using System.Runtime.InteropServices;
using System.Text;

namespace Unravel.Core.Speech;

/// <summary>
/// Converts text to IPA phonemes with the eSpeak NG library that ships inside the Piper folder, using
/// exactly the steps of piper-phonemize (clause loop with terminators, NFD, language-flag removal,
/// clause punctuation). Voices trained by the current Piper treat the diphthongs aɪ, aʊ, ɔɪ, eɪ and oʊ
/// as single phonemes; the 2023 Piper engine Unravel ships cannot express those, so the caller replaces
/// them with private-use characters that the voice's text-mode config maps to the trained ids.
/// Reference implementation for tests: tools/voice_eval/espeak_phonemize.py.
/// </summary>
public sealed class EspeakPhonemizer
{
    private const int AudioOutputSynchronous = 2;
    private const int CharsAuto = 0;
    private const int PhonemesIpa = 0x02;
    private const int ClauseTypeSentence = 0x00080000;

    private static readonly Dictionary<int, string> Punctuation = new()
    {
        [0x80028] = ".", [0x82028] = "?", [0x8302D] = "!", [0x41014] = ", ", [0x4001E] = ": ", [0x4101E] = "; ",
    };

    private static readonly object Gate = new();
    private static EspeakPhonemizer? _instance;
    private static string? _instancePath;

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate int InitializeFn(int output, int buflength, IntPtr path, int options);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate int SetVoiceByNameFn(IntPtr name);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private unsafe delegate IntPtr TextToPhonemesFn(IntPtr* textPtr, int textMode, int phonemeMode, int* terminator);

    private readonly SetVoiceByNameFn _setVoice;
    private readonly TextToPhonemesFn _toPhonemes;
    private string? _currentVoice;

    private EspeakPhonemizer(string library, string dataParent)
    {
        var h = NativeLibrary.Load(library);
        var init = Marshal.GetDelegateForFunctionPointer<InitializeFn>(NativeLibrary.GetExport(h, "espeak_Initialize"));
        _setVoice = Marshal.GetDelegateForFunctionPointer<SetVoiceByNameFn>(NativeLibrary.GetExport(h, "espeak_SetVoiceByName"));
        _toPhonemes = Marshal.GetDelegateForFunctionPointer<TextToPhonemesFn>(NativeLibrary.GetExport(h, "espeak_TextToPhonemesWithTerminator"));
        var p = Marshal.StringToCoTaskMemUTF8(dataParent);
        try
        {
            if (init(AudioOutputSynchronous, 0, p, 0) <= 0)
                throw new InvalidOperationException("The eSpeak NG phonemiser could not start (espeak-ng-data missing?).");
        }
        finally { Marshal.FreeCoTaskMem(p); }
    }

    /// <summary>Loads eSpeak NG from the Piper folder (once per process).</summary>
    public static EspeakPhonemizer Open(string piperDirectory)
    {
        lock (Gate)
        {
            if (_instance != null)
            {
                if (!string.Equals(_instancePath, piperDirectory, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException("eSpeak NG is already loaded from another folder.");
                return _instance;
            }
            var lib = OperatingSystem.IsWindows() ? Path.Combine(piperDirectory, "espeak-ng.dll") : Path.Combine(piperDirectory, "libespeak-ng.so.1");
            if (!File.Exists(lib)) throw new FileNotFoundException("The eSpeak NG library is missing from the speech engine folder.", lib);
            _instance = new EspeakPhonemizer(lib, piperDirectory);
            _instancePath = piperDirectory;
            return _instance;
        }
    }

    /// <summary>
    /// Phonemes for <paramref name="text"/> in <paramref name="voice"/> (e.g. "en-us"), with each key of
    /// <paramref name="replacements"/> replaced by its value (longest keys first).
    /// </summary>
    public unsafe string Phonemize(string text, string voice, IReadOnlyDictionary<string, string>? replacements = null)
    {
        var sb = new StringBuilder();
        lock (Gate)
        {
            if (_currentVoice != voice)
            {
                var v = Marshal.StringToCoTaskMemUTF8(voice);
                try
                {
                    if (_setVoice(v) != 0) throw new InvalidOperationException($"eSpeak NG has no voice '{voice}'.");
                }
                finally { Marshal.FreeCoTaskMem(v); }
                _currentVoice = voice;
            }
            var buffer = Marshal.StringToCoTaskMemUTF8(text);
            try
            {
                IntPtr cursor = buffer;
                int terminator = 0;
                int guard = 0;
                while (cursor != IntPtr.Zero && guard++ < 10000)
                {
                    var result = _toPhonemes(&cursor, CharsAuto, PhonemesIpa, &terminator);
                    var clause = (Marshal.PtrToStringUTF8(result) ?? "").Normalize(NormalizationForm.FormD);
                    bool inFlag = false;
                    foreach (var r in clause.EnumerateRunes())
                    {
                        if (inFlag) { if (r.Value == ')') inFlag = false; }
                        else if (r.Value == '(') inFlag = true;
                        else sb.Append(r.ToString());
                    }
                    if (Punctuation.TryGetValue(terminator & 0x000FFFFF, out var p)) sb.Append(p);
                    if ((terminator & ClauseTypeSentence) == ClauseTypeSentence) sb.Append(' ');
                }
            }
            finally { Marshal.FreeCoTaskMem(buffer); }
        }
        var s = sb.ToString().Trim();
        if (replacements != null)
            foreach (var kv in replacements.OrderByDescending(k => k.Key.Length))
                s = s.Replace(kv.Key, kv.Value, StringComparison.Ordinal);
        return s;
    }
}

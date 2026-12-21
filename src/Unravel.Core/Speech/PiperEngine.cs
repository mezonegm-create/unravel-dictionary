using System.Diagnostics;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace Unravel.Core.Speech;

public enum Accent { UK, US }

public sealed record VoiceInfo(Accent Accent, string Name, string ModelPath, string Description, bool Synthesized = true)
{
    public bool Available => File.Exists(ModelPath) && File.Exists(ModelPath + ".json");

    /// <summary>Model file name without extension, e.g. <c>en_GB-cori-high</c>. Part of the audio cache key.</summary>
    public string Id => Path.GetFileNameWithoutExtension(ModelPath);

    /// <summary>Sample rate from the voice's .onnx.json (22050 when the file cannot be read).</summary>
    public int SampleRate => Config.Rate;

    /// <summary>eSpeak NG voice the model was trained with, from its .onnx.json (e.g. <c>en-us</c>).</summary>
    public string EspeakVoice => Config.Espeak;

    /// <summary>
    /// Set when the voice config has an <c>unravel_phonemizer</c> section: Unravel then phonemises the text
    /// itself (eSpeak voice + diphthong replacements) and Piper reads the phonemes in text mode.
    /// </summary>
    public string? PhonemizerVoice => Config.PhonVoice;
    public IReadOnlyDictionary<string, string> PhonemeReplacements => Config.Merge;

    private VoiceConfig? _config;
    private VoiceConfig Config => _config ??= VoiceConfig.Read(ModelPath + ".json");

    private sealed record VoiceConfig(int Rate, string Espeak, string? PhonVoice, IReadOnlyDictionary<string, string> Merge)
    {
        public static VoiceConfig Read(string path)
        {
            try
            {
                using var doc = System.Text.Json.JsonDocument.Parse(File.ReadAllBytes(path));
                var r = doc.RootElement;
                int rate = r.TryGetProperty("audio", out var a) && a.TryGetProperty("sample_rate", out var sr) ? sr.GetInt32() : 22050;
                string esp = r.TryGetProperty("espeak", out var e) && e.TryGetProperty("voice", out var v) ? v.GetString() ?? "" : "";
                string? phonVoice = null;
                var merge = new Dictionary<string, string>();
                if (r.TryGetProperty("unravel_phonemizer", out var u))
                {
                    phonVoice = u.TryGetProperty("espeak_voice", out var ev) ? ev.GetString() : esp;
                    if (u.TryGetProperty("merge", out var m))
                        foreach (var kv in m.EnumerateObject()) merge[kv.Name] = kv.Value.GetString() ?? "";
                }
                return new VoiceConfig(rate, esp, phonVoice, merge);
            }
            catch { return new VoiceConfig(22050, "", null, new Dictionary<string, string>()); }
        }
    }
}

/// <summary>
/// Offline neural text-to-speech using the Piper engine (separate process, MIT licence).
/// The British and American voices are different models trained on different speakers.
/// Generated audio is cached on disk so repeated words play instantly.
/// </summary>
public sealed class PiperEngine
{
    private readonly string _piperExe;
    private readonly string _cacheDir;
    private readonly SemaphoreSlim _gate = new(2);

    /// <summary>
    /// Version of the audio cache layout. Bump it whenever a voice or the synthesis settings change so
    /// audio made by an older version is never played again. Version 1 (Unravel 1.0.0) stored files in
    /// <c>cache/uk</c> and <c>cache/us</c>, keyed only by accent, speed and text. Version 3 (1.0.2) drops clips made
    /// before the length check, because some of them were babble instead of the word.
    /// </summary>
    public const int CacheVersion = 3;
    private readonly string _versionedCacheDir;

    public VoiceInfo UkVoice { get; }
    public VoiceInfo UsVoice { get; }

    public PiperEngine(string speechDirectory, string cacheDirectory)
    {
        var exe = OperatingSystem.IsWindows() ? "piper.exe" : "piper";
        _piperExe = Path.Combine(speechDirectory, "piper", exe);
        _cacheDir = cacheDirectory;
        _versionedCacheDir = Path.Combine(cacheDirectory, "v" + CacheVersion);
        RemoveOutdatedCache();
        var voices = Path.Combine(speechDirectory, "voices");
        UkVoice = new VoiceInfo(Accent.UK, "Cori (British English)", Path.Combine(voices, "en_GB-cori-high.onnx"),
            "Synthesized British English voice (Piper model en_GB-cori-high, trained on public-domain LibriVox recordings)");
        UkBackupVoice = new VoiceInfo(Accent.UK, "Cori (British English, backup model)", Path.Combine(voices, "en_GB-cori-medium.onnx"),
            "Synthesized British English voice (Piper model en_GB-cori-medium: the same reader, Cori Samuel, from the Hi-Fi TTS dataset, CC BY 4.0); used only for words the main British model cannot say cleanly");
        // 1.0.1: en_US-ljspeech-high was replaced. That model was trained on British (eSpeak "en") phonemes,
        // so it said e.g. "schedule" the British way, and it squeezed single words to about 0.2 s.
        UsVoice = new VoiceInfo(Accent.US, "Kathleen (American English)", Path.Combine(voices, "en_US-kathleen-medium.onnx"),
            "Synthesized American English voice (Piper model en_US-kathleen-medium, trained on a CC0 dataset from the Open Home Foundation)");
    }

    public bool EngineAvailable => File.Exists(_piperExe);
    public VoiceInfo Voice(Accent a) => a == Accent.UK ? UkVoice : UsVoice;
    public bool IsAvailable(Accent a) => EngineAvailable && Voice(a).Available;

    /// <summary>Path the cached WAV for this text would have.</summary>
    public string CachePath(string text, Accent accent, double speed)
    {
        var key = $"{CacheVersion}|{Voice(accent).Id}|{accent}|{speed.ToString("0.00", CultureInfo.InvariantCulture)}|{text.Trim()}";
        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(key)))[..24].ToLowerInvariant();
        return Path.Combine(_versionedCacheDir, accent.ToString().ToLowerInvariant(), hash + ".wav");
    }

    /// <summary>Deletes audio cached by older versions (any folder in the cache root except the current one).</summary>
    private void RemoveOutdatedCache()
    {
        try
        {
            if (!Directory.Exists(_cacheDir)) return;
            foreach (var d in Directory.EnumerateDirectories(_cacheDir))
                if (!string.Equals(Path.GetFileName(d), "v" + CacheVersion, StringComparison.OrdinalIgnoreCase))
                    try { Directory.Delete(d, true); } catch { }
            foreach (var f in Directory.EnumerateFiles(_cacheDir, "*.wav"))
                try { File.Delete(f); } catch { }
        }
        catch { }
    }

    /// <summary>Synthesises <paramref name="text"/> (or returns the cached file). Speed 1.0 = normal; 0.5 = half speed.</summary>
    public async Task<string> SynthesizeAsync(string text, Accent accent, double speed = 1.0, CancellationToken ct = default)
    {
        text = TextNormalizer.Clean(text);
        if (text.Length == 0) throw new ArgumentException("Nothing to pronounce.");
        if (text.Length > 600) text = text[..600];
        var voice = Voice(accent);
        if (!EngineAvailable) throw new FileNotFoundException("The offline speech engine is not installed.", _piperExe);
        if (!voice.Available) throw new FileNotFoundException($"The {accent} voice is not installed.", voice.ModelPath);
        speed = Math.Clamp(speed, 0.4, 2.0);
        var path = CachePath(text, accent, speed);
        if (File.Exists(path) && new FileInfo(path).Length > 44) return path;
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var tmp = path + "." + Guid.NewGuid().ToString("N")[..8] + ".tmp";
        await _gate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            LastWarning = null;
            LastUsedBackup = false;
            string? chosen = null, best = null;
            double bestLen = double.MaxValue;
            var all = new List<string>();
            // Neural voices are random: now and then a short word comes out as seconds of babble (seen with the
            // British voice for "and", "bed", "good"...). Make up to MaxBatches x CandidatesPerBatch takes, one
            // engine run per batch, and keep the first whose speech length is plausible for the text.
            async Task TryVoiceAsync(VoiceInfo v, string tag)
            {
                var input = text;
                if (v.PhonemizerVoice != null)
                {
                    // Newer voices: phonemise here (eSpeak voice from the config, diphthongs as single tokens);
                    // the voice's config puts Piper in text mode so it reads these phonemes directly.
                    var phonemizer = EspeakPhonemizer.Open(Path.GetDirectoryName(_piperExe)!);
                    input = phonemizer.Phonemize(text, v.PhonemizerVoice, v.PhonemeReplacements);
                    if (input.Length == 0) throw new InvalidOperationException("Nothing to pronounce.");
                }
                else if (char.IsLetterOrDigit(text[^1])) input += "."; // a sentence end makes the older model stop cleanly
                for (int batch = 0; batch < MaxBatches && chosen == null; batch++)
                {
                    var outs = Enumerable.Range(0, CandidatesPerBatch).Select(i => $"{tmp}.{tag}{batch}{i}.wav").ToList();
                    all.AddRange(outs);
                    await RunPiperAsync(v, input, outs, speed, ct).ConfigureAwait(false);
                    foreach (var o in outs)
                    {
                        if (!File.Exists(o) || new FileInfo(o).Length <= 44) continue;
                        var w = WavFile.Read(o);
                        if (w.SampleRate != voice.SampleRate) continue;
                        var len = SpeechSeconds(w);
                        if (len <= MaxPlausibleSpeech(text, speed)) { chosen = o; break; }
                        if (len < bestLen) { bestLen = len; best = o; }
                    }
                }
            }
            await TryVoiceAsync(voice, "a").ConfigureAwait(false);
            // 1.0.2: for the few words the British "high" model cannot say cleanly (bed, dead, end, of, could...),
            // use the newer model of the same reader, Cori Samuel (en_GB-cori-medium), for that word only.
            if (chosen == null && accent == Accent.UK && UkBackupVoice.Available && UkBackupVoice.SampleRate == voice.SampleRate)
            {
                await TryVoiceAsync(UkBackupVoice, "b").ConfigureAwait(false);
                if (chosen != null) LastUsedBackup = true;
            }
            bool verified = chosen != null;
            chosen ??= best ?? throw new InvalidOperationException("The speech engine produced no audio.");
            var wav = WavFile.Read(chosen);
            if (wav.SampleRate != voice.SampleRate)
                throw new InvalidOperationException($"The speech engine wrote {wav.SampleRate} Hz audio but the voice is {voice.SampleRate} Hz.");
            // The American voice starts sounding at the very first sample; audio devices need a moment to
            // start, which can swallow the first consonant, so its clips get a 60 ms lead-in. The British
            // voice already begins with silence and its files are left exactly as Piper writes them.
            if (accent == Accent.US)
            {
                var (start, _) = wav.SpeechSpan();
                if (start < wav.SampleRate * wav.Channels / 100)
                    wav = wav.WithSilencePadding(0.06, 0);
            }
            wav.Write(tmp);
            foreach (var o in all) try { File.Delete(o); } catch { }
            if (!verified)
            {
                // Never cache a take that failed the check: keep it outside the cache so the next request tries again.
                var unchecked_ = Path.Combine(_cacheDir, "unchecked", Path.GetFileName(path));
                Directory.CreateDirectory(Path.GetDirectoryName(unchecked_)!);
                if (File.Exists(unchecked_)) File.Delete(unchecked_);
                File.Move(tmp, unchecked_);
                LastWarning = $"The {accent} voice could not produce a clean recording of \"{(text.Length > 40 ? text[..40] + "…" : text)}\".";
                return unchecked_;
            }
            if (File.Exists(path)) File.Delete(path);
            File.Move(tmp, path);
            return path;
        }
        finally
        {
            _gate.Release();
            try { if (File.Exists(tmp)) File.Delete(tmp); } catch { }
        }
    }

    public const int CandidatesPerBatch = 3;
    public const int MaxBatches = 3;

    /// <summary>Set when the last request could not pass the length check (the audio was still played, but not cached).</summary>
    public string? LastWarning { get; private set; }

    /// <summary>True when the last British clip came from <see cref="UkBackupVoice"/>.</summary>
    public bool LastUsedBackup { get; private set; }

    /// <summary>Same reader as the British voice (Cori Samuel), newer model; used only for words the main model babbles.</summary>
    public VoiceInfo UkBackupVoice { get; }

    /// <summary>
    /// Longest plausible speech for a text at the given speed: 0.55 s plus 0.11 s per letter or digit.
    /// Real words measured with both voices stay well inside it (e.g. "love" 0.6 s, "pronunciation" 1.0 s);
    /// babble runs to several seconds.
    /// </summary>
    public static double MaxPlausibleSpeech(string text, double speed = 1.0) =>
        (0.55 + 0.11 * text.Count(char.IsLetterOrDigit)) / Math.Clamp(speed, 0.4, 2.0);

    /// <summary>Seconds between the first and last sound louder than 40 dB below the peak.</summary>
    public static double SpeechSeconds(WavFile w)
    {
        var (a, b) = w.SpeechSpan();
        return w.SampleRate > 0 ? (b - a) / (double)(w.SampleRate * w.Channels) : 0;
    }

    private async Task RunPiperAsync(VoiceInfo voice, string input, IReadOnlyList<string> outputs, double speed, CancellationToken ct)
    {
        var psi = new ProcessStartInfo
        {
            FileName = _piperExe,
            WorkingDirectory = Path.GetDirectoryName(_piperExe)!,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
            StandardInputEncoding = new UTF8Encoding(false),
        };
        psi.ArgumentList.Add("--model");
        psi.ArgumentList.Add(voice.ModelPath);
        psi.ArgumentList.Add("--json-input");
        psi.ArgumentList.Add("--length_scale");
        psi.ArgumentList.Add((1.0 / speed).ToString("0.00", CultureInfo.InvariantCulture));
        psi.ArgumentList.Add("--sentence_silence");
        psi.ArgumentList.Add("0.1");
        using var p = Process.Start(psi) ?? throw new InvalidOperationException("Could not start the speech engine.");
        var errTask = p.StandardError.ReadToEndAsync(ct);
        var outTask = p.StandardOutput.ReadToEndAsync(ct);
        var opts = new System.Text.Json.JsonSerializerOptions { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
        foreach (var o in outputs)
            await p.StandardInput.WriteLineAsync(System.Text.Json.JsonSerializer.Serialize(new Dictionary<string, string> { ["text"] = input, ["output_file"] = o }, opts).AsMemory(), ct).ConfigureAwait(false);
        p.StandardInput.Close();
        using (ct.Register(() => { try { if (!p.HasExited) p.Kill(true); } catch { } }))
            await p.WaitForExitAsync(ct).ConfigureAwait(false);
        await Task.WhenAll(errTask, outTask).ConfigureAwait(false);
        if (p.ExitCode != 0 || !outputs.Any(o => File.Exists(o) && new FileInfo(o).Length > 44))
            throw new InvalidOperationException("The speech engine failed: " + errTask.Result.Trim().Split('\n').LastOrDefault());
    }

    /// <summary>Duration of a PCM WAV file in seconds (0 if unreadable).</summary>
    public static double WavDuration(string path)
    {
        try { return WavFile.Read(path).Seconds; }
        catch { return 0; }
    }

    public long CacheSizeBytes() =>
        Directory.Exists(_cacheDir) ? new DirectoryInfo(_cacheDir).EnumerateFiles("*.wav", SearchOption.AllDirectories).Sum(f => f.Length) : 0;

    public void ClearCache()
    {
        if (Directory.Exists(_cacheDir)) Directory.Delete(_cacheDir, true);
    }
}

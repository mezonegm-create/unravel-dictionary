using System.Diagnostics;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace Unravel.Core.Speech;

public enum Accent { UK, US }

public sealed record VoiceInfo(Accent Accent, string Name, string ModelPath, string Description, bool Synthesized = true)
{
    public bool Available => File.Exists(ModelPath) && File.Exists(ModelPath + ".json");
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

    public VoiceInfo UkVoice { get; }
    public VoiceInfo UsVoice { get; }

    public PiperEngine(string speechDirectory, string cacheDirectory)
    {
        var exe = OperatingSystem.IsWindows() ? "piper.exe" : "piper";
        _piperExe = Path.Combine(speechDirectory, "piper", exe);
        _cacheDir = cacheDirectory;
        var voices = Path.Combine(speechDirectory, "voices");
        UkVoice = new VoiceInfo(Accent.UK, "Cori (British English)", Path.Combine(voices, "en_GB-cori-high.onnx"),
            "Synthesized British English voice (Piper model en_GB-cori-high, trained on public-domain LibriVox recordings)");
        UsVoice = new VoiceInfo(Accent.US, "LJ (American English)", Path.Combine(voices, "en_US-ljspeech-high.onnx"),
            "Synthesized American English voice (Piper model en_US-ljspeech-high, trained on the public-domain LJ Speech dataset)");
    }

    public bool EngineAvailable => File.Exists(_piperExe);
    public VoiceInfo Voice(Accent a) => a == Accent.UK ? UkVoice : UsVoice;
    public bool IsAvailable(Accent a) => EngineAvailable && Voice(a).Available;

    /// <summary>Path the cached WAV for this text would have.</summary>
    public string CachePath(string text, Accent accent, double speed)
    {
        var key = $"{accent}|{speed.ToString("0.00", CultureInfo.InvariantCulture)}|{text.Trim()}";
        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(key)))[..24].ToLowerInvariant();
        return Path.Combine(_cacheDir, accent.ToString().ToLowerInvariant(), hash + ".wav");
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
            psi.ArgumentList.Add("--output_file");
            psi.ArgumentList.Add(tmp);
            psi.ArgumentList.Add("--length_scale");
            psi.ArgumentList.Add((1.0 / speed).ToString("0.00", CultureInfo.InvariantCulture));
            psi.ArgumentList.Add("--sentence_silence");
            psi.ArgumentList.Add("0.1");
            using var p = Process.Start(psi) ?? throw new InvalidOperationException("Could not start the speech engine.");
            var errTask = p.StandardError.ReadToEndAsync(ct);
            var outTask = p.StandardOutput.ReadToEndAsync(ct);
            await p.StandardInput.WriteLineAsync(text.AsMemory(), ct).ConfigureAwait(false);
            p.StandardInput.Close();
            using (ct.Register(() => { try { if (!p.HasExited) p.Kill(true); } catch { } }))
                await p.WaitForExitAsync(ct).ConfigureAwait(false);
            await Task.WhenAll(errTask, outTask).ConfigureAwait(false);
            if (p.ExitCode != 0 || !File.Exists(tmp) || new FileInfo(tmp).Length <= 44)
                throw new InvalidOperationException("The speech engine failed: " + errTask.Result.Trim().Split('\n').LastOrDefault());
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

    /// <summary>Duration of a PCM WAV file in seconds (0 if unreadable).</summary>
    public static double WavDuration(string path)
    {
        try
        {
            using var br = new BinaryReader(File.OpenRead(path));
            br.BaseStream.Seek(22, SeekOrigin.Begin);
            int channels = br.ReadInt16();
            int rate = br.ReadInt32();
            br.BaseStream.Seek(34, SeekOrigin.Begin);
            int bits = br.ReadInt16();
            long data = br.BaseStream.Length - 44;
            return data / (double)(rate * channels * (bits / 8));
        }
        catch { return 0; }
    }

    public long CacheSizeBytes() =>
        Directory.Exists(_cacheDir) ? new DirectoryInfo(_cacheDir).EnumerateFiles("*.wav", SearchOption.AllDirectories).Sum(f => f.Length) : 0;

    public void ClearCache()
    {
        if (Directory.Exists(_cacheDir)) Directory.Delete(_cacheDir, true);
    }
}

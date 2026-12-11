using System.IO;
using System.Media;
using System.Speech.Synthesis;
using Unravel.Core.Speech;

namespace Unravel.App.Services;

public sealed record SpeechResult(string File, Accent Accent, string VoiceLabel, bool Synthesized, double Seconds);

/// <summary>
/// Plays pronunciations. Primary engine: the bundled offline Piper voices (one British, one American).
/// Fallback (only if the bundled voices are missing): an installed Windows voice whose culture is
/// en-GB or en-US. A fallback is never used for the other accent, so the UK and US buttons never
/// play the same voice while pretending they differ.
/// </summary>
public sealed class AudioService
{
    private readonly PiperEngine _piper;
    private SoundPlayer? _player;
    public SpeechResult? Last { get; private set; }

    public AudioService(PiperEngine piper) => _piper = piper;

    public string VoiceLabel(Accent a)
    {
        if (_piper.IsAvailable(a)) return _piper.Voice(a).Name + " — synthesized voice (Piper, offline)";
        var w = WindowsVoice(a);
        return w != null ? w + " — Windows voice (synthesized)" : "not installed";
    }

    public bool IsAvailable(Accent a) => _piper.IsAvailable(a) || WindowsVoice(a) != null;

    private static string? WindowsVoice(Accent a)
    {
        try
        {
            using var s = new SpeechSynthesizer();
            var culture = a == Accent.UK ? "en-GB" : "en-US";
            return s.GetInstalledVoices().Where(v => v.Enabled && v.VoiceInfo.Culture.Name == culture).Select(v => v.VoiceInfo.Name).FirstOrDefault();
        }
        catch { return null; }
    }

    public async Task<SpeechResult> PrepareAsync(string text, Accent accent, double speed, CancellationToken ct = default)
    {
        if (_piper.IsAvailable(accent))
        {
            var f = await _piper.SynthesizeAsync(text, accent, speed, ct);
            return new SpeechResult(f, accent, _piper.Voice(accent).Name, true, PiperEngine.WavDuration(f));
        }
        var name = WindowsVoice(accent) ?? throw new InvalidOperationException(
            $"No {(accent == Accent.UK ? "British" : "American")} English voice is installed. Reinstall Unravel with its voice package.");
        var path = _piper.CachePath("win|" + name + "|" + text, accent, speed);
        if (!File.Exists(path))
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            await Task.Run(() =>
            {
                using var s = new SpeechSynthesizer();
                s.SelectVoice(name);
                s.Rate = (int)Math.Round((speed - 1.0) * 10);
                s.SetOutputToWaveFile(path);
                s.Speak(text);
                s.SetOutputToNull();
            }, ct);
        }
        return new SpeechResult(path, accent, name, true, PiperEngine.WavDuration(path));
    }

    public async Task<SpeechResult> SpeakAsync(string text, Accent accent, double speed, CancellationToken ct = default)
    {
        var r = await PrepareAsync(text, accent, speed, ct);
        Play(r.File);
        Last = r;
        return r;
    }

    public void Play(string file)
    {
        try { _player?.Stop(); } catch { }
        _player = new SoundPlayer(file);
        _player.Load();
        _player.Play();
    }

    public bool Repeat()
    {
        if (Last == null || !File.Exists(Last.File)) return false;
        Play(Last.File);
        return true;
    }

    public void Stop()
    {
        try { _player?.Stop(); } catch { }
    }
}

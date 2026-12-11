using Unravel.Core.Speech;

namespace Unravel.Core.Tests;

public class SpeechTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "unravel-speech-" + Guid.NewGuid().ToString("N"));

    public SpeechTests() => Directory.CreateDirectory(_dir);
    public void Dispose() { try { Directory.Delete(_dir, true); } catch { } }

    private static WavFile Tone(int rate, double leadSilence, double tone, double tail)
    {
        int lead = (int)(leadSilence * rate), n = (int)(tone * rate), t = (int)(tail * rate);
        var s = new short[lead + n + t];
        for (int i = 0; i < n; i++) s[lead + i] = (short)(8000 * Math.Sin(2 * Math.PI * 220 * i / rate));
        return new WavFile { SampleRate = rate, Samples = s };
    }

    [Fact]
    public void WavRoundTripAndDuration()
    {
        var p = Path.Combine(_dir, "a.wav");
        Tone(22050, 0.05, 0.5, 0.1).Write(p);
        var w = WavFile.Read(p);
        Assert.Equal(22050, w.SampleRate);
        Assert.Equal(0.65, w.Seconds, 2);
        Assert.Equal(0.65, PiperEngine.WavDuration(p), 2);
        Assert.Equal(44 + w.Samples.Length * 2, new FileInfo(p).Length);
    }

    [Fact]
    public void ReaderHandlesExtraChunks()
    {
        var p = Path.Combine(_dir, "b.wav");
        Tone(16000, 0, 0.25, 0).Write(p);
        var bytes = File.ReadAllBytes(p).ToList();
        // insert a LIST chunk between fmt and data
        var list = new List<byte>(); list.AddRange("LIST"u8.ToArray()); list.AddRange(BitConverter.GetBytes(4)); list.AddRange("INFO"u8.ToArray());
        bytes.InsertRange(36, list);
        File.WriteAllBytes(p, bytes.ToArray());
        var w = WavFile.Read(p);
        Assert.Equal(16000, w.SampleRate);
        Assert.Equal(0.25, w.Seconds, 2);
    }

    [Fact]
    public void PaddingAddsLeadInOnlyWhenSoundStartsImmediately()
    {
        var immediate = Tone(22050, 0, 0.3, 0.1);
        var (s0, _) = immediate.SpeechSpan();
        Assert.True(s0 < 221);
        var padded = immediate.WithSilencePadding(0.06, 0);
        var (s1, e1) = padded.SpeechSpan();
        Assert.InRange(s1 / 22050.0, 0.055, 0.075);
        Assert.Equal(0.3, (e1 - s1) / 22050.0, 1);

        var already = Tone(22050, 0.08, 0.3, 0.1);
        Assert.Same(already, already.WithSilencePadding(0.06, 0));
    }

    [Fact]
    public void CacheKeyDependsOnVoiceAndOldCacheIsRemoved()
    {
        var cache = Path.Combine(_dir, "audio-cache");
        Directory.CreateDirectory(Path.Combine(cache, "us"));
        File.WriteAllText(Path.Combine(cache, "us", "old.wav"), "x");
        var e = new PiperEngine(Path.Combine(_dir, "speech"), cache);
        Assert.False(Directory.Exists(Path.Combine(cache, "us")));
        var us = e.CachePath("love", Accent.US, 1.0);
        var uk = e.CachePath("love", Accent.UK, 1.0);
        Assert.NotEqual(us, uk);
        Assert.Contains(Path.Combine(cache, "v" + PiperEngine.CacheVersion), us);
        Assert.Equal(us, e.CachePath(" love ", Accent.US, 1.0));
        Assert.NotEqual(us, e.CachePath("love", Accent.US, 0.8));
    }
}

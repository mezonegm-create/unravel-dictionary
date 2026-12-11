namespace Unravel.Core.Speech;

/// <summary>Minimal reader/writer for 16-bit PCM WAV files as written by Piper.</summary>
public sealed class WavFile
{
    public int SampleRate { get; init; }
    public short Channels { get; init; } = 1;
    public short BitsPerSample { get; init; } = 16;
    public short[] Samples { get; init; } = Array.Empty<short>();

    public double Seconds => SampleRate > 0 && Channels > 0 ? Samples.Length / (double)(SampleRate * Channels) : 0;

    /// <summary>Reads a RIFF/WAVE file, walking the chunk list instead of assuming a 44-byte header.</summary>
    public static WavFile Read(string path)
    {
        using var br = new BinaryReader(File.OpenRead(path));
        if (new string(br.ReadChars(4)) != "RIFF") throw new InvalidDataException("Not a RIFF file.");
        br.ReadInt32();
        if (new string(br.ReadChars(4)) != "WAVE") throw new InvalidDataException("Not a WAVE file.");
        int rate = 0; short ch = 0, bits = 0, fmt = 0;
        short[]? samples = null;
        while (br.BaseStream.Position + 8 <= br.BaseStream.Length)
        {
            var id = new string(br.ReadChars(4));
            int size = br.ReadInt32();
            long next = br.BaseStream.Position + size + (size & 1);
            if (id == "fmt ")
            {
                fmt = br.ReadInt16(); ch = br.ReadInt16(); rate = br.ReadInt32();
                br.ReadInt32(); br.ReadInt16(); bits = br.ReadInt16();
            }
            else if (id == "data")
            {
                long avail = Math.Min(size, br.BaseStream.Length - br.BaseStream.Position);
                var bytes = br.ReadBytes((int)avail);
                samples = new short[bytes.Length / 2];
                Buffer.BlockCopy(bytes, 0, samples, 0, samples.Length * 2);
            }
            if (next > br.BaseStream.Length) break;
            br.BaseStream.Seek(next, SeekOrigin.Begin);
        }
        if (fmt != 1 || bits != 16) throw new InvalidDataException($"Unsupported WAV format (format {fmt}, {bits}-bit).");
        if (samples == null || rate <= 0 || ch <= 0) throw new InvalidDataException("The WAV file has no audio data.");
        return new WavFile { SampleRate = rate, Channels = ch, BitsPerSample = bits, Samples = samples };
    }

    /// <summary>Writes a canonical 44-byte-header PCM file.</summary>
    public void Write(string path)
    {
        using var bw = new BinaryWriter(File.Create(path));
        int dataBytes = Samples.Length * 2;
        bw.Write("RIFF"u8); bw.Write(36 + dataBytes); bw.Write("WAVE"u8);
        bw.Write("fmt "u8); bw.Write(16); bw.Write((short)1); bw.Write(Channels); bw.Write(SampleRate);
        bw.Write(SampleRate * Channels * 2); bw.Write((short)(Channels * 2)); bw.Write((short)16);
        bw.Write("data"u8); bw.Write(dataBytes);
        var bytes = new byte[dataBytes];
        Buffer.BlockCopy(Samples, 0, bytes, 0, dataBytes);
        bw.Write(bytes);
    }

    /// <summary>
    /// Index range [start, end) of samples louder than <paramref name="thresholdDb"/> below the loudest 5 ms window.
    /// </summary>
    public (int Start, int End) SpeechSpan(double thresholdDb = -40)
    {
        int hop = Math.Max(1, SampleRate * Channels / 200);
        var db = new List<double>();
        for (int i = 0; i < Samples.Length; i += hop)
        {
            double sum = 0; int n = Math.Min(hop, Samples.Length - i);
            for (int j = 0; j < n; j++) { double s = Samples[i + j] / 32768.0; sum += s * s; }
            db.Add(10 * Math.Log10(sum / Math.Max(1, n) + 1e-18));
        }
        if (db.Count == 0) return (0, 0);
        double peak = db.Max();
        int first = db.FindIndex(d => d > peak + thresholdDb), last = db.FindLastIndex(d => d > peak + thresholdDb);
        if (first < 0) return (0, 0);
        return (first * hop, Math.Min(Samples.Length, (last + 1) * hop));
    }

    /// <summary>
    /// Returns a copy with at least <paramref name="minLead"/> seconds of silence before the speech and
    /// <paramref name="minTail"/> after it. Audio devices often take a moment to start, so a clip that
    /// begins with sound at its very first sample loses its first consonant when played.
    /// </summary>
    public WavFile WithSilencePadding(double minLead, double minTail)
    {
        var (start, end) = SpeechSpan();
        int frame = Channels;
        int needLead = Math.Max(0, (int)(minLead * SampleRate) * frame - start);
        int needTail = Math.Max(0, (int)(minTail * SampleRate) * frame - (Samples.Length - end));
        needLead -= needLead % frame; needTail -= needTail % frame;
        if (needLead == 0 && needTail == 0) return this;
        var s = new short[Samples.Length + needLead + needTail];
        Array.Copy(Samples, 0, s, needLead, Samples.Length);
        if (needLead > 0)
        {
            // 3 ms fade-in so a clip that starts mid-waveform does not click after the added silence.
            int ramp = Math.Min(Samples.Length, SampleRate * frame * 3 / 1000);
            for (int i = 0; i < ramp; i++) s[needLead + i] = (short)(s[needLead + i] * (i / (double)ramp));
        }
        return new WavFile { SampleRate = SampleRate, Channels = Channels, BitsPerSample = BitsPerSample, Samples = s };
    }
}

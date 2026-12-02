namespace AF.Mixer.Engine.Export;

/// <summary>Ziel für gerenderte Stereo-Samples (WAV, AIFF, FLAC …).</summary>
public interface IAudioSampleSink : IDisposable
{
    /// <summary>Schreibt verschachtelte Samples (L, R, L, R …), Bereich −1 … +1.</summary>
    void WriteInterleavedSamples(ReadOnlySpan<float> interleavedSamples);
}

/// <summary>
/// Wandelt Gleitkomma-Samples in Ganzzahlen mit 16 oder 24 Bit. Bei 16 Bit mit dreieckförmigem Dither (TPDF), damit
/// leise Ausklänge nicht verzerren – dieselbe Rechnung wie <see cref="WaveFileWriter"/>.
/// </summary>
public sealed class PcmQuantizer(int bitsPerSample)
{
    private uint _ditherState = 0x9E3779B9;

    /// <summary>Bits je Sample (16 oder 24).</summary>
    public int BitsPerSample { get; } = bitsPerSample is 16 or 24 ? bitsPerSample : throw new ArgumentOutOfRangeException(nameof(bitsPerSample));

    /// <summary>Wandelt ein Sample.</summary>
    public int Quantize(float sample)
    {
        double sampleValue = Math.Clamp(sample, -1.0f, 1.0f);
        if (BitsPerSample == 16)
        {
            double dither = (NextDitherValue() - NextDitherValue()) / 32_768.0;
            return (int)Math.Clamp(Math.Round((sampleValue + dither) * 32_767.0), short.MinValue, short.MaxValue);
        }

        return (int)Math.Clamp(Math.Round(sampleValue * 8_388_607.0), -8_388_608, 8_388_607);
    }

    private double NextDitherValue()
    {
        _ditherState ^= _ditherState << 13;
        _ditherState ^= _ditherState >> 17;
        _ditherState ^= _ditherState << 5;
        return _ditherState / (double)uint.MaxValue;
    }
}

using AF.Mixer.Dsp.Effects;

namespace AF.Mixer.Dsp.Vocoder;

/// <summary>Eine gesprochene oder gesungene Aufnahme als Stimme des Vocoders (mono).</summary>
/// <param name="Samples">Samples.</param>
/// <param name="SampleRate">Abtastrate der Aufnahme.</param>
public sealed record VoiceSample(float[] Samples, double SampleRate)
{
    /// <summary>Länge in Sekunden.</summary>
    public double DurationSeconds => SampleRate > 0.0 ? Samples.Length / SampleRate : 0.0;
}

/// <summary>
/// Stimme, die ein Instrument oder Effekt bekommt: ein laufendes Signal (Spur, Mikrofon) oder eine Aufnahme. Entsteht
/// außerhalb des Audio-Threads und ändert sich danach nicht mehr; nur die Verzögerungsspeicher gehören dem Audio-Thread.
/// </summary>
public sealed class VoiceInput
{
    private const int DelayCapacity = 1 << 16;

    /// <summary>Laufendes Signal; null, wenn eine Aufnahme spielt.</summary>
    public ISidechainSignal? Signal { get; init; }

    /// <summary>Aufnahme; null bei einem laufenden Signal.</summary>
    public VoiceSample? Sample { get; init; }

    /// <summary>Aufnahme bei jeder Taste neu beginnen, sonst nur bei der ersten nach einer Pause.</summary>
    public bool IsRetriggered { get; init; } = true;

    /// <summary>Aufnahme wiederholen, solange Tasten gehalten werden.</summary>
    public bool IsLooped { get; init; } = true;

    /// <summary>Länge der Aufnahme auf ganze Schläge des Songtempos bringen.</summary>
    public bool IsTempoFitted { get; init; } = true;

    /// <summary>Grundton der Tonart 0 … 11 zum Einrasten; −1 = alle Halbtöne.</summary>
    public int KeyRoot { get; init; } = -1;

    /// <summary>Tonart in Moll.</summary>
    public bool IsMinorKey { get; init; }

    /// <summary>
    /// Verzögerung, mit der die Stimme ankommt (Effekte auf ihrer Spur), in Samples. Der Synth wird um so viel verzögert,
    /// damit beides zusammenpasst, und meldet sie dem Latenzausgleich.
    /// </summary>
    public int LatencySamples
    {
        get;
        init
        {
            field = Math.Clamp(value, 0, DelayCapacity - 1);
            if (field > 0)
            {
                DelayLeft = new float[DelayCapacity];
                DelayRight = new float[DelayCapacity];
            }
        }
    }

    /// <summary>Die Töne der Tonart als Bitmaske (Bit 0 = C).</summary>
    public int ScaleMask
    {
        get
        {
            if (KeyRoot < 0)
            {
                return 0xFFF;
            }

            int pattern = IsMinorKey ? 0b0101_1010_1101 : 0b1010_1011_0101;
            int root = KeyRoot % 12;
            return ((pattern << root) | (pattern >> (12 - root))) & 0xFFF;
        }
    }

    private float[] DelayLeft { get; init; } = [];

    private float[] DelayRight { get; init; } = [];

    private int _delayPosition;

    /// <summary>Verzögert den Synth um <see cref="LatencySamples"/> (Audio-Thread).</summary>
    internal void DelayCarrier(Span<float> leftChannel, Span<float> rightChannel)
    {
        if (LatencySamples == 0)
        {
            return;
        }

        for (int frame = 0; frame < leftChannel.Length; frame++)
        {
            int readPosition = (_delayPosition - LatencySamples) & (DelayCapacity - 1);
            DelayLeft[_delayPosition] = leftChannel[frame];
            DelayRight[_delayPosition] = rightChannel[frame];
            leftChannel[frame] = DelayLeft[readPosition];
            rightChannel[frame] = DelayRight[readPosition];
            _delayPosition = (_delayPosition + 1) & (DelayCapacity - 1);
        }
    }
}

/// <summary>Instrument, das eine Stimme hört (Vocoder, Tonhöhe, Modulation).</summary>
public interface IVoiceInputInstrument
{
    /// <summary>Stimme; null = der mitgelieferte Satz (beliebiger Thread, wirkt ab dem nächsten Block).</summary>
    VoiceInput? VoiceInput { get; set; }

    /// <summary>Der Klang benutzt die Stimme gerade.</summary>
    bool UsesVoice { get; }

    /// <summary>Verzögerung des Klangs durch die Anpassung an die Stimme in Samples.</summary>
    int VoiceLatencySamples { get; }

    /// <summary>Meldet die Position des Blocks auf der Zeitleiste (Audio-Thread, vor dem ersten Render-Abschnitt).</summary>
    void BeginVoiceBlock(long timelineSample);

    /// <summary>Messwerte der Stimme für die Anzeige.</summary>
    VoiceMeter VoiceMeter { get; }
}

/// <summary>Messwerte des Vocoders für die Oberfläche; der Audio-Thread schreibt, die Oberfläche liest.</summary>
public sealed class VoiceMeter
{
    private readonly float[] _bands = new float[VocoderCore.MaximumBands];
    private int _bandCount;
    private float _level;
    private float _unvoiced;
    private float _note = float.NaN;
    private long _watchedUntil;

    /// <summary>Anzahl der gezeigten Bänder.</summary>
    public int BandCount => Volatile.Read(ref _bandCount);

    /// <summary>Pegel der Stimme 0 … 1.</summary>
    public float Level => Volatile.Read(ref _level);

    /// <summary>Zischlaut 0 … 1.</summary>
    public float Unvoiced => Volatile.Read(ref _unvoiced);

    /// <summary>Tonhöhe als MIDI-Note; NaN = kein Ton.</summary>
    public float Note => Volatile.Read(ref _note);

    /// <summary>Pegel eines Bandes 0 … 1.</summary>
    public float Band(int bandIndex) => (uint)bandIndex < (uint)_bands.Length ? Volatile.Read(ref _bands[bandIndex]) : 0f;

    /// <summary>
    /// Eine Anzeige schaut gerade zu: Die Bänder der Stimme werden auch gemessen, solange kein Ton klingt (die nächste halbe
    /// Sekunde).
    /// </summary>
    public void Watch() => Volatile.Write(ref _watchedUntil, Environment.TickCount64 + 500);

    /// <summary>Eine Anzeige schaut zu.</summary>
    internal bool IsWatched => Environment.TickCount64 < Volatile.Read(ref _watchedUntil);

    internal void Update(ReadOnlySpan<float> bands, double level, double unvoiced, double note)
    {
        bands.CopyTo(_bands);
        Volatile.Write(ref _bandCount, bands.Length);
        Volatile.Write(ref _level, (float)level);
        Volatile.Write(ref _unvoiced, (float)unvoiced);
        Volatile.Write(ref _note, (float)note);
    }
}

using AF.Mixer.Dsp.Effects;
using AF.Mixer.Model;

namespace AF.Mixer.Engine.Graph;

/// <summary>Informationen zum aktuell verarbeiteten Block, für alle Knoten gleich.</summary>
/// <param name="SampleRate">Abtastrate in Hz.</param>
/// <param name="FrameCount">Anzahl Frames in diesem Block.</param>
/// <param name="TimelineStartSample">Position des ersten Frames auf der Zeitleiste in Samples.</param>
/// <param name="TempoBeatsPerMinute">Tempo am Blockanfang (bei gleitendem Tempo ändert es sich im Block kaum).</param>
/// <param name="IsPlaying">True, wenn der Transport läuft.</param>
/// <param name="Tempo">Tempokarte für Umrechnungen über den Block hinaus; null = gleichbleibendes Tempo.</param>
/// <param name="Meter">Taktartkarte; null = 4/4.</param>
public readonly record struct ProcessContext(
    double SampleRate,
    int FrameCount,
    long TimelineStartSample,
    double TempoBeatsPerMinute,
    bool IsPlaying,
    TempoMap? Tempo = null,
    MeterMap? Meter = null)
{
    /// <summary>Samples pro Schlag beim Tempo am Blockanfang.</summary>
    public double SamplesPerBeat => SampleRate * 60.0 / TempoBeatsPerMinute;

    /// <summary>Position des Blockanfangs in Schlägen.</summary>
    public double StartBeat => SampleToBeat(TimelineStartSample);

    /// <summary>Position direkt nach dem Blockende in Schlägen.</summary>
    public double EndBeat => SampleToBeat(TimelineStartSample + FrameCount);

    /// <summary>Sample-Position eines Schlags (mit Tempowechseln).</summary>
    public long BeatToSample(double beat) => Tempo is null ? (long)Math.Round(beat * SamplesPerBeat) : Tempo.BeatToSample(beat, SampleRate);

    /// <summary>Schlag an einer Sample-Position (mit Tempowechseln).</summary>
    public double SampleToBeat(double sample) => Tempo is null ? sample / SamplesPerBeat : Tempo.SampleToBeat(sample, SampleRate);

    /// <summary>Zeitbezug für Effekte und Instrumente am Blockanfang.</summary>
    public EffectTiming EffectTiming() => EffectTimingAt(TimelineStartSample);

    /// <summary>Zeitbezug für Effekte ab einer Sample-Position im Block (Automation in Teilblöcken).</summary>
    public EffectTiming EffectTimingAt(long sample)
    {
        double beat = SampleToBeat(sample);
        MeterSegment meter = Meter?.SegmentAtBeat(beat) ?? new MeterSegment(0, 0.0, 4, 4);
        return new EffectTiming(SampleRate, SamplesPerBeat, sample, IsPlaying, beat, meter.Numerator, meter.Denominator);
    }
}

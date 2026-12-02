using AF.Mixer.Dsp.Analysis;

namespace AF.Mixer.Dsp.Effects;

/// <summary>
/// Messwerte eines Effekts für das Bild auf der Gerätekarte: Spitzenpegel am Ein- und Ausgang, größte Pegelreduktion
/// seit dem letzten Abruf und auf Wunsch ein Abgriff des Eingangs für das Spektrum. Gemessen wird nur, solange jemand
/// die Werte abruft (spätestens jede Sekunde) – sonst kostet der Effekt keine zusätzliche Rechenzeit.
/// </summary>
public sealed class EffectMeter
{
    /// <summary>Kleinster gemeldeter Pegel in dB (Stille).</summary>
    public const double SilenceDecibels = -120.0;

    private const long ActiveMilliseconds = 1_000;

    private double _inputPeak;
    private double _outputPeak;
    private double _reductionDecibels;
    private long _lastReadTicks = long.MinValue / 2;
    private SampleTap? _inputTap;

    /// <summary>True, solange die Werte abgerufen werden (Audio-Thread: misst nur dann).</summary>
    public bool IsActive => Environment.TickCount64 - Volatile.Read(ref _lastReadTicks) < ActiveMilliseconds;

    /// <summary>Abgriff des Eingangs (null, bis <see cref="EnsureInputTap"/> ihn anlegt).</summary>
    public SampleTap? InputTap => Volatile.Read(ref _inputTap);

    /// <summary>Hält die Messung an (UI-Thread; jeder Abruf tut das auch).</summary>
    public void KeepAlive() => Volatile.Write(ref _lastReadTicks, Environment.TickCount64);

    /// <summary>Legt den Abgriff für das Spektrum an (UI-Thread, einmal).</summary>
    public SampleTap EnsureInputTap()
    {
        SampleTap? tap = Volatile.Read(ref _inputTap);
        if (tap is null)
        {
            tap = new SampleTap(8_192);
            Volatile.Write(ref _inputTap, tap);
        }

        return tap;
    }

    /// <summary>Größter Eingangspegel seit dem letzten Abruf in dB (setzt zurück).</summary>
    public double ReadInputPeakDecibels()
    {
        KeepAlive();
        return ToDecibels(Interlocked.Exchange(ref _inputPeak, 0.0));
    }

    /// <summary>Größter Ausgangspegel seit dem letzten Abruf in dB (setzt zurück).</summary>
    public double ReadOutputPeakDecibels()
    {
        KeepAlive();
        return ToDecibels(Interlocked.Exchange(ref _outputPeak, 0.0));
    }

    /// <summary>Größte Pegelreduktion seit dem letzten Abruf in dB, positiv (setzt zurück).</summary>
    public double ReadReductionDecibels()
    {
        KeepAlive();
        return Interlocked.Exchange(ref _reductionDecibels, 0.0);
    }

    /// <summary>Misst den Eingang eines Blocks (Audio-Thread).</summary>
    internal void MeasureInput(ReadOnlySpan<float> leftChannel, ReadOnlySpan<float> rightChannel)
    {
        RaiseTo(ref _inputPeak, Peak(leftChannel, rightChannel));
        Volatile.Read(ref _inputTap)?.Write(leftChannel, rightChannel);
    }

    /// <summary>Misst den Ausgang eines Blocks (Audio-Thread).</summary>
    internal void MeasureOutput(ReadOnlySpan<float> leftChannel, ReadOnlySpan<float> rightChannel, double reductionDecibels)
    {
        RaiseTo(ref _outputPeak, Peak(leftChannel, rightChannel));
        RaiseTo(ref _reductionDecibels, reductionDecibels);
    }

    private static double Peak(ReadOnlySpan<float> leftChannel, ReadOnlySpan<float> rightChannel)
    {
        float peak = 0.0f;
        for (int frame = 0; frame < leftChannel.Length; frame++)
        {
            peak = MathF.Max(peak, MathF.Max(MathF.Abs(leftChannel[frame]), MathF.Abs(rightChannel[frame])));
        }

        return float.IsFinite(peak) ? peak : 0.0;
    }

    // Ein Schreiber (Audio-Thread), ein Leser (UI): Geht ein Wert beim Zurücksetzen verloren, fehlt er nur einem Bild.
    private static void RaiseTo(ref double field, double value)
    {
        if (value > Volatile.Read(ref field))
        {
            Volatile.Write(ref field, value);
        }
    }

    private static double ToDecibels(double gain) => gain > 1e-6 ? 20.0 * Math.Log10(gain) : SilenceDecibels;
}

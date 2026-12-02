namespace AF.Mixer.Model;

/// <summary>
/// Ein Tempowechsel der Tempospur. Das Tempo zu Beginn ist <see cref="ProjectDocument.TempoBeatsPerMinute"/>;
/// jeder Wechsel gilt ab seinem Schlag bis zum nächsten.
/// </summary>
public sealed class TempoChangeDefinition
{
    /// <summary>Position in Schlägen (Viertelnoten) ab Songanfang; größer als 0.</summary>
    public double Beat { get; set; }

    /// <summary>Tempo ab diesem Punkt in Viertelnoten pro Minute.</summary>
    public double BeatsPerMinute { get; set; } = 120.0;

    /// <summary>
    /// True: Das Tempo gleitet vom vorigen Punkt bis hierher gleichmäßig auf diesen Wert (Accelerando, Ritardando);
    /// false: es springt an diesem Punkt.
    /// </summary>
    public bool IsRamp { get; set; }
}

/// <summary>
/// Ein Taktartwechsel. Die Taktart zu Beginn steht in <see cref="ProjectDocument.TimeSignatureNumerator"/> und
/// <see cref="ProjectDocument.TimeSignatureDenominator"/>; ein Wechsel gilt ab dem Anfang seines Takts.
/// </summary>
public sealed class TimeSignatureChangeDefinition
{
    /// <summary>Takt, mit dem die neue Taktart beginnt (0 = erster Takt; Wechsel dort ersetzen die Anfangstaktart).</summary>
    public int Bar { get; set; }

    /// <summary>Zähler (Schläge pro Takt), 1 bis 32.</summary>
    public int Numerator { get; set; } = 4;

    /// <summary>Nenner (Notenwert eines Schlags): 2, 4, 8 oder 16.</summary>
    public int Denominator { get; set; } = 4;
}

/// <summary>
/// Tempokarte: rechnet zwischen Schlägen (Viertelnoten) und Zeit um, auch mit Tempowechseln und gleitenden Übergängen.
/// Unveränderlich – die Engine tauscht bei Änderungen die ganze Karte aus, damit der Audio-Thread ohne Sperren liest.
/// </summary>
public sealed class TempoMap
{
    /// <summary>Kleinstes erlaubtes Tempo.</summary>
    public const double MinimumBeatsPerMinute = 20.0;

    /// <summary>Größtes erlaubtes Tempo.</summary>
    public const double MaximumBeatsPerMinute = 400.0;

    private readonly double[] _beats;
    private readonly double[] _tempos;
    private readonly bool[] _isRamp;
    private readonly double[] _seconds;

    private TempoMap(double[] beats, double[] tempos, bool[] isRamp)
    {
        _beats = beats;
        _tempos = tempos;
        _isRamp = isRamp;
        _seconds = new double[beats.Length];
        for (int pointIndex = 1; pointIndex < beats.Length; pointIndex++)
        {
            _seconds[pointIndex] = _seconds[pointIndex - 1] + SegmentSeconds(pointIndex - 1, beats[pointIndex]);
        }
    }

    /// <summary>Gleichbleibendes Tempo.</summary>
    public static TempoMap Constant(double beatsPerMinute) => new([0.0], [Clamp(beatsPerMinute)], [false]);

    /// <summary>Tempokarte eines Projekts (Anfangstempo und Tempowechsel; ungültige Punkte werden übergangen).</summary>
    public static TempoMap FromProject(ProjectDocument project)
    {
        ArgumentNullException.ThrowIfNull(project);
        List<double> beats = [0.0];
        List<double> tempos = [Clamp(project.TempoBeatsPerMinute)];
        List<bool> ramps = [false];
        foreach (TempoChangeDefinition change in project.TempoChanges.Where(change => change.Beat > 0.0 && double.IsFinite(change.Beat)).OrderBy(change => change.Beat))
        {
            if (change.Beat - beats[^1] < 1e-9)
            {
                // Zwei Punkte auf demselben Schlag: der spätere gilt.
                tempos[^1] = Clamp(change.BeatsPerMinute);
                ramps[^1] = change.IsRamp && beats.Count > 1;
                continue;
            }

            beats.Add(change.Beat);
            tempos.Add(Clamp(change.BeatsPerMinute));
            ramps.Add(change.IsRamp);
        }

        return new TempoMap([.. beats], [.. tempos], [.. ramps]);
    }

    /// <summary>True ohne Tempowechsel.</summary>
    public bool IsConstant => _beats.Length == 1;

    /// <summary>Anzahl der Punkte (der erste ist das Anfangstempo bei Schlag 0).</summary>
    public int PointCount => _beats.Length;

    /// <summary>Schlag eines Punkts.</summary>
    public double PointBeat(int pointIndex) => _beats[pointIndex];

    /// <summary>Tempo eines Punkts.</summary>
    public double PointTempo(int pointIndex) => _tempos[pointIndex];

    /// <summary>True, wenn das Tempo zum Punkt hin gleitet.</summary>
    public bool PointIsRamp(int pointIndex) => _isRamp[pointIndex];

    /// <summary>Tempo an einer Position in Viertelnoten pro Minute.</summary>
    public double TempoAt(double beat)
    {
        int segment = SegmentAtBeat(beat);
        if (segment + 1 < _beats.Length && _isRamp[segment + 1])
        {
            double progress = (beat - _beats[segment]) / (_beats[segment + 1] - _beats[segment]);
            return _tempos[segment] + ((_tempos[segment + 1] - _tempos[segment]) * Math.Clamp(progress, 0.0, 1.0));
        }

        return _tempos[segment];
    }

    /// <summary>Zeit in Sekunden ab Songanfang bis zu einem Schlag (vor dem Anfang mit dem Anfangstempo).</summary>
    public double BeatToSeconds(double beat)
    {
        if (beat <= 0.0)
        {
            return beat * 60.0 / _tempos[0];
        }

        int segment = SegmentAtBeat(beat);
        return _seconds[segment] + SegmentSeconds(segment, beat);
    }

    /// <summary>Schlag zu einer Zeit in Sekunden ab Songanfang.</summary>
    public double SecondsToBeat(double seconds)
    {
        if (seconds <= 0.0)
        {
            return seconds * _tempos[0] / 60.0;
        }

        int segment = SegmentAtSeconds(seconds);
        double elapsed = seconds - _seconds[segment];
        if (segment + 1 < _beats.Length && _isRamp[segment + 1])
        {
            double slope = Slope(segment);
            if (Math.Abs(slope) > 1e-12)
            {
                // T(b) = T0 + s·(b − b0), t = 60/s · ln(T/T0)  ⇒  T = T0 · e^(s·t/60).
                double tempo = _tempos[segment] * Math.Exp(slope * elapsed / 60.0);
                return _beats[segment] + ((tempo - _tempos[segment]) / slope);
            }
        }

        return _beats[segment] + (elapsed * _tempos[segment] / 60.0);
    }

    /// <summary>Sample-Position eines Schlags.</summary>
    public long BeatToSample(double beat, double sampleRate) => (long)Math.Round(BeatToSeconds(beat) * sampleRate);

    /// <summary>Schlag an einer Sample-Position.</summary>
    public double SampleToBeat(double sample, double sampleRate) => SecondsToBeat(sample / sampleRate);

    /// <summary>Dauer zwischen zwei Schlägen in Sekunden.</summary>
    public double DurationSeconds(double startBeat, double endBeat) => BeatToSeconds(endBeat) - BeatToSeconds(startBeat);

    private static double Clamp(double beatsPerMinute)
        => double.IsFinite(beatsPerMinute) ? Math.Clamp(beatsPerMinute, MinimumBeatsPerMinute, MaximumBeatsPerMinute) : 120.0;

    private double Slope(int segment) => (_tempos[segment + 1] - _tempos[segment]) / (_beats[segment + 1] - _beats[segment]);

    // Sekunden vom Anfang des Abschnitts bis zum Schlag (innerhalb des Abschnitts oder dahinter mit dessen Endtempo).
    private double SegmentSeconds(int segment, double beat)
    {
        double distance = beat - _beats[segment];
        if (segment + 1 < _beats.Length && _isRamp[segment + 1])
        {
            double slope = Slope(segment);
            double clampedDistance = Math.Min(distance, _beats[segment + 1] - _beats[segment]);
            double rampSeconds = Math.Abs(slope) > 1e-12
                ? 60.0 / slope * Math.Log((_tempos[segment] + (slope * clampedDistance)) / _tempos[segment])
                : clampedDistance * 60.0 / _tempos[segment];
            return rampSeconds + (Math.Max(0.0, distance - clampedDistance) * 60.0 / _tempos[segment + 1]);
        }

        return distance * 60.0 / _tempos[segment];
    }

    private int SegmentAtBeat(double beat)
    {
        int segment = Array.BinarySearch(_beats, beat);
        return Math.Max(0, segment >= 0 ? segment : ~segment - 1);
    }

    private int SegmentAtSeconds(double seconds)
    {
        int segment = Array.BinarySearch(_seconds, seconds);
        return Math.Max(0, segment >= 0 ? segment : ~segment - 1);
    }
}

/// <summary>Taktart eines Abschnitts der Taktartkarte.</summary>
/// <param name="StartBar">Erster Takt (0-basiert).</param>
/// <param name="StartBeat">Anfang in Schlägen (Viertelnoten).</param>
/// <param name="Numerator">Zähler.</param>
/// <param name="Denominator">Nenner.</param>
public readonly record struct MeterSegment(int StartBar, double StartBeat, int Numerator, int Denominator)
{
    /// <summary>Länge eines Takts in Viertelnoten (4/4: 4, 3/4: 3, 6/8: 3, 7/8: 3,5).</summary>
    public double BarLengthBeats => Numerator * 4.0 / Denominator;

    /// <summary>Länge eines Schlags (Zählzeit) in Viertelnoten (/4: 1, /8: 0,5).</summary>
    public double BeatUnitBeats => 4.0 / Denominator;
}

/// <summary>Ein Takt- oder Schlagstrich des Rasters.</summary>
/// <param name="Beat">Position in Viertelnoten.</param>
/// <param name="Bar">Takt (0-basiert).</param>
/// <param name="IsBarStart">True am Taktanfang.</param>
public readonly record struct MeterGridLine(double Beat, int Bar, bool IsBarStart);

/// <summary>
/// Taktartkarte: Taktanfänge, Zählzeiten und Positionstext („Takt.Schlag.Teil“), auch mit Taktartwechseln.
/// Schläge zählen immer in Viertelnoten; die Zählzeit einer Taktart ist ihr Nenner (6/8: Achtel).
/// </summary>
public sealed class MeterMap
{
    private readonly MeterSegment[] _segments;

    private MeterMap(MeterSegment[] segments) => _segments = segments;

    /// <summary>Eine Taktart für das ganze Projekt.</summary>
    public static MeterMap Constant(int numerator, int denominator) => new([new MeterSegment(0, 0.0, ClampNumerator(numerator), ClampDenominator(denominator))]);

    /// <summary>Taktartkarte eines Projekts (Anfangstaktart und Wechsel, nach Takt sortiert).</summary>
    public static MeterMap FromProject(ProjectDocument project)
    {
        ArgumentNullException.ThrowIfNull(project);
        List<MeterSegment> segments = [new MeterSegment(0, 0.0, ClampNumerator(project.TimeSignatureNumerator), ClampDenominator(project.TimeSignatureDenominator))];
        foreach (TimeSignatureChangeDefinition change in project.TimeSignatureChanges.Where(change => change.Bar >= 0).OrderBy(change => change.Bar))
        {
            MeterSegment previous = segments[^1];
            int numerator = ClampNumerator(change.Numerator);
            int denominator = ClampDenominator(change.Denominator);
            if (change.Bar == previous.StartBar)
            {
                segments[^1] = previous with { Numerator = numerator, Denominator = denominator };
                continue;
            }

            double startBeat = previous.StartBeat + ((change.Bar - previous.StartBar) * previous.BarLengthBeats);
            segments.Add(new MeterSegment(change.Bar, startBeat, numerator, denominator));
        }

        return new MeterMap([.. segments]);
    }

    /// <summary>Abschnitte (der erste beginnt bei Takt 0).</summary>
    public IReadOnlyList<MeterSegment> Segments => _segments;

    /// <summary>True ohne Taktartwechsel.</summary>
    public bool IsConstant => _segments.Length == 1;

    /// <summary>Taktart an einer Position.</summary>
    public MeterSegment SegmentAtBeat(double beat)
    {
        int index = _segments.Length - 1;
        while (index > 0 && _segments[index].StartBeat > beat + 1e-9)
        {
            index--;
        }

        return _segments[index];
    }

    /// <summary>Taktart eines Takts.</summary>
    public MeterSegment SegmentAtBar(int bar)
    {
        int index = _segments.Length - 1;
        while (index > 0 && _segments[index].StartBar > bar)
        {
            index--;
        }

        return _segments[index];
    }

    /// <summary>Anfang eines Takts in Viertelnoten.</summary>
    public double BarStartBeat(int bar)
    {
        MeterSegment segment = SegmentAtBar(bar);
        return segment.StartBeat + ((bar - segment.StartBar) * segment.BarLengthBeats);
    }

    /// <summary>Takt (0-basiert) an einer Position.</summary>
    public int BarAtBeat(double beat)
    {
        MeterSegment segment = SegmentAtBeat(beat);
        return segment.StartBar + (int)Math.Floor(((beat - segment.StartBeat) / segment.BarLengthBeats) + 1e-9);
    }

    /// <summary>Taktlänge an einer Position in Viertelnoten.</summary>
    public double BarLengthAt(double beat) => SegmentAtBeat(beat).BarLengthBeats;

    /// <summary>
    /// Ganzzahlige Taktlänge der Anfangstaktart in Viertelnoten (für Editoren mit gleichmäßigem Raster; 6/8 → 3,
    /// 7/8 → 4).
    /// </summary>
    public int StartBeatsPerBar => Math.Max(1, (int)Math.Round(_segments[0].BarLengthBeats, MidpointRounding.AwayFromZero));

    /// <summary>„Takt.Schlag.Teil“ (1-basiert, wie <see cref="FormatPosition"/>) → Position in Viertelnoten.</summary>
    public double ParsePosition(int bar, int beatInBar, int part)
    {
        int barIndex = Math.Max(0, bar - 1);
        MeterSegment segment = SegmentAtBar(barIndex);
        return BarStartBeat(barIndex) + (Math.Max(0, beatInBar - 1) * segment.BeatUnitBeats) + (Math.Max(0, part - 1) * 0.25);
    }

    /// <summary>
    /// Position als „Takt.Schlag.Teil“ (1-basiert): Schlag in der Zählzeit der Taktart, Teil in Sechzehnteln innerhalb
    /// des Schlags (bei /8 also 1 oder 2).
    /// </summary>
    public string FormatPosition(double beat)
    {
        double position = Math.Max(0.0, beat);
        MeterSegment segment = SegmentAtBeat(position);
        int bar = BarAtBeat(position);
        double inBar = position - BarStartBeat(bar);
        int sixteenths = (int)Math.Floor((inBar * 4.0) + 1e-6);
        int sixteenthsPerBeat = Math.Max(1, (int)Math.Round(segment.BeatUnitBeats * 4.0));
        int beatNumber = (sixteenths / sixteenthsPerBeat) + 1;
        int part = (sixteenths % sixteenthsPerBeat) + 1;
        return string.Create(CultureInfo.InvariantCulture, $"{bar + 1:000}.{beatNumber}.{part}");
    }

    /// <summary>Takt- und (wenn gewünscht) Schlagstriche zwischen zwei Positionen.</summary>
    public IEnumerable<MeterGridLine> GridLines(double firstBeat, double lastBeat, bool includeBeats)
    {
        int bar = Math.Max(0, BarAtBeat(Math.Max(0.0, firstBeat)));
        while (true)
        {
            MeterSegment segment = SegmentAtBar(bar);
            double barStart = BarStartBeat(bar);
            if (barStart > lastBeat)
            {
                yield break;
            }

            if (barStart >= firstBeat)
            {
                yield return new MeterGridLine(barStart, bar, true);
            }

            if (includeBeats)
            {
                for (int beatIndex = 1; beatIndex < segment.Numerator; beatIndex++)
                {
                    double beatPosition = barStart + (beatIndex * segment.BeatUnitBeats);
                    if (beatPosition >= firstBeat && beatPosition <= lastBeat)
                    {
                        yield return new MeterGridLine(beatPosition, bar, false);
                    }
                }
            }

            bar++;
        }
    }

    private static int ClampNumerator(int numerator) => Math.Clamp(numerator, 1, 32);

    private static int ClampDenominator(int denominator) => denominator is 2 or 4 or 8 or 16 ? denominator : 4;
}

namespace AF.Mixer.Dsp.Instruments.Wave;

/// <summary>Quelle der Modulationsmatrix.</summary>
public enum WaveModSource
{
    /// <summary>Keine.</summary>
    None,

    /// <summary>Hüllkurve 1 (Lautstärke).</summary>
    Envelope1,

    /// <summary>Hüllkurve 2.</summary>
    Envelope2,

    /// <summary>Hüllkurve 3.</summary>
    Envelope3,

    /// <summary>Hüllkurve 4.</summary>
    Envelope4,

    /// <summary>LFO 1.</summary>
    Lfo1,

    /// <summary>LFO 2.</summary>
    Lfo2,

    /// <summary>LFO 3.</summary>
    Lfo3,

    /// <summary>LFO 4.</summary>
    Lfo4,

    /// <summary>Schritt-Modulator.</summary>
    StepModulator,

    /// <summary>Pad X.</summary>
    PadX,

    /// <summary>Pad Y.</summary>
    PadY,

    /// <summary>Pad Z.</summary>
    PadZ,

    /// <summary>Makro 1.</summary>
    Macro1,

    /// <summary>Makro 2.</summary>
    Macro2,

    /// <summary>Makro 3.</summary>
    Macro3,

    /// <summary>Makro 4.</summary>
    Macro4,

    /// <summary>Makro 5.</summary>
    Macro5,

    /// <summary>Makro 6.</summary>
    Macro6,

    /// <summary>Makro 7.</summary>
    Macro7,

    /// <summary>Makro 8.</summary>
    Macro8,

    /// <summary>Anschlag.</summary>
    Velocity,

    /// <summary>Loslass-Anschlag.</summary>
    ReleaseVelocity,

    /// <summary>Taste (−1 bei C-1 … +1 bei C9, 0 bei C4).</summary>
    KeyTrack,

    /// <summary>Druck (Aftertouch, polyfoner Aftertouch, MPE-Druck).</summary>
    Aftertouch,

    /// <summary>MPE-Slide (CC 74).</summary>
    Slide,

    /// <summary>Zufall je Note (−1 … +1).</summary>
    RandomPerNote,

    /// <summary>Modulationsrad.</summary>
    ModWheel,

    /// <summary>Tonhöhenrad.</summary>
    PitchWheel,

    /// <summary>Pad: Abstand von der Mitte (0 … 1).</summary>
    PadDistance,

    /// <summary>Pad: Winkel um die Mitte (0 … 1, rechts = 0, gegen den Uhrzeigersinn).</summary>
    PadAngle,
}

/// <summary>Ziel der Modulationsmatrix.</summary>
public enum WaveModDestination
{
    /// <summary>Keins.</summary>
    None,

    /// <summary>Tonhöhe aller Oszillatoren (±24 Halbtöne).</summary>
    Pitch,

    /// <summary>Oszillator A: Tonhöhe.</summary>
    PitchA,

    /// <summary>Oszillator A: Position.</summary>
    PositionA,

    /// <summary>Oszillator A: Pegel.</summary>
    LevelA,

    /// <summary>Oszillator A: Panorama.</summary>
    PanA,

    /// <summary>Oszillator A: Warp 1.</summary>
    Warp1A,

    /// <summary>Oszillator A: Warp 2.</summary>
    Warp2A,

    /// <summary>Oszillator A: Unison-Verstimmung.</summary>
    DetuneA,

    /// <summary>Oszillator B: Tonhöhe.</summary>
    PitchB,

    /// <summary>Oszillator B: Position.</summary>
    PositionB,

    /// <summary>Oszillator B: Pegel.</summary>
    LevelB,

    /// <summary>Oszillator B: Panorama.</summary>
    PanB,

    /// <summary>Oszillator B: Warp 1.</summary>
    Warp1B,

    /// <summary>Oszillator B: Warp 2.</summary>
    Warp2B,

    /// <summary>Oszillator B: Unison-Verstimmung.</summary>
    DetuneB,

    /// <summary>Oszillator C: Tonhöhe.</summary>
    PitchC,

    /// <summary>Oszillator C: Position.</summary>
    PositionC,

    /// <summary>Oszillator C: Pegel.</summary>
    LevelC,

    /// <summary>Oszillator C: Panorama.</summary>
    PanC,

    /// <summary>Oszillator C: Warp 1.</summary>
    Warp1C,

    /// <summary>Oszillator C: Warp 2.</summary>
    Warp2C,

    /// <summary>Oszillator C: Unison-Verstimmung.</summary>
    DetuneC,

    /// <summary>Sub: Pegel.</summary>
    SubLevel,

    /// <summary>Rauschen: Pegel.</summary>
    NoiseLevel,

    /// <summary>Filter 1: Frequenz (±6 Oktaven).</summary>
    Filter1Cutoff,

    /// <summary>Filter 1: Resonanz.</summary>
    Filter1Resonance,

    /// <summary>Filter 1: Drive.</summary>
    Filter1Drive,

    /// <summary>Filter 1: Übergang (Multimode, Formant).</summary>
    Filter1Morph,

    /// <summary>Filter 1: Mischung.</summary>
    Filter1Mix,

    /// <summary>Filter 2: Frequenz.</summary>
    Filter2Cutoff,

    /// <summary>Filter 2: Resonanz.</summary>
    Filter2Resonance,

    /// <summary>Filter 2: Drive.</summary>
    Filter2Drive,

    /// <summary>Filter 2: Übergang.</summary>
    Filter2Morph,

    /// <summary>Filter 2: Mischung.</summary>
    Filter2Mix,

    /// <summary>Verstärker: Lautstärke.</summary>
    Volume,

    /// <summary>Verstärker: Panorama.</summary>
    Pan,

    /// <summary>LFO 1: Tempo (±4 Oktaven).</summary>
    Lfo1Rate,

    /// <summary>LFO 2: Tempo.</summary>
    Lfo2Rate,

    /// <summary>LFO 3: Tempo.</summary>
    Lfo3Rate,

    /// <summary>LFO 4: Tempo.</summary>
    Lfo4Rate,

    /// <summary>Effekte: Verzerrung.</summary>
    FxDrive,

    /// <summary>Effekte: Chorus-Mischung.</summary>
    FxChorus,

    /// <summary>Effekte: Delay-Mischung.</summary>
    FxDelay,

    /// <summary>Effekte: Hall-Mischung.</summary>
    FxReverb,
}

/// <summary>Kurve einer Modulation.</summary>
public enum WaveModCurve
{
    /// <summary>Linear.</summary>
    Linear,

    /// <summary>Exponentiell (langsamer Anfang).</summary>
    Exponential,

    /// <summary>Logarithmisch (schneller Anfang).</summary>
    Logarithmic,

    /// <summary>S-Kurve.</summary>
    SCurve,
}

/// <summary>Grundform eines LFO.</summary>
public enum WaveLfoShape
{
    /// <summary>Sinus.</summary>
    Sine,

    /// <summary>Dreieck.</summary>
    Triangle,

    /// <summary>Sägezahn steigend.</summary>
    SawUp,

    /// <summary>Sägezahn fallend.</summary>
    SawDown,

    /// <summary>Rechteck.</summary>
    Square,

    /// <summary>Zufallsstufen.</summary>
    SampleAndHold,

    /// <summary>Weicher Zufall.</summary>
    SmoothRandom,

    /// <summary>Gezeichnete Form (Punkte und Kurven).</summary>
    Drawn,

    /// <summary>Chaos (Lorenz-Attraktor).</summary>
    Chaos,
}

/// <summary>Notenwert für Tempo-Sync (Dauer eines LFO-Durchlaufs bzw. eines Schritts).</summary>
public enum WaveSyncDivision
{
    /// <summary>Vier Takte.</summary>
    FourBars,

    /// <summary>Zwei Takte.</summary>
    TwoBars,

    /// <summary>Ein Takt.</summary>
    OneBar,

    /// <summary>Halbe.</summary>
    Half,

    /// <summary>Punktierte Viertel.</summary>
    DottedQuarter,

    /// <summary>Viertel.</summary>
    Quarter,

    /// <summary>Viertel-Triole.</summary>
    QuarterTriplet,

    /// <summary>Punktierte Achtel.</summary>
    DottedEighth,

    /// <summary>Achtel.</summary>
    Eighth,

    /// <summary>Achtel-Triole.</summary>
    EighthTriplet,

    /// <summary>Sechzehntel.</summary>
    Sixteenth,

    /// <summary>Sechzehntel-Triole.</summary>
    SixteenthTriplet,

    /// <summary>Zweiunddreißigstel.</summary>
    ThirtySecond,
}

/// <summary>Ein Punkt einer gezeichneten LFO-Form.</summary>
public sealed class WaveLfoPoint
{
    /// <summary>Zeit 0 … 1.</summary>
    public double X { get; set; }

    /// <summary>Wert −1 … +1.</summary>
    public double Y { get; set; }

    /// <summary>Krümmung des Abschnitts bis zum nächsten Punkt −1 … +1 (0 = gerade).</summary>
    public double Curve { get; set; }

    /// <summary>Kopie.</summary>
    public WaveLfoPoint Clone() => (WaveLfoPoint)MemberwiseClone();
}

/// <summary>Ein LFO.</summary>
public sealed class WaveLfoSettings
{
    /// <summary>Form.</summary>
    public WaveLfoShape Shape { get; set; } = WaveLfoShape.Sine;

    /// <summary>Tempo in Hz (0,01 … 1000), wenn nicht synchron.</summary>
    public double RateHz { get; set; } = 2.0;

    /// <summary>Synchron zum Songtempo.</summary>
    public bool IsTempoSynced { get; set; }

    /// <summary>Notenwert eines Durchlaufs (synchron).</summary>
    public WaveSyncDivision Division { get; set; } = WaveSyncDivision.Quarter;

    /// <summary>Je Stimme eigener LFO, der bei jedem Anschlag neu beginnt; aus = ein gemeinsamer, frei laufender LFO.</summary>
    public bool IsPerVoice { get; set; } = true;

    /// <summary>Beim Anschlag neu beginnen (nur je Stimme).</summary>
    public bool IsRetriggered { get; set; } = true;

    /// <summary>Startphase 0 … 1.</summary>
    public double Phase { get; set; }

    /// <summary>Nur positive Werte (0 … 1) statt −1 … +1.</summary>
    public bool IsUnipolar { get; set; }

    /// <summary>Verzögerung nach dem Anschlag in ms.</summary>
    public double DelayMilliseconds { get; set; }

    /// <summary>Einblendzeit nach der Verzögerung in ms.</summary>
    public double FadeMilliseconds { get; set; }

    /// <summary>Punkte der gezeichneten Form (sortiert nach Zeit).</summary>
    public WaveLfoPoint[] Points { get; set; } =
    [
        new WaveLfoPoint { X = 0.0, Y = -1.0 },
        new WaveLfoPoint { X = 0.5, Y = 1.0 },
        new WaveLfoPoint { X = 1.0, Y = -1.0 },
    ];

    /// <summary>Kopie.</summary>
    public WaveLfoSettings Clone()
    {
        WaveLfoSettings copy = (WaveLfoSettings)MemberwiseClone();
        copy.Points = [.. Points.Select(point => point.Clone())];
        return copy;
    }

    internal void Normalize()
    {
        if (!Enum.IsDefined(Shape))
        {
            Shape = WaveLfoShape.Sine;
        }

        if (!Enum.IsDefined(Division))
        {
            Division = WaveSyncDivision.Quarter;
        }

        RateHz = WaveParameters.Clamp(RateHz, 0.01, 1_000.0, 2.0);
        Phase = WaveParameters.Clamp(Phase, 0.0, 1.0, 0.0);
        DelayMilliseconds = WaveParameters.Clamp(DelayMilliseconds, 0.0, 10_000.0, 0.0);
        FadeMilliseconds = WaveParameters.Clamp(FadeMilliseconds, 0.0, 10_000.0, 0.0);
        List<WaveLfoPoint> points = [.. (Points ?? []).Where(point => point is not null).Take(32)];
        foreach (WaveLfoPoint point in points)
        {
            point.X = WaveParameters.Clamp(point.X, 0.0, 1.0, 0.0);
            point.Y = WaveParameters.Clamp(point.Y, -1.0, 1.0, 0.0);
            point.Curve = WaveParameters.Clamp(point.Curve, -1.0, 1.0, 0.0);
        }

        points.Sort((first, second) => first.X.CompareTo(second.X));
        if (points.Count == 0)
        {
            points.Add(new WaveLfoPoint { X = 0.0, Y = 0.0 });
        }

        Points = [.. points];
    }
}

/// <summary>Der Schritt-Modulator: 16 Werte, die im Takt nacheinander ausgegeben werden.</summary>
public sealed class WaveStepModulatorSettings
{
    /// <summary>Anzahl Schritte.</summary>
    public const int MaximumSteps = 16;

    /// <summary>Werte −1 … +1.</summary>
    public double[] Values { get; set; } = new double[MaximumSteps];

    /// <summary>Gleiten zum nächsten Schritt 0 … 1 je Schritt.</summary>
    public double[] Glides { get; set; } = new double[MaximumSteps];

    /// <summary>Benutzte Schritte 1 … 16.</summary>
    public int Length { get; set; } = MaximumSteps;

    /// <summary>Dauer eines Schritts.</summary>
    public WaveSyncDivision Division { get; set; } = WaveSyncDivision.Sixteenth;

    /// <summary>Je Stimme ab dem Anschlag; aus = ein gemeinsamer, frei laufender Ablauf.</summary>
    public bool IsPerVoice { get; set; } = true;

    /// <summary>Kopie.</summary>
    public WaveStepModulatorSettings Clone()
    {
        WaveStepModulatorSettings copy = (WaveStepModulatorSettings)MemberwiseClone();
        copy.Values = (double[])Values.Clone();
        copy.Glides = (double[])Glides.Clone();
        return copy;
    }

    internal void Normalize()
    {
        double[] values = new double[MaximumSteps];
        double[] glides = new double[MaximumSteps];
        for (int index = 0; index < MaximumSteps; index++)
        {
            values[index] = Values is not null && index < Values.Length ? WaveParameters.Clamp(Values[index], -1.0, 1.0, 0.0) : 0.0;
            glides[index] = Glides is not null && index < Glides.Length ? WaveParameters.Clamp(Glides[index], 0.0, 1.0, 0.0) : 0.0;
        }

        Values = values;
        Glides = glides;
        Length = Math.Clamp(Length, 1, MaximumSteps);
        if (!Enum.IsDefined(Division))
        {
            Division = WaveSyncDivision.Sixteenth;
        }
    }
}

/// <summary>Ein Platz der Modulationsmatrix.</summary>
public sealed class WaveModulationSlot
{
    /// <summary>Eingeschaltet.</summary>
    public bool IsEnabled { get; set; } = true;

    /// <summary>Quelle.</summary>
    public WaveModSource Source { get; set; }

    /// <summary>Ziel.</summary>
    public WaveModDestination Destination { get; set; }

    /// <summary>Stärke −1 … +1.</summary>
    public double Amount { get; set; }

    /// <summary>Kurve.</summary>
    public WaveModCurve Curve { get; set; }

    /// <summary>„Über“-Quelle: skaliert die Stärke (keine = volle Stärke).</summary>
    public WaveModSource Via { get; set; }

    /// <summary>Kopie.</summary>
    public WaveModulationSlot Clone() => (WaveModulationSlot)MemberwiseClone();

    /// <summary>Der Platz wirkt (Quelle, Ziel, Stärke gesetzt und eingeschaltet).</summary>
    public bool IsActive => IsEnabled && Source != WaveModSource.None && Destination != WaveModDestination.None && Amount != 0.0;

    internal void Normalize()
    {
        Source = Enum.IsDefined(Source) ? Source : WaveModSource.None;
        Destination = Enum.IsDefined(Destination) ? Destination : WaveModDestination.None;
        Curve = Enum.IsDefined(Curve) ? Curve : WaveModCurve.Linear;
        Via = Enum.IsDefined(Via) ? Via : WaveModSource.None;
        Amount = WaveParameters.Clamp(Amount, -1.0, 1.0, 0.0);
    }
}

/// <summary>Teile der Etappe W3: Filter und Modulation.</summary>
public sealed partial class WaveParameters
{
    /// <summary>Anzahl der LFOs.</summary>
    public const int LfoCount = 4;

    /// <summary>Plätze der Modulationsmatrix.</summary>
    public const int MatrixSize = 32;

    /// <summary>Filter 1 und 2.</summary>
    public WaveFilterSettings[] Filters { get; set; } = [new WaveFilterSettings(), new WaveFilterSettings { Type = WaveFilterType.Multimode, CutoffHz = 300.0, Morph = 2.0 }];

    /// <summary>Verschaltung der beiden Filter.</summary>
    public WaveFilterRouting FilterRouting { get; set; } = WaveFilterRouting.Serial;

    /// <summary>LFOs 1–4.</summary>
    public WaveLfoSettings[] Lfos { get; set; } = CreateLfos();

    /// <summary>Schritt-Modulator.</summary>
    public WaveStepModulatorSettings StepModulator { get; set; } = new();

    /// <summary>Modulationsmatrix.</summary>
    public WaveModulationSlot[] Matrix { get; set; } = CreateMatrix();

    /// <summary>Hüllkurven-Zeiten folgen dem Songtempo (Zeiten gelten für 120 BPM), je Hüllkurve.</summary>
    public bool[] EnvelopeTempoSync { get; set; } = new bool[EnvelopeCount];

    /// <summary>MPE: jede Note auf eigenem Kanal mit eigener Tonhöhe, Druck und Slide.</summary>
    public bool IsMpeEnabled { get; set; }

    /// <summary>Tonhöhenbereich einer MPE-Note in Halbtönen.</summary>
    public double MpePitchBendRange { get; set; } = 48.0;

    /// <summary>LFOs mit Grundwerten.</summary>
    public static WaveLfoSettings[] CreateLfos() =>
    [
        new WaveLfoSettings { Shape = WaveLfoShape.Sine, RateHz = 1.0 },
        new WaveLfoSettings { Shape = WaveLfoShape.Triangle, RateHz = 4.0 },
        new WaveLfoSettings { Shape = WaveLfoShape.Drawn, RateHz = 0.5 },
        new WaveLfoSettings { Shape = WaveLfoShape.SmoothRandom, RateHz = 0.3, IsPerVoice = false },
    ];

    /// <summary>Leere Matrix.</summary>
    public static WaveModulationSlot[] CreateMatrix() => [.. Enumerable.Range(0, MatrixSize).Select(_ => new WaveModulationSlot())];

    /// <summary>Legt einen Platz der Matrix an (den ersten freien); liefert sich selbst.</summary>
    public WaveParameters Modulate(WaveModSource source, WaveModDestination destination, double amount, WaveModSource via = WaveModSource.None, WaveModCurve curve = WaveModCurve.Linear)
    {
        WaveModulationSlot? slot = Matrix.FirstOrDefault(entry => entry.Source == WaveModSource.None && entry.Destination == WaveModDestination.None);
        if (slot is not null)
        {
            slot.IsEnabled = true;
            slot.Source = source;
            slot.Destination = destination;
            slot.Amount = amount;
            slot.Via = via;
            slot.Curve = curve;
        }

        return this;
    }

    partial void CloneMore(WaveParameters copy)
    {
        copy.Filters = [.. Filters.Select(filter => filter.Clone())];
        copy.Lfos = [.. Lfos.Select(lfo => lfo.Clone())];
        copy.StepModulator = StepModulator.Clone();
        copy.Matrix = [.. Matrix.Select(slot => slot.Clone())];
        copy.EnvelopeTempoSync = (bool[])EnvelopeTempoSync.Clone();
        copy.Usage = null;
        CloneEffects(copy);
    }

    partial void NormalizeMore()
    {
        WaveFilterSettings[] filterDefaults = new WaveParameters().Filters;
        Filters = Resize(Filters, 2, index => filterDefaults[index]);
        foreach (WaveFilterSettings filter in Filters)
        {
            filter.Normalize();
        }

        if (!Enum.IsDefined(FilterRouting))
        {
            FilterRouting = WaveFilterRouting.Serial;
        }

        WaveLfoSettings[] lfoDefaults = CreateLfos();
        Lfos = Resize(Lfos, LfoCount, index => lfoDefaults[index]);
        foreach (WaveLfoSettings lfo in Lfos)
        {
            lfo.Normalize();
        }

        StepModulator ??= new WaveStepModulatorSettings();
        StepModulator.Normalize();
        Matrix = Resize(Matrix, MatrixSize, _ => new WaveModulationSlot());
        foreach (WaveModulationSlot slot in Matrix)
        {
            slot.Normalize();
        }

        bool[] sync = new bool[EnvelopeCount];
        for (int index = 0; index < EnvelopeCount; index++)
        {
            sync[index] = EnvelopeTempoSync is not null && index < EnvelopeTempoSync.Length && EnvelopeTempoSync[index];
        }

        EnvelopeTempoSync = sync;
        MpePitchBendRange = Clamp(MpePitchBendRange, 0.0, 96.0, 48.0);
        NormalizeEffects();
    }

    /// <summary>Kopiert die Teile der Etappe W4 (Effekte, Pad).</summary>
    partial void CloneEffects(WaveParameters copy);

    /// <summary>Begrenzt die Teile der Etappe W4.</summary>
    partial void NormalizeEffects();
}

/// <summary>Umrechnungen für Tempo-Sync.</summary>
public static class WaveSync
{
    /// <summary>Länge eines Notenwerts in Schlägen (Viertel).</summary>
    public static double Beats(WaveSyncDivision division) => division switch
    {
        WaveSyncDivision.FourBars => 16.0,
        WaveSyncDivision.TwoBars => 8.0,
        WaveSyncDivision.OneBar => 4.0,
        WaveSyncDivision.Half => 2.0,
        WaveSyncDivision.DottedQuarter => 1.5,
        WaveSyncDivision.Quarter => 1.0,
        WaveSyncDivision.QuarterTriplet => 2.0 / 3.0,
        WaveSyncDivision.DottedEighth => 0.75,
        WaveSyncDivision.Eighth => 0.5,
        WaveSyncDivision.EighthTriplet => 1.0 / 3.0,
        WaveSyncDivision.Sixteenth => 0.25,
        WaveSyncDivision.SixteenthTriplet => 1.0 / 6.0,
        _ => 0.125,
    };

    /// <summary>Frequenz eines Durchlaufs in Hz bei einem Tempo.</summary>
    public static double Hertz(WaveSyncDivision division, double beatsPerMinute) => beatsPerMinute / 60.0 / Beats(division);
}

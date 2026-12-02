using AF.Mixer.Dsp.Instruments.MonoSynth;

namespace AF.Mixer.Dsp.Instruments.Wave;

/// <summary>Startphase eines Oszillators beim Anschlag.</summary>
public enum WavePhaseMode
{
    /// <summary>Immer dieselbe Phase (Mittelstimme); die übrigen Unison-Stimmen streuen um den Zufallsanteil.</summary>
    Fixed,

    /// <summary>Läuft frei weiter (wie ein analoger Oszillator).</summary>
    Free,

    /// <summary>Zufällig bei jedem Anschlag.</summary>
    Random,
}

/// <summary>Wellenform des Sub-Oszillators.</summary>
public enum WaveSubShape
{
    /// <summary>Sinus.</summary>
    Sine,

    /// <summary>Dreieck.</summary>
    Triangle,

    /// <summary>Rechteck.</summary>
    Square,
}

/// <summary>Einstellungen eines Wavetable-Oszillators (A, B, C).</summary>
public sealed class WaveOscillatorSettings
{
    /// <summary>Eingeschaltet.</summary>
    public bool IsEnabled { get; set; } = true;

    /// <summary>Kennung der Tabelle (Werkstabelle) – bei eigener Tabelle deren Kennung.</summary>
    public string Table { get; set; } = WavetableFactoryTables.DefaultIdentifier;

    /// <summary>Eigene Tabelle (im Klang gespeichert); null bei Werkstabellen.</summary>
    public WaveCustomTable? CustomTable { get; set; }

    /// <summary>Position in der Tabelle 0 … 1.</summary>
    public double Position { get; set; }

    /// <summary>„Stufen“: springt von Welle zu Welle statt zu überblenden (wie der PPG).</summary>
    public bool IsStepped { get; set; }

    /// <summary>Oktave −4 … +4.</summary>
    public int Octave { get; set; }

    /// <summary>Halbtöne −12 … +12.</summary>
    public int Semitones { get; set; }

    /// <summary>Feinstimmung in Cent −100 … +100.</summary>
    public double FineCents { get; set; }

    /// <summary>Verhältnis-Modus: Frequenz = Grundton × <see cref="Ratio"/> (Obertöne, FM-Verhältnisse).</summary>
    public bool IsRatioMode { get; set; }

    /// <summary>Frequenzverhältnis 0,25 … 16 (im Verhältnis-Modus).</summary>
    public double Ratio { get; set; } = 1.0;

    /// <summary>Pegel 0 … 1.</summary>
    public double Level { get; set; } = 0.8;

    /// <summary>Panorama −1 … +1.</summary>
    public double Pan { get; set; }

    /// <summary>Unison-Stimmen 1 … 16.</summary>
    public int UnisonVoices { get; set; } = 1;

    /// <summary>Verstimmung der äußersten Unison-Stimmen in Cent 0 … 100.</summary>
    public double UnisonDetuneCents { get; set; } = 18.0;

    /// <summary>Kurve der Verstimmung 0 (gleichmäßig) … 1 (Stimmen eng um die Mitte, außen weit).</summary>
    public double UnisonCurve { get; set; } = 0.4;

    /// <summary>Pegel der Seitenstimmen gegenüber der Mitte 0 … 1.</summary>
    public double UnisonBlend { get; set; } = 0.75;

    /// <summary>Stereo-Breite der Unison-Stimmen 0 … 1.</summary>
    public double UnisonWidth { get; set; } = 0.8;

    /// <summary>Spreizung der Position über die Unison-Stimmen 0 … 1.</summary>
    public double UnisonPositionSpread { get; set; }

    /// <summary>Startphase beim Anschlag.</summary>
    public WavePhaseMode PhaseMode { get; set; } = WavePhaseMode.Random;

    /// <summary>Startphase 0 … 1 (fest).</summary>
    public double Phase { get; set; }

    /// <summary>Zufallsanteil der Startphase 0 … 1.</summary>
    public double PhaseRandomness { get; set; } = 1.0;

    /// <summary>Anzahl der Warp-Plätze je Oszillator.</summary>
    public const int WarpCount = 2;

    /// <summary>Zwei Warp-Plätze, nacheinander angewendet.</summary>
    public WaveWarpSettings[] Warps { get; set; } = [new WaveWarpSettings(), new WaveWarpSettings()];

    /// <summary>Spreizung der Warp-Stärke über die Unison-Stimmen 0 … 1.</summary>
    public double UnisonWarpSpread { get; set; }

    /// <summary>Klangcharakter (sauber, 12 Bit, 8 Bit).</summary>
    public WaveCharacter Character { get; set; }

    /// <summary>Kopie.</summary>
    public WaveOscillatorSettings Clone()
    {
        WaveOscillatorSettings copy = (WaveOscillatorSettings)MemberwiseClone();
        copy.CustomTable = CustomTable?.Clone();
        copy.Warps = [.. Warps.Select(warp => warp.Clone())];
        return copy;
    }

    /// <summary>Stellt einen Warp-Platz ein; liefert sich selbst.</summary>
    public WaveOscillatorSettings WithWarp(int slot, WaveWarpType type, double amount, WaveModulatorSource source = WaveModulatorSource.OscillatorB)
    {
        WaveWarpSettings warp = Warps[Math.Clamp(slot, 0, WarpCount - 1)];
        warp.Type = type;
        warp.Amount = amount;
        warp.Source = source;
        return this;
    }

    internal void Normalize()
    {
        Table = string.IsNullOrWhiteSpace(Table) ? WavetableFactoryTables.DefaultIdentifier : Table;
        if (CustomTable is { FrameCount: <= 0 })
        {
            CustomTable = null;
        }

        if (CustomTable is not null)
        {
            Table = CustomTable.Identifier;
        }

        Position = WaveParameters.Clamp(Position, 0.0, 1.0, 0.0);
        Octave = Math.Clamp(Octave, -4, 4);
        Semitones = Math.Clamp(Semitones, -12, 12);
        FineCents = WaveParameters.Clamp(FineCents, -100.0, 100.0, 0.0);
        Ratio = WaveParameters.Clamp(Ratio, 0.25, 16.0, 1.0);
        Level = WaveParameters.Clamp(Level, 0.0, 1.0, 0.8);
        Pan = WaveParameters.Clamp(Pan, -1.0, 1.0, 0.0);
        UnisonVoices = Math.Clamp(UnisonVoices, 1, WaveOscillator.MaximumUnison);
        UnisonDetuneCents = WaveParameters.Clamp(UnisonDetuneCents, 0.0, 100.0, 18.0);
        UnisonCurve = WaveParameters.Clamp(UnisonCurve, 0.0, 1.0, 0.4);
        UnisonBlend = WaveParameters.Clamp(UnisonBlend, 0.0, 1.0, 0.75);
        UnisonWidth = WaveParameters.Clamp(UnisonWidth, 0.0, 1.0, 0.8);
        UnisonPositionSpread = WaveParameters.Clamp(UnisonPositionSpread, 0.0, 1.0, 0.0);
        Phase = WaveParameters.Clamp(Phase, 0.0, 1.0, 0.0);
        PhaseRandomness = WaveParameters.Clamp(PhaseRandomness, 0.0, 1.0, 1.0);
        Warps = WaveParameters.Resize(Warps, WarpCount, _ => new WaveWarpSettings());
        foreach (WaveWarpSettings warp in Warps)
        {
            warp.Normalize();
        }

        UnisonWarpSpread = WaveParameters.Clamp(UnisonWarpSpread, 0.0, 1.0, 0.0);
        if (!Enum.IsDefined(Character))
        {
            Character = WaveCharacter.Clean;
        }
    }
}

/// <summary>Sub-Oszillator.</summary>
public sealed class WaveSubSettings
{
    /// <summary>Eingeschaltet.</summary>
    public bool IsEnabled { get; set; }

    /// <summary>Wellenform.</summary>
    public WaveSubShape Shape { get; set; } = WaveSubShape.Sine;

    /// <summary>Oktaven unter dem Grundton: 1 oder 2.</summary>
    public int OctavesDown { get; set; } = 1;

    /// <summary>Pegel 0 … 1.</summary>
    public double Level { get; set; } = 0.6;

    /// <summary>Panorama −1 … +1.</summary>
    public double Pan { get; set; }

    /// <summary>Kopie.</summary>
    public WaveSubSettings Clone() => (WaveSubSettings)MemberwiseClone();

    internal void Normalize()
    {
        OctavesDown = Math.Clamp(OctavesDown, 1, 2);
        Level = WaveParameters.Clamp(Level, 0.0, 1.0, 0.6);
        Pan = WaveParameters.Clamp(Pan, -1.0, 1.0, 0.0);
    }
}

/// <summary>Rauschen.</summary>
public sealed class WaveNoiseSettings
{
    /// <summary>Eingeschaltet.</summary>
    public bool IsEnabled { get; set; }

    /// <summary>Farbe.</summary>
    public NoiseColor Color { get; set; } = NoiseColor.White;

    /// <summary>Pegel 0 … 1.</summary>
    public double Level { get; set; } = 0.3;

    /// <summary>Panorama −1 … +1.</summary>
    public double Pan { get; set; }

    /// <summary>Kopie.</summary>
    public WaveNoiseSettings Clone() => (WaveNoiseSettings)MemberwiseClone();

    internal void Normalize()
    {
        Level = WaveParameters.Clamp(Level, 0.0, 1.0, 0.3);
        Pan = WaveParameters.Clamp(Pan, -1.0, 1.0, 0.0);
    }
}

/// <summary>
/// Alle Klangparameter von AF Wave, dem Wavetable-Synthesizer: drei Wavetable-Oszillatoren mit Unison, Sub und
/// Rauschen, Hüllkurven und Verstärker. Werte werden mit <see cref="Normalize"/> begrenzt.
/// </summary>
public sealed partial class WaveParameters
{
    /// <summary>Anzahl der Wavetable-Oszillatoren.</summary>
    public const int OscillatorCount = 3;

    /// <summary>Anzahl der Hüllkurven.</summary>
    public const int EnvelopeCount = 4;

    /// <summary>Name eines eigenen Klangs.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Kategorie eines eigenen Klangs.</summary>
    public string Category { get; set; } = string.Empty;

    /// <summary>Oszillatoren A, B, C.</summary>
    public WaveOscillatorSettings[] Oscillators { get; set; } =
    [
        new WaveOscillatorSettings(),
        new WaveOscillatorSettings { IsEnabled = false, Table = "analog.pwm" },
        new WaveOscillatorSettings { IsEnabled = false, Table = "additive.harmonics" },
    ];

    /// <summary>Sub-Oszillator.</summary>
    public WaveSubSettings Sub { get; set; } = new();

    /// <summary>Rauschen.</summary>
    public WaveNoiseSettings Noise { get; set; } = new();

    /// <summary>Hüllkurven 1 … 4 (die erste steuert die Lautstärke).</summary>
    public EnvelopeSettings[] Envelopes { get; set; } = CreateEnvelopes();

    /// <summary>Stimmen 8 … 32.</summary>
    public int VoiceCount { get; set; } = 16;

    /// <summary>Spielweise (polyfon, mono, legato).</summary>
    public PolyphonicPlayMode PlayMode { get; set; } = PolyphonicPlayMode.Poly;

    /// <summary>Gleitzeit in ms (0 = aus).</summary>
    public double GlideMilliseconds { get; set; }

    /// <summary>Gleiten nur bei gebunden gespielten Tasten.</summary>
    public bool IsGlideLegatoOnly { get; set; }

    /// <summary>Tonhöhenrad-Bereich in Halbtönen.</summary>
    public double PitchBendRange { get; set; } = 2.0;

    /// <summary>Wie stark der Anschlag die Lautstärke steuert 0 … 1.</summary>
    public double VelocityToAmplitude { get; set; } = 0.6;

    /// <summary>Ausgangspegel in dB (−36 … +6).</summary>
    public double OutputGainDecibels { get; set; } = -6.0;

    /// <summary>Verschiebung der Positionen aller Oszillatoren −1 … +1 (Schnellregler „Welle“).</summary>
    public double PositionOffset { get; set; }

    /// <summary>Faktor auf die Unison-Breite aller Oszillatoren 0 … 2 (Schnellregler „Breite“).</summary>
    public double WidthScale { get; set; } = 1.0;

    /// <summary>Faktor auf die Ausklingzeiten 0,25 … 4 (Schnellregler „Länge“).</summary>
    public double ReleaseScale { get; set; } = 1.0;

    /// <summary>Faktor auf die Tiefe von LFOs und Schritt-Modulator 0 … 2 (Schnellregler „Bewegung“).</summary>
    public double MotionScale { get; set; } = 1.0;

    /// <summary>Verschiebung der Filterfrequenzen −1 … +1 (±4 Oktaven, Schnellregler „Helligkeit“).</summary>
    public double BrightnessOffset { get; set; }

    /// <summary>Verschiebung des Hall-Anteils −1 … +1 (Schnellregler „Raum“).</summary>
    public double SpaceOffset { get; set; }

    /// <summary>Anzahl der Makros (Quellen der Modulationsmatrix).</summary>
    public const int MacroCount = 8;

    /// <summary>Werte der Makros 1–8, je 0 … 1.</summary>
    public double[] MacroValues { get; set; } = new double[MacroCount];

    /// <summary>Pad X 0 … 1.</summary>
    public double PadX { get; set; }

    /// <summary>Pad Y 0 … 1.</summary>
    public double PadY { get; set; }

    /// <summary>Pad Z (Mausrad) 0 … 1.</summary>
    public double PadZ { get; set; }

    /// <summary>Berechnete Tabellen der Oszillatoren (von <see cref="WavetableSynthesizer.PrepareForPlaying"/>; nicht gespeichert).</summary>
    internal Wavetable[]? ResolvedTables { get; set; }

    /// <summary>Hüllkurven mit Grundwerten (1: Lautstärke, 2–4: Modulation).</summary>
    public static EnvelopeSettings[] CreateEnvelopes() =>
    [
        new EnvelopeSettings { AttackMilliseconds = 3.0, DecayMilliseconds = 600.0, SustainLevel = 0.8, ReleaseMilliseconds = 250.0 },
        new EnvelopeSettings { AttackMilliseconds = 3.0, DecayMilliseconds = 500.0, SustainLevel = 0.3, ReleaseMilliseconds = 300.0 },
        new EnvelopeSettings { AttackMilliseconds = 400.0, DecayMilliseconds = 800.0, SustainLevel = 0.6, ReleaseMilliseconds = 600.0 },
        new EnvelopeSettings { AttackMilliseconds = 1.0, DecayMilliseconds = 150.0, SustainLevel = 0.0, ReleaseMilliseconds = 150.0 },
    ];

    /// <summary>Unabhängige Kopie.</summary>
    public WaveParameters Clone()
    {
        WaveParameters copy = (WaveParameters)MemberwiseClone();
        copy.Oscillators = [.. Oscillators.Select(oscillator => oscillator.Clone())];
        copy.Sub = Sub.Clone();
        copy.Noise = Noise.Clone();
        copy.Envelopes = [.. Envelopes.Select(envelope => envelope.Clone())];
        copy.MacroValues = (double[])MacroValues.Clone();
        CloneMore(copy);
        return copy;
    }

    /// <summary>Begrenzt alle Werte und ergänzt fehlende Teile (ältere Klänge); liefert sich selbst.</summary>
    public WaveParameters Normalize()
    {
        Name ??= string.Empty;
        Category ??= string.Empty;
        Oscillators = Resize(Oscillators, OscillatorCount, index => new WaveOscillatorSettings { IsEnabled = index == 0 });
        foreach (WaveOscillatorSettings oscillator in Oscillators)
        {
            oscillator.Normalize();
        }

        Sub ??= new WaveSubSettings();
        Sub.Normalize();
        Noise ??= new WaveNoiseSettings();
        Noise.Normalize();
        EnvelopeSettings[] defaults = CreateEnvelopes();
        Envelopes = Resize(Envelopes, EnvelopeCount, index => defaults[index]);
        foreach (EnvelopeSettings envelope in Envelopes)
        {
            envelope.AttackMilliseconds = Clamp(envelope.AttackMilliseconds, 0.0, 20_000.0, 3.0);
            envelope.DecayMilliseconds = Clamp(envelope.DecayMilliseconds, 1.0, 30_000.0, 400.0);
            envelope.SustainLevel = Clamp(envelope.SustainLevel, 0.0, 1.0, 0.7);
            envelope.ReleaseMilliseconds = Clamp(envelope.ReleaseMilliseconds, 1.0, 30_000.0, 200.0);
            envelope.DelayMilliseconds = Clamp(envelope.DelayMilliseconds, 0.0, 10_000.0, 0.0);
            envelope.HoldMilliseconds = Clamp(envelope.HoldMilliseconds, 0.0, 10_000.0, 0.0);
            envelope.Curve = Clamp(envelope.Curve, 0.0, 1.0, 1.0);
            envelope.KeyTimeScaling = Clamp(envelope.KeyTimeScaling, 0.0, 1.0, 0.0);
        }

        VoiceCount = Math.Clamp(VoiceCount, 8, WavetableSynthesizer.MaximumVoices);
        if (!Enum.IsDefined(PlayMode))
        {
            PlayMode = PolyphonicPlayMode.Poly;
        }

        GlideMilliseconds = Clamp(GlideMilliseconds, 0.0, 5_000.0, 0.0);
        PitchBendRange = Clamp(PitchBendRange, 0.0, 48.0, 2.0);
        VelocityToAmplitude = Clamp(VelocityToAmplitude, 0.0, 1.0, 0.6);
        OutputGainDecibels = Clamp(OutputGainDecibels, -36.0, 6.0, -6.0);
        PositionOffset = Clamp(PositionOffset, -1.0, 1.0, 0.0);
        WidthScale = Clamp(WidthScale, 0.0, 2.0, 1.0);
        ReleaseScale = Clamp(ReleaseScale, 0.25, 4.0, 1.0);
        MotionScale = Clamp(MotionScale, 0.0, 2.0, 1.0);
        BrightnessOffset = Clamp(BrightnessOffset, -1.0, 1.0, 0.0);
        SpaceOffset = Clamp(SpaceOffset, -1.0, 1.0, 0.0);
        double[] macros = new double[MacroCount];
        for (int index = 0; index < MacroCount; index++)
        {
            macros[index] = MacroValues is not null && index < MacroValues.Length ? Clamp(MacroValues[index], 0.0, 1.0, 0.0) : 0.0;
        }

        MacroValues = macros;
        PadX = Clamp(PadX, 0.0, 1.0, 0.0);
        PadY = Clamp(PadY, 0.0, 1.0, 0.0);
        PadZ = Clamp(PadZ, 0.0, 1.0, 0.0);
        NormalizeMore();
        return this;
    }

    /// <summary>Begrenzt einen Wert; nicht endliche Werte werden zum Ersatzwert.</summary>
    internal static double Clamp(double value, double minimum, double maximum, double fallback)
        => double.IsFinite(value) ? Math.Clamp(value, minimum, maximum) : fallback;

    internal static T[] Resize<T>(T[]? items, int count, Func<int, T> create)
        where T : class
    {
        T[] result = new T[count];
        for (int index = 0; index < count; index++)
        {
            result[index] = items is not null && index < items.Length && items[index] is not null ? items[index] : create(index);
        }

        return result;
    }

    /// <summary>Kopiert die Teile späterer Etappen (Filter, Modulation, Effekte, Pad).</summary>
    partial void CloneMore(WaveParameters copy);

    /// <summary>Begrenzt die Teile späterer Etappen.</summary>
    partial void NormalizeMore();
}

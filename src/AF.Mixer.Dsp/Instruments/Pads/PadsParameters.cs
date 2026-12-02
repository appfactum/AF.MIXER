using System.Text.Json.Serialization;
using AF.Mixer.Dsp.Instruments.Drums;

namespace AF.Mixer.Dsp.Instruments.Pads;

/// <summary>Woher der Klang einer Ebene kommt.</summary>
public enum PadLayerSource
{
    /// <summary>Synth-Klang der Drum-Maschine (wird beim Laden einmal gerechnet).</summary>
    Synth,

    /// <summary>WAV-Datei.</summary>
    File,

    /// <summary>Werks-Klang von AF Pads (One-Shot oder Loop, in AF.MIXER gerechnet).</summary>
    Factory,
}

/// <summary>Welche Ebenen eines Pads bei einem Schlag klingen.</summary>
public enum PadLayerMode
{
    /// <summary>Nach Anschlag: die Ebenen, deren Anschlagbereich passt.</summary>
    Velocity,

    /// <summary>Reihum (Round-Robin).</summary>
    RoundRobin,

    /// <summary>Zufällig, nie zweimal dieselbe hintereinander.</summary>
    Random,

    /// <summary>Alle zugleich.</summary>
    All,
}

/// <summary>Wiedergabe eines Pads.</summary>
public enum PadPlayMode
{
    /// <summary>Spielt bis zum Ende, Loslassen ist egal.</summary>
    OneShot,

    /// <summary>Klingt, solange die Taste gehalten wird.</summary>
    Gate,

    /// <summary>Wiederholt den Ausschnitt, solange die Taste gehalten wird.</summary>
    Loop,
}

/// <summary>Hüllkurve eines Pads.</summary>
public enum PadEnvelopeMode
{
    /// <summary>Aus: das Sample klingt natürlich aus.</summary>
    Off,

    /// <summary>Anstieg, Halten, Abfall (für One-Shots).</summary>
    Ahd,

    /// <summary>Anstieg, Abfall, Halten, Ausklingen (für Gate und Loop).</summary>
    Adsr,
}

/// <summary>Filter eines Pads.</summary>
public enum PadFilterType
{
    /// <summary>Aus.</summary>
    Off,

    /// <summary>Tiefpass.</summary>
    LowPass,

    /// <summary>Bandpass.</summary>
    BandPass,

    /// <summary>Hochpass.</summary>
    HighPass,
}

/// <summary>Wie eine Choke-Gruppe andere Pads beendet.</summary>
public enum PadChokeMode
{
    /// <summary>Abschneiden (in 3 ms ausgeblendet, ohne Knacken).</summary>
    Cut,

    /// <summary>Ausblenden in der eingestellten Zeit.</summary>
    Fade,
}

/// <summary>Eine Ebene eines Pads: ein Sample oder ein Synth-Klang mit Pegel, Stimmung, Panorama und Ausschnitt.</summary>
public sealed class PadLayerSettings
{
    /// <summary>Quelle.</summary>
    public PadLayerSource Source { get; set; }

    /// <summary>Pfad der WAV-Datei (bei <see cref="PadLayerSource.File"/>).</summary>
    public string FilePath { get; set; } = string.Empty;

    /// <summary>Schlüssel des Werks-Klangs (bei <see cref="PadLayerSource.Factory"/>), etwa „kick-sub-03“ oder „loop-05“.</summary>
    public string FactoryKey { get; set; } = string.Empty;

    /// <summary>Synth-Klang der Drum-Maschine.</summary>
    public DrumSoundKind SynthKind { get; set; }

    /// <summary>Schaltungsstil des Synth-Klangs.</summary>
    public DrumCircuitStyle SynthStyle { get; set; }

    /// <summary>Stimmung des Synth-Klangs in Halbtönen −24 … +24.</summary>
    public double SynthTune { get; set; }

    /// <summary>Länge des Synth-Klangs (Faktor 0,2 … 4).</summary>
    public double SynthDecay { get; set; } = 1.0;

    /// <summary>Klangfarbe des Synth-Klangs 0 … 1.</summary>
    public double SynthTone { get; set; } = 0.5;

    /// <summary>Pegel in dB.</summary>
    public double LevelDecibels { get; set; }

    /// <summary>Stimmung der Ebene in Halbtönen −24 … +24.</summary>
    public double TuneSemitones { get; set; }

    /// <summary>Panorama der Ebene −1 … +1.</summary>
    public double Pan { get; set; }

    /// <summary>Kleinster Anschlag (1 … 127) im Modus „nach Anschlag“.</summary>
    public int VelocityLow { get; set; } = 1;

    /// <summary>Größter Anschlag (1 … 127) im Modus „nach Anschlag“.</summary>
    public int VelocityHigh { get; set; } = 127;

    /// <summary>Beginn des Ausschnitts als Anteil der Länge 0 … 1.</summary>
    public double StartFraction { get; set; }

    /// <summary>Ende des Ausschnitts als Anteil der Länge 0 … 1.</summary>
    public double EndFraction { get; set; } = 1.0;

    /// <summary>Zeitdehnung ohne Tonhöhenänderung: neue Länge ÷ alte Länge 0,25 … 4 (1 = aus).</summary>
    public double StretchFactor { get; set; } = 1.0;

    /// <summary>Erzeugt eine unabhängige Kopie.</summary>
    public PadLayerSettings Clone() => (PadLayerSettings)MemberwiseClone();

    /// <summary>Schlüssel des Klangs (für den Zwischenspeicher gerechneter Klänge).</summary>
    [JsonIgnore]
    public string SoundKey => BaseSoundKey
        + (IsStretched ? FormattableString.Invariant($"|stretch:{StretchFactor:0.####}") : string.Empty);

    /// <summary>Schlüssel des ungedehnten Klangs.</summary>
    [JsonIgnore]
    public string BaseSoundKey => Source switch
    {
        PadLayerSource.File => "file:" + FilePath,
        PadLayerSource.Factory => "factory:" + FactoryKey,
        _ => FormattableString.Invariant($"synth:{SynthKind}:{SynthStyle}:{SynthTune:0.###}:{SynthDecay:0.###}:{SynthTone:0.###}"),
    };

    /// <summary>Wird gedehnt.</summary>
    [JsonIgnore]
    public bool IsStretched => Math.Abs(StretchFactor - 1.0) > 1e-4;

    internal void Normalize()
    {
        Source = Enum.IsDefined(Source) ? Source : PadLayerSource.Synth;
        FilePath ??= string.Empty;
        FactoryKey ??= string.Empty;
        SynthKind = Enum.IsDefined(SynthKind) ? SynthKind : DrumSoundKind.Kick;
        SynthStyle = Enum.IsDefined(SynthStyle) ? SynthStyle : DrumCircuitStyle.ClassicAnalog;
        SynthTune = PadsParameters.Clamp(SynthTune, -24.0, 24.0, 0.0);
        SynthDecay = PadsParameters.Clamp(SynthDecay, 0.2, 4.0, 1.0);
        SynthTone = PadsParameters.Clamp(SynthTone, 0.0, 1.0, 0.5);
        LevelDecibels = PadsParameters.Clamp(LevelDecibels, -48.0, 12.0, 0.0);
        TuneSemitones = PadsParameters.Clamp(TuneSemitones, -24.0, 24.0, 0.0);
        Pan = PadsParameters.Clamp(Pan, -1.0, 1.0, 0.0);
        VelocityLow = Math.Clamp(VelocityLow, 1, 127);
        VelocityHigh = Math.Clamp(VelocityHigh, VelocityLow, 127);
        StartFraction = PadsParameters.Clamp(StartFraction, 0.0, 1.0, 0.0);
        EndFraction = PadsParameters.Clamp(EndFraction, 0.0, 1.0, 1.0);
        StretchFactor = PadsParameters.Clamp(StretchFactor, 0.25, 4.0, 1.0);
        if (EndFraction <= StartFraction)
        {
            EndFraction = Math.Min(1.0, StartFraction + 1e-4);
        }
    }
}

/// <summary>Ein Pad: bis zu acht Ebenen, Wiedergabe, Ton, Hüllkurve, Filter, Drive, Bitreduktion, Choke-Gruppe.</summary>
public sealed partial class PadSettings
{
    /// <summary>Name des Pads.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>MIDI-Note des Pads (Standard: 36 + Nummer).</summary>
    public int NoteNumber { get; set; } = -1;

    /// <summary>Die Ebenen (0 … 8).</summary>
    public List<PadLayerSettings> Layers { get; set; } = [];

    /// <summary>Welche Ebenen klingen.</summary>
    public PadLayerMode LayerMode { get; set; } = PadLayerMode.Velocity;

    /// <summary>Wiedergabe.</summary>
    public PadPlayMode PlayMode { get; set; } = PadPlayMode.OneShot;

    /// <summary>Rückwärts.</summary>
    public bool IsReversed { get; set; }

    /// <summary>Stimmung in Halbtönen −36 … +36.</summary>
    public double TuneSemitones { get; set; }

    /// <summary>Feinstimmung in Cent −100 … +100.</summary>
    public double FineCents { get; set; }

    /// <summary>Hüllkurve.</summary>
    public PadEnvelopeMode EnvelopeMode { get; set; } = PadEnvelopeMode.Off;

    /// <summary>Anstieg in ms.</summary>
    public double AttackMilliseconds { get; set; } = 0.5;

    /// <summary>Halten in ms (AHD).</summary>
    public double HoldMilliseconds { get; set; } = 50.0;

    /// <summary>Abfall in ms.</summary>
    public double DecayMilliseconds { get; set; } = 400.0;

    /// <summary>Haltepegel 0 … 1 (ADSR).</summary>
    public double SustainLevel { get; set; } = 1.0;

    /// <summary>Ausklingen in ms (Gate, Loop, Choke-Ausblenden ohne eigene Zeit).</summary>
    public double ReleaseMilliseconds { get; set; } = 60.0;

    /// <summary>Filter.</summary>
    public PadFilterType FilterType { get; set; }

    /// <summary>Grenzfrequenz in Hz.</summary>
    public double CutoffHz { get; set; } = 8_000.0;

    /// <summary>Resonanz 0 … 1.</summary>
    public double Resonance { get; set; }

    /// <summary>Drive 0 … 1.</summary>
    public double Drive { get; set; }

    /// <summary>Bitreduktion: Bittiefe 2 … 16 (0 = aus).</summary>
    public int BitDepth { get; set; }

    /// <summary>Pegel in dB.</summary>
    public double LevelDecibels { get; set; }

    /// <summary>Panorama −1 … +1.</summary>
    public double Pan { get; set; }

    /// <summary>Anschlag auf den Pegel 0 … 1.</summary>
    public double VelocityToLevel { get; set; } = 0.8;

    /// <summary>Anschlag auf das Filter in Oktaven 0 … 4.</summary>
    public double VelocityToFilter { get; set; }

    /// <summary>Choke-Gruppe 1 … 8 (0 = keine).</summary>
    public int ChokeGroup { get; set; }

    /// <summary>Wie die Gruppe beendet.</summary>
    public PadChokeMode ChokeMode { get; set; }

    /// <summary>Ausblendzeit beim Choke-Modus „Ausblenden“ in ms.</summary>
    public double ChokeFadeMilliseconds { get; set; } = 120.0;

    /// <summary>Das Pad hat einen Klang.</summary>
    [JsonIgnore]
    public bool HasSound => Layers.Count > 0;

    /// <summary>Erzeugt eine unabhängige Kopie.</summary>
    public PadSettings Clone()
    {
        PadSettings copy = (PadSettings)MemberwiseClone();
        copy.Layers = [.. Layers.Select(layer => layer.Clone())];
        CloneMixing(copy);
        CloneModulation(copy);
        return copy;
    }

    internal void Normalize(int index)
    {
        Name ??= string.Empty;
        NoteNumber = NoteNumber is >= 0 and <= 127 ? NoteNumber : PadsParameters.FirstNote + index;
        Layers = [.. (Layers ?? []).Where(layer => layer is not null).Take(PadsParameters.MaximumLayers)];
        foreach (PadLayerSettings layer in Layers)
        {
            layer.Normalize();
        }

        LayerMode = Enum.IsDefined(LayerMode) ? LayerMode : PadLayerMode.Velocity;
        PlayMode = Enum.IsDefined(PlayMode) ? PlayMode : PadPlayMode.OneShot;
        EnvelopeMode = Enum.IsDefined(EnvelopeMode) ? EnvelopeMode : PadEnvelopeMode.Off;
        FilterType = Enum.IsDefined(FilterType) ? FilterType : PadFilterType.Off;
        ChokeMode = Enum.IsDefined(ChokeMode) ? ChokeMode : PadChokeMode.Cut;
        TuneSemitones = PadsParameters.Clamp(TuneSemitones, -36.0, 36.0, 0.0);
        FineCents = PadsParameters.Clamp(FineCents, -100.0, 100.0, 0.0);
        AttackMilliseconds = PadsParameters.Clamp(AttackMilliseconds, 0.1, 10_000.0, 0.5);
        HoldMilliseconds = PadsParameters.Clamp(HoldMilliseconds, 0.0, 10_000.0, 50.0);
        DecayMilliseconds = PadsParameters.Clamp(DecayMilliseconds, 1.0, 20_000.0, 400.0);
        SustainLevel = PadsParameters.Clamp(SustainLevel, 0.0, 1.0, 1.0);
        ReleaseMilliseconds = PadsParameters.Clamp(ReleaseMilliseconds, 1.0, 20_000.0, 60.0);
        CutoffHz = PadsParameters.Clamp(CutoffHz, 20.0, 20_000.0, 8_000.0);
        Resonance = PadsParameters.Clamp(Resonance, 0.0, 1.0, 0.0);
        Drive = PadsParameters.Clamp(Drive, 0.0, 1.0, 0.0);
        BitDepth = BitDepth <= 0 ? 0 : Math.Clamp(BitDepth, 2, 16);
        LevelDecibels = PadsParameters.Clamp(LevelDecibels, -48.0, 12.0, 0.0);
        Pan = PadsParameters.Clamp(Pan, -1.0, 1.0, 0.0);
        VelocityToLevel = PadsParameters.Clamp(VelocityToLevel, 0.0, 1.0, 0.8);
        VelocityToFilter = PadsParameters.Clamp(VelocityToFilter, 0.0, 4.0, 0.0);
        ChokeGroup = Math.Clamp(ChokeGroup, 0, PadsParameters.ChokeGroupCount);
        ChokeFadeMilliseconds = PadsParameters.Clamp(ChokeFadeMilliseconds, 3.0, 5_000.0, 120.0);
        NormalizeMixing();
        NormalizeModulation();
    }

    partial void CloneMixing(PadSettings copy);

    partial void NormalizeMixing();

    partial void CloneModulation(PadSettings copy);

    partial void NormalizeModulation();
}

/// <summary>
/// Ein Kit von AF Pads: 4 Bänke A–D mit je 16 Pads (Noten 36 bis 99), Bank A in der Belegung nach General MIDI.
/// </summary>
public sealed partial class PadsParameters
{
    /// <summary>Anzahl der Pads.</summary>
    public const int PadCount = 64;

    /// <summary>Pads je Bank.</summary>
    public const int PadsPerBank = 16;

    /// <summary>Anzahl der Bänke.</summary>
    public const int BankCount = 4;

    /// <summary>Note des ersten Pads.</summary>
    public const int FirstNote = 36;

    /// <summary>Höchste Zahl der Ebenen je Pad.</summary>
    public const int MaximumLayers = 8;

    /// <summary>Anzahl der Choke-Gruppen.</summary>
    public const int ChokeGroupCount = 8;

    /// <summary>Name eines eigenen Kits.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Kategorie eines eigenen Kits.</summary>
    public string Category { get; set; } = string.Empty;

    /// <summary>Die 64 Pads.</summary>
    public PadSettings[] Pads { get; set; } = [.. Enumerable.Range(0, PadCount).Select(index => new PadSettings { NoteNumber = FirstNote + index })];

    /// <summary>Startwert der Zufalls-Ebenen (fester Wert je Kit: gleiche Noten, gleiche Ausgabe).</summary>
    public int Seed { get; set; } = 0x5EED;

    /// <summary>Ausgangspegel in dB.</summary>
    public double OutputGainDecibels { get; set; }

    // ---- Schnellregler ----

    /// <summary>Tonhöhe aller Pads in Halbtönen −12 … +12.</summary>
    public double PitchOffset { get; set; }

    /// <summary>Länge: Faktor 0,25 … 4 für Hüllkurvenzeiten (ohne Hüllkurve kürzt er den Ausschnitt).</summary>
    public double LengthScale { get; set; } = 1.0;

    /// <summary>Helligkeit −1 … +1: verschiebt die Filter um bis zu ±3 Oktaven (unter null auch ohne Filter dunkler).</summary>
    public double BrightnessOffset { get; set; }

    /// <summary>Gerechnete Klänge der Ebenen (nach <see cref="PadsInstrument.PrepareForPlaying"/>).</summary>
    [JsonIgnore]
    internal PadsPrepared? Prepared { get; set; }

    /// <summary>Erzeugt eine unabhängige Kopie (die gerechneten Klänge werden geteilt).</summary>
    public PadsParameters Clone()
    {
        PadsParameters copy = (PadsParameters)MemberwiseClone();
        copy.Pads = [.. Pads.Select(pad => pad.Clone())];
        CloneMore(copy);
        return copy;
    }

    /// <summary>
    /// Kopie ohne die gerechneten Klänge – für Änderungen am Kit: das geänderte Kit wird vor dem Spielen neu
    /// vorbereitet (<see cref="PadsInstrument.PrepareForPlaying"/>).
    /// </summary>
    public PadsParameters CloneUnprepared()
    {
        PadsParameters copy = Clone();
        copy.Prepared = null;
        return copy;
    }

    /// <summary>Begrenzt alle Werte (nach dem Laden).</summary>
    public PadsParameters Normalize()
    {
        Name ??= string.Empty;
        Category ??= string.Empty;
        PadSettings[] pads = Pads ?? [];
        Pads = [.. Enumerable.Range(0, PadCount).Select(index => index < pads.Length && pads[index] is { } pad ? pad : new PadSettings())];
        for (int index = 0; index < PadCount; index++)
        {
            Pads[index].Normalize(index);
        }

        OutputGainDecibels = Clamp(OutputGainDecibels, -36.0, 12.0, 0.0);
        PitchOffset = Clamp(PitchOffset, -12.0, 12.0, 0.0);
        LengthScale = Clamp(LengthScale, 0.25, 4.0, 1.0);
        BrightnessOffset = Clamp(BrightnessOffset, -1.0, 1.0, 0.0);
        NormalizeMore();
        return this;
    }

    internal static double Clamp(double value, double minimum, double maximum, double fallback)
        => double.IsFinite(value) ? Math.Clamp(value, minimum, maximum) : fallback;

    partial void CloneMore(PadsParameters copy);

    partial void NormalizeMore();
}

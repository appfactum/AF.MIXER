using System.Text.Json.Serialization;
using AF.Mixer.Dsp.Effects;
using AF.Mixer.Dsp.Instruments.MonoSynth;

namespace AF.Mixer.Dsp.Instruments.Organ;

/// <summary>Bauart des Leslie-Kabinetts.</summary>
public enum OrganLeslieModel
{
    /// <summary>Leslie 122: symmetrischer Eingang, warmer, runder Klang – der Jazz- und Gospel-Klassiker.</summary>
    Leslie122,

    /// <summary>Leslie 147: unsymmetrischer Eingang, etwas offener und bissiger – beliebt im Rock.</summary>
    Leslie147,
}

/// <summary>Ziele des Pads der AF Organ.</summary>
public enum OrganPadTarget
{
    /// <summary>Kein Ziel.</summary>
    None,

    /// <summary>Leslie-Tempo stufenlos (mit der Trägheit der Rotoren).</summary>
    LeslieTempo,

    /// <summary>Verhältnis Horn/Trommel.</summary>
    LeslieBalance,

    /// <summary>Breite der Mikrofone.</summary>
    MicrophoneWidth,

    /// <summary>Leslie-Verstärker.</summary>
    LeslieDrive,

    /// <summary>Schwellpedal.</summary>
    Expression,

    /// <summary>Röhrenstufe der Orgel.</summary>
    Drive,

    /// <summary>Federhall.</summary>
    SpringReverb,

    /// <summary>Fundament: 16′ und 8′.</summary>
    DrawbarsFoundation,

    /// <summary>Quinten: 5⅓′ und 2⅔′.</summary>
    DrawbarsFifths,

    /// <summary>Oktaven: 4′ und 2′.</summary>
    DrawbarsOctaves,

    /// <summary>Glanz: 1⅗′, 1⅓′ und 1′.</summary>
    DrawbarsBrilliance,

    /// <summary>Tiefe von Vibrato/Chorus.</summary>
    VibratoDepth,

    /// <summary>Pegel der Perkussion.</summary>
    PercussionLevel,

    /// <summary>Tastenklick.</summary>
    KeyClick,

    /// <summary>Leakage.</summary>
    Leakage,

    /// <summary>Vox: von Sinus ∿ zu Dreieck ∧.</summary>
    VoxTone,

    /// <summary>Farfisa: Helligkeit.</summary>
    FarfisaBrilliance,
}

/// <summary>Ein Ziel einer Pad-Achse der AF Organ.</summary>
public sealed class OrganPadAssignment
{
    /// <summary>Achse.</summary>
    public PadAxis Axis { get; set; }

    /// <summary>Ziel.</summary>
    public OrganPadTarget Target { get; set; }

    /// <summary>Menge −1 … +1 bei voll ausgelenkter Achse.</summary>
    public double Amount { get; set; }

    /// <summary>Unabhängige Kopie.</summary>
    public OrganPadAssignment Clone() => (OrganPadAssignment)MemberwiseClone();
}

/// <summary>Vibrato der Combo-Orgeln (Vox, Farfisa).</summary>
public enum ComboVibrato
{
    /// <summary>Aus.</summary>
    Off,

    /// <summary>Leicht.</summary>
    Light,

    /// <summary>Stark.</summary>
    Heavy,
}

/// <summary>Register (Wippschalter) der Farfisa Compact.</summary>
public enum FarfisaVoice
{
    /// <summary>Flöte 16′.</summary>
    Flute16,

    /// <summary>Streicher 16′.</summary>
    Strings16,

    /// <summary>Flöte 8′.</summary>
    Flute8,

    /// <summary>Oboe 8′.</summary>
    Oboe8,

    /// <summary>Trompete 8′.</summary>
    Trumpet8,

    /// <summary>Streicher 8′.</summary>
    Strings8,

    /// <summary>Flöte 4′.</summary>
    Flute4,

    /// <summary>Streicher 4′.</summary>
    Strings4,
}

/// <summary>Vibrato/Chorus-Schalter der Orgel.</summary>
public enum OrganVibratoMode
{
    /// <summary>Aus.</summary>
    Off,

    /// <summary>Vibrato schwach.</summary>
    Vibrato1,

    /// <summary>Vibrato mittel.</summary>
    Vibrato2,

    /// <summary>Vibrato stark.</summary>
    Vibrato3,

    /// <summary>Chorus schwach (Vibrato plus trockenes Signal).</summary>
    Chorus1,

    /// <summary>Chorus mittel.</summary>
    Chorus2,

    /// <summary>Chorus stark.</summary>
    Chorus3,

    /// <summary>Tiefer Chorus: breiter und langsamer als C3.</summary>
    ChorusDeep,
}

/// <summary>Orgelmodell.</summary>
public enum OrganModel
{
    /// <summary>Tonrad-Orgel (B-3/C-3).</summary>
    Tonewheel,

    /// <summary>Transistor-Combo-Orgel nach Art der Vox Continental.</summary>
    Vox,

    /// <summary>Transistor-Combo-Orgel nach Art der Farfisa Compact.</summary>
    Farfisa,
}

/// <summary>Wie die Tasten auf Manuale und Pedal verteilt werden.</summary>
public enum OrganKeyboardMode
{
    /// <summary>Die ganze Tastatur spielt das obere Manual.</summary>
    Whole,

    /// <summary>Unter dem Splitpunkt das untere Manual, darüber das obere.</summary>
    Split,

    /// <summary>Unten das Pedal, dann das untere, oben das obere Manual.</summary>
    SplitWithPedal,
}

/// <summary>Ein Manual der Orgel.</summary>
public enum OrganManual
{
    /// <summary>Oberes Manual (Swell).</summary>
    Upper,

    /// <summary>Unteres Manual (Great).</summary>
    Lower,

    /// <summary>Pedal.</summary>
    Pedal,
}

/// <summary>Einstellungen von AF Organ.</summary>
public sealed class TonewheelOrganParameters : IPadSoundSettings
{
    /// <summary>Anzahl der Zugriegel je Manual.</summary>
    public const int DrawbarCount = 9;

    /// <summary>Anzahl der Pedal-Zugriegel (16′, 8′).</summary>
    public const int PedalDrawbarCount = 2;

    /// <summary>Name eines eigenen Klangs (leer bei Werks-Presets).</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Kategorie eines eigenen Klangs.</summary>
    public string Category { get; set; } = string.Empty;

    /// <summary>Orgelmodell.</summary>
    public OrganModel Model { get; set; } = OrganModel.Tonewheel;

    /// <summary>Oberes Manual, Registrierung A: 16′, 5⅓′, 8′, 4′, 2⅔′, 2′, 1⅗′, 1⅓′, 1′ – jeweils 0 bis 8.</summary>
    public double[] Drawbars { get; set; } = [8, 8, 8, 0, 0, 0, 0, 0, 0];

    /// <summary>Oberes Manual, Registrierung B.</summary>
    public double[] UpperDrawbarsB { get; set; } = [8, 3, 8, 0, 0, 0, 0, 0, 0];

    /// <summary>Oberes Manual spielt Registrierung B.</summary>
    public bool IsUpperB { get; set; }

    /// <summary>Unteres Manual, Registrierung A.</summary>
    public double[] LowerDrawbars { get; set; } = [0, 0, 8, 7, 4, 0, 0, 0, 0];

    /// <summary>Unteres Manual, Registrierung B.</summary>
    public double[] LowerDrawbarsB { get; set; } = [0, 0, 6, 6, 0, 0, 0, 0, 0];

    /// <summary>Unteres Manual spielt Registrierung B.</summary>
    public bool IsLowerB { get; set; }

    /// <summary>Pedal 16′ und 8′, jeweils 0 bis 8.</summary>
    public double[] PedalDrawbars { get; set; } = [6, 3];

    /// <summary>Verteilung der Tasten.</summary>
    public OrganKeyboardMode KeyboardMode { get; set; } = OrganKeyboardMode.Whole;

    /// <summary>Erste Note des oberen Manuals beim Split.</summary>
    public int SplitNote { get; set; } = 60;

    /// <summary>Erste Note des unteren Manuals bei Split mit Pedal (darunter Pedal).</summary>
    public int PedalSplitNote { get; set; } = 48;

    /// <summary>MIDI-Kanal 2 spielt das untere Manual, Kanal 3 das Pedal (zusätzlich zum Split).</summary>
    public bool UsesMidiChannels { get; set; } = true;

    /// <summary>Vibrato/Chorus auf dem oberen Manual.</summary>
    public bool IsUpperVibratoOn { get; set; } = true;

    /// <summary>Vibrato/Chorus auf dem unteren Manual.</summary>
    public bool IsLowerVibratoOn { get; set; }

    /// <summary>Perkussion ein.</summary>
    public bool IsPercussionEnabled { get; set; }

    /// <summary>Perkussion auf dem 3. statt dem 2. Teilton.</summary>
    public bool IsPercussionThirdHarmonic { get; set; } = true;

    /// <summary>Schnell abklingende Perkussion.</summary>
    public bool IsPercussionFast { get; set; } = true;

    /// <summary>Leise Perkussion (dann ohne Absenkung der Zugriegel).</summary>
    public bool IsPercussionSoft { get; set; }

    /// <summary>Pegel der Perkussion bei „Normal“ (0 … 1).</summary>
    public double PercussionNormalLevel { get; set; } = 0.7;

    /// <summary>Pegel der Perkussion bei „Soft“ (0 … 1).</summary>
    public double PercussionSoftLevel { get; set; } = 0.35;

    /// <summary>Zeit bis −20 dB bei „Fast“ in Sekunden.</summary>
    public double PercussionFastSeconds { get; set; } = 0.2;

    /// <summary>Zeit bis −20 dB bei „Slow“ in Sekunden.</summary>
    public double PercussionSlowSeconds { get; set; } = 1.0;

    /// <summary>Mit Perkussion fällt der 1′-Zugriegel des oberen Manuals weg (wie im Original).</summary>
    public bool PercussionCancelsOneFoot { get; set; } = true;

    /// <summary>Perkussion „Normal“ senkt den Zugriegelpegel (wie im Original).</summary>
    public bool PercussionNormalLowersDrawbars { get; set; } = true;

    /// <summary>Vibrato/Chorus.</summary>
    public OrganVibratoMode VibratoMode { get; set; } = OrganVibratoMode.Chorus3;

    /// <summary>Tempo des Scanners in Hz.</summary>
    public double ScannerRateHz { get; set; } = 6.9;

    /// <summary>Tastenklick 0 bis 1 (Prellen der Kontakte).</summary>
    public double KeyClick { get; set; } = 0.5;

    /// <summary>Staffelung der neun Kontakte einer Taste 0 bis 1 (langsamer Anschlag = breiter).</summary>
    public double ContactSpread { get; set; } = 0.5;

    /// <summary>Leakage: leises Übersprechen aller laufenden Räder in gespielte Noten, 0 bis 1.</summary>
    public double Leakage { get; set; } = 0.15;

    /// <summary>Crosstalk zwischen den beiden Rädern einer Welle (vier Oktaven Abstand), 0 bis 1.</summary>
    public double Crosstalk { get; set; } = 0.1;

    /// <summary>Alterung: Pegelstreuung der Räder und unsauberere Wellenform, 0 bis 1.</summary>
    public double Age { get; set; } = 0.2;

    /// <summary>Stimmung der Zahnrad-Übersetzungen (leicht unrein) statt exakt gleichstufig.</summary>
    public bool IsGearTuningOn { get; set; } = true;

    /// <summary>Schwellpedal 0 bis 1: leiser und dunkler bis voll.</summary>
    public double Expression { get; set; } = 1.0;

    /// <summary>Rotor-Lautsprecher verwenden.</summary>
    public bool IsRotarySpeakerEnabled { get; set; } = true;

    /// <summary>Startgeschwindigkeit des Rotors (das Modulationsrad schaltet um).</summary>
    public RotarySpeed RotarySpeed { get; set; } = RotarySpeed.Slow;

    /// <summary>Anzahl der Vox-Zugriegel (16′, 8′, 4′, IV, Sinus ∿, Dreieck ∧).</summary>
    public const int VoxDrawbarCount = 6;

    /// <summary>Anzahl der Farfisa-Register.</summary>
    public const int FarfisaVoiceCount = 8;

    /// <summary>Vox-Zugriegel 0 bis 8: 16′, 8′, 4′, IV (Mixtur), Klangfarbe Sinus ∿ und Dreieck ∧.</summary>
    public double[] VoxDrawbars { get; set; } = [6, 8, 6, 0, 8, 4];

    /// <summary>Gedrückte Farfisa-Register (Reihenfolge wie <see cref="FarfisaVoice"/>).</summary>
    public bool[] FarfisaVoices { get; set; } = [false, false, true, false, false, true, true, false];

    /// <summary>Farfisa-Helligkeit („Bright“) 0 bis 1.</summary>
    public double FarfisaBrilliance { get; set; } = 0.5;

    /// <summary>Farfisa-Kniehebel „Booster“ 0 bis 1: lauter und heller.</summary>
    public double FarfisaBooster { get; set; }

    /// <summary>Vibrato der Combo-Orgeln.</summary>
    public ComboVibrato ComboVibrato { get; set; }

    /// <summary>Schnelles Combo-Vibrato (sonst langsam).</summary>
    public bool IsComboVibratoFast { get; set; }

    /// <summary>Tiefe von Vibrato/Chorus als Faktor 0 bis 2 (1 = wie der Schalter).</summary>
    public double VibratoDepth { get; set; } = 1.0;

    /// <summary>Vom Pad gesetzter Zuschlag zum Leslie-Tempo (−1 … +1, Schalter langsam = 0, schnell = 1); nicht gespeichert.</summary>
    [JsonIgnore]
    public double LeslieTempoOffset { get; set; }

    // ---- Pad (wie in AF Mono) ----

    /// <summary>Anzahl Pad-Ziele (3 je Achse).</summary>
    public const int PadAssignmentCount = 9;

    /// <summary>Pad X 0 … 1.</summary>
    public double PadX { get; set; }

    /// <summary>Pad Y 0 … 1.</summary>
    public double PadY { get; set; }

    /// <summary>Pad Z (Mausrad) 0 … 1.</summary>
    public double PadZ { get; set; }

    /// <summary>Zuweisung oder Morph über vier Registrierungen.</summary>
    public PadMode PadMode { get; set; } = PadMode.Assign;

    /// <summary>Je drei Ziele für X, Y, Z.</summary>
    public OrganPadAssignment[] PadAssignments { get; set; } = CreateFactoryPadAssignments();

    /// <summary>Verhalten beim Loslassen.</summary>
    public PadReleaseBehavior PadReleaseBehavior { get; set; } = PadReleaseBehavior.Hold;

    /// <summary>Dauer des Zurückfederns in ms.</summary>
    public double PadSpringMilliseconds { get; set; } = 150.0;

    /// <summary>Was das Pad beim Drücken spielt.</summary>
    public PadPlayMode PadPlayMode { get; set; }

    /// <summary>Tonleiter für Tonleiter- und Akkord-Modus.</summary>
    public PadScale PadScale { get; set; } = PadScale.Major;

    /// <summary>Note bzw. Grundton ganz links.</summary>
    public int PadNoteNumber { get; set; } = 60;

    /// <inheritdoc />
    public PadPhysicsSettings PadPhysics { get; set; } = new();

    /// <summary>Morph: vier Registrierungen in den Ecken (links unten, rechts unten, links oben, rechts oben).</summary>
    public TonewheelOrganParameters?[] MorphCorners { get; set; } = new TonewheelOrganParameters?[4];

    /// <summary>Werksbelegung: X Leslie-Tempo, Y Röhre und Schweller, Z Glanz.</summary>
    public static OrganPadAssignment[] CreateFactoryPadAssignments()
    {
        OrganPadAssignment[] assignments = [.. Enumerable.Range(0, PadAssignmentCount).Select(index => new OrganPadAssignment { Axis = (PadAxis)(index / 3) })];
        assignments[0].Target = OrganPadTarget.LeslieTempo;
        assignments[0].Amount = 1.0;
        assignments[3].Target = OrganPadTarget.Drive;
        assignments[3].Amount = 0.6;
        assignments[4].Target = OrganPadTarget.Expression;
        assignments[4].Amount = 0.3;
        assignments[6].Target = OrganPadTarget.DrawbarsBrilliance;
        assignments[6].Amount = 1.0;
        return assignments;
    }

    /// <summary>Leslie-Modell.</summary>
    public OrganLeslieModel LeslieModel { get; set; } = OrganLeslieModel.Leslie122;

    /// <summary>Verhältnis Horn zu Trommel −1 (nur Trommel) bis +1 (nur Horn); 0 = Werkseinstellung.</summary>
    public double LeslieBalance { get; set; }

    /// <summary>Stereobreite der beiden Mikrofone 0 (mono) bis 1 (gegenüber).</summary>
    public double MicrophoneWidth { get; set; } = 0.8;

    /// <summary>Mikrofonabstand 0 (nah: starkes Pumpen) bis 1 (fern: weich, mehr Raum).</summary>
    public double MicrophoneDistance { get; set; } = 0.35;

    /// <summary>Übersteuerung des Leslie-Röhrenverstärkers 0 bis 1.</summary>
    public double LeslieDrive { get; set; } = 0.15;

    /// <summary>Federhall vor dem Leslie 0 (aus) bis 1.</summary>
    public double SpringReverb { get; set; }

    /// <summary>Pedal am Leslie vorbei direkt ausgeben (eigener Bassverstärker).</summary>
    public bool IsPedalBypassingLeslie { get; set; }

    /// <summary>Horn langsam in U/min.</summary>
    public double HornSlowRpm { get; set; } = 48.0;

    /// <summary>Horn schnell in U/min.</summary>
    public double HornFastRpm { get; set; } = 400.0;

    /// <summary>Trommel langsam in U/min.</summary>
    public double DrumSlowRpm { get; set; } = 40.0;

    /// <summary>Trommel schnell in U/min.</summary>
    public double DrumFastRpm { get; set; } = 340.0;

    /// <summary>Hochlaufzeit des Horns in Sekunden.</summary>
    public double HornRampUpSeconds { get; set; } = 1.5;

    /// <summary>Auslaufzeit des Horns in Sekunden.</summary>
    public double HornRampDownSeconds { get; set; } = 2.5;

    /// <summary>Hochlaufzeit der Trommel in Sekunden.</summary>
    public double DrumRampUpSeconds { get; set; } = 5.0;

    /// <summary>Auslaufzeit der Trommel in Sekunden.</summary>
    public double DrumRampDownSeconds { get; set; } = 7.5;

    /// <summary>Röhren-Übersteuerung des Vorverstärkers 0 bis 1.</summary>
    public double Drive { get; set; } = 0.2;

    /// <summary>Lautstärke.</summary>
    public double Volume { get; set; } = 0.8;

    /// <summary>Zugriegel des oberen Manuals, die gerade spielen (A oder B).</summary>
    [JsonIgnore]
    public double[] ActiveUpperDrawbars => IsUpperB ? UpperDrawbarsB : Drawbars;

    /// <summary>Zugriegel des unteren Manuals, die gerade spielen (A oder B).</summary>
    [JsonIgnore]
    public double[] ActiveLowerDrawbars => IsLowerB ? LowerDrawbarsB : LowerDrawbars;

    /// <summary>Tiefe Kopie.</summary>
    public TonewheelOrganParameters Clone()
    {
        TonewheelOrganParameters copy = (TonewheelOrganParameters)MemberwiseClone();
        copy.Drawbars = [.. Drawbars];
        copy.UpperDrawbarsB = [.. UpperDrawbarsB];
        copy.LowerDrawbars = [.. LowerDrawbars];
        copy.LowerDrawbarsB = [.. LowerDrawbarsB];
        copy.PedalDrawbars = [.. PedalDrawbars];
        copy.VoxDrawbars = [.. VoxDrawbars];
        copy.FarfisaVoices = [.. FarfisaVoices];
        copy.PadAssignments = [.. PadAssignments.Select(assignment => assignment.Clone())];
        copy.MorphCorners = [.. MorphCorners.Select(corner => corner?.Clone())];
        copy.PadPhysics = (PadPhysics ?? new PadPhysicsSettings()).Clone();
        return copy;
    }

    /// <summary>Begrenzt alle Werte auf gültige Bereiche (nach dem Laden fremder Daten); liefert sich selbst.</summary>
    public TonewheelOrganParameters Normalize()
    {
        static double Clamp(double value, double minimum, double maximum, double fallback)
            => double.IsFinite(value) ? Math.Clamp(value, minimum, maximum) : fallback;

        static double[] Bars(double[]? values, int count)
        {
            double[] result = new double[count];
            for (int index = 0; index < count; index++)
            {
                result[index] = values is not null && index < values.Length ? Clamp(values[index], 0.0, 8.0, 0.0) : 0.0;
            }

            return result;
        }

        Name ??= string.Empty;
        Category ??= string.Empty;
        Drawbars = Bars(Drawbars, DrawbarCount);
        UpperDrawbarsB = Bars(UpperDrawbarsB, DrawbarCount);
        LowerDrawbars = Bars(LowerDrawbars, DrawbarCount);
        LowerDrawbarsB = Bars(LowerDrawbarsB, DrawbarCount);
        PedalDrawbars = Bars(PedalDrawbars, PedalDrawbarCount);
        VoxDrawbars = Bars(VoxDrawbars, VoxDrawbarCount);
        bool[] voices = new bool[FarfisaVoiceCount];
        for (int index = 0; index < FarfisaVoiceCount; index++)
        {
            voices[index] = FarfisaVoices is not null && index < FarfisaVoices.Length && FarfisaVoices[index];
        }

        FarfisaVoices = voices;
        FarfisaBrilliance = Clamp(FarfisaBrilliance, 0.0, 1.0, 0.5);
        FarfisaBooster = Clamp(FarfisaBooster, 0.0, 1.0, 0.0);
        VibratoDepth = Clamp(VibratoDepth, 0.0, 2.0, 1.0);
        PadX = Clamp(PadX, 0.0, 1.0, 0.0);
        PadY = Clamp(PadY, 0.0, 1.0, 0.0);
        PadZ = Clamp(PadZ, 0.0, 1.0, 0.0);
        PadSpringMilliseconds = Clamp(PadSpringMilliseconds, 20.0, 2_000.0, 150.0);
        PadNoteNumber = Math.Clamp(PadNoteNumber, 24, 96);
        PadPhysics = (PadPhysics ?? new PadPhysicsSettings()).Normalize();
        OrganPadAssignment[] assignments = [.. Enumerable.Range(0, PadAssignmentCount).Select(index => new OrganPadAssignment { Axis = (PadAxis)(index / 3) })];
        if (PadAssignments is not null)
        {
            for (int index = 0; index < PadAssignmentCount && index < PadAssignments.Length; index++)
            {
                if (PadAssignments[index] is { } stored)
                {
                    assignments[index].Target = Enum.IsDefined(stored.Target) ? stored.Target : OrganPadTarget.None;
                    assignments[index].Amount = Clamp(stored.Amount, -1.0, 1.0, 0.0);
                }
            }
        }

        PadAssignments = assignments;
        TonewheelOrganParameters?[] corners = new TonewheelOrganParameters?[4];
        for (int index = 0; index < 4 && MorphCorners is not null && index < MorphCorners.Length; index++)
        {
            if (MorphCorners[index] is { } corner)
            {
                // Ecken haben selbst keine Ecken (keine Verschachtelung).
                corner.MorphCorners = new TonewheelOrganParameters?[4];
                corner.PadMode = PadMode.Assign;
                corners[index] = corner.Normalize();
            }
        }

        MorphCorners = corners;
        SplitNote = Math.Clamp(SplitNote, 24, 108);
        PedalSplitNote = Math.Clamp(PedalSplitNote, 12, SplitNote);
        PercussionNormalLevel = Clamp(PercussionNormalLevel, 0.0, 1.5, 0.7);
        PercussionSoftLevel = Clamp(PercussionSoftLevel, 0.0, 1.5, 0.35);
        PercussionFastSeconds = Clamp(PercussionFastSeconds, 0.05, 2.0, 0.2);
        PercussionSlowSeconds = Clamp(PercussionSlowSeconds, 0.2, 6.0, 1.0);
        ScannerRateHz = Clamp(ScannerRateHz, 3.0, 12.0, 6.9);
        KeyClick = Clamp(KeyClick, 0.0, 1.0, 0.5);
        ContactSpread = Clamp(ContactSpread, 0.0, 1.0, 0.5);
        Leakage = Clamp(Leakage, 0.0, 1.0, 0.15);
        Crosstalk = Clamp(Crosstalk, 0.0, 1.0, 0.1);
        Age = Clamp(Age, 0.0, 1.0, 0.2);
        Expression = Clamp(Expression, 0.0, 1.0, 1.0);
        Drive = Clamp(Drive, 0.0, 1.0, 0.2);
        Volume = Clamp(Volume, 0.0, 1.5, 0.8);
        LeslieBalance = Clamp(LeslieBalance, -1.0, 1.0, 0.0);
        MicrophoneWidth = Clamp(MicrophoneWidth, 0.0, 1.0, 0.8);
        MicrophoneDistance = Clamp(MicrophoneDistance, 0.0, 1.0, 0.35);
        LeslieDrive = Clamp(LeslieDrive, 0.0, 1.0, 0.15);
        SpringReverb = Clamp(SpringReverb, 0.0, 1.0, 0.0);
        HornSlowRpm = Clamp(HornSlowRpm, 10.0, 200.0, 48.0);
        HornFastRpm = Clamp(HornFastRpm, 200.0, 600.0, 400.0);
        DrumSlowRpm = Clamp(DrumSlowRpm, 10.0, 200.0, 40.0);
        DrumFastRpm = Clamp(DrumFastRpm, 150.0, 500.0, 340.0);
        HornRampUpSeconds = Clamp(HornRampUpSeconds, 0.2, 8.0, 1.5);
        HornRampDownSeconds = Clamp(HornRampDownSeconds, 0.2, 10.0, 2.5);
        DrumRampUpSeconds = Clamp(DrumRampUpSeconds, 0.5, 15.0, 5.0);
        DrumRampDownSeconds = Clamp(DrumRampDownSeconds, 0.5, 20.0, 7.5);
        return this;
    }
}

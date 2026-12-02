using AF.Mixer.Dsp.Instruments.MonoSynth;

namespace AF.Mixer.Dsp.Instruments.Keys;

/// <summary>Instrumente (Modelle) der AF Keys.</summary>
public enum KeysModel
{
    /// <summary>Konzertflügel: voll, lange Ausklingzeit, gut gestimmt.</summary>
    ConcertGrand,

    /// <summary>Pop-Flügel: harte Hämmer, hell, kürzer.</summary>
    PopGrand,

    /// <summary>Historischer Flügel (um 1840): Lederhämmer, dünner Bass, silbriger Diskant.</summary>
    HistoricGrand,

    /// <summary>Klavier (Upright): kürzere Saiten, mehr Inharmonizität, Gehäuse dominanter.</summary>
    Upright,

    /// <summary>Saloon-Klavier: stark verstimmte Chorsaiten, honky.</summary>
    Saloon,

    /// <summary>Tine-E-Piano (Stimmgabel-Zinke, elektromagnetischer Tonabnehmer).</summary>
    Tine,

    /// <summary>Reed-E-Piano (Stahlzunge, elektrostatischer Tonabnehmer).</summary>
    Reed,

    /// <summary>Clavinet (Tangente schlägt die Saite gegen den Amboss, zwei Tonabnehmer).</summary>
    Clavinet,

    /// <summary>Cembalo (Kiel zupft die Saite; Register 8′ I, 8′ II, 4′, Laute).</summary>
    Harpsichord,
}

/// <summary>Familien der Modelle (Auswahl im Editor).</summary>
public enum KeysFamily
{
    /// <summary>Flügel.</summary>
    Grand,

    /// <summary>Klavier.</summary>
    Upright,

    /// <summary>E-Piano.</summary>
    ElectricPiano,

    /// <summary>Clavinet und Cembalo.</summary>
    PluckedKeys,
}

/// <summary>Wie die beiden Schichten auf der Tastatur liegen.</summary>
public enum KeysLayerMode
{
    /// <summary>Nur Schicht A.</summary>
    Solo,

    /// <summary>A und B übereinander.</summary>
    Layer,

    /// <summary>B links vom Splitpunkt, A ab dem Splitpunkt.</summary>
    Split,
}

/// <summary>Anschlagkurve.</summary>
public enum KeysVelocityCurve
{
    /// <summary>Leicht: schon sanftes Spiel klingt kräftig.</summary>
    Light,

    /// <summary>Normal.</summary>
    Normal,

    /// <summary>Schwer: volle Lautstärke nur mit kräftigem Anschlag.</summary>
    Heavy,

    /// <summary>Fest: jede Note mit derselben Stärke.</summary>
    Fixed,
}

/// <summary>Stimmungen (Temperaturen).</summary>
public enum KeysTemperament
{
    /// <summary>Gleichstufig.</summary>
    Equal,

    /// <summary>Werckmeister III.</summary>
    Werckmeister,

    /// <summary>Kirnberger III.</summary>
    Kirnberger,

    /// <summary>Vallotti.</summary>
    Vallotti,

    /// <summary>Mitteltönig (¼-Komma).</summary>
    Meantone,

    /// <summary>Pythagoreisch.</summary>
    Pythagorean,

    /// <summary>Rein (Dur).</summary>
    JustMajor,

    /// <summary>Rein (Moll).</summary>
    JustMinor,
}

/// <summary>Gemeinsamer Raum (Hall) beider Schichten.</summary>
public enum KeysRoomType
{
    /// <summary>Studio: kurz, dicht.</summary>
    Studio,

    /// <summary>Konzertsaal.</summary>
    Hall,

    /// <summary>Kirche: lang.</summary>
    Church,

    /// <summary>Platte: hell, glatt (E-Pianos).</summary>
    Plate,
}

/// <summary>Wellenform des Vari-Pan.</summary>
public enum KeysVariPanWave
{
    /// <summary>Sinus.</summary>
    Sine,

    /// <summary>Dreieck.</summary>
    Triangle,

    /// <summary>Rampe.</summary>
    Ramp,

    /// <summary>Rechteck (weich gerundet).</summary>
    Square,
}

/// <summary>Was das Vari-Pan bewegt.</summary>
public enum KeysVariPanMode
{
    /// <summary>Stereo-Panorama (Auto-Pan).</summary>
    Pan,

    /// <summary>Lautstärke (Tremolo).</summary>
    Tremolo,
}

/// <summary>Tonabnehmer des Clavinets.</summary>
public enum KeysClavPickup
{
    /// <summary>Oberer Tonabnehmer (Hals): warm, rund.</summary>
    Upper,

    /// <summary>Unterer Tonabnehmer (Steg): hell, dünn.</summary>
    Lower,

    /// <summary>Beide.</summary>
    Both,

    /// <summary>Beide gegenphasig: hohl, nasal (Funk).</summary>
    BothOutOfPhase,
}

/// <summary>Modulationseffekt einer Schicht.</summary>
public enum KeysModulationEffect
{
    /// <summary>Aus.</summary>
    Off,

    /// <summary>Phaser (vier Stufen).</summary>
    Phaser,

    /// <summary>Chorus (Eimerketten-Charakter).</summary>
    Chorus,
}

/// <summary>Ziele des Pads der AF Keys.</summary>
public enum KeysPadTarget
{
    /// <summary>Kein Ziel.</summary>
    None,

    /// <summary>Helligkeit beider Schichten.</summary>
    Brightness,

    /// <summary>Ausklingzeit.</summary>
    Decay,

    /// <summary>Deckel (Flügel).</summary>
    Lid,

    /// <summary>Saiten- und Dämpferresonanz.</summary>
    Resonance,

    /// <summary>Drive/Bark des Preamps.</summary>
    Drive,

    /// <summary>Envelope-Wah.</summary>
    Wah,

    /// <summary>Vari-Pan-Tiefe.</summary>
    VariPanDepth,

    /// <summary>Vari-Pan-Tempo.</summary>
    VariPanRate,

    /// <summary>Tiefe des Modulationseffekts.</summary>
    ModulationDepth,

    /// <summary>Delay-Anteil.</summary>
    DelayMix,

    /// <summary>Raum-Anteil.</summary>
    Room,

    /// <summary>Balance A/B.</summary>
    Balance,

    /// <summary>Lautstärke.</summary>
    Volume,
}

/// <summary>Ein Ziel einer Pad-Achse der AF Keys.</summary>
public sealed class KeysPadAssignment
{
    /// <summary>Achse.</summary>
    public PadAxis Axis { get; set; }

    /// <summary>Ziel.</summary>
    public KeysPadTarget Target { get; set; }

    /// <summary>Menge −1 … +1 bei voll ausgelenkter Achse.</summary>
    public double Amount { get; set; }

    /// <summary>Unabhängige Kopie.</summary>
    public KeysPadAssignment Clone() => (KeysPadAssignment)MemberwiseClone();
}

/// <summary>Eine Schicht der AF Keys: Modell, Klang, Technik, Preamp und Effekte.</summary>
public sealed class KeysLayerParameters
{
    /// <summary>Modell.</summary>
    public KeysModel Model { get; set; } = KeysModel.ConcertGrand;

    /// <summary>Oktavlage −2 … +2.</summary>
    public int Octave { get; set; }

    /// <summary>Pegel der Schicht 0 … 1.</summary>
    public double Level { get; set; } = 0.8;

    /// <summary>Helligkeit 0 … 1 (Hammerfilz, Tonabnehmer, Plektrum).</summary>
    public double Brightness { get; set; } = 0.5;

    /// <summary>Ausklingzeit als Faktor (0,3 … 3).</summary>
    public double DecayFactor { get; set; } = 1.0;

    /// <summary>Stereobreite 0 … 1 (Spielerperspektive: Bass links).</summary>
    public double StereoWidth { get; set; } = 0.6;

    // ---- Flügel und Klavier ----

    /// <summary>Deckel 0 (zu) … 1 (ganz offen).</summary>
    public double Lid { get; set; } = 1.0;

    /// <summary>Saitensteifigkeit als Faktor (0,3 … 3; 1 = Konzertflügel).</summary>
    public double Stiffness { get; set; } = 1.0;

    /// <summary>Verstimmung der Chorsaiten in Cent (0 … 12).</summary>
    public double UnisonDetuneCents { get; set; } = 0.8;

    /// <summary>Hammer- bzw. Anschlaggeräusch 0 … 1.</summary>
    public double HammerNoise { get; set; } = 0.4;

    /// <summary>Geräusch beim Loslassen (Dämpfer, Mechanik) 0 … 1.</summary>
    public double KeyOffNoise { get; set; } = 0.3;

    /// <summary>Pedalgeräusch 0 … 1.</summary>
    public double PedalNoise { get; set; } = 0.3;

    /// <summary>Saitenresonanz (gehaltene Tasten klingen mit) 0 … 1.</summary>
    public double StringResonance { get; set; } = 0.4;

    /// <summary>Dämpferresonanz (Haltepedal: alle Saiten frei) 0 … 1.</summary>
    public double DamperResonance { get; set; } = 0.5;

    /// <summary>Duplex-Skala bzw. Aliquot (ungedämpfter Diskant) 0 … 1.</summary>
    public double Duplex { get; set; } = 0.3;

    /// <summary>Gehäuse- und Resonanzbodenklang 0 … 1.</summary>
    public double Cabinet { get; set; } = 0.4;

    // ---- E-Piano-Preamp (auch Clavinet) ----

    /// <summary>Drive/Bark 0 … 1.</summary>
    public double Bark { get; set; } = 0.4;

    /// <summary>Glockiger Anschlag-Oberton 0 … 1.</summary>
    public double Bell { get; set; } = 0.4;

    /// <summary>Abstand Zinke/Zunge zum Tonabnehmer (Voicing) 0 … 1: 0 = mittig (rund), 1 = versetzt (bissig).</summary>
    public double Voicing { get; set; } = 0.4;

    /// <summary>Envelope-Wah 0 (aus) … 1.</summary>
    public double Wah { get; set; }

    /// <summary>Bass ±12 dB.</summary>
    public double EqBassDecibels { get; set; }

    /// <summary>Mitte ±12 dB.</summary>
    public double EqMidDecibels { get; set; }

    /// <summary>Mittenfrequenz 200 … 5000 Hz.</summary>
    public double EqMidHz { get; set; } = 800.0;

    /// <summary>Höhen ±12 dB.</summary>
    public double EqTrebleDecibels { get; set; }

    /// <summary>Vari-Pan-Tiefe 0 … 1.</summary>
    public double VariPanDepth { get; set; }

    /// <summary>Vari-Pan-Tempo 0,1 … 12 Hz.</summary>
    public double VariPanRateHz { get; set; } = 4.5;

    /// <summary>Vari-Pan im Songtempo.</summary>
    public bool IsVariPanSynced { get; set; }

    /// <summary>Vari-Pan-Periode in Schlägen (bei Songtempo): 0,25 … 4.</summary>
    public double VariPanBeats { get; set; } = 0.5;

    /// <summary>Wellenform des Vari-Pan.</summary>
    public KeysVariPanWave VariPanWave { get; set; }

    /// <summary>Panorama oder Tremolo.</summary>
    public KeysVariPanMode VariPanMode { get; set; }

    // ---- Clavinet ----

    /// <summary>Tonabnehmer.</summary>
    public KeysClavPickup ClavPickup { get; set; } = KeysClavPickup.Lower;

    /// <summary>Filterschalter „Brilliant“.</summary>
    public bool ClavBrilliant { get; set; }

    /// <summary>Filterschalter „Treble“.</summary>
    public bool ClavTreble { get; set; }

    /// <summary>Filterschalter „Medium“.</summary>
    public bool ClavMedium { get; set; }

    /// <summary>Filterschalter „Soft“.</summary>
    public bool ClavSoft { get; set; }

    /// <summary>Dämpfer-Schieber (Mute) 0 … 1.</summary>
    public double ClavMute { get; set; }

    // ---- Cembalo ----

    /// <summary>Register 8′ I (hinteres Manual).</summary>
    public bool Harpsichord8I { get; set; } = true;

    /// <summary>Register 8′ II (vorderes, näselnd).</summary>
    public bool Harpsichord8II { get; set; }

    /// <summary>Register 4′ (Oktave).</summary>
    public bool Harpsichord4 { get; set; }

    /// <summary>Lautenzug (Filz an der 8′-II-Saite).</summary>
    public bool HarpsichordLute { get; set; }

    // ---- Effekte der Schicht ----

    /// <summary>Kompressor an.</summary>
    public bool IsCompressorOn { get; set; }

    /// <summary>Kompression 0 … 1.</summary>
    public double CompressorAmount { get; set; } = 0.4;

    /// <summary>Modulationseffekt.</summary>
    public KeysModulationEffect ModulationEffect { get; set; }

    /// <summary>Tempo des Modulationseffekts 0,05 … 8 Hz.</summary>
    public double ModulationRateHz { get; set; } = 0.6;

    /// <summary>Tiefe 0 … 1.</summary>
    public double ModulationDepth { get; set; } = 0.5;

    /// <summary>Anteil 0 … 1.</summary>
    public double ModulationMix { get; set; } = 0.5;

    /// <summary>Delay an.</summary>
    public bool IsDelayOn { get; set; }

    /// <summary>Delay-Zeit 20 … 1500 ms.</summary>
    public double DelayMilliseconds { get; set; } = 380.0;

    /// <summary>Delay im Songtempo.</summary>
    public bool IsDelaySynced { get; set; } = true;

    /// <summary>Delay in Schlägen (bei Songtempo) 0,25 … 2.</summary>
    public double DelayBeats { get; set; } = 0.75;

    /// <summary>Rückkopplung 0 … 0,9.</summary>
    public double DelayFeedback { get; set; } = 0.3;

    /// <summary>Anteil 0 … 1.</summary>
    public double DelayMix { get; set; } = 0.2;

    /// <summary>Familie des Modells.</summary>
    public KeysFamily Family => FamilyOf(Model);

    /// <summary>Familie eines Modells.</summary>
    public static KeysFamily FamilyOf(KeysModel model) => model switch
    {
        KeysModel.ConcertGrand or KeysModel.PopGrand or KeysModel.HistoricGrand => KeysFamily.Grand,
        KeysModel.Upright or KeysModel.Saloon => KeysFamily.Upright,
        KeysModel.Tine or KeysModel.Reed => KeysFamily.ElectricPiano,
        _ => KeysFamily.PluckedKeys,
    };

    /// <summary>Akustisches Saiteninstrument mit Hammer (Flügel oder Klavier).</summary>
    public bool IsHammered => Family is KeysFamily.Grand or KeysFamily.Upright;

    /// <summary>Unabhängige Kopie.</summary>
    public KeysLayerParameters Clone() => (KeysLayerParameters)MemberwiseClone();

    /// <summary>Werte begrenzen (gelesene Dateien).</summary>
    public KeysLayerParameters Normalize()
    {
        static double Clamp(double value, double minimum, double maximum, double fallback)
            => double.IsFinite(value) ? Math.Clamp(value, minimum, maximum) : fallback;

        Model = Enum.IsDefined(Model) ? Model : KeysModel.ConcertGrand;
        Octave = Math.Clamp(Octave, -2, 2);
        Level = Clamp(Level, 0.0, 1.0, 0.8);
        Brightness = Clamp(Brightness, 0.0, 1.0, 0.5);
        DecayFactor = Clamp(DecayFactor, 0.3, 3.0, 1.0);
        StereoWidth = Clamp(StereoWidth, 0.0, 1.0, 0.6);
        Lid = Clamp(Lid, 0.0, 1.0, 1.0);
        Stiffness = Clamp(Stiffness, 0.3, 3.0, 1.0);
        UnisonDetuneCents = Clamp(UnisonDetuneCents, 0.0, 12.0, 0.8);
        HammerNoise = Clamp(HammerNoise, 0.0, 1.0, 0.4);
        KeyOffNoise = Clamp(KeyOffNoise, 0.0, 1.0, 0.3);
        PedalNoise = Clamp(PedalNoise, 0.0, 1.0, 0.3);
        StringResonance = Clamp(StringResonance, 0.0, 1.0, 0.4);
        DamperResonance = Clamp(DamperResonance, 0.0, 1.0, 0.5);
        Duplex = Clamp(Duplex, 0.0, 1.0, 0.3);
        Cabinet = Clamp(Cabinet, 0.0, 1.0, 0.4);
        Bark = Clamp(Bark, 0.0, 1.0, 0.4);
        Bell = Clamp(Bell, 0.0, 1.0, 0.4);
        Voicing = Clamp(Voicing, 0.0, 1.0, 0.4);
        Wah = Clamp(Wah, 0.0, 1.0, 0.0);
        EqBassDecibels = Clamp(EqBassDecibels, -12.0, 12.0, 0.0);
        EqMidDecibels = Clamp(EqMidDecibels, -12.0, 12.0, 0.0);
        EqMidHz = Clamp(EqMidHz, 200.0, 5_000.0, 800.0);
        EqTrebleDecibels = Clamp(EqTrebleDecibels, -12.0, 12.0, 0.0);
        VariPanDepth = Clamp(VariPanDepth, 0.0, 1.0, 0.0);
        VariPanRateHz = Clamp(VariPanRateHz, 0.1, 12.0, 4.5);
        VariPanBeats = Clamp(VariPanBeats, 0.25, 4.0, 0.5);
        VariPanWave = Enum.IsDefined(VariPanWave) ? VariPanWave : KeysVariPanWave.Sine;
        VariPanMode = Enum.IsDefined(VariPanMode) ? VariPanMode : KeysVariPanMode.Pan;
        ClavPickup = Enum.IsDefined(ClavPickup) ? ClavPickup : KeysClavPickup.Lower;
        ClavMute = Clamp(ClavMute, 0.0, 1.0, 0.0);
        CompressorAmount = Clamp(CompressorAmount, 0.0, 1.0, 0.4);
        ModulationEffect = Enum.IsDefined(ModulationEffect) ? ModulationEffect : KeysModulationEffect.Off;
        ModulationRateHz = Clamp(ModulationRateHz, 0.05, 8.0, 0.6);
        ModulationDepth = Clamp(ModulationDepth, 0.0, 1.0, 0.5);
        ModulationMix = Clamp(ModulationMix, 0.0, 1.0, 0.5);
        DelayMilliseconds = Clamp(DelayMilliseconds, 20.0, 1_500.0, 380.0);
        DelayBeats = Clamp(DelayBeats, 0.25, 2.0, 0.75);
        DelayFeedback = Clamp(DelayFeedback, 0.0, 0.9, 0.3);
        DelayMix = Clamp(DelayMix, 0.0, 1.0, 0.2);
        if (!Harpsichord8I && !Harpsichord8II && !Harpsichord4 && !HarpsichordLute)
        {
            Harpsichord8I = true;
        }

        return this;
    }

    /// <summary>Werkseinstellung eines Modells (Charakter des Instruments, neutrale Effekte).</summary>
    public static KeysLayerParameters ForModel(KeysModel model)
    {
        KeysLayerParameters layer = new() { Model = model };
        switch (model)
        {
            case KeysModel.ConcertGrand:
                layer.Brightness = 0.5;
                layer.Stiffness = 0.85;
                layer.UnisonDetuneCents = 0.7;
                layer.Cabinet = 0.35;
                break;
            case KeysModel.PopGrand:
                layer.Brightness = 0.78;
                layer.DecayFactor = 0.8;
                layer.Stiffness = 1.0;
                layer.UnisonDetuneCents = 1.0;
                layer.HammerNoise = 0.5;
                layer.Cabinet = 0.25;
                break;
            case KeysModel.HistoricGrand:
                layer.Brightness = 0.38;
                layer.DecayFactor = 0.7;
                layer.Stiffness = 0.7;
                layer.UnisonDetuneCents = 1.4;
                layer.HammerNoise = 0.55;
                layer.KeyOffNoise = 0.45;
                layer.Cabinet = 0.55;
                layer.Duplex = 0.0;
                layer.Lid = 0.8;
                break;
            case KeysModel.Upright:
                layer.Brightness = 0.5;
                layer.DecayFactor = 0.75;
                layer.Stiffness = 1.7;
                layer.UnisonDetuneCents = 1.2;
                layer.HammerNoise = 0.5;
                layer.KeyOffNoise = 0.45;
                layer.Cabinet = 0.7;
                layer.Duplex = 0.0;
                layer.Lid = 0.5;
                layer.StereoWidth = 0.45;
                break;
            case KeysModel.Saloon:
                layer.Brightness = 0.62;
                layer.DecayFactor = 0.6;
                layer.Stiffness = 2.2;
                layer.UnisonDetuneCents = 7.0;
                layer.HammerNoise = 0.65;
                layer.KeyOffNoise = 0.6;
                layer.Cabinet = 0.8;
                layer.Duplex = 0.0;
                layer.Lid = 0.4;
                layer.StereoWidth = 0.35;
                break;
            case KeysModel.Tine:
                layer.Brightness = 0.6;
                layer.Bark = 0.4;
                layer.Bell = 0.45;
                layer.Voicing = 0.35;
                layer.HammerNoise = 0.3;
                layer.KeyOffNoise = 0.25;
                layer.VariPanDepth = 0.25;
                layer.VariPanRateHz = 4.0;
                break;
            case KeysModel.Reed:
                layer.Brightness = 0.55;
                layer.Bark = 0.45;
                layer.Bell = 0.2;
                layer.Voicing = 0.5;
                layer.HammerNoise = 0.35;
                layer.KeyOffNoise = 0.3;
                layer.VariPanMode = KeysVariPanMode.Tremolo;
                layer.VariPanDepth = 0.3;
                layer.VariPanRateHz = 5.5;
                layer.StereoWidth = 0.2;
                break;
            case KeysModel.Clavinet:
                layer.Brightness = 0.65;
                layer.Bark = 0.25;
                layer.HammerNoise = 0.35;
                layer.KeyOffNoise = 0.5;
                layer.ClavPickup = KeysClavPickup.Both;
                layer.ClavTreble = true;
                layer.StereoWidth = 0.2;
                layer.Cabinet = 0.0;
                break;
            case KeysModel.Harpsichord:
                layer.Brightness = 0.6;
                layer.HammerNoise = 0.35;
                layer.KeyOffNoise = 0.5;
                layer.Cabinet = 0.5;
                layer.Lid = 1.0;
                layer.StereoWidth = 0.5;
                layer.Harpsichord8I = true;
                break;
        }

        return layer;
    }
}

/// <summary>
/// Klang der AF Keys: zwei Schichten (A und B) mit eigenem Modell und Effekten, Spielweise Einzeln/Layer/Split,
/// Anschlag, Stimmung (Kammerton, Temperatur, Spreizung, je Taste), gemeinsamer Raum, Pad und Morph.
/// </summary>
public sealed class KeysParameters : IPadSoundSettings
{
    /// <summary>Tasten des Klaviers: A0 (21) … C8 (108).</summary>
    public const int FirstKey = 21;

    /// <summary>Anzahl Tasten.</summary>
    public const int KeyCount = 88;

    /// <summary>Anzahl Pad-Ziele (3 je Achse).</summary>
    public const int PadAssignmentCount = 9;

    /// <summary>Name eines eigenen Klangs (leer bei Werks-Presets).</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Kategorie (Werksklänge).</summary>
    public string Category { get; set; } = string.Empty;

    /// <summary>Spielweise.</summary>
    public KeysLayerMode Mode { get; set; }

    /// <summary>Splitpunkt (erste Note von Schicht A).</summary>
    public int SplitNote { get; set; } = 60;

    /// <summary>Balance −1 (nur B) … +1 (nur A).</summary>
    public double Balance { get; set; }

    /// <summary>Schicht A.</summary>
    public KeysLayerParameters LayerA { get; set; } = KeysLayerParameters.ForModel(KeysModel.ConcertGrand);

    /// <summary>Schicht B.</summary>
    public KeysLayerParameters LayerB { get; set; } = KeysLayerParameters.ForModel(KeysModel.Tine);

    // ---- Anschlag ----

    /// <summary>Anschlagkurve.</summary>
    public KeysVelocityCurve VelocityCurve { get; set; } = KeysVelocityCurve.Normal;

    /// <summary>Feste Anschlagstärke 0,05 … 1.</summary>
    public double FixedVelocity { get; set; } = 0.75;

    /// <summary>Hammer-Response 0 … 1: leise Töne setzen etwas später ein (wie die Mechanik).</summary>
    public double HammerResponse { get; set; } = 0.3;

    /// <summary>Key-Off-Response 0 … 1: wie schnell die Dämpfer greifen.</summary>
    public double KeyOffResponse { get; set; } = 0.5;

    // ---- Stimmung ----

    /// <summary>Kammerton A4 in Hz (415 … 466).</summary>
    public double ConcertPitchHz { get; set; } = 440.0;

    /// <summary>Spreizung (Railsback-Kurve) 0 … 1.</summary>
    public double StretchTuning { get; set; } = 1.0;

    /// <summary>Temperatur.</summary>
    public KeysTemperament Temperament { get; set; }

    /// <summary>Grundton der Temperatur 0 (C) … 11 (H).</summary>
    public int TemperamentRoot { get; set; }

    /// <summary>Stimmung je Taste in Cent (88 Werte, A0 … C8).</summary>
    public double[] KeyTuningCents { get; set; } = new double[KeyCount];

    /// <summary>Lautstärke je Taste in dB (88 Werte).</summary>
    public double[] KeyVolumeDecibels { get; set; } = new double[KeyCount];

    // ---- Raum und Pegel ----

    /// <summary>Raumtyp.</summary>
    public KeysRoomType RoomType { get; set; } = KeysRoomType.Hall;

    /// <summary>Raumanteil 0 … 1.</summary>
    public double RoomAmount { get; set; } = 0.2;

    /// <summary>
    /// Hörposition 0 … 1: 0 = Mikrofone nah über den Saiten (voll, hell, wie gesampelte Flügel), 1 = Zuhörer im Saal
    /// (wärmer, Höhen und tiefster Bass gedämpft, mehr frühe Reflexionen). Wirkt auf Flügel und Klavier.
    /// </summary>
    public double Distance { get; set; } = 0.6;

    /// <summary>Lautstärke 0 … 1.</summary>
    public double Volume { get; set; } = 0.8;

    // ---- Pad ----

    /// <summary>Pad X 0 … 1.</summary>
    public double PadX { get; set; }

    /// <summary>Pad Y 0 … 1.</summary>
    public double PadY { get; set; }

    /// <summary>Pad Z (Mausrad) 0 … 1.</summary>
    public double PadZ { get; set; }

    /// <inheritdoc />
    public PadMode PadMode { get; set; } = PadMode.Assign;

    /// <summary>Ziele der Pad-Achsen.</summary>
    public KeysPadAssignment[] PadAssignments { get; set; } = CreateFactoryPadAssignments();

    /// <inheritdoc />
    public PadReleaseBehavior PadReleaseBehavior { get; set; } = PadReleaseBehavior.Hold;

    /// <inheritdoc />
    public double PadSpringMilliseconds { get; set; } = 150.0;

    /// <inheritdoc />
    public PadPlayMode PadPlayMode { get; set; }

    /// <inheritdoc />
    public PadScale PadScale { get; set; } = PadScale.Major;

    /// <inheritdoc />
    public int PadNoteNumber { get; set; } = 60;

    /// <inheritdoc />
    public PadPhysicsSettings PadPhysics { get; set; } = new();

    /// <summary>Vier Klänge in den Ecken des Morph-Modus (links unten, rechts unten, links oben, rechts oben).</summary>
    public KeysParameters?[] MorphCorners { get; set; } = new KeysParameters?[4];

    /// <summary>Werks-Pad-Ziele: X Helligkeit, Y Raum, Z Resonanz.</summary>
    public static KeysPadAssignment[] CreateFactoryPadAssignments()
    {
        KeysPadAssignment[] assignments = [.. Enumerable.Range(0, PadAssignmentCount).Select(index => new KeysPadAssignment { Axis = (PadAxis)(index / 3) })];
        assignments[0].Target = KeysPadTarget.Brightness;
        assignments[0].Amount = 0.6;
        assignments[3].Target = KeysPadTarget.Room;
        assignments[3].Amount = 0.6;
        assignments[6].Target = KeysPadTarget.Resonance;
        assignments[6].Amount = 0.8;
        return assignments;
    }

    /// <summary>Schicht 0 = A, 1 = B.</summary>
    public KeysLayerParameters Layer(int index) => index == 0 ? LayerA : LayerB;

    /// <summary>Unabhängige Kopie.</summary>
    public KeysParameters Clone()
    {
        KeysParameters copy = (KeysParameters)MemberwiseClone();
        copy.LayerA = LayerA.Clone();
        copy.LayerB = LayerB.Clone();
        copy.KeyTuningCents = [.. KeyTuningCents];
        copy.KeyVolumeDecibels = [.. KeyVolumeDecibels];
        copy.PadAssignments = [.. PadAssignments.Select(assignment => assignment.Clone())];
        copy.MorphCorners = [.. MorphCorners.Select(corner => corner?.Clone())];
        copy.PadPhysics = (PadPhysics ?? new PadPhysicsSettings()).Clone();
        return copy;
    }

    /// <summary>Werte begrenzen und fehlende Teile ergänzen (gelesene Dateien); liefert sich selbst.</summary>
    public KeysParameters Normalize()
    {
        static double Clamp(double value, double minimum, double maximum, double fallback)
            => double.IsFinite(value) ? Math.Clamp(value, minimum, maximum) : fallback;

        static double[] Keys(double[]? values, double minimum, double maximum)
        {
            double[] result = new double[KeyCount];
            for (int index = 0; index < KeyCount; index++)
            {
                result[index] = values is not null && index < values.Length ? Clamp(values[index], minimum, maximum, 0.0) : 0.0;
            }

            return result;
        }

        Name ??= string.Empty;
        Category ??= string.Empty;
        Mode = Enum.IsDefined(Mode) ? Mode : KeysLayerMode.Solo;
        SplitNote = Math.Clamp(SplitNote, 28, 100);
        Balance = Clamp(Balance, -1.0, 1.0, 0.0);
        LayerA = (LayerA ?? KeysLayerParameters.ForModel(KeysModel.ConcertGrand)).Normalize();
        LayerB = (LayerB ?? KeysLayerParameters.ForModel(KeysModel.Tine)).Normalize();
        VelocityCurve = Enum.IsDefined(VelocityCurve) ? VelocityCurve : KeysVelocityCurve.Normal;
        FixedVelocity = Clamp(FixedVelocity, 0.05, 1.0, 0.75);
        HammerResponse = Clamp(HammerResponse, 0.0, 1.0, 0.3);
        KeyOffResponse = Clamp(KeyOffResponse, 0.0, 1.0, 0.5);
        ConcertPitchHz = Clamp(ConcertPitchHz, 415.0, 466.0, 440.0);
        StretchTuning = Clamp(StretchTuning, 0.0, 1.0, 1.0);
        Temperament = Enum.IsDefined(Temperament) ? Temperament : KeysTemperament.Equal;
        TemperamentRoot = Math.Clamp(TemperamentRoot, 0, 11);
        KeyTuningCents = Keys(KeyTuningCents, -50.0, 50.0);
        KeyVolumeDecibels = Keys(KeyVolumeDecibels, -12.0, 6.0);
        RoomType = Enum.IsDefined(RoomType) ? RoomType : KeysRoomType.Hall;
        RoomAmount = Clamp(RoomAmount, 0.0, 1.0, 0.2);
        Distance = Clamp(Distance, 0.0, 1.0, 0.6);
        Volume = Clamp(Volume, 0.0, 1.5, 0.8);
        PadX = Clamp(PadX, 0.0, 1.0, 0.0);
        PadY = Clamp(PadY, 0.0, 1.0, 0.0);
        PadZ = Clamp(PadZ, 0.0, 1.0, 0.0);
        PadSpringMilliseconds = Clamp(PadSpringMilliseconds, 20.0, 2_000.0, 150.0);
        PadNoteNumber = Math.Clamp(PadNoteNumber, 24, 96);
        PadPhysics = (PadPhysics ?? new PadPhysicsSettings()).Normalize();
        KeysPadAssignment[] assignments = [.. Enumerable.Range(0, PadAssignmentCount).Select(index => new KeysPadAssignment { Axis = (PadAxis)(index / 3) })];
        if (PadAssignments is not null)
        {
            for (int index = 0; index < PadAssignmentCount && index < PadAssignments.Length; index++)
            {
                if (PadAssignments[index] is { } stored)
                {
                    assignments[index].Target = Enum.IsDefined(stored.Target) ? stored.Target : KeysPadTarget.None;
                    assignments[index].Amount = Clamp(stored.Amount, -1.0, 1.0, 0.0);
                }
            }
        }

        PadAssignments = assignments;
        KeysParameters?[] corners = new KeysParameters?[4];
        for (int index = 0; index < 4 && MorphCorners is not null && index < MorphCorners.Length; index++)
        {
            if (MorphCorners[index] is { } corner)
            {
                // Ecken haben selbst keine Ecken (keine Verschachtelung).
                corner.MorphCorners = new KeysParameters?[4];
                corner.PadMode = PadMode.Assign;
                corners[index] = corner.Normalize();
            }
        }

        MorphCorners = corners;
        return this;
    }
}

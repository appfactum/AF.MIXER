namespace AF.Mixer.Dsp.Instruments.Keys;

/// <summary>Die Werksklänge der AF Keys in fünf Kategorien.</summary>
public static partial class AfKeysPresets
{
    // ── Flügel ──────────────────────────────────────────────────────────────

    /// <summary>Intimer Kammerflügel, Deckel halb offen.</summary>
    public static InstrumentPreset<KeysParameters> ChamberGrand { get; } = Preset("keys.chamber-grand", "Chamber Grand", "Kammerflügel", KeysPresetCategories.Grand, s =>
    {
        s.LayerA = KeysLayerParameters.ForModel(KeysModel.ConcertGrand);
        s.LayerA.Lid = 0.5;
        s.LayerA.Brightness = 0.42;
        s.LayerA.StereoWidth = 0.6;
        s.RoomType = KeysRoomType.Studio;
        s.RoomAmount = 0.35;
        s.Distance = 0.6;
    });

    /// <summary>Großer Saal, weit offener Deckel.</summary>
    public static InstrumentPreset<KeysParameters> HallGrand { get; } = Preset("keys.hall-grand", "Concert Hall Grand", "Flügel im Konzertsaal", KeysPresetCategories.Grand, s =>
    {
        s.LayerA = KeysLayerParameters.ForModel(KeysModel.ConcertGrand);
        s.LayerA.Lid = 1.0;
        s.LayerA.DamperResonance = 0.7;
        s.RoomType = KeysRoomType.Hall;
        s.RoomAmount = 0.85;
        s.LayerA.Brightness = 0.6;
        s.Distance = 1.0;
    });

    /// <summary>Dunkler, weicher Flügel für Balladen.</summary>
    public static InstrumentPreset<KeysParameters> BalladGrand { get; } = Preset("keys.ballad-grand", "Ballad Grand", "Balladen-Flügel", KeysPresetCategories.Grand, s =>
    {
        s.LayerA = KeysLayerParameters.ForModel(KeysModel.ConcertGrand);
        s.LayerA.Brightness = 0.3;
        s.LayerA.Lid = 0.6;
        s.LayerA.HammerNoise = 0.25;
        s.LayerA.DecayFactor = 1.3;
        s.VelocityCurve = KeysVelocityCurve.Light;
        s.RoomType = KeysRoomType.Hall;
        s.RoomAmount = 0.5;
        s.Distance = 0.8;
    });

    /// <summary>Komprimierter, nah abgenommener Rock-Flügel.</summary>
    public static InstrumentPreset<KeysParameters> RockGrand { get; } = Preset("keys.rock-grand", "Rock Grand", "Rock-Flügel", KeysPresetCategories.Grand, s =>
    {
        s.LayerA = KeysLayerParameters.ForModel(KeysModel.PopGrand);
        s.LayerA.Brightness = 0.75;
        s.LayerA.IsCompressorOn = true;
        s.LayerA.CompressorAmount = 0.35;
        s.LayerA.EqTrebleDecibels = 3.0;
        s.LayerA.EqBassDecibels = 2.0;
        s.RoomType = KeysRoomType.Studio;
        s.RoomAmount = 0.1;
        s.Distance = 0.1;
    });

    /// <summary>Historischer Hammerflügel in ungleichstufiger Stimmung.</summary>
    public static InstrumentPreset<KeysParameters> HistoricGrand { get; } = Preset("keys.historic-grand", "Historic Fortepiano", "Historischer Hammerflügel", KeysPresetCategories.Grand, s =>
    {
        s.LayerA = KeysLayerParameters.ForModel(KeysModel.HistoricGrand);
        s.Temperament = KeysTemperament.Vallotti;
        s.ConcertPitchHz = 430.0;
        s.RoomType = KeysRoomType.Church;
        s.RoomAmount = 0.25;
        s.Distance = 0.7;
    });

    // ── Klavier ─────────────────────────────────────────────────────────────

    /// <summary>Modernes Studio-Klavier.</summary>
    public static InstrumentPreset<KeysParameters> StudioUpright { get; } = Preset("keys.studio-upright", "Studio Upright", "Studio-Klavier", KeysPresetCategories.Upright, s =>
    {
        s.LayerA = KeysLayerParameters.ForModel(KeysModel.Upright);
        s.RoomType = KeysRoomType.Studio;
        s.RoomAmount = 0.15;
        s.Distance = 0.4;
    });

    /// <summary>Gedämpftes Klavier mit Filz (Moderator) für leise Songs.</summary>
    public static InstrumentPreset<KeysParameters> FeltUpright { get; } = Preset("keys.felt-upright", "Felt Piano", "Filz-Klavier", KeysPresetCategories.Upright, s =>
    {
        s.LayerA = KeysLayerParameters.ForModel(KeysModel.Upright);
        s.LayerA.Brightness = 0.12;
        s.LayerA.DecayFactor = 0.6;
        s.LayerA.HammerNoise = 0.6;
        s.LayerA.KeyOffNoise = 0.7;
        s.LayerA.PedalNoise = 0.6;
        s.LayerA.StereoWidth = 0.5;
        s.VelocityCurve = KeysVelocityCurve.Light;
        s.RoomType = KeysRoomType.Studio;
        s.RoomAmount = 0.22;
        s.Distance = 0.2;
    });

    /// <summary>Verstimmtes Honky-Tonk-Klavier.</summary>
    public static InstrumentPreset<KeysParameters> HonkyTonk { get; } = Preset("keys.honky-tonk", "Honky-Tonk", "Honky-Tonk-Klavier", KeysPresetCategories.Upright, s =>
    {
        s.LayerA = KeysLayerParameters.ForModel(KeysModel.Saloon);
        s.LayerA.UnisonDetuneCents = 12.0;
        s.LayerA.Brightness = 0.75;
        s.RoomType = KeysRoomType.Studio;
        s.RoomAmount = 0.12;
        s.Distance = 0.4;
    });

    // ── E-Pianos ────────────────────────────────────────────────────────────

    /// <summary>Tine-Piano mit Stereo-Tremolo im Songtempo (Suitcase).</summary>
    public static InstrumentPreset<KeysParameters> SuitcaseTine { get; } = Preset("keys.suitcase-tine", "Suitcase Stereo", "Suitcase-Stereo", KeysPresetCategories.Electric, s =>
    {
        s.LayerA = KeysLayerParameters.ForModel(KeysModel.Tine);
        s.LayerA.Bark = 0.4;
        s.LayerA.VariPanDepth = 0.8;
        s.LayerA.IsVariPanSynced = true;
        s.LayerA.VariPanBeats = 0.25;
        s.LayerA.EqBassDecibels = 3.0;
        s.RoomType = KeysRoomType.Plate;
        s.RoomAmount = 0.15;
        s.StretchTuning = 0.0;
    });

    /// <summary>Tine-Piano durch den Phaser (70er Soul).</summary>
    public static InstrumentPreset<KeysParameters> PhaserTine { get; } = Preset("keys.phaser-tine", "Phased Tine", "Tine mit Phaser", KeysPresetCategories.Electric, s =>
    {
        s.LayerA = KeysLayerParameters.ForModel(KeysModel.Tine);
        s.LayerA.Bark = 0.35;
        s.LayerA.VariPanDepth = 0.0;
        s.LayerA.ModulationEffect = KeysModulationEffect.Phaser;
        s.LayerA.ModulationRateHz = 0.4;
        s.LayerA.ModulationDepth = 0.7;
        s.LayerA.ModulationMix = 0.5;
        s.RoomType = KeysRoomType.Plate;
        s.RoomAmount = 0.18;
        s.StretchTuning = 0.0;
    });

    /// <summary>Glasklares 80er-E-Piano mit Chorus und Echo.</summary>
    public static InstrumentPreset<KeysParameters> ChorusTine { get; } = Preset("keys.chorus-tine", "Glassy Chorus EP", "Gläsernes Chorus-Piano", KeysPresetCategories.Electric, s =>
    {
        s.LayerA = KeysLayerParameters.ForModel(KeysModel.Tine);
        s.LayerA.Bark = 0.2;
        s.LayerA.Bell = 0.8;
        s.LayerA.Voicing = 0.3;
        s.LayerA.Brightness = 0.7;
        s.LayerA.VariPanDepth = 0.0;
        s.LayerA.ModulationEffect = KeysModulationEffect.Chorus;
        s.LayerA.ModulationDepth = 0.6;
        s.LayerA.ModulationMix = 0.5;
        s.LayerA.IsDelayOn = true;
        s.LayerA.IsDelaySynced = true;
        s.LayerA.DelayBeats = 0.75;
        s.LayerA.DelayFeedback = 0.3;
        s.LayerA.DelayMix = 0.2;
        s.RoomType = KeysRoomType.Hall;
        s.RoomAmount = 0.2;
        s.StretchTuning = 0.0;
    });

    /// <summary>Tine-Piano mit Envelope-Wah (Funk).</summary>
    public static InstrumentPreset<KeysParameters> WahTine { get; } = Preset("keys.wah-tine", "Funky Wah EP", "Funk-Wah-Piano", KeysPresetCategories.Electric, s =>
    {
        s.LayerA = KeysLayerParameters.ForModel(KeysModel.Tine);
        s.LayerA.Bark = 0.55;
        s.LayerA.Wah = 0.5;
        s.LayerA.VariPanDepth = 0.0;
        s.RoomType = KeysRoomType.Studio;
        s.RoomAmount = 0.1;
        s.StretchTuning = 0.0;
    });

    /// <summary>Verzerrtes Zungen-Piano durch den Verstärker.</summary>
    public static InstrumentPreset<KeysParameters> DirtyReed { get; } = Preset("keys.dirty-reed", "Dirty Reed", "Schmutziges Zungen-Piano", KeysPresetCategories.Electric, s =>
    {
        s.LayerA = KeysLayerParameters.ForModel(KeysModel.Reed);
        s.LayerA.Bark = 0.95;
        s.LayerA.Voicing = 0.7;
        s.LayerA.EqMidDecibels = 3.0;
        s.LayerA.EqMidHz = 900.0;
        s.LayerA.VariPanDepth = 0.45;
        s.LayerA.VariPanMode = KeysVariPanMode.Tremolo;
        s.LayerA.VariPanRateHz = 5.0;
        s.RoomType = KeysRoomType.Studio;
        s.RoomAmount = 0.1;
        s.StretchTuning = 0.0;
    });

    // ── Clavinet & Cembalo ──────────────────────────────────────────────────

    /// <summary>Klassisches Funk-Clavinet.</summary>
    public static InstrumentPreset<KeysParameters> FunkClav { get; } = Preset("keys.funk-clav", "Funk Clavinet", "Funk-Clavinet", KeysPresetCategories.Plucked, s =>
    {
        s.LayerA = KeysLayerParameters.ForModel(KeysModel.Clavinet);
        s.LayerA.ClavPickup = KeysClavPickup.Both;
        s.LayerA.ClavTreble = true;
        s.LayerA.Brightness = 0.7;
        s.LayerA.IsCompressorOn = true;
        s.LayerA.CompressorAmount = 0.35;
        s.RoomType = KeysRoomType.Studio;
        s.RoomAmount = 0.08;
        s.StretchTuning = 0.0;
    });

    /// <summary>Clavinet mit Wah.</summary>
    public static InstrumentPreset<KeysParameters> WahClav { get; } = Preset("keys.wah-clav", "Wah Clavinet", "Wah-Clavinet", KeysPresetCategories.Plucked, s =>
    {
        s.LayerA = KeysLayerParameters.ForModel(KeysModel.Clavinet);
        s.LayerA.ClavPickup = KeysClavPickup.Upper;
        s.LayerA.ClavBrilliant = true;
        s.LayerA.Wah = 0.55;
        s.LayerA.Bark = 0.3;
        s.RoomType = KeysRoomType.Studio;
        s.RoomAmount = 0.08;
        s.StretchTuning = 0.0;
    });

    /// <summary>Gedämpftes, dünnes Clavinet (gegenphasige Tonabnehmer, Dämpfer).</summary>
    public static InstrumentPreset<KeysParameters> MutedClav { get; } = Preset("keys.muted-clav", "Muted Clavinet", "Gedämpftes Clavinet", KeysPresetCategories.Plucked, s =>
    {
        s.LayerA = KeysLayerParameters.ForModel(KeysModel.Clavinet);
        s.LayerA.ClavPickup = KeysClavPickup.BothOutOfPhase;
        s.LayerA.ClavMedium = true;
        s.LayerA.ClavMute = 0.7;
        s.LayerA.ModulationEffect = KeysModulationEffect.Phaser;
        s.LayerA.ModulationDepth = 0.5;
        s.LayerA.ModulationMix = 0.4;
        s.RoomType = KeysRoomType.Studio;
        s.RoomAmount = 0.1;
        s.StretchTuning = 0.0;
    });

    /// <summary>Barockes Cembalo, zwei 8'-Register, Kirchenraum.</summary>
    public static InstrumentPreset<KeysParameters> BaroqueHarpsichord { get; } = Preset("keys.baroque-harpsichord", "Baroque Harpsichord", "Barock-Cembalo", KeysPresetCategories.Plucked, s =>
    {
        s.LayerA = KeysLayerParameters.ForModel(KeysModel.Harpsichord);
        s.LayerA.Harpsichord8I = true;
        s.LayerA.Harpsichord8II = true;
        s.Temperament = KeysTemperament.Werckmeister;
        s.ConcertPitchHz = 415.0;
        s.StretchTuning = 0.0;
        s.RoomType = KeysRoomType.Church;
        s.RoomAmount = 0.25;
    });

    /// <summary>Volles Cembalo (8' + 8' + 4').</summary>
    public static InstrumentPreset<KeysParameters> FullHarpsichord { get; } = Preset("keys.full-harpsichord", "Full Harpsichord", "Volles Cembalo", KeysPresetCategories.Plucked, s =>
    {
        s.LayerA = KeysLayerParameters.ForModel(KeysModel.Harpsichord);
        s.LayerA.Harpsichord8I = true;
        s.LayerA.Harpsichord8II = true;
        s.LayerA.Harpsichord4 = true;
        s.StretchTuning = 0.0;
        s.RoomType = KeysRoomType.Hall;
        s.RoomAmount = 0.2;
    });

    /// <summary>Lautenzug: gedämpftes, zupfendes Cembalo.</summary>
    public static InstrumentPreset<KeysParameters> LuteHarpsichord { get; } = Preset("keys.lute-harpsichord", "Lute Stop", "Lautenzug", KeysPresetCategories.Plucked, s =>
    {
        s.LayerA = KeysLayerParameters.ForModel(KeysModel.Harpsichord);
        s.LayerA.Harpsichord8I = true;
        s.LayerA.Harpsichord8II = false;
        s.LayerA.HarpsichordLute = true;
        s.Temperament = KeysTemperament.Meantone;
        s.StretchTuning = 0.0;
        s.RoomType = KeysRoomType.Studio;
        s.RoomAmount = 0.2;
    });

    // ── Layer & Split ───────────────────────────────────────────────────────

    /// <summary>Flügel mit leise darunter liegendem Tine-Piano (90er-Ballade).</summary>
    public static InstrumentPreset<KeysParameters> GrandAndTine { get; } = Preset("keys.grand-tine-layer", "Grand + EP Layer", "Flügel + E-Piano", KeysPresetCategories.Combinations, s =>
    {
        s.Mode = KeysLayerMode.Layer;
        s.Balance = 0.35;
        s.LayerA = KeysLayerParameters.ForModel(KeysModel.ConcertGrand);
        s.LayerB = KeysLayerParameters.ForModel(KeysModel.Tine);
        s.LayerB.Bell = 0.7;
        s.LayerB.Bark = 0.15;
        s.LayerB.VariPanDepth = 0.0;
        s.LayerB.ModulationEffect = KeysModulationEffect.Chorus;
        s.LayerB.ModulationMix = 0.4;
        s.RoomType = KeysRoomType.Hall;
        s.RoomAmount = 0.28;
        s.Distance = 0.8;
    });

    /// <summary>Klavier und Cembalo übereinander.</summary>
    public static InstrumentPreset<KeysParameters> PianoAndHarpsichord { get; } = Preset("keys.piano-harpsichord-layer", "Piano + Harpsichord", "Klavier + Cembalo", KeysPresetCategories.Combinations, s =>
    {
        s.Mode = KeysLayerMode.Layer;
        s.Balance = 0.4;
        s.LayerA = KeysLayerParameters.ForModel(KeysModel.PopGrand);
        s.LayerB = KeysLayerParameters.ForModel(KeysModel.Harpsichord);
        s.LayerB.Harpsichord8II = false;
        s.RoomType = KeysRoomType.Studio;
        s.RoomAmount = 0.18;
        s.Distance = 0.5;
    });

    /// <summary>Zwei Tine-Pianos (eins bissig, eins glockig), breit verteilt.</summary>
    public static InstrumentPreset<KeysParameters> DualTine { get; } = Preset("keys.dual-tine-layer", "Dual EP", "Doppel-E-Piano", KeysPresetCategories.Combinations, s =>
    {
        s.Mode = KeysLayerMode.Layer;
        s.Balance = 0.5;
        s.StretchTuning = 0.0;
        s.LayerA = KeysLayerParameters.ForModel(KeysModel.Tine);
        s.LayerA.Bark = 0.6;
        s.LayerA.VariPanDepth = 0.5;
        s.LayerA.VariPanRateHz = 3.5;
        s.LayerB = KeysLayerParameters.ForModel(KeysModel.Reed);
        s.LayerB.Bark = 0.3;
        s.LayerB.VariPanDepth = 0.5;
        s.LayerB.VariPanRateHz = 4.4;
        s.RoomType = KeysRoomType.Plate;
        s.RoomAmount = 0.15;
    });

    /// <summary>Split: Tine-Piano links (Begleitung), Flügel rechts (Melodie).</summary>
    public static InstrumentPreset<KeysParameters> TineSplitGrand { get; } = Preset("keys.tine-grand-split", "EP | Grand Split", "E-Piano | Flügel (Split)", KeysPresetCategories.Combinations, s =>
    {
        s.Mode = KeysLayerMode.Split;
        s.SplitNote = 60;
        s.LayerA = KeysLayerParameters.ForModel(KeysModel.ConcertGrand);
        s.LayerB = KeysLayerParameters.ForModel(KeysModel.Tine);
        s.LayerB.VariPanDepth = 0.35;
        s.RoomType = KeysRoomType.Hall;
        s.RoomAmount = 0.2;
        s.Distance = 0.6;
    });

    /// <summary>Split: Clavinet links, Zungen-Piano rechts (Funk-Band).</summary>
    public static InstrumentPreset<KeysParameters> ClavSplitReed { get; } = Preset("keys.clav-reed-split", "Clav | Reed Split", "Clavinet | Zungen-Piano (Split)", KeysPresetCategories.Combinations, s =>
    {
        s.Mode = KeysLayerMode.Split;
        s.SplitNote = 55;
        s.StretchTuning = 0.0;
        s.LayerA = KeysLayerParameters.ForModel(KeysModel.Reed);
        s.LayerA.Bark = 0.6;
        s.LayerB = KeysLayerParameters.ForModel(KeysModel.Clavinet);
        s.LayerB.Octave = 1;
        s.RoomType = KeysRoomType.Studio;
        s.RoomAmount = 0.1;
    });

    private static List<InstrumentPreset<KeysParameters>> BuildAll()
    {
        List<InstrumentPreset<KeysParameters>> presets =
        [
            ConcertGrand, ChamberGrand, HallGrand, BalladGrand, BrightPop, RockGrand, HistoricGrand,
            StudioUpright, UprightSaloon, FeltUpright, HonkyTonk,
            ClassicTine, MellowTine, BarkingTine, SuitcaseTine, PhaserTine, ChorusTine, WahTine, ReedPiano, DirtyReed,
            FunkClav, WahClav, MutedClav, BaroqueHarpsichord, FullHarpsichord, LuteHarpsichord,
            GrandAndTine, PianoAndHarpsichord, DualTine, TineSplitGrand, ClavSplitReed,
        ];
        return presets;
    }
}

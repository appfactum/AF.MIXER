using AF.Mixer.Dsp.Effects;
using AF.Mixer.Dsp.Instruments.Keys;
using AF.Mixer.Dsp.Instruments.MonoSynth;
using AF.Mixer.Engine.Playback;

namespace AF.Mixer.ViewModels.Instruments;

/// <summary>
/// Kästen der acht Module der AF Keys und der Leiste. Was das Modell der gewählten Schicht nicht hat (Resonanz bei
/// E-Piano und Clavinet, Preamp und EQ bei Flügel, Klavier und Cembalo, Vari-Pan außer beim E-Piano) oder gerade nicht
/// wirkt (Delay aus, Effekt aus, Split nur im Split …), bleibt gesperrt an seinem Platz und nennt Grund und Lösung.
/// </summary>
public sealed partial class KeysEditorViewModel
{
    /// <summary>Instrument der Schicht: Helligkeit (= Hammerhärte), Ausklang, Breite, Pegel, Oktave.</summary>
    internal MonoSectionViewModel InstrumentSection { get; private set; } = null!;

    /// <summary>
    /// Mechanik, dem Modell folgend: Flügel und Klavier Deckel, Steifigkeit, Unisono; E-Piano Bell, Voicing; Clavinet
    /// Tonabnehmer und Dämpfer (die vier Filter-Wippen im Bild); Cembalo die vier Register (im Bild).
    /// </summary>
    internal MonoSectionViewModel MechanicsSection { get; private set; } = null!;

    /// <summary>Resonanz (Flügel, Klavier, Cembalo).</summary>
    internal MonoSectionViewModel ResonanceSection { get; private set; } = null!;

    /// <summary>Geräusche.</summary>
    internal MonoSectionViewModel NoiseSection { get; private set; } = null!;

    /// <summary>Preamp und EQ (E-Piano, Clavinet).</summary>
    internal MonoSectionViewModel PreampSection { get; private set; } = null!;

    /// <summary>Vari-Pan (E-Piano).</summary>
    internal MonoSectionViewModel VariPanSection { get; private set; } = null!;

    /// <summary>Effekte der Schicht: Kompressor, Modulation, Delay.</summary>
    internal MonoSectionViewModel EffectsSection { get; private set; } = null!;

    /// <summary>Raum und Lautstärke (beide Schichten).</summary>
    internal MonoSectionViewModel RoomSection { get; private set; } = null!;

    /// <summary>Schichten: Modus, Split-Punkt, Balance (Reiter Tastatur).</summary>
    internal MonoSectionViewModel LayersSection { get; private set; } = null!;

    /// <summary>Anschlag (Reiter Anschlag).</summary>
    internal MonoSectionViewModel TouchSection { get; private set; } = null!;

    /// <summary>Stimmung (Reiter Stimmung).</summary>
    internal MonoSectionViewModel TuningSection { get; private set; } = null!;

    /// <summary>Feste Gruppen der Effekte (Experte): Kompressor · Modulation · Delay.</summary>
    internal IReadOnlyList<(string TitleKey, IReadOnlyList<MonoControlViewModel> Controls)> EffectGroups { get; private set; } = [];

    /// <summary>Alle Kästen (zum Auffrischen).</summary>
    internal IReadOnlyList<MonoSectionViewModel> AllSections { get; private set; } = [];

    /// <summary>Bedingung mit Grund und Lösung an ein Bedienelement hängen (gesperrt, solange sie nicht erfüllt ist).</summary>
    internal static TControl When<TControl>(TControl control, Func<KeysParameters, bool> isMet, string reasonKey, string? fixKey = null, Action<KeysParameters>? fix = null)
        where TControl : MonoControlViewModel
        => control.Requires(sound => isMet((KeysParameters)sound), reasonKey, fixKey, fix is null ? null : sound => fix((KeysParameters)sound));

    /// <summary>Setzt ein Modell in eine Schicht: Charakter des Modells, Oktave, Pegel und Effekte der Schicht bleiben.</summary>
    internal static void ApplyModel(KeysParameters sound, int index, KeysModel model)
    {
        KeysLayerParameters old = sound.Layer(index);
        KeysLayerParameters fresh = KeysLayerParameters.ForModel(model);
        fresh.Octave = old.Octave;
        fresh.Level = old.Level;
        fresh.IsCompressorOn = old.IsCompressorOn;
        fresh.CompressorAmount = old.CompressorAmount;
        fresh.ModulationEffect = old.ModulationEffect;
        fresh.ModulationRateHz = old.ModulationRateHz;
        fresh.ModulationDepth = old.ModulationDepth;
        fresh.ModulationMix = old.ModulationMix;
        fresh.IsDelayOn = old.IsDelayOn;
        fresh.DelayMilliseconds = old.DelayMilliseconds;
        fresh.IsDelaySynced = old.IsDelaySynced;
        fresh.DelayBeats = old.DelayBeats;
        fresh.DelayFeedback = old.DelayFeedback;
        fresh.DelayMix = old.DelayMix;
        if (index == 0)
        {
            sound.LayerA = fresh;

            // E-Pianos, Clavinet und Cembalo sind gleichstufig gestimmt; Flügel und Klavier gespreizt.
            sound.StretchTuning = fresh.IsHammered ? 1.0 : 0.0;
        }
        else
        {
            sound.LayerB = fresh;
        }
    }

    // Bedingung an die gewählte Schicht.
    private TControl WhenLayer<TControl>(TControl control, Func<KeysLayerParameters, bool> isMet, string reasonKey, string? fixKey = null, Action<KeysParameters>? fix = null)
        where TControl : MonoControlViewModel
        => When(control, sound => isMet(sound.Layer(SelectedLayer)), reasonKey, fixKey, fix);

    private MonoSectionViewModel SectionWhenLayer(MonoSectionViewModel section, Func<KeysLayerParameters, bool> isMet, string reasonKey, string fixKey, KeysModel model)
        => section.Requires(sound => isMet(((KeysParameters)sound).Layer(SelectedLayer)), reasonKey, fixKey, sound => ApplyModel((KeysParameters)sound, SelectedLayer, model));

    // Lösung „Modell: …“ für die gewählte Schicht.
    private Action<KeysParameters> ModelFix(KeysModel model) => sound => ApplyModel(sound, SelectedLayer, model);

    private static bool Hammered(KeysLayerParameters layer) => layer.IsHammered;

    private static bool Electric(KeysLayerParameters layer) => layer.Family == KeysFamily.ElectricPiano;

    private static bool HasPreamp(KeysLayerParameters layer) => layer.Family == KeysFamily.ElectricPiano || layer.Model == KeysModel.Clavinet;

    private static bool HasBody(KeysLayerParameters layer) => layer.IsHammered || layer.Model == KeysModel.Harpsichord;

    private static bool AnyHammered(KeysParameters sound) => sound.LayerA.IsHammered || (sound.Mode != KeysLayerMode.Solo && sound.LayerB.IsHammered);

    private void BuildSections()
    {
        InstrumentSection = new MonoSectionViewModel(this, "Keys_Instrument",
        [
            Knob("Keys_Brightness", layer => layer.Brightness, (layer, value) => layer.Brightness = value, new MonoKnobScale(0.0, 1.0), Percent, target: KeysPadTarget.Brightness),
            Knob("Keys_Decay", layer => layer.DecayFactor, (layer, value) => layer.DecayFactor = value, new MonoKnobScale(0.3, 3.0, true), Factor, target: KeysPadTarget.Decay),
            Knob("Keys_Width", layer => layer.StereoWidth, (layer, value) => layer.StereoWidth = value, new MonoKnobScale(0.0, 1.0), Percent),
            Knob("Keys_LayerLevel", layer => layer.Level, (layer, value) => layer.Level = value, new MonoKnobScale(0.0, 1.0), Percent),
            Knob("Keys_Octave", layer => layer.Octave, (layer, value) => layer.Octave = (int)Math.Round(value), new MonoKnobScale(-2.0, 2.0, Step: 1.0), Octaves),
        ]);

        T Belongs<T>(T control, Func<KeysLayerParameters, bool> belongs)
            where T : MonoControlViewModel
            => control.OnlyFor(sound => belongs(((KeysParameters)sound).Layer(SelectedLayer)));
        static bool Clavinet(KeysLayerParameters layer) => layer.Model == KeysModel.Clavinet;
        MechanicsSection = new MonoSectionViewModel(this, "Keys_Mechanics",
        [
            Belongs(Knob("Keys_Lid", layer => layer.Lid, (layer, value) => layer.Lid = value, new MonoKnobScale(0.0, 1.0), Percent, target: KeysPadTarget.Lid), Hammered),
            Belongs(Knob("Keys_Stiffness", layer => layer.Stiffness, (layer, value) => layer.Stiffness = value, new MonoKnobScale(0.3, 3.0, true), Factor), Hammered),
            Belongs(Knob("Keys_Unison", layer => layer.UnisonDetuneCents, (layer, value) => layer.UnisonDetuneCents = value, new MonoKnobScale(0.0, 12.0, Step: 0.1), Cents),
                Hammered),
            Belongs(Knob("Keys_Bell", layer => layer.Bell, (layer, value) => layer.Bell = value, new MonoKnobScale(0.0, 1.0), Percent), Electric),
            Belongs(Knob("Keys_Voicing", layer => layer.Voicing, (layer, value) => layer.Voicing = value, new MonoKnobScale(0.0, 1.0), Percent), Electric),
            Belongs(Choice("Keys_ClavPickup", layer => layer.ClavPickup, (layer, value) => layer.ClavPickup = value), Clavinet),
            Belongs(Knob("Keys_ClavMute", layer => layer.ClavMute, (layer, value) => layer.ClavMute = value, new MonoKnobScale(0.0, 1.0), Percent), Clavinet),
        ]);

        ResonanceSection = SectionWhenLayer(new MonoSectionViewModel(this, "Keys_Resonances",
        [
            WhenLayer(Knob("Keys_StringResonance", layer => layer.StringResonance, (layer, value) => layer.StringResonance = value, new MonoKnobScale(0.0, 1.0), Percent,
                target: KeysPadTarget.Resonance), Hammered, "Keys_ReasonHammeredOnly", "Keys_FixConcertGrand", ModelFix(KeysModel.ConcertGrand)),
            WhenLayer(Knob("Keys_DamperResonance", layer => layer.DamperResonance, (layer, value) => layer.DamperResonance = value, new MonoKnobScale(0.0, 1.0), Percent,
                target: KeysPadTarget.Resonance), Hammered, "Keys_ReasonHammeredOnly", "Keys_FixConcertGrand", ModelFix(KeysModel.ConcertGrand)),
            WhenLayer(Knob("Keys_Duplex", layer => layer.Duplex, (layer, value) => layer.Duplex = value, new MonoKnobScale(0.0, 1.0), Percent),
                Hammered, "Keys_ReasonHammeredOnly", "Keys_FixConcertGrand", ModelFix(KeysModel.ConcertGrand)),
            Knob("Keys_Cabinet", layer => layer.Cabinet, (layer, value) => layer.Cabinet = value, new MonoKnobScale(0.0, 1.0), Percent),
        ]), HasBody, "Keys_ReasonBodyOnly", "Keys_FixConcertGrand", KeysModel.ConcertGrand);

        NoiseSection = new MonoSectionViewModel(this, "Keys_Noises",
        [
            Knob("Keys_HammerNoise", layer => layer.HammerNoise, (layer, value) => layer.HammerNoise = value, new MonoKnobScale(0.0, 1.0), Percent),
            Knob("Keys_KeyOffNoise", layer => layer.KeyOffNoise, (layer, value) => layer.KeyOffNoise = value, new MonoKnobScale(0.0, 1.0), Percent),
            WhenLayer(Knob("Keys_PedalNoise", layer => layer.PedalNoise, (layer, value) => layer.PedalNoise = value, new MonoKnobScale(0.0, 1.0), Percent),
                layer => layer.Model != KeysModel.Clavinet, "Keys_ReasonNoPedal"),
        ]);

        PreampSection = SectionWhenLayer(new MonoSectionViewModel(this, "Keys_PreampEq",
        [
            Knob("Keys_Bark", layer => layer.Bark, (layer, value) => layer.Bark = value, new MonoKnobScale(0.0, 1.0), Percent, target: KeysPadTarget.Drive),
            Knob("Keys_Wah", layer => layer.Wah, (layer, value) => layer.Wah = value, new MonoKnobScale(0.0, 1.0), Percent, target: KeysPadTarget.Wah),
            Knob("Keys_EqBass", layer => layer.EqBassDecibels, (layer, value) => layer.EqBassDecibels = value, new MonoKnobScale(-12.0, 12.0, Step: 0.1), Decibels),
            Knob("Keys_EqMid", layer => layer.EqMidDecibels, (layer, value) => layer.EqMidDecibels = value, new MonoKnobScale(-12.0, 12.0, Step: 0.1), Decibels),
            Knob("Keys_EqMidFrequency", layer => layer.EqMidHz, (layer, value) => layer.EqMidHz = value, new MonoKnobScale(200.0, 5_000.0, true), Hertz),
            Knob("Keys_EqTreble", layer => layer.EqTrebleDecibels, (layer, value) => layer.EqTrebleDecibels = value, new MonoKnobScale(-12.0, 12.0, Step: 0.1), Decibels),
        ]), HasPreamp, "Keys_ReasonPreampOnly", "Keys_FixTine", KeysModel.Tine);

        MonoKnobViewModel variPanRate = Knob("Keys_VariPanRate", layer => layer.VariPanRateHz, (layer, value) => layer.VariPanRateHz = value, new MonoKnobScale(0.1, 12.0, true),
            Hertz, target: KeysPadTarget.VariPanRate);
        MonoChoiceViewModel variPanBeats = new(this, "Keys_VariPanBeats", sound => NoteDivisions.IndexOf(sound.Layer(SelectedLayer).VariPanBeats),
            (sound, value) => sound.Layer(SelectedLayer).VariPanBeats = Math.Max(0.25, NoteDivisions.BeatsAt(value)),
            NoteDivisions.All.Count, index => NoteDivisions.All[index].Name.ForCulture(Culture), mergeKey: "layer.variPanBeats");
        VariPanSection = SectionWhenLayer(new MonoSectionViewModel(this, "Keys_VariPan",
        [
            Knob("Keys_VariPanDepth", layer => layer.VariPanDepth, (layer, value) => layer.VariPanDepth = value, new MonoKnobScale(0.0, 1.0), Percent, target: KeysPadTarget.VariPanDepth),
            new MonoSharedSlotViewModel(this, variPanRate, variPanBeats, sound => ((KeysParameters)sound).Layer(SelectedLayer).IsVariPanSynced),
            Toggle("Keys_VariPanSync", layer => layer.IsVariPanSynced, (layer, value) => layer.IsVariPanSynced = value),
            Choice("Keys_VariPanWave", layer => layer.VariPanWave, (layer, value) => layer.VariPanWave = value),
            Choice("Keys_VariPanMode", layer => layer.VariPanMode, (layer, value) => layer.VariPanMode = value),
        ]), Electric, "Keys_ReasonElectricOnly", "Keys_FixTine", KeysModel.Tine);

        static bool CompressorOn(KeysLayerParameters layer) => layer.IsCompressorOn;
        static bool ModulationOn(KeysLayerParameters layer) => layer.ModulationEffect != KeysModulationEffect.Off;
        static bool DelayOn(KeysLayerParameters layer) => layer.IsDelayOn;
        T WhenCompressor<T>(T control)
            where T : MonoControlViewModel
            => WhenLayer(control, CompressorOn, "Keys_ReasonCompressorOff", "Keys_FixCompressorOn", sound => sound.Layer(SelectedLayer).IsCompressorOn = true);
        T WhenModulation<T>(T control)
            where T : MonoControlViewModel
            => WhenLayer(control, ModulationOn, "Keys_ReasonModulationOff", "Keys_FixChorus", sound => sound.Layer(SelectedLayer).ModulationEffect = KeysModulationEffect.Chorus);
        T WhenDelay<T>(T control)
            where T : MonoControlViewModel
            => WhenLayer(control, DelayOn, "Keys_ReasonDelayOff", "Keys_FixDelayOn", sound => sound.Layer(SelectedLayer).IsDelayOn = true);

        MonoControlViewModel[] compressor =
        [
            Toggle("Keys_CompressorOn", layer => layer.IsCompressorOn, (layer, value) => layer.IsCompressorOn = value),
            WhenCompressor(Knob("Keys_CompressorAmount", layer => layer.CompressorAmount, (layer, value) => layer.CompressorAmount = value, new MonoKnobScale(0.0, 1.0), Percent)),
        ];
        MonoControlViewModel[] modulation =
        [
            Choice("Keys_ModulationEffect", layer => layer.ModulationEffect, (layer, value) => layer.ModulationEffect = value),
            WhenModulation(Knob("Keys_ModulationRate", layer => layer.ModulationRateHz, (layer, value) => layer.ModulationRateHz = value, new MonoKnobScale(0.05, 8.0, true), Hertz,
                MonoControlLevel.Expert)),
            WhenModulation(Knob("Keys_ModulationDepth", layer => layer.ModulationDepth, (layer, value) => layer.ModulationDepth = value, new MonoKnobScale(0.0, 1.0), Percent,
                target: KeysPadTarget.ModulationDepth)),
            WhenModulation(Knob("Keys_ModulationMix", layer => layer.ModulationMix, (layer, value) => layer.ModulationMix = value, new MonoKnobScale(0.0, 1.0), Percent)),
        ];
        MonoKnobViewModel delayTime = Knob("Keys_DelayTime", layer => layer.DelayMilliseconds, (layer, value) => layer.DelayMilliseconds = value, new MonoKnobScale(20.0, 1_500.0, true),
            Milliseconds);
        MonoChoiceViewModel delayBeats = new(this, "Keys_DelayBeats", sound => NoteDivisions.IndexOf(sound.Layer(SelectedLayer).DelayBeats),
            (sound, value) => sound.Layer(SelectedLayer).DelayBeats = Math.Clamp(NoteDivisions.BeatsAt(value), 0.25, 2.0),
            NoteDivisions.All.Count, index => NoteDivisions.All[index].Name.ForCulture(Culture), mergeKey: "layer.delayBeats");
        MonoControlViewModel[] delay =
        [
            Toggle("Keys_DelayOn", layer => layer.IsDelayOn, (layer, value) => layer.IsDelayOn = value),
            WhenDelay(Toggle("Keys_DelaySync", layer => layer.IsDelaySynced, (layer, value) => layer.IsDelaySynced = value, level: MonoControlLevel.Expert)),
            WhenDelay(new MonoSharedSlotViewModel(this, delayTime, delayBeats, sound => ((KeysParameters)sound).Layer(SelectedLayer).IsDelaySynced)),
            WhenDelay(Knob("Keys_DelayFeedback", layer => layer.DelayFeedback, (layer, value) => layer.DelayFeedback = value, new MonoKnobScale(0.0, 0.9), Percent,
                MonoControlLevel.Expert)),
            WhenDelay(Knob("Keys_DelayMix", layer => layer.DelayMix, (layer, value) => layer.DelayMix = value, new MonoKnobScale(0.0, 1.0), Percent, target: KeysPadTarget.DelayMix)),
        ];
        EffectGroups = [("Keys_Compressor", compressor), ("Keys_Modulation", modulation), ("Keys_Delay", delay)];
        EffectsSection = new MonoSectionViewModel(this, "Keys_Effects", [.. compressor, .. modulation, .. delay]);

        RoomSection = new MonoSectionViewModel(this, "Keys_Room",
        [
            new MonoChoiceViewModel(this, "Keys_RoomType", sound => (int)sound.RoomType, (sound, value) => sound.RoomType = (KeysRoomType)value,
                Enum.GetValues<KeysRoomType>().Length, EnumNames<KeysRoomType>()),
            new MonoKnobViewModel(this, "Keys_RoomAmount", sound => sound.RoomAmount, (sound, value) => sound.RoomAmount = value, new MonoKnobScale(0.0, 1.0), Percent)
                .ModulatedAs((int)KeysPadTarget.Room),
            When(new MonoKnobViewModel(this, "Keys_Distance", sound => sound.Distance, (sound, value) => sound.Distance = value, new MonoKnobScale(0.0, 1.0), Percent),
                AnyHammered, "Keys_ReasonNoHammeredLayer", "Keys_FixConcertGrand", sound => ApplyModel(sound, 0, KeysModel.ConcertGrand)),
            new MonoKnobViewModel(this, "Keys_Volume", sound => sound.Volume, (sound, value) => sound.Volume = value, new MonoKnobScale(0.0, 1.5), Percent)
                .ModulatedAs((int)KeysPadTarget.Volume),
        ]);

        LayersSection = new MonoSectionViewModel(this, "Keys_Layers",
        [
            new MonoChoiceViewModel(this, "Keys_Mode", sound => (int)sound.Mode, (sound, value) => sound.Mode = (KeysLayerMode)value,
                Enum.GetValues<KeysLayerMode>().Length, EnumNames<KeysLayerMode>(), helpKey: "Help_Keys_Mode"),
            When(new MonoKnobViewModel(this, "Keys_SplitPoint", sound => sound.SplitNote, (sound, value) => sound.SplitNote = (int)value,
                new MonoKnobScale(28.0, 100.0, Step: 1.0), NoteName), sound => sound.Mode == KeysLayerMode.Split, "Keys_ReasonNoSplit", "Keys_FixSplit",
                sound => sound.Mode = KeysLayerMode.Split),
            When(new MonoKnobViewModel(this, "Keys_Balance", sound => sound.Balance, (sound, value) => sound.Balance = value, new MonoKnobScale(-1.0, 1.0, Step: 0.01), SignedPercent)
                .ModulatedAs((int)KeysPadTarget.Balance), sound => sound.Mode != KeysLayerMode.Solo, "Keys_ReasonSolo", "Keys_FixLayer",
                sound => sound.Mode = KeysLayerMode.Layer),
        ]);

        TouchSection = new MonoSectionViewModel(this, "Keys_Touch",
        [
            new MonoChoiceViewModel(this, "Keys_VelocityCurve", sound => (int)sound.VelocityCurve, (sound, value) => sound.VelocityCurve = (KeysVelocityCurve)value,
                Enum.GetValues<KeysVelocityCurve>().Length, EnumNames<KeysVelocityCurve>()),
            When(new MonoKnobViewModel(this, "Keys_FixedVelocity", sound => sound.FixedVelocity, (sound, value) => sound.FixedVelocity = value, new MonoKnobScale(0.05, 1.0), Percent),
                sound => sound.VelocityCurve == KeysVelocityCurve.Fixed, "Keys_ReasonCurveNotFixed", "Keys_FixCurveFixed", sound => sound.VelocityCurve = KeysVelocityCurve.Fixed),
            new MonoKnobViewModel(this, "Keys_HammerResponse", sound => sound.HammerResponse, (sound, value) => sound.HammerResponse = value, new MonoKnobScale(0.0, 1.0), Percent),
            new MonoKnobViewModel(this, "Keys_KeyOffResponse", sound => sound.KeyOffResponse, (sound, value) => sound.KeyOffResponse = value, new MonoKnobScale(0.0, 1.0), Percent),
        ]);

        TuningSection = new MonoSectionViewModel(this, "Keys_Tuning",
        [
            new MonoKnobViewModel(this, "Keys_ConcertPitch", sound => sound.ConcertPitchHz, (sound, value) => sound.ConcertPitchHz = value,
                new MonoKnobScale(415.0, 466.0, Step: 0.1), ConcertPitch),
            new MonoKnobViewModel(this, "Keys_Stretch", sound => sound.StretchTuning, (sound, value) => sound.StretchTuning = value, new MonoKnobScale(0.0, 1.0), Percent),
            new MonoChoiceViewModel(this, "Keys_Temperament", sound => (int)sound.Temperament, (sound, value) => sound.Temperament = (KeysTemperament)value,
                Enum.GetValues<KeysTemperament>().Length, EnumNames<KeysTemperament>()),
            When(new MonoChoiceViewModel(this, "Keys_TemperamentRoot", sound => sound.TemperamentRoot, (sound, value) => sound.TemperamentRoot = value, 12, PitchClassName),
                sound => sound.Temperament != KeysTemperament.Equal, "Keys_ReasonEqualTemperament", "Keys_FixWerckmeister", sound => sound.Temperament = KeysTemperament.Werckmeister),
        ]);

        AllSections =
        [
            InstrumentSection, MechanicsSection, ResonanceSection, NoiseSection, PreampSection, VariPanSection, EffectsSection,
            RoomSection, LayersSection, TouchSection, TuningSection,
        ];
    }

    // Bedienelemente und Kästen neu lesen (Werte, Sperren, Ringe).
    private void RefreshControls()
    {
        foreach (MonoSectionViewModel section in AllSections)
        {
            section.Refresh();
        }

        foreach (MonoToggleViewModel tab in (ClavFilterTabs ?? []).Concat(RegisterTabs ?? []))
        {
            tab.Refresh();
        }
    }
}

using AF.Mixer.Dsp.Effects;
using AF.Mixer.Dsp.Instruments.Sampler;
using CommunityToolkit.Mvvm.Input;

namespace AF.Mixer.ViewModels.Instruments;

/// <summary>Seiten des Editors des AF Sampler.</summary>
public enum SamplerEditorPage
{
    /// <summary>Samples: Zonen oder Chops.</summary>
    Sample,

    /// <summary>Klang: Signalweg, X/Y-Pad, Modulation.</summary>
    Tone,

    /// <summary>Effekte: drei Plätze.</summary>
    Effects,

    /// <summary>Klänge: Werks- und eigene Klänge.</summary>
    Sounds,
}

// Seite Klang (Signalweg Quelle → Tonhöhe → Filter → Verstärker → Ausgang mit Detailfeld, X/Y-Pad mit vier Morph-Ecken,
// Modulation mit LFO, Mod-Hüllkurve und acht Plätzen) und Seite Effekte (drei Plätze aus dem Effekt-Katalog).
public sealed partial class SamplerEditorViewModel
{
    private static readonly double[] s_syncBeats = [0.25, 0.5, 1.0, 2.0, 4.0, 8.0, 16.0];
    private static readonly string[] s_syncNames = ["1/16", "1/8", "1/4", "1/2", "1/1", "2/1", "4/1"];
    private SamplerEditorPage _page;
    private string _selectedModuleId = "filter";

    /// <summary>Gezeigte Seite.</summary>
    public SamplerEditorPage Page
    {
        get => _page;
        set
        {
            if (SetProperty(ref _page, value))
            {
                OnPropertyChanged(nameof(IsSamplePage));
                OnPropertyChanged(nameof(IsTonePage));
                OnPropertyChanged(nameof(IsEffectsPage));
                OnPropertyChanged(nameof(IsSoundsPage));
            }
        }
    }

    /// <summary>Seite Sample.</summary>
    public bool IsSamplePage
    {
        get => _page == SamplerEditorPage.Sample;
        set => SelectPage(value, SamplerEditorPage.Sample);
    }

    /// <summary>Seite Klang.</summary>
    public bool IsTonePage
    {
        get => _page == SamplerEditorPage.Tone;
        set => SelectPage(value, SamplerEditorPage.Tone);
    }

    /// <summary>Seite Effekte.</summary>
    public bool IsEffectsPage
    {
        get => _page == SamplerEditorPage.Effects;
        set => SelectPage(value, SamplerEditorPage.Effects);
    }

    /// <summary>Seite Klänge.</summary>
    public bool IsSoundsPage
    {
        get => _page == SamplerEditorPage.Sounds;
        set => SelectPage(value, SamplerEditorPage.Sounds);
    }

    /// <summary>Module des Signalwegs.</summary>
    public IReadOnlyList<SamplerToneModuleViewModel> ToneModules { get; private set; } = [];

    /// <summary>Kennung des gewählten Moduls.</summary>
    public string SelectedModuleId
    {
        get => _selectedModuleId;
        set
        {
            if (SetProperty(ref _selectedModuleId, value ?? "filter"))
            {
                foreach (SamplerToneModuleViewModel module in ToneModules)
                {
                    module.Refresh();
                }

                OnPropertyChanged(nameof(SelectedModule));
            }
        }
    }

    /// <summary>Das gewählte Modul (Detailfeld).</summary>
    public SamplerToneModuleViewModel? SelectedModule => ToneModules.FirstOrDefault(module => module.Id == _selectedModuleId);

    /// <summary>Formen des LFO.</summary>
    public IReadOnlyList<SamplerChoiceViewModel> LfoShapeChoices { get; private set; } = [];

    /// <summary>Regler des LFO (Tempo, bei Sync als Notenwert).</summary>
    public IReadOnlyList<SamplerValueKnobViewModel> LfoKnobs { get; private set; } = [];

    /// <summary>LFO im Songtempo.</summary>
    public bool IsLfoSynced
    {
        get => _sound.Tone.LfoSync;
        set => ChangeSound("lfo.sync", sound => sound.Tone.LfoSync = value);
    }

    /// <summary>LFO beginnt mit jeder Note neu.</summary>
    public bool IsLfoRetriggered
    {
        get => _sound.Tone.LfoRetrigger;
        set => ChangeSound("lfo.retrigger", sound => sound.Tone.LfoRetrigger = value);
    }

    /// <summary>Regler der Mod-Hüllkurve (Anstieg, Abfall).</summary>
    public IReadOnlyList<SamplerValueKnobViewModel> ModEnvelopeKnobs { get; private set; } = [];

    /// <summary>Die acht Plätze der Modulation.</summary>
    public IReadOnlyList<SamplerModSlotViewModel> ModSlots { get; private set; } = [];

    /// <summary>Die in dieser Stufe gezeigten Plätze (Einsteiger 2, Standard 4, Experte 8).</summary>
    public IReadOnlyList<SamplerModSlotViewModel> VisibleModSlots => [.. ModSlots.Take(IsBeginner ? 2 : IsExpert ? SamplerToneSettings.MaximumSlots : 4)];

    /// <summary>„3 Modulationen“ bzw. „Keine Modulation“.</summary>
    public string ModulationSummary
    {
        get
        {
            int count = _sound.Tone.Slots.Count(slot => slot.IsActive);
            return count == 0 ? Text("Sampler_ModNone") : string.Format(Culture, Text(count == 1 ? "Sampler_ModOne" : "Sampler_ModMany"), count);
        }
    }

    /// <summary>Morph-Ecken: links unten, rechts unten, links oben, rechts oben.</summary>
    public IReadOnlyList<SamplerMorphCornerViewModel> MorphCorners { get; private set; } = [];

    /// <summary>Namen der Ecken für das Pad (in derselben Reihenfolge).</summary>
    public IReadOnlyList<string> MorphCornerNames => [.. MorphCorners.Select(corner => corner.Name)];

    /// <summary>Alle vier Ecken sind belegt.</summary>
    public bool CanMorph => _sound.Tone.MorphCorners.All(corner => corner is not null);

    /// <summary>Das Pad mischt die vier Ecken.</summary>
    public bool IsMorphing
    {
        get => _sound.Tone.IsMorphing;
        set => ChangeSoundStep("morph.on", sound => sound.Tone.IsMorphing = value && sound.Tone.MorphCorners.All(corner => corner is not null));
    }

    /// <summary>Lage des Pads waagerecht (0 links … 1 rechts).</summary>
    public double PadX
    {
        get => _sound.Tone.PadX;
        set => ChangeSound("pad", sound => sound.Tone.PadX = value);
    }

    /// <summary>Lage des Pads senkrecht (0 unten … 1 oben).</summary>
    public double PadY
    {
        get => _sound.Tone.PadY;
        set => ChangeSound("pad", sound => sound.Tone.PadY = value);
    }

    /// <summary>Hinweis unter dem Pad (was zu tun ist bzw. was gerade klingt).</summary>
    public string MorphNote
    {
        get
        {
            if (!CanMorph)
            {
                int filled = _sound.Tone.MorphCorners.Count(corner => corner is not null);
                return string.Format(Culture, Text("Sampler_MorphFill"), filled);
            }

            return Text(_sound.Tone.IsMorphing ? "Sampler_MorphActive" : "Sampler_MorphReady");
        }
    }

    /// <summary>Die drei Effektplätze.</summary>
    public IReadOnlyList<SamplerEffectSlotViewModel> EffectSlots { get; private set; } = [];

    /// <summary>„Hall · Delay“ bzw. „Keine Effekte“.</summary>
    public string EffectsSummary => _sound.Tone.Effects.Count == 0
        ? Text("Sampler_EffectsNone")
        : string.Join(" · ", _sound.Tone.Effects.Select(effect => (EffectCatalog.Find(effect.Kind)?.Name.ForCulture(Culture) ?? effect.Kind) + (effect.IsBypassed ? " (" + Text("Sampler_EffectBypassedShort") + ")" : string.Empty)));

    /// <summary>Setzt die Seite Klang auf neutral zurück (Ecken, Modulation und Effekte bleiben).</summary>
    public IRelayCommand ResetToneCommand { get; private set; } = null!;

    /// <summary>Legt einen freien Modulationsplatz an (Quelle Hüllkurve → Filter).</summary>
    public IRelayCommand AddModulationCommand { get; private set; } = null!;

    /// <summary>Kurzbeschreibung des Filters („Tiefpass · 2,4 kHz“, „aus“).</summary>
    public string FilterSummary(SamplerToneSettings tone)
    {
        ArgumentNullException.ThrowIfNull(tone);
        return tone.FilterMode == SamplerFilterMode.Off
            ? Text("Sampler_FilterOff")
            : Text("Sampler_Filter" + tone.FilterMode) + " · " + HertzText(tone.CutoffHz);
    }

    /// <summary>Legt den jetzigen Klang (Seite Klang) in eine Ecke; sind dann alle vier belegt, mischt das Pad.</summary>
    internal void StoreMorphCorner(int index) => ChangeSoundStep("morph.store", sound =>
    {
        SamplerToneSettings corner = sound.Tone.CloneWithoutCorners();
        corner.Name = CornerName(corner);
        sound.Tone.MorphCorners[index] = corner;
        sound.Tone.IsMorphing = sound.Tone.MorphCorners.All(existing => existing is not null);
    });

    /// <summary>Leert eine Ecke (Morph ist dann aus).</summary>
    internal void ClearMorphCorner(int index) => ChangeSoundStep("morph.clear", sound =>
    {
        sound.Tone.MorphCorners[index] = null;
        sound.Tone.IsMorphing = false;
    });

    /// <summary>Holt den Klang einer Ecke in die Regler (zum Bearbeiten; danach wieder übernehmen).</summary>
    internal void LoadMorphCorner(int index) => ChangeSoundStep("morph.load", sound =>
    {
        if (sound.Tone.MorphCorners[index] is not { } corner)
        {
            return;
        }

        SamplerToneSettings loaded = corner.CloneWithoutCorners();
        loaded.MorphCorners = sound.Tone.MorphCorners;
        loaded.PadX = sound.Tone.PadX;
        loaded.PadY = sound.Tone.PadY;
        loaded.IsMorphing = false;
        loaded.Name = string.Empty;
        sound.Tone = loaded;
    });

    private static string FormatHertz(double hertz, CultureInfo culture) => hertz >= 1_000.0
        ? (hertz / 1_000.0).ToString(hertz >= 10_000.0 ? "0.#" : "0.0#", culture) + " kHz"
        : hertz.ToString("0", culture) + " Hz";

    private static string FormatMilliseconds(double milliseconds, CultureInfo culture) => milliseconds >= 1_000.0
        ? (milliseconds / 1_000.0).ToString("0.0#", culture) + " s"
        : milliseconds.ToString(milliseconds < 10.0 ? "0.0" : "0", culture) + " ms";

    private static int SyncIndex(double beats)
    {
        int best = 0;
        for (int index = 1; index < s_syncBeats.Length; index++)
        {
            if (Math.Abs(Math.Log(s_syncBeats[index] / beats)) < Math.Abs(Math.Log(s_syncBeats[best] / beats)))
            {
                best = index;
            }
        }

        return best;
    }

    private string HertzText(double hertz) => FormatHertz(hertz, Culture);

    private string TimeText(double milliseconds) => FormatMilliseconds(milliseconds, Culture);

    private string FormatPercent(double value) => string.Format(Culture, "{0:0} %", value * 100.0);

    private string FormatSemitones(double value) => string.Format(Culture, Text("Sampler_SemitonesValue"), value);

    private string FormatDecibels(double value) => string.Format(Culture, "{0:+0.0;−0.0;0.0} dB", value);

    private string FormatPan(double value) => Math.Abs(value) < 0.005
        ? Text("Sampler_PanCenter")
        : string.Format(Culture, Text(value < 0 ? "Sampler_PanLeft" : "Sampler_PanRight"), Math.Abs(value) * 100.0);

    private string CornerName(SamplerToneSettings tone)
    {
        List<string> parts = [FilterSummary(tone)];
        if (Math.Abs(tone.TransposeSemitones) >= 0.5)
        {
            parts.Add(FormatSemitones(tone.TransposeSemitones));
        }

        if (tone.Effects.Count > 0)
        {
            parts.Add(EffectCatalog.Find(tone.Effects[0].Kind)?.Name.ForCulture(Culture) ?? tone.Effects[0].Kind);
        }

        return string.Join(" · ", parts);
    }

    private void SelectPage(bool isSelected, SamplerEditorPage page)
    {
        if (isSelected)
        {
            Page = page;
        }
    }

    private void InitializeTone()
    {
        ToneModules =
        [
            new SamplerToneModuleViewModel(this, "source", "Sampler_ModuleSource", "Help_Sampler_ModuleSource", () => SoundSummary, [], VelocityChoices, "Sampler_ModuleSourceNote"),
            new SamplerToneModuleViewModel(this, "pitch", "Sampler_ModulePitch", "Help_Sampler_ModulePitch", PitchSummary, CreatePitchKnobs()),
            new SamplerToneModuleViewModel(this, "filter", "Sampler_ModuleFilter", "Help_Sampler_ModuleFilter", () => FilterSummary(_sound.Tone), CreateFilterKnobs(), CreateFilterChoices()),
            new SamplerToneModuleViewModel(this, "amp", "Sampler_ModuleAmp", "Help_Sampler_ModuleAmp", AmpSummary, CreateAmpKnobs()),
            new SamplerToneModuleViewModel(this, "output", "Sampler_ModuleOutput", "Help_Sampler_ModuleOutput", OutputSummary, CreateOutputKnobs()),
        ];
        LfoShapeChoices = [.. Enum.GetValues<SamplerLfoShape>().Select(shape => new SamplerChoiceViewModel(this, "Sampler_LfoShape" + shape,
            () => _sound.Tone.LfoShape == shape, () => ChangeSound("lfo.shape", sound => sound.Tone.LfoShape = shape), "Help_Sampler_Lfo"))];
        LfoKnobs =
        [
            new SamplerValueKnobViewModel(this, "Sampler_LfoRate", "Help_Sampler_Lfo", "lfo.rate",
                sound => sound.Tone.LfoSync ? SyncIndex(sound.Tone.LfoSyncBeats) : sound.Tone.LfoRateHertz,
                (sound, value) =>
                {
                    if (sound.Tone.LfoSync)
                    {
                        sound.Tone.LfoSyncBeats = s_syncBeats[Math.Clamp((int)Math.Round(value), 0, s_syncBeats.Length - 1)];
                    }
                    else
                    {
                        sound.Tone.LfoRateHertz = value;
                    }
                },
                (value => _sound.Tone.LfoSync ? value / (s_syncBeats.Length - 1) : Math.Log(Math.Max(0.02, value) / 0.02) / Math.Log(40.0 / 0.02),
                 position => _sound.Tone.LfoSync ? Math.Round(position * (s_syncBeats.Length - 1)) : Math.Round(0.02 * Math.Pow(40.0 / 0.02, position), 2)),
                value => _sound.Tone.LfoSync ? s_syncNames[Math.Clamp((int)Math.Round(value), 0, s_syncNames.Length - 1)] : string.Format(Culture, "{0:0.0#} Hz", value),
                4.0, level: SamplerControlLevel.Beginner),
        ];
        ModEnvelopeKnobs =
        [
            TimeKnob("Sampler_ModAttack", "Help_Sampler_ModEnvelope", "modenv.attack", sound => sound.Tone.ModAttackMilliseconds, (sound, value) => sound.Tone.ModAttackMilliseconds = value, 10_000.0, 5.0, SamplerControlLevel.Beginner),
            TimeKnob("Sampler_ModDecay", "Help_Sampler_ModEnvelope", "modenv.decay", sound => sound.Tone.ModDecayMilliseconds, (sound, value) => sound.Tone.ModDecayMilliseconds = Math.Max(1.0, value), 20_000.0, 400.0, SamplerControlLevel.Beginner),
        ];
        ModSlots = [.. Enumerable.Range(0, SamplerToneSettings.MaximumSlots).Select(index => new SamplerModSlotViewModel(this, index))];
        MorphCorners = [.. Enumerable.Range(0, 4).Select(index => new SamplerMorphCornerViewModel(this, index))];
        EffectSlots = [.. Enumerable.Range(0, SamplerToneSettings.MaximumEffects).Select(index => new SamplerEffectSlotViewModel(this, index))];
        ResetToneCommand = new RelayCommand(() => ChangeSoundStep("tone.reset", sound =>
        {
            SamplerToneSettings neutral = new()
            {
                Slots = sound.Tone.Slots,
                Effects = sound.Tone.Effects,
                MorphCorners = sound.Tone.MorphCorners,
                PadX = sound.Tone.PadX,
                PadY = sound.Tone.PadY,
            };
            sound.Tone = neutral;
        }));
        AddModulationCommand = new RelayCommand(AddModulation, () => _sound.Tone.FreeSlot() >= 0 || _sound.Tone.Slots.Count < SamplerToneSettings.MaximumSlots);
    }

    private void AddModulation() => ChangeSoundStep("mod.add", sound =>
    {
        int index = sound.Tone.FreeSlot();
        if (index < 0)
        {
            return;
        }

        SamplerModSlot slot = sound.Tone.EnsureSlot(index);
        slot.Source = SamplerModSource.Envelope;
        slot.Target = SamplerModTarget.Cutoff;
        slot.Amount = 0.5;
        if (sound.Tone.FilterMode == SamplerFilterMode.Off)
        {
            sound.Tone.FilterMode = SamplerFilterMode.LowPass;
        }
    });

    private SamplerValueKnobViewModel TimeKnob(string labelKey, string helpKey, string mergeKey, Func<SamplerParameters, double> read, Action<SamplerParameters, double> write, double maximum, double defaultValue, SamplerControlLevel level, Func<SamplerParameters, bool>? isEnabled = null)
        => new(this, labelKey, helpKey, mergeKey, read, write, SamplerValueKnobViewModel.Squared(maximum), TimeText, defaultValue, level: level, isEnabled: isEnabled);

    private List<SamplerValueKnobViewModel> CreatePitchKnobs() =>
    [
        new(this, "Sampler_Transpose", "Help_Sampler_ModulePitch", "tone.transpose", sound => sound.Tone.TransposeSemitones, (sound, value) => sound.Tone.TransposeSemitones = value,
            SamplerValueKnobViewModel.Linear(-24.0, 24.0, 1.0), FormatSemitones, 0.0, isBipolar: true, SamplerControlLevel.Beginner),
        new(this, "Sampler_Fine", "Help_Sampler_ModulePitch", "tone.fine", sound => sound.Tone.FineCents, (sound, value) => sound.Tone.FineCents = value,
            SamplerValueKnobViewModel.Linear(-100.0, 100.0, 1.0), value => string.Format(Culture, "{0:+0;−0;0} ct", value), 0.0, isBipolar: true),
        TimeKnob("Sampler_Glide", "Help_Sampler_Glide", "glide", sound => sound.GlideMilliseconds, (sound, value) => sound.GlideMilliseconds = Math.Round(value), 2_000.0, 0.0, SamplerControlLevel.Beginner, sound => sound.IsMonophonic),
        new(this, "Sampler_BendRange", "Help_Sampler_BendRange", "tone.bend", sound => sound.Tone.PitchBendSemitones, (sound, value) => sound.Tone.PitchBendSemitones = value,
            SamplerValueKnobViewModel.Linear(0.0, 24.0, 1.0), value => string.Format(Culture, Text("Sampler_BendValue"), value), 2.0, level: SamplerControlLevel.Expert),
    ];

    private List<SamplerValueKnobViewModel> CreateFilterKnobs()
    {
        static bool IsOn(SamplerParameters sound) => sound.Tone.FilterMode != SamplerFilterMode.Off;
        return
        [
            new(this, "Sampler_Cutoff", "Help_Sampler_Cutoff", "tone.cutoff", sound => sound.Tone.CutoffHz, (sound, value) => sound.Tone.CutoffHz = value,
                SamplerValueKnobViewModel.Logarithmic(20.0, 20_000.0), HertzText, 8_000.0, level: SamplerControlLevel.Beginner, isEnabled: IsOn),
            new(this, "Sampler_Resonance", "Help_Sampler_Resonance", "tone.resonance", sound => sound.Tone.Resonance, (sound, value) => sound.Tone.Resonance = value,
                SamplerValueKnobViewModel.Linear(0.0, 1.0, 0.01), FormatPercent, 0.0, level: SamplerControlLevel.Beginner, isEnabled: IsOn),
            new(this, "Sampler_Drive", "Help_Sampler_Drive", "tone.drive", sound => sound.Tone.Drive, (sound, value) => sound.Tone.Drive = value,
                SamplerValueKnobViewModel.Linear(0.0, 1.0, 0.01), FormatPercent, 0.0, level: SamplerControlLevel.Beginner),
            new(this, "Sampler_FilterEnvelope", "Help_Sampler_FilterEnvelope", "tone.fenv", sound => sound.Tone.FilterEnvelopeOctaves, (sound, value) => sound.Tone.FilterEnvelopeOctaves = value,
                SamplerValueKnobViewModel.Linear(-6.0, 6.0, 0.1), value => string.Format(Culture, Text("Sampler_OctavesValue"), value), 0.0, isBipolar: true, isEnabled: IsOn),
            TimeKnob("Sampler_FilterAttack", "Help_Sampler_FilterEnvelope", "tone.fattack", sound => sound.Tone.FilterAttackMilliseconds, (sound, value) => sound.Tone.FilterAttackMilliseconds = value, 10_000.0, 1.0, SamplerControlLevel.Standard, IsOn),
            TimeKnob("Sampler_FilterDecay", "Help_Sampler_FilterEnvelope", "tone.fdecay", sound => sound.Tone.FilterDecayMilliseconds, (sound, value) => sound.Tone.FilterDecayMilliseconds = Math.Max(1.0, value), 20_000.0, 400.0, SamplerControlLevel.Standard, IsOn),
            new(this, "Sampler_FilterSustain", "Help_Sampler_FilterEnvelope", "tone.fsustain", sound => sound.Tone.FilterSustain, (sound, value) => sound.Tone.FilterSustain = value,
                SamplerValueKnobViewModel.Linear(0.0, 1.0, 0.01), FormatPercent, 0.0, isEnabled: IsOn),
            TimeKnob("Sampler_FilterRelease", "Help_Sampler_FilterEnvelope", "tone.frelease", sound => sound.Tone.FilterReleaseMilliseconds, (sound, value) => sound.Tone.FilterReleaseMilliseconds = Math.Max(1.0, value), 20_000.0, 300.0, SamplerControlLevel.Standard, IsOn),
            new(this, "Sampler_KeyTracking", "Help_Sampler_KeyTracking", "tone.keytrack", sound => sound.Tone.FilterKeyTracking, (sound, value) => sound.Tone.FilterKeyTracking = value,
                SamplerValueKnobViewModel.Linear(0.0, 1.0, 0.01), FormatPercent, 0.0, level: SamplerControlLevel.Expert, isEnabled: IsOn),
        ];
    }

    private List<SamplerChoiceViewModel> CreateFilterChoices() =>
    [
        .. Enum.GetValues<SamplerFilterMode>().Select(mode => new SamplerChoiceViewModel(this, mode == SamplerFilterMode.Off ? "Sampler_FilterOff" : "Sampler_Filter" + mode,
            () => _sound.Tone.FilterMode == mode, () => ChangeSound("tone.filtermode", sound => sound.Tone.FilterMode = mode), "Help_Sampler_ModuleFilter")),
    ];

    private List<SamplerValueKnobViewModel> CreateAmpKnobs() =>
    [
        TimeKnob("Sampler_Attack", "Help_Sampler_ModuleAmp", "amp.attack", sound => sound.AttackMilliseconds, (sound, value) => sound.AttackMilliseconds = value, 10_000.0, 1.0, SamplerControlLevel.Beginner),
        TimeKnob("Sampler_Decay", "Help_Sampler_ModuleAmp", "amp.decay", sound => sound.DecayMilliseconds, (sound, value) => sound.DecayMilliseconds = Math.Max(1.0, value), 20_000.0, 1.0, SamplerControlLevel.Standard),
        new(this, "Sampler_Sustain", "Help_Sampler_ModuleAmp", "amp.sustain", sound => sound.SustainLevel, (sound, value) => sound.SustainLevel = value,
            SamplerValueKnobViewModel.Linear(0.0, 1.0, 0.01), FormatPercent, 1.0),
        TimeKnob("Sampler_Release", "Help_Sampler_ModuleAmp", "amp.release", sound => sound.ReleaseMilliseconds, (sound, value) => sound.ReleaseMilliseconds = Math.Max(1.0, value), 20_000.0, 150.0, SamplerControlLevel.Beginner),
    ];

    private List<SamplerValueKnobViewModel> CreateOutputKnobs() =>
    [
        new(this, "Sampler_Level", "Help_Sampler_ModuleOutput", "tone.level", sound => sound.Tone.LevelDecibels, (sound, value) => sound.Tone.LevelDecibels = value,
            SamplerValueKnobViewModel.Linear(-30.0, 12.0, 0.1), FormatDecibels, 0.0, level: SamplerControlLevel.Beginner),
        new(this, "Sampler_Pan", "Help_Sampler_ModuleOutput", "tone.pan", sound => sound.Tone.Pan, (sound, value) => sound.Tone.Pan = value,
            SamplerValueKnobViewModel.Linear(-1.0, 1.0, 0.01), FormatPan, 0.0, isBipolar: true, SamplerControlLevel.Beginner),
    ];

    private string PitchSummary()
    {
        SamplerToneSettings tone = _sound.Tone;
        List<string> parts = [];
        if (Math.Abs(tone.TransposeSemitones) >= 0.5)
        {
            parts.Add(FormatSemitones(tone.TransposeSemitones));
        }

        if (Math.Abs(tone.FineCents) >= 0.5)
        {
            parts.Add(string.Format(Culture, "{0:+0;−0;0} ct", tone.FineCents));
        }

        if (_sound.IsMonophonic && _sound.GlideMilliseconds > 0.0)
        {
            parts.Add(string.Format(Culture, Text("Sampler_GlideValue"), _sound.GlideMilliseconds));
        }

        return parts.Count == 0 ? Text("Sampler_PitchNeutral") : string.Join(" · ", parts);
    }

    private string AmpSummary() => string.Format(Culture, "A {0} · R {1}", TimeText(_sound.AttackMilliseconds), TimeText(_sound.ReleaseMilliseconds));

    private string OutputSummary() => FormatDecibels(_sound.Tone.LevelDecibels) + " · " + FormatPan(_sound.Tone.Pan);

    private void RefreshTone()
    {
        foreach (SamplerToneModuleViewModel module in ToneModules)
        {
            module.Refresh();
        }

        foreach (SamplerChoiceViewModel choice in LfoShapeChoices)
        {
            choice.Refresh();
        }

        foreach (SamplerValueKnobViewModel knob in LfoKnobs.Concat(ModEnvelopeKnobs))
        {
            knob.Refresh();
        }

        foreach (SamplerModSlotViewModel slot in ModSlots)
        {
            slot.Refresh();
        }

        foreach (SamplerMorphCornerViewModel corner in MorphCorners)
        {
            corner.Refresh();
        }

        foreach (SamplerEffectSlotViewModel slot in EffectSlots)
        {
            slot.Refresh();
        }

        AddModulationCommand?.NotifyCanExecuteChanged();
        OnPropertyChanged(nameof(SelectedModule));
        OnPropertyChanged(nameof(IsLfoSynced));
        OnPropertyChanged(nameof(IsLfoRetriggered));
        OnPropertyChanged(nameof(VisibleModSlots));
        OnPropertyChanged(nameof(ModulationSummary));
        OnPropertyChanged(nameof(MorphCornerNames));
        OnPropertyChanged(nameof(CanMorph));
        OnPropertyChanged(nameof(IsMorphing));
        OnPropertyChanged(nameof(PadX));
        OnPropertyChanged(nameof(PadY));
        OnPropertyChanged(nameof(MorphNote));
        OnPropertyChanged(nameof(EffectsSummary));
    }
}

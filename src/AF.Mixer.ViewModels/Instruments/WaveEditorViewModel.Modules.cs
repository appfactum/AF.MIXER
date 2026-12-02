using AF.Mixer.Dsp.Instruments;
using AF.Mixer.Dsp.Instruments.MonoSynth;
using AF.Mixer.Dsp.Instruments.Wave;
using AF.Mixer.ViewModels.Devices;
using AF.Mixer.ViewModels.Menus;
using CommunityToolkit.Mvvm.Input;

namespace AF.Mixer.ViewModels.Instruments;

/// <summary>
/// Signalweg, Detailfeld und Modulationsleiste von AF Wave: neun Module von Oszillator A bis Ausgang, elf Reiter
/// (Hüllkurven 2–4, LFO 1–4, Schritte, Makros, Spielhilfen, Matrix, Pad-Ziele, Morph-Ecken; LFO 3/4, Hüllkurven 3/4 und
/// die Matrix nur im Experten-Modus) und die Modulation der Regler über die Matrix. Jede Quellengruppe hat ihre Farbe:
/// Hüllkurven bernstein, LFOs violett, Schritte petrol, Pad blau, Makros grün, Spielhilfen orange.
/// </summary>
public sealed partial class WaveEditorViewModel : ISoundModulationHost
{
    private static readonly WaveModSource[] EnvelopeSources = [WaveModSource.Envelope2, WaveModSource.Envelope3, WaveModSource.Envelope4];

    private static readonly WaveModSource[] LfoSources = [WaveModSource.Lfo1, WaveModSource.Lfo2, WaveModSource.Lfo3, WaveModSource.Lfo4];

    private static readonly WaveModSource[] MacroSources =
        [WaveModSource.Macro1, WaveModSource.Macro2, WaveModSource.Macro3, WaveModSource.Macro4, WaveModSource.Macro5, WaveModSource.Macro6, WaveModSource.Macro7, WaveModSource.Macro8];

    private static readonly WaveModSource[] PerformanceSources =
    [
        WaveModSource.Velocity, WaveModSource.ReleaseVelocity, WaveModSource.KeyTrack, WaveModSource.Aftertouch,
        WaveModSource.ModWheel, WaveModSource.PitchWheel, WaveModSource.Slide, WaveModSource.RandomPerNote,
    ];

    private static readonly WaveModSource[] PadSources = [WaveModSource.PadX, WaveModSource.PadY, WaveModSource.PadZ, WaveModSource.PadDistance, WaveModSource.PadAngle];

    // Quellen zum Ziehen auf der Seite Effekte (dieselben wie früher in der Modulationszeile).
    private static readonly WaveModSource[] EffectRowSources =
    [
        WaveModSource.Envelope2, WaveModSource.Envelope3, WaveModSource.Envelope4,
        WaveModSource.Lfo1, WaveModSource.Lfo2, WaveModSource.Lfo3, WaveModSource.Lfo4,
        WaveModSource.StepModulator,
        WaveModSource.PadX, WaveModSource.PadY, WaveModSource.PadZ,
        WaveModSource.Macro1, WaveModSource.Macro2, WaveModSource.Macro3, WaveModSource.Macro4,
        WaveModSource.Velocity, WaveModSource.KeyTrack, WaveModSource.Aftertouch, WaveModSource.ModWheel, WaveModSource.RandomPerNote,
    ];

    private readonly List<ModulationSourceChipViewModel> _sourceChips = [];
    private int _highlightedSlot = -1;
    private List<InstrumentMacroViewModel>? _macros;
    private ModulatorSetViewModel _envelopes = null!;

    /// <summary>Die Module in der Reihenfolge des Signals; das gewählte zeigt das Detailfeld.</summary>
    public SignalPathViewModel SignalPath { get; private set; } = null!;

    /// <summary>Die Modulationsleiste mit ihren Reitern.</summary>
    public ModulationStripViewModel ModulationStrip { get; private set; } = null!;

    /// <summary>Quellen zum Ziehen auf der Seite Effekte (Ziehen auf einen Effekt-Regler legt die Verbindung an).</summary>
    public IReadOnlyList<ModulationSourceChipViewModel> EffectSources { get; private set; } = [];

    /// <summary>Die Hüllkurven 2–4 (ein Reiter, eine gezeigt).</summary>
    public ModulatorSetViewModel Envelopes => _envelopes;

    /// <summary>Hervorgehobener Platz der Matrix (nach „+ Modulation“ oder Klick auf eine Verbindung), sonst −1.</summary>
    public int HighlightedSlot => _highlightedSlot;

    /// <summary>Die acht Makros der Gerätekarte (automatisierbar; Quellen der Matrix).</summary>
    public IReadOnlyList<InstrumentMacroViewModel> MacroControls
    {
        get
        {
            List<InstrumentMacroViewModel> current = [.. Enumerable.Range(0, WaveParameters.MacroCount)
                .Select(index => _card.Macros.FirstOrDefault(macro => macro.Identifier == WaveMacros.MacroIdentifier(index))).OfType<InstrumentMacroViewModel>()];
            if (_macros is null || !current.SequenceEqual(_macros))
            {
                _macros = current;
            }

            return _macros;
        }
    }

    ISoundModulationHost? ISoundEditor.ModulationHost => this;

    /// <inheritdoc />
    bool ISoundModulationHost.CanAddModulation => IsExpert;

    /// <inheritdoc />
    IReadOnlyList<ModulationLinkViewModel> ISoundModulationHost.LinksTo(IReadOnlyCollection<int> destinations)
        => Links(slot => destinations.Contains((int)slot.Destination));

    /// <inheritdoc />
    double ISoundModulationHost.AmountTo(int destination)
        => Math.Clamp(_sound.Matrix.Where(slot => slot.IsActive && (int)slot.Destination == destination).Sum(slot => slot.Amount), -1.0, 1.0);

    /// <inheritdoc />
    string ISoundModulationHost.ColorTo(int destination)
        => _sound.Matrix.FirstOrDefault(slot => slot.IsActive && (int)slot.Destination == destination) is { } slot ? SourceColorKey(slot.Source) : "Brush.Modulation";

    /// <inheritdoc />
    bool ISoundModulationHost.IsHighlighted(int destination)
    {
        if (ModulationStrip?.SelectedTab?.Id == "matrix")
        {
            return _highlightedSlot >= 0 && _sound.Matrix[_highlightedSlot].IsActive && (int)_sound.Matrix[_highlightedSlot].Destination == destination;
        }

        WaveModSource[] sources = SelectedSources();
        return sources.Length > 0 && _sound.Matrix.Any(slot => slot.IsActive && (int)slot.Destination == destination && sources.Contains(slot.Source));
    }

    /// <inheritdoc />
    IReadOnlyList<MenuEntryViewModel> ISoundModulationHost.MenuFor(int destination)
    {
        List<MenuEntryViewModel> entries = [];
        WaveModulationSlot[] matrix = _sound.Matrix;
        for (int index = 0; index < matrix.Length; index++)
        {
            WaveModulationSlot slot = matrix[index];
            if (!slot.IsActive || (int)slot.Destination != destination)
            {
                continue;
            }

            int slotIndex = index;
            entries.Add(MenuEntryViewModel.Submenu(SourceName(slot.Source) + "  " + SignedPercent(slot.Amount),
            [
                MenuEntryViewModel.Item(Text("Wave_ModMore"), new RelayCommand(() => Modulation.ScaleSlot(slotIndex, 1.25))),
                MenuEntryViewModel.Item(Text("Wave_ModLess"), new RelayCommand(() => Modulation.ScaleSlot(slotIndex, 0.8))),
                MenuEntryViewModel.Item(Text("Wave_ModInvert"), new RelayCommand(() => Modulation.ScaleSlot(slotIndex, -1.0))),
                MenuEntryViewModel.Item(Text("Wave_ModRemove"), new RelayCommand(() => RemoveSlot(slotIndex))),
            ]));
        }

        return entries;
    }

    /// <inheritdoc />
    void ISoundModulationHost.Assign(IModulationDragSource source, int destination)
    {
        WaveModSource from = (WaveModSource)ModulationDrop.SourceIdOf(source);

        // Achse aus dem Reiter „Pad-Ziele“: höchstens drei Ziele je Achse (so viele zeigt ihre Spalte).
        if (source is ModulationSourceChipViewModel { Axis: { } axis }
            && _sound.Matrix.Count(slot => slot.Source == from && slot.Destination != WaveModDestination.None) >= 3
            && !_sound.Matrix.Any(slot => slot.Source == from && slot.Destination == (WaveModDestination)destination))
        {
            ReportStatus(string.Format(CultureInfo.CurrentCulture, Text("Pad_AxisFull"), SourceName(from)));
            return;
        }

        Modulation.Assign(from, (WaveModDestination)destination);
    }

    /// <inheritdoc />
    ModulationDropPlan? ISoundModulationHost.PlanAssign(IModulationDragSource source, int destination)
    {
        WaveModSource from = (WaveModSource)ModulationDrop.SourceIdOf(source);
        WaveModDestination to = (WaveModDestination)destination;
        return from == WaveModSource.None || to == WaveModDestination.None
            ? null
            : new ModulationDropPlan(_sound.Matrix.Any(slot => slot.Source == from && slot.Destination == to), WaveModulationViewModel.StartAmount(to));
    }

    /// <inheritdoc />
    void ISoundModulationHost.AddModulation(int destination)
    {
        int free = Array.FindIndex(_sound.Matrix, slot => !WaveModulationViewModel.IsUsed(slot));
        if (free < 0)
        {
            ReportStatus(Text("Wave_MatrixFull"));
            return;
        }

        Change("matrix.add" + free.ToString(CultureInfo.InvariantCulture), sound => sound.Matrix[free] = new WaveModulationSlot
        {
            Destination = (WaveModDestination)destination,
            Amount = 0.5,
        });
        ShowSlot(free);
    }

    /// <summary>Quelle gehört zum Pad (X, Y, Z, Abstand, Winkel).</summary>
    internal static bool IsPadSource(WaveModSource source) => PadSources.Contains(source);

    /// <summary>Zeigt einen Platz in der Matrix (Reiter „Matrix“, Platz hervorgehoben; nur Experte).</summary>
    internal void ShowSlot(int slotIndex)
    {
        _highlightedSlot = slotIndex;
        if (IsExpert)
        {
            ModulationStrip.Select("matrix");
        }

        RefreshModulationViews();
    }

    private void BuildModules()
    {
        static MonoControlViewModel Control(MonoSectionViewModel section, string labelKey) => section.AllControls.First(control => control.LabelKey == labelKey);
        SoundModuleViewModel Module(string id, string shortTitleKey, MonoSectionViewModel section, string[] primary, Func<ModuleVisualData> visual, Func<string> describe,
            WaveModDestination[] destinations, WaveModSource dragSource = WaveModSource.None, object? display = null, IReadOnlyList<MonoControlViewModel>? head = null)
            => new(this, id, shortTitleKey, section, [.. primary.Select(label => Control(section, label))], new ModuleVisualViewModel(visual), describe,
                [.. destinations.Select(destination => (int)destination)], dragSource == WaveModSource.None ? null : SourceChip(dragSource), module => SignalPath.Select(module))
            {
                Display = display,
                HeadControls = head ?? [],
            };
        SoundModuleViewModel Oscillator(int index)
        {
            WaveOscillatorCardViewModel card = Oscillators[index];
            int offset = index * ((int)WaveModDestination.PitchB - (int)WaveModDestination.PitchA);
            WaveModDestination Destination(WaveModDestination first) => (WaveModDestination)((int)first + offset);
            return Module("osc" + card.Letter, "Wave_ModuleOsc" + card.Letter, card.Section, ["Wave_Position", "Wave_Level"], () => WaveModuleVisuals.Oscillator(card.CurrentWave),
                () => DescribeOscillator(card),
                [
                    Destination(WaveModDestination.PositionA), Destination(WaveModDestination.LevelA), Destination(WaveModDestination.Warp1A), Destination(WaveModDestination.Warp2A),
                    Destination(WaveModDestination.DetuneA), Destination(WaveModDestination.PanA), Destination(WaveModDestination.PitchA), WaveModDestination.Pitch,
                ], display: card, head: [card.EnabledToggle]).WithGroups(card.Groups);
        }

        SoundModuleViewModel Filter(int index)
        {
            int offset = index * ((int)WaveModDestination.Filter2Cutoff - (int)WaveModDestination.Filter1Cutoff);
            WaveModDestination Destination(WaveModDestination first) => (WaveModDestination)((int)first + offset);
            string number = (index + 1).ToString(CultureInfo.InvariantCulture);
            return Module("filter" + number, "Wave_ModuleFilter" + number, SynthSections.First(section => section.LayoutKey == "Wave_Filter" + number), ["Wave_Cutoff", "Wave_Resonance"],
                () => WaveModuleVisuals.Filter(_sound.Filters[index]), () => DescribeFilter(index),
                [
                    Destination(WaveModDestination.Filter1Cutoff), Destination(WaveModDestination.Filter1Resonance), Destination(WaveModDestination.Filter1Drive),
                    Destination(WaveModDestination.Filter1Morph), Destination(WaveModDestination.Filter1Mix),
                ], head: FilterHead(index));
        }

        MonoSectionViewModel Synth(string key) => SynthSections.First(section => section.LayoutKey == key);
        MonoSectionViewModel Modulating(string key) => ModulationSections.First(section => section.LayoutKey == key);
        SignalPath = new SignalPathViewModel(
        [
            Oscillator(0),
            Oscillator(1),
            Oscillator(2),
            Module("subNoise", "Wave_ModuleSubNoise", Synth("Wave_SubNoise"), ["Wave_SubLevel", "Wave_NoiseLevel"], () => WaveModuleVisuals.SubNoise(_sound),
                () => Text("Wave_DescSubNoise"), [WaveModDestination.SubLevel, WaveModDestination.NoiseLevel]),
            Filter(0),
            Filter(1),
            Module("amp", "Wave_ModuleAmp", Synth("Wave_AmpEnvelope"), ["Mono_Attack", "Mono_Release"], () => PolyModuleVisuals.Envelope(_sound.Envelopes[0]),
                () => Text("Wave_DescAmp"), [], WaveModSource.Envelope1),
            Module("voices", "Wave_ModuleVoices", Synth("Wave_Play"), ["Wave_Voices", "Wave_Glide"], () => WaveModuleVisuals.Voices(_sound), DescribeVoices, []),
            Module("output", "Wave_ModuleOutput", Synth("Wave_Output"), ["Wave_Volume", "Wave_BendRange"], () => WaveModuleVisuals.Output(_sound),
                () => Text("Wave_DescOutput"), [WaveModDestination.Volume, WaveModDestination.Pan]),
        ]);
        SignalPath.Select("oscA");

        // Hüllkurven 2–4 in einem Reiter (3 und 4 nur im Experten-Modus).
        List<ModulatorViewModel> envelopes = [.. Enumerable.Range(1, WaveParameters.EnvelopeCount - 1).Select(index =>
        {
            WaveModSource source = EnvelopeSources[index - 1];
            return new ModulatorViewModel((int)source, SourceName(source), TargetsOf(source), Modulating("Wave_Envelope" + (index + 1).ToString(CultureInfo.InvariantCulture)),
                new ModuleVisualViewModel(() => PolyModuleVisuals.Envelope(_sound.Envelopes[index])), () => LinksFrom(source), SourceColorKey(source));
        })];
        _envelopes = new ModulatorSetViewModel(envelopes, () => IsExpert ? envelopes : [envelopes[0]]);
        _envelopes.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(ModulatorSetViewModel.Selected))
            {
                RefreshModulationViews();
            }
        };
        List<ModulatorViewModel> lfos = [.. Modulation.Lfos.Select(lfo =>
        {
            WaveModSource source = LfoSources[lfo.Index];
            return new ModulatorViewModel((int)source, SourceName(source), TargetsOf(source), lfo.Section, new ModuleVisualViewModel(() => WaveModuleVisuals.Lfo(lfo.Settings)),
                () => LinksFrom(source), SourceColorKey(source))
            {
                ShapeEditor = lfo,
                TemplateMenu = lfo.TemplateMenu,
            };
        })];
        ModulatorViewModel steps = new((int)WaveModSource.StepModulator, SourceName(WaveModSource.StepModulator), TargetsOf(WaveModSource.StepModulator), Modulation.Steps.Section,
            new ModuleVisualViewModel(() => WaveModuleVisuals.Steps(_sound.StepModulator)), () => LinksFrom(WaveModSource.StepModulator), SourceColorKey(WaveModSource.StepModulator))
        {
            BarEditor = Modulation.Steps,
        };
        ModulationGroupViewModel macros = new([], [.. MacroSources.Select(SourceChip)], "Wave_MacrosHint", Text, () => MacroControls);
        ModulationGroupViewModel performance = new([Modulating("Wave_Mpe")], [.. PerformanceSources.Select(SourceChip)], "Poly_DragSourceHint", Text);
        ModulationMatrixViewModel matrix = new([.. Modulation.Slots], () => _sound.Matrix.Count(WaveModulationViewModel.IsUsed), Text);
        PadModulationTabViewModel pad = new([.. Modulation.PadAxisGroups.Select(group => group with { Source = PadAxisChip(Enum.Parse<PadAxis>(group.AxisName)) })],
            Modulation.PadSection, Pad);
        PadModeTabViewModel padMode = new(pad.Settings, pad.Pad);
        MorphCornersTabViewModel morph = new([.. Modulation.Corners], () => _sound.PadMode == PadMode.Morph, () => Change("pad.mode", sound => sound.PadMode = PadMode.Morph), Text)
        {
            Access = MorphAccess,
        };
        ModulationStrip = new ModulationStripViewModel(
        [
            Tab("envelopes", "Wave_TabEnvelopes", _envelopes, () => EnvelopeSources.Any(IsUsed), _envelopes.Refresh, colorKey: SourceColorKey(WaveModSource.Envelope2)),
            .. lfos.Select(lfo => Tab("lfo" + (lfo.SourceId - (int)WaveModSource.Lfo1 + 1).ToString(CultureInfo.InvariantCulture), "Wave_Lfo" + (lfo.SourceId - (int)WaveModSource.Lfo1 + 1).ToString(CultureInfo.InvariantCulture),
                lfo, () => IsUsed((WaveModSource)lfo.SourceId), lfo.Refresh, lfo.SourceId < (int)WaveModSource.Lfo3 ? null : () => IsExpert, lfo.ColorKey)),
            Tab("steps", "Wave_TabSteps", steps, () => IsUsed(WaveModSource.StepModulator), steps.Refresh, colorKey: steps.ColorKey),
            Tab("macros", "Wave_TabMacros", macros, () => MacroSources.Any(IsUsed), macros.Refresh, colorKey: SourceColorKey(WaveModSource.Macro1)),
            Tab("performance", "Wave_TabPerformance", performance, () => PerformanceSources.Any(IsUsed) || _sound.IsMpeEnabled, performance.Refresh,
                colorKey: SourceColorKey(WaveModSource.Velocity)),
            Tab("matrix", "Wave_TabMatrix", matrix, () => _sound.Matrix.Any(slot => slot.IsActive), matrix.Refresh, () => IsExpert),
            Tab("pad", "Wave_TabPad", pad, () => PadSources.Any(IsUsed), colorKey: SourceColorKey(WaveModSource.PadX)),
            Tab("padmode", "PadMode_Tab", padMode, () => padMode.Pad.IsPhysics, colorKey: SourceColorKey(WaveModSource.PadX)),
            Tab("morph", "Wave_TabMorph", morph, () => _sound.MorphCorners.Any(corner => corner is not null), morph.Refresh),
        ]);
        ModulationStrip.Select("lfo1");
        ModulationStrip.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(ModulationStripViewModel.SelectedTab))
            {
                RefreshModulationViews();
            }
        };
        EffectSources = [.. EffectRowSources.Select(SourceChip)];
    }

    private ModulationTabViewModel Tab(string id, string titleKey, object content, Func<bool> isUsed, Action? refresh = null, Func<bool>? isVisible = null, string colorKey = "Brush.Modulation")
        => new(this, id, titleKey, content, isUsed, tab => ModulationStrip.Select(tab), refresh, isVisible, colorKey);

    private string TargetsOf(WaveModSource source) => string.Format(CultureInfo.CurrentCulture, Text("Poly_TargetsOf"), SourceName(source));

    private ModulationSourceChipViewModel SourceChip(WaveModSource source)
    {
        ModulationSourceChipViewModel chip = new((int)source, SourceName(source), () => IsUsed(source), SourceColorKey(source));
        _sourceChips.Add(chip);
        return chip;
    }

    // Achse als Quelle über ihrer Spalte im Reiter „Pad-Ziele“ (blau): Ablegen legt einen Matrix-Platz mit dieser Achse an.
    private ModulationSourceChipViewModel PadAxisChip(PadAxis axis)
    {
        WaveModSource source = PadSources[(int)axis];
        ModulationSourceChipViewModel chip = new((int)source, SourceName(source), () => IsUsed(source), SourceColorKey(source)) { Axis = axis };
        _sourceChips.Add(chip);
        return chip;
    }

    private bool IsUsed(WaveModSource source) => _sound.Matrix.Any(slot => slot.IsActive && slot.Source == source);

    private List<ModulationLinkViewModel> LinksFrom(WaveModSource source) => Links(slot => slot.Source == source);

    private List<ModulationLinkViewModel> Links(Func<WaveModulationSlot, bool> predicate)
    {
        List<ModulationLinkViewModel> links = [];
        WaveModulationSlot[] matrix = _sound.Matrix;
        for (int index = 0; index < matrix.Length; index++)
        {
            WaveModulationSlot slot = matrix[index];
            if (!slot.IsActive || !predicate(slot))
            {
                continue;
            }

            int slotIndex = index;
            links.Add(new ModulationLinkViewModel(slotIndex, SourceName(slot.Source), DestinationName(slot.Destination),
                slot.Via == WaveModSource.None ? string.Empty : "× " + SourceName(slot.Via), slot.Amount, SignedPercent(slot.Amount),
                IsPadSource(slot.Source), () => ShowSlot(slotIndex), () => RemoveSlot(slotIndex), SourceColorKey(slot.Source)));
        }

        return links;
    }

    // Quellen des gewählten Reiters (für die Hervorhebung der Regler).
    private WaveModSource[] SelectedSources() => ModulationStrip?.SelectedTab?.Id switch
    {
        "envelopes" => [(WaveModSource)_envelopes.Selected.SourceId],
        "lfo1" => [WaveModSource.Lfo1],
        "lfo2" => [WaveModSource.Lfo2],
        "lfo3" => [WaveModSource.Lfo3],
        "lfo4" => [WaveModSource.Lfo4],
        "steps" => [WaveModSource.StepModulator],
        "macros" => MacroSources,
        "performance" => PerformanceSources,
        "pad" => PadSources,
        _ => [],
    };

    private void RemoveSlot(int slotIndex)
    {
        if (_highlightedSlot == slotIndex)
        {
            _highlightedSlot = -1;
        }

        Modulation.RemoveSlot(slotIndex);
    }

    // Leiste, Bilder und Reiter neu lesen (nach jeder Änderung; Kästen und Plätze frischt RefreshAll selbst auf).
    private void RefreshModuleSummaries()
    {
        SignalPath?.Refresh();
        ModulationStrip?.Refresh();
        foreach (ModulationSourceChipViewModel chip in _sourceChips)
        {
            chip.Refresh();
        }

        OnPropertyChanged(nameof(MacroControls));
    }

    // Dazu Plätze und modulierbare Regler (Hervorhebung beim Reiterwechsel, gewählter Platz).
    private void RefreshModulationViews()
    {
        RefreshModuleSummaries();
        foreach (WaveMatrixSlotViewModel slot in Modulation.Slots)
        {
            slot.Refresh();
        }

        foreach (MonoKnobViewModel knob in SynthSections.Concat(ModulationSections).Concat(EffectSections)
            .SelectMany(section => section.AllControls).SelectMany(Flatten).OfType<MonoKnobViewModel>().Where(knob => knob.IsModulatable))
        {
            knob.Refresh();
        }
    }

    private static IEnumerable<MonoControlViewModel> Flatten(MonoControlViewModel control)
        => control is MonoSharedSlotViewModel shared ? [shared.Primary, shared.Alternative] : [control];

    private string DescribeOscillator(WaveOscillatorCardViewModel card)
        => string.Format(Culture, Text("Wave_DescOscillator"), card.TableName, card.FrameCountText);

    private string DescribeFilter(int index)
    {
        WaveFilterSettings filter = _sound.Filters[index];
        return filter.IsEnabled
            ? string.Format(Culture, Text("Wave_DescFilter"), EnumName(filter.Type), EnumName(_sound.FilterRouting))
            : Text("Wave_DescFilterOff");
    }

    private string DescribeVoices()
        => _sound.PlayMode == PolyphonicPlayMode.Poly
            ? string.Format(Culture, Text("Wave_DescVoicesPoly"), _sound.VoiceCount)
            : EnumName(_sound.PlayMode);
}

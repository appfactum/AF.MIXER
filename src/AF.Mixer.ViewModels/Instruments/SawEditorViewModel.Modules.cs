using System.Globalization;
using AF.Mixer.Dsp.Instruments.MonoSynth;
using AF.Mixer.Dsp.Instruments.Poly;
using AF.Mixer.Dsp.Instruments.Saw;
using AF.Mixer.ViewModels.Menus;
using CommunityToolkit.Mvvm.Input;

namespace AF.Mixer.ViewModels.Instruments;

/// <summary>
/// Signalweg, Detailfeld und Modulationsleiste von AF Saw: neun Module von Oszillator 1 bis Ausgang, sieben Reiter
/// (LFO 1, LFO 2, Makros, Spielhilfen, Matrix, Pad, Morph-Ecken) und die Modulation der Regler über die Matrix der
/// gezeigten Ebene.
/// </summary>
public sealed partial class SawEditorViewModel : ISoundModulationHost
{
    private static readonly SawModSource[] MacroSources = [SawModSource.Macro1, SawModSource.Macro2, SawModSource.Macro3, SawModSource.Macro4, SawModSource.Macro5, SawModSource.Macro6];

    private static readonly SawModSource[] PerformanceSources =
        [SawModSource.Velocity, SawModSource.KeyTrack, SawModSource.Aftertouch, SawModSource.ModWheel, SawModSource.PitchBend, SawModSource.Breath, SawModSource.Slide, SawModSource.RandomPerNote, SawModSource.Gate];

    private static readonly SawModSource[] PadSources = [SawModSource.PadX, SawModSource.PadY, SawModSource.PadZ];

    private int _highlightedSlot = -1;
    private List<ModulatorViewModel> _modulators = [];
    private readonly List<ModulationSourceChipViewModel> _sourceChips = [];
    private ModulationMatrixViewModel? _matrix;
    private MorphCornersTabViewModel? _morphTab;

    /// <summary>Die Module in der Reihenfolge des Signals; das gewählte zeigt das Detailfeld.</summary>
    public SignalPathViewModel SignalPath { get; private set; } = null!;

    /// <summary>Die Modulationsleiste mit ihren Reitern.</summary>
    public ModulationStripViewModel ModulationStrip { get; private set; } = null!;

    /// <summary>Hervorgehobener Platz der Matrix (nach „+ Modulation“ oder Klick auf eine Verbindung), sonst −1.</summary>
    public int HighlightedSlot => _highlightedSlot;

    ISoundModulationHost? ISoundEditor.ModulationHost => this;

    /// <inheritdoc />
    IReadOnlyList<ModulationLinkViewModel> ISoundModulationHost.LinksTo(IReadOnlyCollection<int> destinations)
        => Links(slot => destinations.Contains((int)slot.Destination));

    /// <inheritdoc />
    double ISoundModulationHost.AmountTo(int destination)
        => Math.Clamp(Layer.Matrix.Where(slot => slot.IsActive && (int)slot.Destination == destination).Sum(slot => slot.Amount), -1.0, 1.0);

    /// <inheritdoc />
    bool ISoundModulationHost.IsHighlighted(int destination)
    {
        if (ModulationStrip?.SelectedTab?.Id == "matrix")
        {
            return _highlightedSlot >= 0 && Layer.Matrix[_highlightedSlot].IsActive && (int)Layer.Matrix[_highlightedSlot].Destination == destination;
        }

        SawModSource[] sources = SelectedSources();
        return sources.Length > 0 && Layer.Matrix.Any(slot => slot.IsActive && (int)slot.Destination == destination && sources.Contains(slot.Source));
    }

    /// <inheritdoc />
    IReadOnlyList<MenuEntryViewModel> ISoundModulationHost.MenuFor(int destination)
    {
        List<MenuEntryViewModel> entries = [];
        SawModulationSlot[] matrix = Layer.Matrix;
        for (int index = 0; index < matrix.Length; index++)
        {
            SawModulationSlot slot = matrix[index];
            if (!slot.IsActive || (int)slot.Destination != destination)
            {
                continue;
            }

            int slotIndex = index;
            entries.Add(MenuEntryViewModel.Submenu(EnumName(slot.Source) + "  " + SignedPercent(slot.Amount),
            [
                MenuEntryViewModel.Item(Text("Wave_ModMore"), new RelayCommand(() => ScaleSlot(slotIndex, 1.25))),
                MenuEntryViewModel.Item(Text("Wave_ModLess"), new RelayCommand(() => ScaleSlot(slotIndex, 0.8))),
                MenuEntryViewModel.Item(Text("Wave_ModInvert"), new RelayCommand(() => ScaleSlot(slotIndex, -1.0))),
                MenuEntryViewModel.Item(Text("Wave_ModRemove"), new RelayCommand(() => RemoveSlot(slotIndex))),
            ]));
        }

        return entries;
    }

    /// <inheritdoc />
    void ISoundModulationHost.Assign(IModulationDragSource source, int destination)
    {
        SawModSource from = (SawModSource)ModulationDrop.SourceIdOf(source);

        // Achse aus dem Reiter „Pad-Ziele“: höchstens drei Ziele je Achse (so viele zeigt ihre Spalte).
        if (source is ModulationSourceChipViewModel { Axis: { } }
            && Layer.Matrix.Count(slot => slot.Source == from && slot.Destination != SawModDestination.None) >= 3
            && !Layer.Matrix.Any(slot => slot.Source == from && slot.Destination == (SawModDestination)destination))
        {
            _services?.ReportStatus(string.Format(CultureInfo.CurrentCulture, Text("Pad_AxisFull"), EnumName(from)));
            return;
        }

        AssignModulation(from, (SawModDestination)destination);
    }

    /// <inheritdoc />
    ModulationDropPlan? ISoundModulationHost.PlanAssign(IModulationDragSource source, int destination)
    {
        SawModSource from = (SawModSource)ModulationDrop.SourceIdOf(source);
        SawModDestination to = (SawModDestination)destination;
        return from == SawModSource.None || to == SawModDestination.None
            ? null
            : new ModulationDropPlan(Layer.Matrix.Any(slot => slot.Source == from && slot.Destination == to), AssignAmount);
    }

    /// <summary>Startstärke einer per Ziehen angelegten Verbindung.</summary>
    private const double AssignAmount = 0.5;

    /// <inheritdoc />
    void ISoundModulationHost.AddModulation(int destination)
    {
        int free = Array.FindIndex(Layer.Matrix, slot => slot.Source == SawModSource.None && slot.Destination == SawModDestination.None);
        if (free < 0)
        {
            _services?.ReportStatus(Text("Poly_MatrixFull"));
            return;
        }

        Change("matrix.add" + free.ToString(CultureInfo.InvariantCulture), layer =>
        {
            layer.Matrix[free].Destination = (SawModDestination)destination;
            layer.Matrix[free].Amount = 0.5;
        });
        ShowSlot(free);
    }

    /// <summary>Legt eine Quelle auf ein Ziel (ein Rückgängig-Schritt); vorhandene Verbindungen bleiben einmalig.</summary>
    internal void AssignModulation(SawModSource source, SawModDestination destination)
    {
        if (source == SawModSource.None || destination == SawModDestination.None
            || Layer.Matrix.Any(slot => slot.Source == source && slot.Destination == destination))
        {
            return;
        }

        int free = Array.FindIndex(Layer.Matrix, slot => slot.Source == SawModSource.None && slot.Destination == SawModDestination.None);
        if (free < 0)
        {
            _services?.ReportStatus(Text("Poly_MatrixFull"));
            return;
        }

        Change("matrix.assign", layer => layer.Matrix[free] = new SawModulationSlot { Source = source, Destination = destination, Amount = AssignAmount });
    }

    /// <summary>Zeigt einen Platz in der Matrix (Reiter „Matrix“, Platz hervorgehoben).</summary>
    internal void ShowSlot(int slotIndex)
    {
        _highlightedSlot = slotIndex;
        ModulationStrip.Select("matrix");
        RefreshModulationViews();
    }

    private void BuildModules()
    {
        MonoSectionViewModel Synth(string key) => SynthSections.First(section => section.LayoutKey == key);
        MonoSectionViewModel Modulation(string key) => ModulationSections.First(section => section.LayoutKey == key);
        static MonoControlViewModel Control(MonoSectionViewModel section, string labelKey) => section.AllControls.First(control => control.LabelKey == labelKey);
        SoundModuleViewModel Module(string id, string shortTitleKey, string sectionKey, string[] primary, Func<ModuleVisualData> visual, Func<string> describe,
            SawModDestination[] destinations, SawModSource dragSource = SawModSource.None)
        {
            MonoSectionViewModel section = Synth(sectionKey);
            return new SoundModuleViewModel(this, id, shortTitleKey, section, [.. primary.Select(label => Control(section, label))], new ModuleVisualViewModel(visual), describe,
                [.. destinations.Select(destination => (int)destination)],
                dragSource == SawModSource.None ? null : SourceChip(dragSource), module => SignalPath.Select(module));
        }

        SignalPath = new SignalPathViewModel(
        [
            Module("stackA", "Saw_ModuleStackA", "Saw_StackA", ["Saw_Detune", "Saw_Blend"], () => SawModuleVisuals.Stack(Layer.Stacks[0], Layer.WidthScale), () => DescribeStack(0),
                [SawModDestination.StackADetune, SawModDestination.StackABlend, SawModDestination.StackALevel, SawModDestination.StackAPitch, SawModDestination.Width, SawModDestination.PulseWidth, SawModDestination.Pitch]),
            Module("stackB", "Saw_ModuleStackB", "Saw_StackB", ["Saw_Detune", "Saw_Level"], () => SawModuleVisuals.Stack(Layer.Stacks[1], Layer.WidthScale), () => DescribeStack(1),
                [SawModDestination.StackBDetune, SawModDestination.StackBBlend, SawModDestination.StackBLevel, SawModDestination.StackBPitch, SawModDestination.Width, SawModDestination.PulseWidth, SawModDestination.Pitch]),
            Module("sub", "Saw_ModuleSub", "Saw_SubNoise", ["Mono_SubLevel", "Mono_NoiseLevel"], () => SawModuleVisuals.SubNoise(Layer), () => Text("Saw_DescSub"),
                [SawModDestination.SubLevel, SawModDestination.NoiseLevel]),
            Module("filter", "Poly_ModuleFilter", "Mono_Filter", ["Mono_Cutoff", "Mono_Resonance"], () => SawModuleVisuals.Filter(Layer), DescribeFilter,
                [SawModDestination.Cutoff, SawModDestination.Resonance]),
            Module("filterEnvelope", "Poly_ModuleFilterEnvelope", "Mono_FilterEnvelope", ["Mono_Decay", "Mono_EnvelopeAmount"], () => PolyModuleVisuals.Envelope(Layer.FilterEnvelope),
                () => Text("Poly_DescFilterEnvelope"), [], SawModSource.FilterEnvelope),
            Module("ampEnvelope", "Poly_ModuleAmpEnvelope", "Mono_AmplitudeEnvelope", ["Mono_Attack", "Mono_Release"], () => PolyModuleVisuals.Envelope(Layer.AmplitudeEnvelope),
                () => Text("Poly_DescAmpEnvelope"), [], SawModSource.AmplitudeEnvelope),
            Module("gate", "Saw_ModuleGate", "Saw_Gate", ["Saw_GateDepth", "Saw_GateSmoothing"], () => SawModuleVisuals.Gate(Layer.Gate, GateSteps.CurrentStep), () => Text("Saw_DescGate"),
                [SawModDestination.GateDepth], SawModSource.Gate),
            Module("pump", "Saw_ModulePump", "Saw_Pump", ["Saw_PumpDepth", "Saw_PumpShape"], () => SawModuleVisuals.Pump(Layer.Pump), () => Text("Saw_DescPump"),
                [SawModDestination.PumpDepth]),
            Module("voices", "Poly_ModuleVoices", "Poly_Voices", ["Mono_GlideTime", "Saw_Drift"], () => SawModuleVisuals.Voices(Layer), DescribeVoices,
                [SawModDestination.Pan]),
            Module("output", "Poly_ModuleOutput", "Mono_Output", ["Saw_WidthScale", "Mono_Volume"], () => SawModuleVisuals.Output(Layer), () => Text("Poly_DescOutput"),
                [SawModDestination.Amplitude]),
        ]);
        SignalPath.Select("stackA");
        _modulators =
        [
            new((int)SawModSource.Lfo1, EnumName(SawModSource.Lfo1), TargetsOf(SawModSource.Lfo1), Modulation("Wave_Lfo1"), new ModuleVisualViewModel(() => PolyModuleVisuals.Lfo(Layer.Lfos[0])), () => LinksFrom(SawModSource.Lfo1)),
            new((int)SawModSource.Lfo2, EnumName(SawModSource.Lfo2), TargetsOf(SawModSource.Lfo2), Modulation("Wave_Lfo2"), new ModuleVisualViewModel(() => PolyModuleVisuals.Lfo(Layer.Lfos[1])), () => LinksFrom(SawModSource.Lfo2)),
            new((int)SawModSource.ModulationEnvelope, EnumName(SawModSource.ModulationEnvelope), TargetsOf(SawModSource.ModulationEnvelope), Modulation("Saw_ModEnvelope"),
                new ModuleVisualViewModel(() => PolyModuleVisuals.Envelope(Layer.ModulationEnvelope)), () => LinksFrom(SawModSource.ModulationEnvelope)),
        ];
        ModulationGroupViewModel macros = new([Modulation("Poly_Macros")], [.. MacroSources.Select(SourceChip)], "Poly_DragSourceHint", Text);
        ModulationGroupViewModel performance = new([Modulation("Poly_VibratoSection"), Modulation("Wave_Mpe")], [.. PerformanceSources.Select(SourceChip)], "Poly_DragSourceHint", Text);
        _matrix = new ModulationMatrixViewModel([.. Slots], () => Layer.Matrix.Count(slot => slot.IsActive), Text);
        PadModulationTabViewModel pad = new([.. PadAxisGroups.Select(group => group with { Source = PadAxisChip(Enum.Parse<PadAxis>(group.AxisName)) })],
            Modulation("Mono_PadSettings"), Pad);
        PadModeTabViewModel padMode = new(pad.Settings, pad.Pad);
        _morphTab = new MorphCornersTabViewModel([.. Corners], () => _sound.PadMode == PadMode.Morph, () => ChangeWhole("pad.mode", sound => sound.PadMode = PadMode.Morph), Text)
        {
            Access = MorphAccess,
        };
        ModulationStrip = new ModulationStripViewModel(
        [
            Tab("lfo1", "Wave_Lfo1", _modulators[0], () => IsUsed(SawModSource.Lfo1), _modulators[0].Refresh),
            Tab("lfo2", "Wave_Lfo2", _modulators[1], () => IsUsed(SawModSource.Lfo2), _modulators[1].Refresh),
            Tab("modenv", "Saw_TabModEnvelope", _modulators[2], () => IsUsed(SawModSource.ModulationEnvelope), _modulators[2].Refresh),
            Tab("macros", "Poly_TabMacros", macros, () => MacroSources.Any(IsUsed), macros.Refresh),
            Tab("performance", "Poly_TabPerformance", performance, () => PerformanceSources.Any(IsUsed) || Layer.ModWheelVibrato > 0.0 || _sound.IsMpeEnabled, performance.Refresh),
            Tab("matrix", "Poly_TabMatrix", _matrix, () => Layer.Matrix.Any(slot => slot.IsActive), _matrix.Refresh),
            Tab("pad", "Poly_TabPad", pad, () => PadSources.Any(source => _sound.Matrix.Any(slot => slot.IsActive && slot.Source == source))),
            Tab("padmode", "PadMode_Tab", padMode, () => padMode.Pad.IsPhysics),
            Tab("morph", "Poly_TabMorph", _morphTab, () => _sound.MorphCorners.Any(corner => corner is not null), _morphTab.Refresh),
        ]);
        ModulationStrip.Select("lfo1");
        ModulationStrip.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(ModulationStripViewModel.SelectedTab))
            {
                RefreshModulationViews();
            }
        };
    }

    private ModulationTabViewModel Tab(string id, string titleKey, object content, Func<bool> isUsed, Action? refresh = null)
        => new(this, id, titleKey, content, isUsed, tab => ModulationStrip.Select(tab), refresh);

    private string TargetsOf(SawModSource source) => string.Format(CultureInfo.CurrentCulture, Text("Poly_TargetsOf"), EnumName(source));

    private ModulationSourceChipViewModel SourceChip(SawModSource source)
    {
        ModulationSourceChipViewModel chip = new((int)source, EnumName(source), () => IsUsed(source));
        _sourceChips.Add(chip);
        return chip;
    }

    // Achse als Quelle über ihrer Spalte im Reiter „Pad-Ziele“ (blau): Ablegen legt einen Matrix-Platz mit dieser Achse an.
    private ModulationSourceChipViewModel PadAxisChip(PadAxis axis)
    {
        SawModSource source = PadSources[(int)axis];
        ModulationSourceChipViewModel chip = new((int)source, EnumName(source), () => IsUsed(source), "Brush.Track.Blue") { Axis = axis };
        _sourceChips.Add(chip);
        return chip;
    }

    private bool IsUsed(SawModSource source) => Layer.Matrix.Any(slot => slot.IsActive && slot.Source == source);

    private List<ModulationLinkViewModel> LinksFrom(SawModSource source) => Links(slot => slot.Source == source);

    private List<ModulationLinkViewModel> Links(Func<SawModulationSlot, bool> predicate)
    {
        List<ModulationLinkViewModel> links = [];
        SawModulationSlot[] matrix = Layer.Matrix;
        for (int index = 0; index < matrix.Length; index++)
        {
            SawModulationSlot slot = matrix[index];
            if (!slot.IsActive || !predicate(slot))
            {
                continue;
            }

            int slotIndex = index;
            links.Add(new ModulationLinkViewModel(slotIndex, EnumName(slot.Source), EnumName(slot.Destination),
                slot.Via == SawModSource.None ? string.Empty : "× " + EnumName(slot.Via), slot.Amount, SignedPercent(slot.Amount),
                PadSources.Contains(slot.Source), () => ShowSlot(slotIndex), () => RemoveSlot(slotIndex)));
        }

        return links;
    }

    // Quellen des gewählten Reiters (für die Hervorhebung der Regler).
    private SawModSource[] SelectedSources() => ModulationStrip?.SelectedTab?.Id switch
    {
        "lfo1" => [SawModSource.Lfo1],
        "lfo2" => [SawModSource.Lfo2],
        "modenv" => [SawModSource.ModulationEnvelope],
        "macros" => MacroSources,
        "performance" => PerformanceSources,
        "pad" => PadSources,
        _ => [],
    };

    private void ScaleSlot(int slotIndex, double factor)
        => Change("matrix.scale" + slotIndex.ToString(CultureInfo.InvariantCulture), layer => layer.Matrix[slotIndex].Amount = Math.Clamp(layer.Matrix[slotIndex].Amount * factor, -1.0, 1.0));

    private void RemoveSlot(int slotIndex)
    {
        if (_highlightedSlot == slotIndex)
        {
            _highlightedSlot = -1;
        }

        Change("matrix.remove" + slotIndex.ToString(CultureInfo.InvariantCulture), layer => layer.Matrix[slotIndex] = new SawModulationSlot());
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
    }

    // Dazu Plätze und modulierbare Regler (Hervorhebung beim Reiterwechsel, gewählter Platz).
    private void RefreshModulationViews()
    {
        RefreshModuleSummaries();
        foreach (SawSlotViewModel slot in Slots)
        {
            slot.Refresh();
        }

        foreach (MonoSectionViewModel section in SynthSections.Concat(ModulationSections))
        {
            foreach (MonoKnobViewModel knob in section.AllControls.SelectMany(Flatten).OfType<MonoKnobViewModel>().Where(knob => knob.IsModulatable))
            {
                knob.Refresh();
            }
        }
    }

    private static IEnumerable<MonoControlViewModel> Flatten(MonoControlViewModel control)
        => control is MonoSharedSlotViewModel shared ? [shared.Primary, shared.Alternative] : [control];

    private string DescribeStack(int index)
    {
        SawStackSettings stack = Layer.Stacks[index];
        return string.Format(Culture, Text("Saw_DescStack"), stack.Voices, EnumName(stack.Waveform), EnumName(stack.Curve));
    }

    private string DescribeFilter() => string.Format(Culture, Text("Saw_DescFilter"), EnumName(Layer.FilterType));

    private string DescribeVoices() => string.Format(Culture, Text("Saw_DescVoices"), _sound.VoiceCount, Text("Wave_PolyphonicPlayMode_" + _sound.PlayMode));
}

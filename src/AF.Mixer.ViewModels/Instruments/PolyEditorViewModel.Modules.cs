using System.Globalization;
using AF.Mixer.Dsp.Instruments.MonoSynth;
using AF.Mixer.Dsp.Instruments.Poly;
using AF.Mixer.ViewModels.Menus;
using CommunityToolkit.Mvvm.Input;

namespace AF.Mixer.ViewModels.Instruments;

/// <summary>
/// Signalweg, Detailfeld und Modulationsleiste von AF Poly: zehn Module von Oszillator 1 bis Ausgang, acht Reiter
/// (LFO 1, LFO 2, Makros, Spielhilfen, Matrix, Stimme, Pad, Morph-Ecken) und die Modulation der Regler über die Matrix der
/// gezeigten Ebene.
/// </summary>
public sealed partial class PolyEditorViewModel : ISoundModulationHost
{
    private static readonly PolyModSource[] MacroSources = [PolyModSource.Macro1, PolyModSource.Macro2, PolyModSource.Macro3, PolyModSource.Macro4, PolyModSource.Macro5, PolyModSource.Macro6];

    private static readonly PolyModSource[] PerformanceSources =
        [PolyModSource.Velocity, PolyModSource.KeyTrack, PolyModSource.Aftertouch, PolyModSource.ModWheel, PolyModSource.PitchBend, PolyModSource.Breath, PolyModSource.Slide, PolyModSource.RandomPerNote];

    private static readonly PolyModSource[] VoiceSources = [PolyModSource.VoiceLevel, PolyModSource.VoiceUnvoiced, PolyModSource.VoicePitch];

    private static readonly PolyModSource[] PadSources = [PolyModSource.PadX, PolyModSource.PadY, PolyModSource.PadZ];

    private int _highlightedSlot = -1;
    private List<ModulatorViewModel> _modulators = [];
    private readonly List<ModulationSourceChipViewModel> _sourceChips = [];
    private ModulationMatrixViewModel? _matrix;
    private ModuleVisualViewModel? _vocoderVisual;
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

        PolyModSource[] sources = SelectedSources();
        return sources.Length > 0 && Layer.Matrix.Any(slot => slot.IsActive && (int)slot.Destination == destination && sources.Contains(slot.Source));
    }

    /// <inheritdoc />
    IReadOnlyList<MenuEntryViewModel> ISoundModulationHost.MenuFor(int destination)
    {
        List<MenuEntryViewModel> entries = [];
        PolyModulationSlot[] matrix = Layer.Matrix;
        for (int index = 0; index < matrix.Length; index++)
        {
            PolyModulationSlot slot = matrix[index];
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
        PolyModSource from = (PolyModSource)ModulationDrop.SourceIdOf(source);

        // Achse aus dem Reiter „Pad-Ziele“: höchstens drei Ziele je Achse (so viele zeigt ihre Spalte).
        if (source is ModulationSourceChipViewModel { Axis: { } }
            && Layer.Matrix.Count(slot => slot.Source == from && slot.Destination != PolyModDestination.None) >= 3
            && !Layer.Matrix.Any(slot => slot.Source == from && slot.Destination == (PolyModDestination)destination))
        {
            _services?.ReportStatus(string.Format(CultureInfo.CurrentCulture, Text("Pad_AxisFull"), EnumName(from)));
            return;
        }

        AssignModulation(from, (PolyModDestination)destination);
    }

    /// <inheritdoc />
    ModulationDropPlan? ISoundModulationHost.PlanAssign(IModulationDragSource source, int destination)
    {
        PolyModSource from = (PolyModSource)ModulationDrop.SourceIdOf(source);
        PolyModDestination to = (PolyModDestination)destination;
        return from == PolyModSource.None || to == PolyModDestination.None
            ? null
            : new ModulationDropPlan(Layer.Matrix.Any(slot => slot.Source == from && slot.Destination == to), AssignAmount);
    }

    /// <summary>Startstärke einer per Ziehen angelegten Verbindung.</summary>
    private const double AssignAmount = 0.5;

    /// <inheritdoc />
    void ISoundModulationHost.AddModulation(int destination)
    {
        int free = Array.FindIndex(Layer.Matrix, slot => slot.Source == PolyModSource.None && slot.Destination == PolyModDestination.None);
        if (free < 0)
        {
            _services?.ReportStatus(Text("Poly_MatrixFull"));
            return;
        }

        Change("matrix.add" + free.ToString(CultureInfo.InvariantCulture), layer =>
        {
            layer.Matrix[free].Destination = (PolyModDestination)destination;
            layer.Matrix[free].Amount = 0.5;
        });
        ShowSlot(free);
    }

    /// <summary>Legt eine Quelle auf ein Ziel (ein Rückgängig-Schritt); vorhandene Verbindungen bleiben einmalig.</summary>
    internal void AssignModulation(PolyModSource source, PolyModDestination destination)
    {
        if (source == PolyModSource.None || destination == PolyModDestination.None
            || Layer.Matrix.Any(slot => slot.Source == source && slot.Destination == destination))
        {
            return;
        }

        int free = Array.FindIndex(Layer.Matrix, slot => slot.Source == PolyModSource.None && slot.Destination == PolyModDestination.None);
        if (free < 0)
        {
            _services?.ReportStatus(Text("Poly_MatrixFull"));
            return;
        }

        Change("matrix.assign", layer => layer.Matrix[free] = new PolyModulationSlot { Source = source, Destination = destination, Amount = AssignAmount });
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
            PolyModDestination[] destinations, PolyModSource dragSource = PolyModSource.None)
        {
            MonoSectionViewModel section = Synth(sectionKey);
            return new SoundModuleViewModel(this, id, shortTitleKey, section, [.. primary.Select(label => Control(section, label))], new ModuleVisualViewModel(visual), describe,
                [.. destinations.Select(destination => (int)destination)],
                dragSource == PolyModSource.None ? null : SourceChip(dragSource), module => SignalPath.Select(module));
        }

        SignalPath = new SignalPathViewModel(
        [
            Module("osc1", "Poly_ModuleOsc1", "Mono_Oscillator1", ["Poly_Saw", "Poly_Pulse"], () => PolyModuleVisuals.Oscillator(Layer.Oscillators[0]), DescribeOscillator,
                [PolyModDestination.Oscillator1PulseWidth, PolyModDestination.Oscillator1Pitch, PolyModDestination.Pitch]),
            Module("osc2", "Poly_ModuleOsc2", "Mono_Oscillator2", ["Poly_Saw", "Mono_Fine"], () => PolyModuleVisuals.Oscillator(Layer.Oscillators[1]), DescribeOscillator,
                [PolyModDestination.Oscillator2PulseWidth, PolyModDestination.Oscillator2Pitch, PolyModDestination.Pitch]),
            Module("between", "Poly_ModuleBetween", "Poly_BetweenOscillators", ["Poly_CrossMod", "Poly_PolyModEnvelope"], () => PolyModuleVisuals.Between(Layer),
                () => Text("Poly_DescBetween"), [PolyModDestination.CrossMod, PolyModDestination.PolyModAmount]),
            Module("mixer", "Poly_ModuleMixer", "Mono_Mixer", ["Mono_Osc1Level", "Mono_SubLevel"], () => PolyModuleVisuals.Mixer(Layer), () => Text("Poly_DescMixer"),
                [PolyModDestination.Oscillator1Level, PolyModDestination.Oscillator2Level, PolyModDestination.SubLevel, PolyModDestination.NoiseLevel]),
            Module("filter", "Poly_ModuleFilter", "Mono_Filter", ["Mono_Cutoff", "Mono_Resonance"], () => PolyModuleVisuals.Filter(Layer), DescribeFilter,
                [PolyModDestination.Cutoff, PolyModDestination.Resonance, PolyModDestination.HighPass]),
            Module("filterEnvelope", "Poly_ModuleFilterEnvelope", "Mono_FilterEnvelope", ["Mono_Attack", "Mono_Decay"], () => PolyModuleVisuals.Envelope(Layer.FilterEnvelope),
                () => Text("Poly_DescFilterEnvelope"), [], PolyModSource.FilterEnvelope),
            Module("ampEnvelope", "Poly_ModuleAmpEnvelope", "Mono_AmplitudeEnvelope", ["Mono_Attack", "Mono_Release"], () => PolyModuleVisuals.Envelope(Layer.AmplitudeEnvelope),
                () => Text("Poly_DescAmpEnvelope"), [], PolyModSource.AmplitudeEnvelope),
            Module("voices", "Poly_ModuleVoices", "Poly_Voices", ["Wave_Unison", "Poly_Vintage"], () => PolyModuleVisuals.Voices(Layer), DescribeVoices,
                [PolyModDestination.UnisonDetune, PolyModDestination.Pan]),
            new SoundModuleViewModel(this, "vocoder", "Vocoder_Module", _vocoder.Main, [Control(_vocoder.Main, "Vocoder_Formant"), Control(_vocoder.Main, "Vocoder_Unvoiced")],
                _vocoderVisual = new ModuleVisualViewModel(() => VocoderControls.Visual(Synthesizer?.VoiceMeter, _sound.Vocoder)), () => Text("Poly_DescVocoder"),
                [(int)PolyModDestination.VocoderFormant, (int)PolyModDestination.VocoderClarity, (int)PolyModDestination.VocoderUnvoiced, (int)PolyModDestination.VocoderOriginal],
                null, module => SignalPath.Select(module))
            {
                Display = VoiceSource,
                StatusOf = () => _sound.Vocoder.IsEnabled ? string.Empty : Text("Vocoder_Off"),
            },
            Module("output", "Poly_ModuleOutput", "Mono_Output", ["Mono_Volume", "Mono_VelocityToAmplitude"], () => PolyModuleVisuals.Output(Layer), () => Text("Poly_DescOutput"),
                [PolyModDestination.Amplitude]),
        ]);
        SignalPath.Select("filter");

        _modulators =
        [
            new((int)PolyModSource.Lfo1, EnumName(PolyModSource.Lfo1), TargetsOf(PolyModSource.Lfo1), Modulation("Wave_Lfo1"), new ModuleVisualViewModel(() => PolyModuleVisuals.Lfo(Layer.Lfos[0])), () => LinksFrom(PolyModSource.Lfo1)),
            new((int)PolyModSource.Lfo2, EnumName(PolyModSource.Lfo2), TargetsOf(PolyModSource.Lfo2), Modulation("Wave_Lfo2"), new ModuleVisualViewModel(() => PolyModuleVisuals.Lfo(Layer.Lfos[1])), () => LinksFrom(PolyModSource.Lfo2)),
        ];
        ModulationGroupViewModel macros = new([Modulation("Poly_Macros")], [.. MacroSources.Select(SourceChip)], "Poly_DragSourceHint", Text);
        ModulationGroupViewModel performance = new([Modulation("Poly_VibratoSection"), Modulation("Wave_Mpe")], [.. PerformanceSources.Select(SourceChip)], "Poly_DragSourceHint", Text);
        ModulationGroupViewModel voice = new(_vocoder.StripSections, [.. VoiceSources.Select(SourceChip)], "Poly_DragSourceHint", Text);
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
            Tab("lfo1", "Wave_Lfo1", _modulators[0], () => IsUsed(PolyModSource.Lfo1), _modulators[0].Refresh),
            Tab("lfo2", "Wave_Lfo2", _modulators[1], () => IsUsed(PolyModSource.Lfo2), _modulators[1].Refresh),
            Tab("macros", "Poly_TabMacros", macros, () => MacroSources.Any(IsUsed), macros.Refresh),
            Tab("performance", "Poly_TabPerformance", performance, () => PerformanceSources.Any(IsUsed) || Layer.ModWheelVibrato > 0.0 || _sound.IsMpeEnabled, performance.Refresh),
            Tab("matrix", "Poly_TabMatrix", _matrix, () => Layer.Matrix.Any(slot => slot.IsActive), _matrix.Refresh),
            Tab("voice", "Vocoder_TabVoice", voice, () => VoiceSources.Any(IsUsed), voice.Refresh),
            Tab("pad", "Poly_TabPad", pad, () => PadSources.Any(source => _sound.Matrix.Any(slot => slot.IsActive && slot.Source == source))),
            Tab("padmode", "PadMode_Tab", padMode, () => padMode.Pad.IsPhysics),
            Tab("morph", "Poly_TabMorph", _morphTab, () => _sound.MorphCorners.Any(corner => corner is not null), _morphTab.Refresh),
            // Ebenen und Stimmen gehören zum Klang, nicht zur Klang-Auswahl: eigener Reiter statt Fußzeile der Seite „Klänge“.
            Tab("layers", "Poly_TabLayers", new PolyLayersTabViewModel(this), () => _sound.LayerB is not null && _sound.LayerMode != PolyLayerMode.Off),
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

    private string TargetsOf(PolyModSource source) => string.Format(CultureInfo.CurrentCulture, Text("Poly_TargetsOf"), EnumName(source));

    private ModulationSourceChipViewModel SourceChip(PolyModSource source)
    {
        ModulationSourceChipViewModel chip = new((int)source, EnumName(source), () => IsUsed(source));
        _sourceChips.Add(chip);
        return chip;
    }

    // Achse als Quelle über ihrer Spalte im Reiter „Pad-Ziele“ (blau): Ablegen legt einen Matrix-Platz mit dieser Achse an.
    private ModulationSourceChipViewModel PadAxisChip(PadAxis axis)
    {
        PolyModSource source = PadSources[(int)axis];
        ModulationSourceChipViewModel chip = new((int)source, EnumName(source), () => IsUsed(source), "Brush.Track.Blue") { Axis = axis };
        _sourceChips.Add(chip);
        return chip;
    }

    private bool IsUsed(PolyModSource source) => Layer.Matrix.Any(slot => slot.IsActive && slot.Source == source);

    private List<ModulationLinkViewModel> LinksFrom(PolyModSource source) => Links(slot => slot.Source == source);

    private List<ModulationLinkViewModel> Links(Func<PolyModulationSlot, bool> predicate)
    {
        List<ModulationLinkViewModel> links = [];
        PolyModulationSlot[] matrix = Layer.Matrix;
        for (int index = 0; index < matrix.Length; index++)
        {
            PolyModulationSlot slot = matrix[index];
            if (!slot.IsActive || !predicate(slot))
            {
                continue;
            }

            int slotIndex = index;
            links.Add(new ModulationLinkViewModel(slotIndex, EnumName(slot.Source), EnumName(slot.Destination),
                slot.Via == PolyModSource.None ? string.Empty : "× " + EnumName(slot.Via), slot.Amount, SignedPercent(slot.Amount),
                PadSources.Contains(slot.Source), () => ShowSlot(slotIndex), () => RemoveSlot(slotIndex)));
        }

        return links;
    }

    // Quellen des gewählten Reiters (für die Hervorhebung der Regler).
    private PolyModSource[] SelectedSources() => ModulationStrip?.SelectedTab?.Id switch
    {
        "lfo1" => [PolyModSource.Lfo1],
        "lfo2" => [PolyModSource.Lfo2],
        "macros" => MacroSources,
        "performance" => PerformanceSources,
        "voice" => VoiceSources,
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

        Change("matrix.remove" + slotIndex.ToString(CultureInfo.InvariantCulture), layer => layer.Matrix[slotIndex] = new PolyModulationSlot());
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
        foreach (PolySlotViewModel slot in Slots)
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

    private string DescribeOscillator()
        => string.Format(Culture, Text("Poly_DescOscillator"), EnumName(Layer.OscillatorModel));

    private string DescribeFilter()
        => string.Format(Culture, Text("Poly_DescFilter"), EnumName(Layer.FilterType),
            Text(Layer.FilterType is PolyFilterType.Ota12 or PolyFilterType.Sem ? "Poly_Slope12" : "Poly_Slope24"));

    private string DescribeVoices()
        => string.Format(Culture, Text("Poly_DescVoices"), _sound.VoiceCount, Layer.UnisonVoices);
}

/// <summary>
/// Reiter „Ebenen &amp; Stimmen“ von AF Poly: zweiten Klang dazunehmen oder entfernen, Dual/Split mit Trennpunkt und Balance,
/// Stimmenzahl und Stimmenvergabe.
/// </summary>
public sealed class PolyLayersTabViewModel
{
    internal PolyLayersTabViewModel(PolyEditorViewModel editor) => Editor = editor;

    /// <summary>Der Editor: Kästen (<see cref="PolyEditorViewModel.SoundSections"/>) und Befehle für Ebene B.</summary>
    public PolyEditorViewModel Editor { get; }
}

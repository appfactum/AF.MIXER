using AF.Mixer.Dsp.Instruments.MonoSynth;
using AF.Mixer.Dsp.Vocoder;
using AF.Mixer.ViewModels.Menus;
using CommunityToolkit.Mvvm.Input;

namespace AF.Mixer.ViewModels.Instruments;

/// <summary>
/// Signalweg, Detailfeld und Modulationsleiste von AF Mono: zehn Module nach dem Model D (Osz 1–3, Mixer, Filter,
/// Filter-Hüllkurve, Verstärker, Spielweise, Vocoder, Ausgang), acht Reiter (LFO 1, LFO 2, Mod-Mix · Rad, Spielhilfen,
/// Busse bzw. Matrix, Pad-Ziele, Morph-Ecken) und die Modulation der Regler über die zehn Plätze (zwei Busse und acht
/// weitere) sowie die Pad-Ziele. Jede Quellengruppe hat ihre Farbe: Hüllkurven bernstein, LFOs violett, Osz 3 ·
/// Rauschen · Mod-Mix petrol, Pad blau, Spielhilfen orange.
/// </summary>
public sealed partial class MonoEditorViewModel : ISoundModulationHost
{
    /// <summary>Plätze, die der Standard-Modus zeigt und belegt (die zwei Busse).</summary>
    internal const int BusCount = 2;

    private static readonly MonoModulationSource[] ModMixSources = [MonoModulationSource.ModMix, MonoModulationSource.Oscillator3, MonoModulationSource.Noise];

    private static readonly MonoModulationSource[] PerformanceSources =
    [
        MonoModulationSource.Velocity, MonoModulationSource.Aftertouch, MonoModulationSource.ModWheel, MonoModulationSource.PitchBend,
        MonoModulationSource.KeyTrack, MonoModulationSource.RandomPerNote, MonoModulationSource.Breath,
    ];

    private static readonly MonoModulationSource[] VoiceSources = [MonoModulationSource.VoiceLevel, MonoModulationSource.VoiceUnvoiced, MonoModulationSource.VoicePitch];

    private static readonly MonoModulationSource[] PadSources = [MonoModulationSource.PadX, MonoModulationSource.PadY, MonoModulationSource.PadZ];

    private readonly List<ModulationSourceChipViewModel> _sourceChips = [];
    private int _highlightedSlot = -1;
    private ModuleVisualViewModel? _vocoderVisual;

    /// <summary>Die Module in der Reihenfolge des Signals; das gewählte zeigt das Detailfeld.</summary>
    public SignalPathViewModel SignalPath { get; private set; } = null!;

    /// <summary>Die Modulationsleiste mit ihren Reitern.</summary>
    public ModulationStripViewModel ModulationStrip { get; private set; } = null!;

    /// <summary>Hervorgehobener Platz (nach „+ Modulation“, Ziehen oder Klick auf eine Verbindung), sonst −1.</summary>
    public int HighlightedSlot => _highlightedSlot;

    /// <summary>Plätze, die „+ Modulation“ und Ziehen belegen: im Standard-Modus die zwei Busse, im Experten-Modus alle zehn.</summary>
    internal int UsableSlotCount => IsExpert ? MonoSynthParameters.ModulationSlotCount : BusCount;

    ISoundModulationHost? ISoundEditor.ModulationHost => this;

    /// <inheritdoc />
    IReadOnlyList<ModulationLinkViewModel> ISoundModulationHost.LinksTo(IReadOnlyCollection<int> destinations)
        => Links(slot => destinations.Contains((int)slot.Destination), assignment => destinations.Contains((int)assignment.Destination));

    /// <inheritdoc />
    double ISoundModulationHost.AmountTo(int destination)
        => Math.Clamp(_sound.ModulationSlots.Where(slot => slot.IsActive && (int)slot.Destination == destination).Sum(slot => slot.Amount)
            + _sound.PadAssignments.Where(assignment => IsActive(assignment) && (int)assignment.Destination == destination).Sum(assignment => assignment.Amount), -1.0, 1.0);

    /// <inheritdoc />
    string ISoundModulationHost.ColorTo(int destination)
    {
        if (_sound.ModulationSlots.FirstOrDefault(slot => slot.IsActive && (int)slot.Destination == destination) is { } slot)
        {
            return SourceColorKey(slot.Source);
        }

        return _sound.PadAssignments.Any(assignment => IsActive(assignment) && (int)assignment.Destination == destination) ? SourceColorKey(MonoModulationSource.PadX) : "Brush.Modulation";
    }

    /// <inheritdoc />
    bool ISoundModulationHost.IsHighlighted(int destination)
    {
        MonoModulationSlot[] slots = _sound.ModulationSlots;
        switch (ModulationStrip?.SelectedTab?.Id)
        {
            case "matrix":
                return _highlightedSlot >= 0 && slots[_highlightedSlot].IsActive && (int)slots[_highlightedSlot].Destination == destination;
            case "pad":
                return _sound.PadAssignments.Any(assignment => IsActive(assignment) && (int)assignment.Destination == destination)
                    || slots.Any(slot => slot.IsActive && (int)slot.Destination == destination && PadSources.Contains(slot.Source));
        }

        MonoModulationSource[] sources = SelectedSources();
        return sources.Length > 0 && slots.Any(slot => slot.IsActive && (int)slot.Destination == destination && sources.Contains(slot.Source));
    }

    /// <inheritdoc />
    IReadOnlyList<MenuEntryViewModel> ISoundModulationHost.MenuFor(int destination)
    {
        List<MenuEntryViewModel> entries = [];
        MonoModulationSlot[] slots = _sound.ModulationSlots;
        for (int index = 0; index < slots.Length; index++)
        {
            MonoModulationSlot slot = slots[index];
            if (slot.IsActive && (int)slot.Destination == destination)
            {
                int slotIndex = index;
                entries.Add(LinkMenu(SourceName(slot.Source) + "  " + SignedPercent(slot.Amount), factor => Modulation.ScaleSlot(slotIndex, factor), () => RemoveSlot(slotIndex)));
            }
        }

        PadAssignment[] assignments = _sound.PadAssignments;
        for (int index = 0; index < assignments.Length; index++)
        {
            PadAssignment assignment = assignments[index];
            if (IsActive(assignment) && (int)assignment.Destination == destination)
            {
                int assignmentIndex = index;
                entries.Add(LinkMenu(PadName(assignment.Axis) + "  " + SignedPercent(assignment.Amount), factor => Modulation.ScalePadAssignment(assignmentIndex, factor),
                    () => Modulation.ClearPadAssignment(assignmentIndex)));
            }
        }

        return entries;
    }

    /// <inheritdoc />
    void ISoundModulationHost.Assign(IModulationDragSource source, int destination)
    {
        // Achse aus dem Reiter „Pad-Ziele“: ein Pad-Ziel statt einer Verbindung in den Bussen.
        if (source is ModulationSourceChipViewModel { Axis: { } axis })
        {
            Modulation.AssignPad(axis, (MonoModulationDestination)destination);
            return;
        }

        MonoModulationSource from = (MonoModulationSource)ModulationDrop.SourceIdOf(source);
        int slotIndex = Modulation.Assign(from, (MonoModulationDestination)destination);
        if (slotIndex >= 0)
        {
            _highlightedSlot = slotIndex;
            RefreshModulationViews();
        }
    }

    /// <inheritdoc />
    ModulationDropPlan? ISoundModulationHost.PlanAssign(IModulationDragSource source, int destination)
        => source is ModulationSourceChipViewModel { Axis: { } axis }
            ? Modulation.PlanPad(axis, (MonoModulationDestination)destination)
            : Modulation.Plan((MonoModulationSource)ModulationDrop.SourceIdOf(source), (MonoModulationDestination)destination);

    /// <inheritdoc />
    void ISoundModulationHost.AddModulation(int destination)
    {
        int free = Modulation.FreeSlot();
        if (free < 0)
        {
            ReportStatus(Text(IsExpert ? "Mono_MatrixFull" : "Mono_BusesFull"));
            return;
        }

        Change("slot.add" + free.ToString(CultureInfo.InvariantCulture), sound => sound.ModulationSlots[free] = new MonoModulationSlot
        {
            Destination = (MonoModulationDestination)destination,
            Amount = 0.5,
        });
        ShowSlot(free);
    }

    /// <summary>Farbe der Quellengruppe (Ressourcenschlüssel).</summary>
    internal static string SourceColorKey(MonoModulationSource source) => source switch
    {
        MonoModulationSource.FilterEnvelope or MonoModulationSource.AmplitudeEnvelope => "Brush.Track.Amber",
        MonoModulationSource.Lfo1 or MonoModulationSource.Lfo2 => "Brush.Track.Violet",
        MonoModulationSource.Oscillator3 or MonoModulationSource.Noise or MonoModulationSource.ModMix => "Brush.Track.Teal",
        MonoModulationSource.PadX or MonoModulationSource.PadY or MonoModulationSource.PadZ => "Brush.Track.Blue",
        MonoModulationSource.None => "Brush.Track.Grey",
        _ => "Brush.Track.Orange",
    };

    /// <summary>Quelle gehört zum Pad (X, Y, Z).</summary>
    internal static bool IsPadSource(MonoModulationSource source) => PadSources.Contains(source);

    /// <summary>Name einer Quelle.</summary>
    internal string SourceName(MonoModulationSource source) => EnumName(source);

    /// <summary>Name eines Ziels.</summary>
    internal string DestinationName(MonoModulationDestination destination) => EnumName(destination);

    /// <summary>Meldung in der Statuszeile (ohne Dienste, etwa in Tests, ohne Wirkung).</summary>
    internal void ReportStatus(string message) => _services?.ReportStatus(message);

    /// <summary>Zeigt einen Platz im Reiter „Busse“ bzw. „Matrix“ (hervorgehoben).</summary>
    internal void ShowSlot(int slotIndex)
    {
        _highlightedSlot = slotIndex;
        ModulationStrip.Select("matrix");
        RefreshModulationViews();
    }

    private static bool IsActive(PadAssignment assignment) => assignment.Destination != MonoModulationDestination.None && assignment.Amount != 0.0;

    private void BuildModules()
    {
        static MonoControlViewModel Control(MonoSectionViewModel section, string labelKey) => section.AllControls.First(control => control.LabelKey == labelKey);
        MonoSectionViewModel Synth(string key) => SynthSections.First(section => section.LayoutKey == key);
        SoundModuleViewModel Module(string id, string shortTitleKey, string sectionKey, string[] primary, Func<ModuleVisualData> visual, Func<string> describe,
            MonoModulationDestination[] destinations, MonoModulationSource dragSource = MonoModulationSource.None, IReadOnlyList<MonoControlViewModel>? head = null,
            Func<string>? status = null)
        {
            MonoSectionViewModel section = Synth(sectionKey);
            return new SoundModuleViewModel(this, id, shortTitleKey, section, [.. primary.Select(label => Control(section, label))], new ModuleVisualViewModel(visual), describe,
                [.. destinations.Select(destination => (int)destination)], dragSource == MonoModulationSource.None ? null : SourceChip(dragSource), module => SignalPath.Select(module))
            {
                HeadControls = head ?? [],
                StatusOf = status,
            };
        }

        SoundModuleViewModel Oscillator(int index)
        {
            string number = (index + 1).ToString(CultureInfo.InvariantCulture);
            List<MonoModulationDestination> destinations = [MonoModulationDestination.Oscillator1Pitch + index, MonoModulationDestination.Pitch];
            if (index < 2)
            {
                destinations.Add(MonoModulationDestination.Oscillator1Shape + index);
            }

            destinations.AddRange([MonoModulationDestination.Shape, MonoModulationDestination.PulseWidth]);
            if (index == 1)
            {
                destinations.Add(MonoModulationDestination.Oscillator2Fm);
            }

            // Stumm (Pegel 0 %) heißt nicht gesperrt: Osz 3 moduliert weiter, Osz 1 treibt die FM von Osz 2.
            return Module("osc" + number, "Mono_ModuleOsc" + number, "Mono_Oscillator" + number, ["Mono_Shape", "Mono_Octave"],
                () => MonoModuleVisuals.Oscillator(_sound.Oscillators[index]), () => DescribeOscillator(index), [.. destinations],
                index == 2 ? MonoModulationSource.Oscillator3 : MonoModulationSource.None,
                status: () => _sound.Oscillators[index].Level <= 0.0 ? Text("Mono_Muted") : string.Empty);
        }

        SignalPath = new SignalPathViewModel(
        [
            Oscillator(0),
            Oscillator(1),
            Oscillator(2),
            Module("mixer", "Mono_ModuleMixer", "Mono_Mixer", ["Mono_Osc1Level", "Mono_Osc2Level"], () => MonoModuleVisuals.Mixer(_sound), DescribeMixer,
            [
                MonoModulationDestination.Oscillator1Level, MonoModulationDestination.Oscillator2Level, MonoModulationDestination.Oscillator3Level,
                MonoModulationDestination.SubLevel, MonoModulationDestination.NoiseLevel, MonoModulationDestination.Feedback, MonoModulationDestination.MixerDrive,
            ], MonoModulationSource.Noise).WithGroups(MixerGroups),
            Module("filter", "Mono_ModuleFilter", "Mono_Filter", ["Mono_Cutoff", "Mono_Resonance"], () => MonoModuleVisuals.Filter(_sound), DescribeFilter,
            [
                MonoModulationDestination.Cutoff, MonoModulationDestination.Resonance, MonoModulationDestination.FilterDrive,
                MonoModulationDestination.HighPassCutoff, MonoModulationDestination.MultimodeMorph, MonoModulationDestination.Spacing,
            ], head: FilterHead).WithGroups(FilterGroups),
            Module("filterEnv", "Mono_ModuleFilterEnv", "Mono_FilterEnvelope", ["Mono_Attack", "Mono_Decay"], () => PolyModuleVisuals.Envelope(_sound.FilterEnvelope),
                () => string.Format(Culture, Text("Mono_DescFilterEnvelope"), Octaves(_sound.FilterEnvelopeAmountOctaves)), [], MonoModulationSource.FilterEnvelope),
            Module("amp", "Mono_ModuleAmp", "Mono_AmplitudeEnvelope", ["Mono_Attack", "Mono_Release"], () => PolyModuleVisuals.Envelope(_sound.AmplitudeEnvelope),
                () => Text("Mono_DescAmp"), [], MonoModulationSource.AmplitudeEnvelope),
            Module("play", "Mono_ModulePlay", "Mono_Play", ["Mono_GlideTime", "Mono_VelocityToAmplitude"], () => MonoModuleVisuals.Glide(_sound), DescribePlay, []),
            new SoundModuleViewModel(this, "vocoder", "Mono_ModuleVocoder", _vocoder.Main, [Control(_vocoder.Main, "Vocoder_Formant"), Control(_vocoder.Main, "Vocoder_Unvoiced")],
                _vocoderVisual = new ModuleVisualViewModel(() => VocoderControls.Visual(Synthesizer?.VoiceMeter, _sound.Vocoder)), () => Text("Mono_DescVocoder"),
                [(int)MonoModulationDestination.VocoderFormant, (int)MonoModulationDestination.VocoderClarity, (int)MonoModulationDestination.VocoderUnvoiced, (int)MonoModulationDestination.VocoderOriginal],
                null, module => SignalPath.Select(module))
            {
                Display = VoiceSource,
                StatusOf = () => _sound.Vocoder.IsEnabled ? string.Empty : Text("Vocoder_Off"),
            },
            Module("output", "Mono_ModuleOutput", "Mono_Output", ["Mono_Volume", "Mono_Width"], () => MonoModuleVisuals.Output(_sound),
                () => string.Format(Culture, Text("Mono_DescOutput"), EnumName(_sound.OutputColor)), [MonoModulationDestination.Amplitude]),
        ]);
        SignalPath.Select("osc1");

        MonoSectionViewModel Modulating(string key) => Modulation.Sections.First(section => section.LayoutKey == key);
        ModulatorViewModel Lfo(int number)
        {
            MonoModulationSource source = number == 1 ? MonoModulationSource.Lfo1 : MonoModulationSource.Lfo2;
            return new ModulatorViewModel((int)source, SourceName(source), TargetsOf(source), Modulating("Mono_Lfo" + number.ToString(CultureInfo.InvariantCulture)),
                new ModuleVisualViewModel(() => MonoModuleVisuals.Lfo(number == 1 ? _sound.Lfo1 : _sound.Lfo2)), () => LinksFrom(source), SourceColorKey(source));
        }

        ModulatorViewModel lfo1 = Lfo(1);
        ModulatorViewModel lfo2 = Lfo(2);

        // Mod-Mix des Model D: Osz 3 und Rauschen gemischt, mit dem Rad auf Tonhöhe und Filter; Osz 3 und Rauschen auch einzeln.
        ModulatorViewModel modMix = new((int)MonoModulationSource.ModMix, SourceName(MonoModulationSource.ModMix), TargetsOf(MonoModulationSource.ModMix), Modulating("Mono_ModWheel"),
            new ModuleVisualViewModel(() => MonoModuleVisuals.ModMix(_sound)), () => Links(slot => ModMixSources.Contains(slot.Source), _ => false),
            SourceColorKey(MonoModulationSource.ModMix))
        {
            ExtraSources = [SourceChip(MonoModulationSource.Oscillator3), SourceChip(MonoModulationSource.Noise)],
        };
        ModulationGroupViewModel performance = new([], [.. PerformanceSources.Select(SourceChip)], "Mono_PerformanceHint", Text);
        ModulationGroupViewModel voice = new(_vocoder.StripSections, [.. VoiceSources.Select(SourceChip)], "Mono_PerformanceHint", Text);
        ModulationMatrixViewModel matrix = new([.. Modulation.AllSlots], () => Modulation.VisibleSlots.Count(slot => MonoModulationEditorViewModel.IsUsed(slot.Slot)), Text,
            () => Modulation.VisibleSlots);
        PadModulationTabViewModel pad = new([.. Modulation.PadAxisGroups.Select(group => group with { Source = PadAxisChip(Enum.Parse<PadAxis>(group.AxisName)) })],
            Modulating("Mono_PadSettings"), Pad);
        PadModeTabViewModel padMode = new(pad.Settings, pad.Pad);
        MorphCornersTabViewModel morph = new([.. Modulation.Corners], () => _sound.PadMode == PadMode.Morph, () => Change("pad.mode", sound => sound.PadMode = PadMode.Morph), Text)
        {
            Access = MorphAccess,
        };
        ModulationStrip = new ModulationStripViewModel(
        [
            Tab("lfo1", "Mono_Lfo1", lfo1, () => IsUsed(MonoModulationSource.Lfo1), lfo1.Refresh, lfo1.ColorKey),
            Tab("lfo2", "Mono_Lfo2", lfo2, () => IsUsed(MonoModulationSource.Lfo2), lfo2.Refresh, lfo2.ColorKey),
            Tab("modmix", "Mono_TabModMix", modMix, () => ModMixSources.Any(IsUsed) || _sound.ModWheelPitchSemitones > 0.0 || _sound.ModWheelFilterOctaves > 0.0, modMix.Refresh,
                modMix.ColorKey),
            Tab("performance", "Mono_TabPerformance", performance, () => PerformanceSources.Any(IsUsed), performance.Refresh, SourceColorKey(MonoModulationSource.Velocity)),
            new ModulationTabViewModel(this, "matrix", "Mono_TabMatrix", matrix, () => _sound.ModulationSlots.Any(slot => slot.IsActive), tab => ModulationStrip.Select(tab), matrix.Refresh)
            {
                TitleKeyOf = () => IsExpert ? "Mono_TabMatrix" : "Mono_TabBuses",
            },
            Tab("voice", "Vocoder_TabVoice", voice, () => VoiceSources.Any(IsUsed) || (_sound.Vocoder.IsEnabled && _sound.Vocoder.PitchMode != VocoderPitchMode.Keys), voice.Refresh,
                SourceColorKey(MonoModulationSource.VoiceLevel)),
            Tab("pad", "Mono_TabPad", pad, () => _sound.PadAssignments.Any(IsActive) || PadSources.Any(IsUsed), colorKey: SourceColorKey(MonoModulationSource.PadX)),
            Tab("padmode", "PadMode_Tab", padMode, () => padMode.Pad.IsPhysics, colorKey: SourceColorKey(MonoModulationSource.PadX)),
            Tab("morph", "Mono_TabMorph", morph, () => _sound.MorphCorners.Any(corner => corner is not null), morph.Refresh),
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

    private ModulationTabViewModel Tab(string id, string titleKey, object content, Func<bool> isUsed, Action? refresh = null, string colorKey = "Brush.Modulation")
        => new(this, id, titleKey, content, isUsed, tab => ModulationStrip.Select(tab), refresh, colorKey: colorKey);

    private MenuEntryViewModel LinkMenu(string title, Action<double> scale, Action remove) => MenuEntryViewModel.Submenu(title,
    [
        MenuEntryViewModel.Item(Text("Wave_ModMore"), new RelayCommand(() => scale(1.25))),
        MenuEntryViewModel.Item(Text("Wave_ModLess"), new RelayCommand(() => scale(0.8))),
        MenuEntryViewModel.Item(Text("Wave_ModInvert"), new RelayCommand(() => scale(-1.0))),
        MenuEntryViewModel.Item(Text("Wave_ModRemove"), new RelayCommand(remove)),
    ]);

    private string TargetsOf(MonoModulationSource source) => string.Format(CultureInfo.CurrentCulture, Text("Poly_TargetsOf"), SourceName(source));

    private string PadName(PadAxis axis) => string.Format(Culture, Text("Mono_PadAxisSource"), axis);

    private ModulationSourceChipViewModel SourceChip(MonoModulationSource source)
    {
        ModulationSourceChipViewModel chip = new((int)source, SourceName(source), () => IsUsed(source), SourceColorKey(source));
        _sourceChips.Add(chip);
        return chip;
    }

    // Achse als Quelle über ihrer Spalte im Reiter „Pad-Ziele“ (blau).
    private ModulationSourceChipViewModel PadAxisChip(PadAxis axis)
    {
        ModulationSourceChipViewModel chip = new((int)PadSources[(int)axis], PadName(axis),
            () => _sound.PadAssignments.Any(assignment => assignment.Axis == axis && IsActive(assignment)), SourceColorKey(MonoModulationSource.PadX))
        {
            Axis = axis,
        };
        _sourceChips.Add(chip);
        return chip;
    }

    private bool IsUsed(MonoModulationSource source) => _sound.ModulationSlots.Any(slot => slot.IsActive && (slot.Source == source || slot.Via == source));

    private List<ModulationLinkViewModel> LinksFrom(MonoModulationSource source) => Links(slot => slot.Source == source, _ => false);

    private List<ModulationLinkViewModel> Links(Func<MonoModulationSlot, bool> slotFilter, Func<PadAssignment, bool> padFilter)
    {
        List<ModulationLinkViewModel> links = [];
        MonoModulationSlot[] slots = _sound.ModulationSlots;
        for (int index = 0; index < slots.Length; index++)
        {
            MonoModulationSlot slot = slots[index];
            if (!slot.IsActive || !slotFilter(slot))
            {
                continue;
            }

            int slotIndex = index;
            links.Add(new ModulationLinkViewModel(slotIndex, SourceName(slot.Source), DestinationName(slot.Destination),
                slot.Via == MonoModulationSource.None ? string.Empty : "× " + SourceName(slot.Via), slot.Amount, SignedPercent(slot.Amount),
                IsPadSource(slot.Source), () => ShowSlot(slotIndex), () => RemoveSlot(slotIndex), SourceColorKey(slot.Source)));
        }

        // Pad-Ziele (eigene Plätze je Achse): Klick zeigt den Reiter „Pad-Ziele“.
        PadAssignment[] assignments = _sound.PadAssignments;
        for (int index = 0; index < assignments.Length; index++)
        {
            PadAssignment assignment = assignments[index];
            if (!IsActive(assignment) || !padFilter(assignment))
            {
                continue;
            }

            int assignmentIndex = index;
            links.Add(new ModulationLinkViewModel(MonoSynthParameters.ModulationSlotCount + assignmentIndex, PadName(assignment.Axis), DestinationName(assignment.Destination),
                string.Empty, assignment.Amount, SignedPercent(assignment.Amount), true, () => ModulationStrip.Select("pad"),
                () => Modulation.ClearPadAssignment(assignmentIndex), SourceColorKey(MonoModulationSource.PadX)));
        }

        return links;
    }

    // Quellen des gewählten Reiters (für die Hervorhebung der Regler).
    private MonoModulationSource[] SelectedSources() => ModulationStrip?.SelectedTab?.Id switch
    {
        "lfo1" => [MonoModulationSource.Lfo1],
        "lfo2" => [MonoModulationSource.Lfo2],
        "modmix" => ModMixSources,
        "performance" => PerformanceSources,
        "voice" => VoiceSources,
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
    }

    // Dazu Plätze und modulierbare Regler (Hervorhebung beim Reiterwechsel, gewählter Platz).
    private void RefreshModulationViews()
    {
        RefreshModuleSummaries();
        Modulation.RefreshSlots();
        foreach (MonoKnobViewModel knob in SynthSections.Concat(Modulation.Sections).Concat(_vocoder.StripSections)
            .SelectMany(section => section.AllControls).SelectMany(Flatten).OfType<MonoKnobViewModel>().Where(knob => knob.IsModulatable))
        {
            knob.Refresh();
        }
    }

    private static IEnumerable<MonoControlViewModel> Flatten(MonoControlViewModel control)
        => control is MonoSharedSlotViewModel shared ? [shared.Primary, shared.Alternative] : [control];

    // „Säge · 8′“: Form und Fußlage (Oktave 0 = 8′).
    private string DescribeOscillator(int index)
    {
        OscillatorSettings oscillator = _sound.Oscillators[index];
        double feet = 8.0 * Math.Pow(2.0, -oscillator.OctaveOffset);
        string footage = feet.ToString(feet < 1.0 ? "0.##" : "0", Culture) + "′";
        return string.Format(Culture, Text("Mono_DescOscillator"), ShapeName(MonoSynthMorph.ShapeOf(oscillator)), footage);
    }

    private string DescribeMixer()
    {
        int sources = _sound.Oscillators.Count(oscillator => oscillator.Level > 0.0) + (_sound.SubOscillatorLevel > 0.0 ? 1 : 0) + (_sound.NoiseLevel > 0.0 ? 1 : 0);
        return string.Format(Culture, Text("Mono_DescMixer"), sources);
    }

    private string DescribeFilter()
    {
        string detail = _sound.FilterCharacter switch
        {
            FilterCharacter.Ladder => Text("Mono_Slope" + ((SlopeIndex(_sound.FilterSlope) + 1) * 6).ToString(CultureInfo.InvariantCulture)),
            FilterCharacter.Ms => Text("Mono_DescFilterMs"),
            FilterCharacter.Curtis => Text("Mono_Slope24"),
            _ => MorphName(_sound.MultimodeMorph),
        };
        return string.Format(Culture, Text("Mono_DescFilter"), EnumName(_sound.FilterCharacter), detail);
    }

    private string DescribePlay()
    {
        string glide = _sound.GlideMode == GlideMode.Off || _sound.GlideMilliseconds <= 0.0
            ? Text("Mono_DescGlideOff")
            : string.Format(Culture, Text("Mono_DescGlide"), Milliseconds(_sound.GlideMilliseconds), EnumName(_sound.GlideMode));
        return _sound.IsDuoMode ? glide + " · " + Text("Mono_Duo") : glide;
    }
}

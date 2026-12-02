using AF.Mixer.Dsp.Instruments.Pads;
using AF.Mixer.ViewModels.Devices;
using AF.Mixer.ViewModels.Menus;
using CommunityToolkit.Mvvm.Input;

namespace AF.Mixer.ViewModels.Instruments;

/// <summary>
/// Seite „Pads“ nach Variante B der kompakten Oberfläche (wie AF Poly, Wave, Mono, Organ, Keys und der FM-Synth): oben der
/// Signalweg des gewählten Pads mit acht Feldern (Spielen, Ebenen, Tonhöhe, Filter, Charakter, Hüllkurve, Effekte,
/// Ausgang), darunter das Detailfeld, rechts statt des X/Y-Pads die 16 Pads der Bank, unten die Leiste mit Anschlag,
/// Zufall, Mod-Hüllkurve und LFO als Quellen zum Ziehen, den Kit-Reglern der Karte, der Aufnahme und der Matrix (Standard
/// vier, Experte acht Plätze je Pad). Was gerade nicht wirkt, bleibt gesperrt an seinem Platz. Quellenfarben: Anschlag
/// orange, Zufall türkis, Mod-Hüllkurve bernstein, LFO violett, Kit-Regler grün.
/// </summary>
public sealed partial class PadsEditorViewModel : ISoundModulationHost
{
    /// <summary>Plätze der Matrix im Standard-Modus (Experte: alle acht).</summary>
    public const int StandardSlotCount = 4;

    private static readonly double CutoffKnobOctaves = Math.Log2(1_000.0);

    private static readonly string[] LayerGroupKeys = ["Pads_LayerLevel", "Pads_LayerTune", "Pads_LayerPan", "Pads_VelocityLow", "Pads_VelocityHigh", "Pads_Stretch"];

    private static readonly string[] SynthGroupKeys = ["Pads_SynthKind", "Pads_SynthStyle", "Pads_SynthTune", "Pads_SynthDecay", "Pads_SynthTone"];

    private readonly List<PadsMatrixSlotViewModel> _slots = [];
    private int _highlightedSlot = -1;
    private int _pendingLayerSelection = -1;
    private List<InstrumentMacroViewModel>? _kitMacros;
    private List<MonoKnobViewModel>? _liveKnobs;
    private ModulatorViewModel[] _sources = [];

    /// <summary>Die Felder in der Reihenfolge des Signals; das gewählte zeigt das Detailfeld.</summary>
    public SignalPathViewModel SignalPath { get; private set; } = null!;

    /// <summary>Die Leiste unten mit ihren Reitern.</summary>
    public ModulationStripViewModel ModulationStrip { get; private set; } = null!;

    /// <summary>Kästen der acht Module (in der Reihenfolge des Signals).</summary>
    public IReadOnlyList<MonoSectionViewModel> ModuleSections { get; private set; } = [];

    /// <summary>Kästen der Quellen in der Leiste (Anschlag, Zufall, Mod-Hüllkurve, LFO).</summary>
    public IReadOnlyList<MonoSectionViewModel> SourceSections { get; private set; } = [];

    /// <summary>Bedienelemente in den Köpfen der Detailfelder (Ebenen-Wahl, Filterart, Hüllkurve, Stumm, Solo).</summary>
    public IReadOnlyList<MonoControlViewModel> HeadControls { get; private set; } = [];

    /// <summary>Großes Bild des Moduls Ebenen (Chips, Wellenform mit Kanten, Anschlagskarte).</summary>
    public PadsLayerDisplayViewModel LayerDisplay { get; private set; } = null!;

    /// <summary>Großes Bild des Moduls Hüllkurve (zum Ziehen, das Sample dahinter).</summary>
    public PadsEnvelopeDisplayViewModel EnvelopeDisplay { get; private set; } = null!;

    /// <summary>Großes Bild des Moduls Spielen (Spielweise als Zeitstrahl, Choke-Karte der Bank).</summary>
    public PadsPlayDisplayViewModel PlayDisplay { get; private set; } = null!;

    /// <summary>Großes Bild des Moduls Effekte (die Regler der beiden Plätze).</summary>
    public PadsEffectsDisplayViewModel EffectsDisplay { get; private set; } = null!;

    /// <summary>Reiter „Aufnahme“.</summary>
    public PadsRecordingTabViewModel RecordingTab { get; private set; } = null!;

    /// <summary>Alle acht Plätze der Matrix des gewählten Pads.</summary>
    public IReadOnlyList<PadsMatrixSlotViewModel> Slots => _slots;

    /// <summary>Die in dieser Stufe gezeigten Plätze (Standard 4, Experte 8).</summary>
    public IReadOnlyList<PadsMatrixSlotViewModel> VisibleSlots => IsExpert ? _slots : _standardSlots.Get(_slots.Take(StandardSlotCount));

    private readonly StableList<PadsMatrixSlotViewModel> _standardSlots = new();

    /// <summary>Hervorgehobener Platz der Matrix (nach „+ Modulation“ oder Klick auf eine Verbindung), sonst −1.</summary>
    public int HighlightedSlot => _highlightedSlot;

    /// <summary>Die vier Kit-Regler der Gerätekarte (Lautstärke, Tonhöhe, Länge, Helligkeit; automatisierbar).</summary>
    public IReadOnlyList<InstrumentMacroViewModel> KitMacros
    {
        get
        {
            List<InstrumentMacroViewModel> current = [.. PadsMacros.Definitions
                .Select(definition => _card.Macros.FirstOrDefault(macro => macro.Identifier == definition.Identifier)).OfType<InstrumentMacroViewModel>()];
            if (_kitMacros is null || !current.SequenceEqual(_kitMacros))
            {
                _kitMacros = current;
            }

            return _kitMacros;
        }
    }

    /// <summary>Die Quellen der Leiste (Anschlag, Zufall, Mod-Hüllkurve, LFO).</summary>
    public IReadOnlyList<ModulatorViewModel> Sources => _sources;

    internal IEnumerable<MonoSectionViewModel> AllSections => [.. ModuleSections, .. SourceSections];

    private PadModulationSettings ShownModulation => SelectedPad.Modulation ?? DefaultModulation;

    // ---- Modulation der Regler ----

    /// <inheritdoc />
    IReadOnlyList<ModulationLinkViewModel> ISoundModulationHost.LinksTo(IReadOnlyCollection<int> destinations)
        => Links(slot => destinations.Contains((int)slot.Target));

    /// <inheritdoc />
    double ISoundModulationHost.AmountTo(int destination)
        => Math.Clamp(ShownModulation.Slots.Where(slot => slot.IsActive && (int)slot.Target == destination).Sum(slot => KnobTravel(slot.Target, slot.Amount)), -1.0, 1.0);

    /// <inheritdoc />
    string ISoundModulationHost.ColorTo(int destination)
        => ShownModulation.Slots.FirstOrDefault(slot => slot.IsActive && (int)slot.Target == destination) is { } slot ? SourceColorKey(slot.Source) : "Brush.Modulation";

    /// <inheritdoc />
    bool ISoundModulationHost.IsHighlighted(int destination)
    {
        List<PadModulationSlot> slots = ShownModulation.Slots;
        if (ModulationStrip?.SelectedTab?.Id == "matrix")
        {
            return _highlightedSlot >= 0 && _highlightedSlot < slots.Count && slots[_highlightedSlot].IsActive && (int)slots[_highlightedSlot].Target == destination;
        }

        return SelectedSource() is { } source && slots.Any(slot => slot.IsActive && slot.Source == source && (int)slot.Target == destination);
    }

    /// <inheritdoc />
    IReadOnlyList<MenuEntryViewModel> ISoundModulationHost.MenuFor(int destination)
    {
        List<MenuEntryViewModel> entries = [];
        List<PadModulationSlot> slots = ShownModulation.Slots;
        for (int index = 0; index < slots.Count; index++)
        {
            PadModulationSlot slot = slots[index];
            if (!slot.IsActive || (int)slot.Target != destination)
            {
                continue;
            }

            int slotIndex = index;
            entries.Add(MenuEntryViewModel.Submenu(SourceName(slot.Source) + "  " + AmountText(slot.Source, slot.Target, slot.Amount),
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
        PadModulationSource from = (PadModulationSource)ModulationDrop.SourceIdOf(source);
        Assign(from, (PadModulationTarget)destination);
    }

    /// <inheritdoc />
    ModulationDropPlan? ISoundModulationHost.PlanAssign(IModulationDragSource source, int destination)
    {
        PadModulationSource from = (PadModulationSource)ModulationDrop.SourceIdOf(source);
        PadModulationTarget target = (PadModulationTarget)destination;

        // Ein Pad ohne Klang nimmt nichts an (Assign täte nichts).
        return from == PadModulationSource.None || !SelectedPad.HasSound
            ? null
            : new ModulationDropPlan(ShownModulation.Slots.Any(slot => slot.Source == from && slot.Target == target), DefaultAmount(from, target),
                KnobTravel(target, DefaultAmount(from, target)));
    }

    /// <inheritdoc />
    void ISoundModulationHost.AddModulation(int destination)
    {
        int free = FreeSlot();
        if (free < 0)
        {
            ReportStatus(Text(IsExpert ? "Pads_MatrixFull" : "Pads_MatrixFullStandard"));
            return;
        }

        PadModulationTarget target = (PadModulationTarget)destination;
        ChangePad("mod.add" + free.ToString(CultureInfo.InvariantCulture), pad =>
        {
            PadModulationSlot slot = pad.EnsureModulation().EnsureSlot(free);
            slot.Source = PadModulationSource.None;
            slot.Target = target;
            slot.Amount = DefaultAmount(PadModulationSource.Envelope, target);
        });
        ShowSlot(free);
    }

    /// <inheritdoc />
    double ISoundModulationHost.LiveModulation(int destination)
    {
        if (Instrument is not { } instrument || destination < 0)
        {
            return double.NaN;
        }

        PadModulationTarget target = (PadModulationTarget)destination;
        double value = instrument.LiveModulation(_selectedPad, target);
        return double.IsFinite(value) ? LiveTravel(target, value) : double.NaN;
    }

    /// <summary>Meldung in der Statuszeile.</summary>
    internal void ReportStatus(string text) => _services?.ReportStatus(text);

    /// <summary>
    /// Legt eine Quelle auf ein Ziel (Ziehen und Ablegen): erster freier Platz des Pads (Standard unter den ersten vier),
    /// Startstärke je Quelle und Ziel; schon verbunden: nichts.
    /// </summary>
    internal void Assign(PadModulationSource source, PadModulationTarget target)
    {
        if (source == PadModulationSource.None || !SelectedPad.HasSound || ShownModulation.Slots.Any(slot => slot.Source == source && slot.Target == target))
        {
            return;
        }

        int free = FreeSlot();
        if (free < 0)
        {
            ReportStatus(Text(IsExpert ? "Pads_MatrixFull" : "Pads_MatrixFullStandard"));
            return;
        }

        ChangePad("mod.assign", pad =>
        {
            PadModulationSlot slot = pad.EnsureModulation().EnsureSlot(free);
            slot.Source = source;
            slot.Target = target;
            slot.Amount = DefaultAmount(source, target);
        });
    }

    /// <summary>Zeigt einen Platz in der Matrix (Reiter „Matrix“, Platz hervorgehoben).</summary>
    internal void ShowSlot(int slotIndex)
    {
        _highlightedSlot = slotIndex;
        ModulationStrip.Select("matrix");
        RefreshModulationViews();
    }

    internal void ScaleSlot(int slotIndex, double factor)
        => ChangePad("mod.slot" + slotIndex.ToString(CultureInfo.InvariantCulture) + ".amount", pad =>
        {
            PadModulationSlot slot = pad.EnsureModulation().EnsureSlot(slotIndex);
            slot.Amount = Math.Clamp(Math.Round(slot.Amount * factor, 3), -1.0, 1.0);
        });

    internal void RemoveSlot(int slotIndex)
    {
        if (_highlightedSlot == slotIndex)
        {
            _highlightedSlot = -1;
        }

        ChangePad("mod.remove", pad =>
        {
            if (pad.Modulation is { } modulation && slotIndex < modulation.Slots.Count)
            {
                modulation.Slots[slotIndex] = new PadModulationSlot();
            }
        });
    }

    /// <summary>Hörbare, aber nicht übertriebene Startstärke je Quelle und Ziel.</summary>
    internal static double DefaultAmount(PadModulationSource source, PadModulationTarget target) => (source, target) switch
    {
        (PadModulationSource.Envelope, PadModulationTarget.Pitch) => 0.5,
        (_, PadModulationTarget.Pitch) => source == PadModulationSource.Velocity ? 0.1 : 0.02,
        (PadModulationSource.Random, PadModulationTarget.Start) => 0.05,
        (_, PadModulationTarget.Start) => 0.2,
        (PadModulationSource.Random, PadModulationTarget.Length) => 0.1,
        (_, PadModulationTarget.Length) => 0.3,
        (PadModulationSource.Random, PadModulationTarget.Cutoff) => 0.1,
        (PadModulationSource.Lfo, PadModulationTarget.Cutoff) => 0.17,
        (PadModulationSource.Envelope, PadModulationTarget.Cutoff) => 0.33,
        (_, PadModulationTarget.Cutoff) => 0.25,
        (PadModulationSource.Random, PadModulationTarget.Level) => 0.125,
        (_, PadModulationTarget.Level) => 0.25,
        (PadModulationSource.Lfo, PadModulationTarget.Pan) => 0.5,
        (_, PadModulationTarget.Pan) => 0.3,
        _ => 0.3,
    };

    /// <summary>Farbe einer Quelle (Ressourcenschlüssel).</summary>
    internal static string SourceColorKey(PadModulationSource source) => source switch
    {
        PadModulationSource.Velocity => "Brush.Track.Orange",
        PadModulationSource.Random => "Brush.Track.Teal",
        PadModulationSource.Envelope => "Brush.Track.Amber",
        PadModulationSource.Lfo => "Brush.Track.Violet",
        _ => "Brush.Modulation",
    };

    /// <summary>Name einer Quelle („Anschlag“).</summary>
    internal string SourceName(PadModulationSource source) => source == PadModulationSource.None ? "—" : EnumName(source);

    /// <summary>Name eines Ziels („Tonhöhe“).</summary>
    internal string TargetName(PadModulationTarget target) => EnumName(target);

    /// <summary>Stärke in der Einheit des Ziels („+12,0 HT“, „+1,5 Okt.“, „±3,0 dB“ beim Zufall).</summary>
    internal string AmountText(PadModulationSource source, PadModulationTarget target, double amount)
    {
        string text = target switch
        {
            PadModulationTarget.Pitch => SemitonesFine(amount * PadModulationSettings.PitchRange),
            PadModulationTarget.Cutoff => Octaves(amount * PadModulationSettings.CutoffRange),
            PadModulationTarget.Level => Decibels(amount * PadModulationSettings.LevelRange),
            _ => SignedPercent(amount),
        };
        return source == PadModulationSource.Random && text.Length > 0 && text[0] is '+' or '−' ? "±" + text[1..] : text;
    }

    // Anteil des Reglerwegs, den eine Stärke ausmacht (Tonhöhe ±36 HT, Frequenz 20 Hz – 20 kHz, Pegel 48 dB, Panorama ±1).
    private static double KnobTravel(PadModulationTarget target, double amount) => target switch
    {
        PadModulationTarget.Pitch => amount * PadModulationSettings.PitchRange / 72.0,
        PadModulationTarget.Cutoff => amount * PadModulationSettings.CutoffRange / CutoffKnobOctaves,
        PadModulationTarget.Level => amount * PadModulationSettings.LevelRange / 48.0,
        PadModulationTarget.Pan => amount / 2.0,
        PadModulationTarget.Length => Math.Log(Math.Max(0.05, 1.0 + amount)) / Math.Log(1_000.0),
        _ => amount,
    };

    // Dasselbe für einen Wert in der Einheit des Ziels (aus der Engine).
    private static double LiveTravel(PadModulationTarget target, double value) => target switch
    {
        PadModulationTarget.Pitch => value / 72.0,
        PadModulationTarget.Cutoff => value / CutoffKnobOctaves,
        PadModulationTarget.Level => value / 48.0,
        PadModulationTarget.Pan => value / 2.0,
        PadModulationTarget.Length => Math.Log(Math.Max(0.05, 1.0 + value)) / Math.Log(1_000.0),
        _ => value,
    };

    // Erster unbelegter Platz unter den gezeigten (−1 = alle belegt).
    private int FreeSlot()
    {
        int free = ShownModulation.FirstFreeSlot();
        return free < 0 || (!IsExpert && free >= StandardSlotCount) ? -1 : free;
    }

    private PadModulationSource? SelectedSource() => ModulationStrip?.SelectedTab?.Id switch
    {
        "velocity" => PadModulationSource.Velocity,
        "random" => PadModulationSource.Random,
        "envelope" => PadModulationSource.Envelope,
        "lfo" => PadModulationSource.Lfo,
        _ => null,
    };

    private bool IsUsed(PadModulationSource source) => ShownModulation.Uses(source);

    private List<ModulationLinkViewModel> LinksFrom(PadModulationSource source) => Links(slot => slot.Source == source);

    private List<ModulationLinkViewModel> Links(Func<PadModulationSlot, bool> predicate)
    {
        List<ModulationLinkViewModel> links = [];
        List<PadModulationSlot> slots = ShownModulation.Slots;
        for (int index = 0; index < slots.Count; index++)
        {
            PadModulationSlot slot = slots[index];
            if (!slot.IsActive || !predicate(slot))
            {
                continue;
            }

            int slotIndex = index;
            links.Add(new ModulationLinkViewModel(slotIndex, SourceName(slot.Source), TargetName(slot.Target), string.Empty, slot.Amount,
                AmountText(slot.Source, slot.Target, slot.Amount), false, () => ShowSlot(slotIndex), () => RemoveSlot(slotIndex), SourceColorKey(slot.Source)));
        }

        return links;
    }

    // ---- Aufbau ----

    private void BuildModules()
    {
        HeadControls = BuildHeads();
        MonoSectionViewModel play = BuildPlaySection();
        MonoSectionViewModel layers = BuildLayerSection();
        MonoSectionViewModel pitch = BuildPitchSection();
        MonoSectionViewModel filter = BuildFilterSection();
        MonoSectionViewModel character = BuildCharacterSection();
        MonoSectionViewModel envelope = BuildEnvelopeSection();
        MonoSectionViewModel effects = BuildEffectsSection();
        MonoSectionViewModel output = BuildOutputSection();
        ModuleSections = [play, layers, pitch, filter, character, envelope, effects, output];
        MonoSectionViewModel velocity = BuildVelocitySection();
        MonoSectionViewModel random = Section(_padEditor, "Pads_SectionRandom", []);
        MonoSectionViewModel modEnvelope = BuildModEnvelopeSection();
        MonoSectionViewModel lfo = BuildLfoSection();
        SourceSections = [velocity, random, modEnvelope, lfo];
        LayerDisplay = new PadsLayerDisplayViewModel(this);
        EnvelopeDisplay = new PadsEnvelopeDisplayViewModel(this);
        PlayDisplay = new PadsPlayDisplayViewModel(this);
        EffectsDisplay = new PadsEffectsDisplayViewModel(this);
        RecordingTab = new PadsRecordingTabViewModel(this);
        for (int index = 0; index < PadModulationSettings.SlotCount; index++)
        {
            _slots.Add(CreateSlot(index));
        }

        static MonoControlViewModel Control(MonoSectionViewModel section, string labelKey) => section.AllControls.First(control => control.LabelKey == labelKey);
        MonoControlViewModel Head(string labelKey) => HeadControls.First(control => control.LabelKey == labelKey);
        SoundModuleViewModel Module(string id, MonoSectionViewModel section, MonoControlViewModel[] primary, Func<ModuleVisualData> visual, Func<string> describe,
            PadModulationTarget[] targets, object? display = null, IReadOnlyList<MonoControlViewModel>? head = null, Func<string?>? tileValue = null, Func<string>? tileCaption = null)
            => new(_padEditor, id, "Pads_Module" + char.ToUpperInvariant(id[0]) + id[1..], section, primary, new ModuleVisualViewModel(visual), describe,
                [.. targets.Select(target => (int)target)], null, module => SignalPath.Select(module))
            {
                Display = display,
                HeadControls = head ?? [],
                TileValueOf = tileValue,
                TileCaptionOf = tileCaption,
            };

        SignalPath = new SignalPathViewModel(
        [
            Module("play", play, [], () => PadsModuleVisuals.Play(SelectedPad), DescribePlay, [], PlayDisplay,
                tileValue: () => EnumName(SelectedPad.PlayMode), tileCaption: PlayCaption),
            Module("layers", layers, [], () => PadsModuleVisuals.Waveform(_waveform), DescribeLayers, [PadModulationTarget.Start], LayerDisplay, [Head("Pads_LayerMode")],
                tileValue: () => SelectedPad.HasSound ? LayerCountText(SelectedPad.Layers.Count) : Text("Pads_EmptyPad"),
                tileCaption: () => SelectedPad.HasSound ? EnumName(SelectedPad.LayerMode) : string.Empty)
                .WithGroups(
                [
                    ("Pads_GroupLayer", [.. LayerGroupKeys.Select(key => Control(layers, key))]),
                    ("Pads_GroupSynth", [.. SynthGroupKeys.Select(key => Control(layers, key))]),
                ]),
            Module("pitch", pitch, [Control(pitch, "Pads_Pitch")], () => PadsModuleVisuals.Pitch(SelectedPad), DescribePitch, [PadModulationTarget.Pitch]),
            Module("filter", filter, [Control(filter, "Pads_Cutoff"), Control(filter, "Pads_Resonance")], () => PadsModuleVisuals.Filter(SelectedPad), DescribeFilter,
                [PadModulationTarget.Cutoff, PadModulationTarget.Resonance], head: [Head("Pads_FilterType")]),
            Module("character", character, [Control(character, "Pads_Drive"), Control(character, "Pads_BitDepth")], () => PadsModuleVisuals.Character(SelectedPad), DescribeCharacter,
                [PadModulationTarget.Drive]),
            Module("envelope", envelope, [Control(envelope, "Pads_Attack"), Control(envelope, "Pads_Decay")], () => PadsModuleVisuals.Envelope(SelectedPad), DescribeEnvelope,
                [PadModulationTarget.Length], EnvelopeDisplay, [Head("Pads_EnvelopeMode")]),
            Module("effects", effects, [], () => PadsModuleVisuals.Effects(SelectedPad), DescribeEffects, [], EffectsDisplay,
                tileValue: EffectsText, tileCaption: () => string.Format(Culture, Text("Pads_EffectsUsed"), SelectedPad.Effects.Count, PadSettings.MaximumEffects)),
            Module("output", output, [Control(output, "Pads_Level"), Control(output, "Pads_Pan")], () => PadsModuleVisuals.Output(SelectedPad), DescribeOutput,
                [PadModulationTarget.Level, PadModulationTarget.Pan], head: [Head("Pads_Mute"), Head("Pads_Solo")]),
        ]);
        SignalPath.Select("layers");

        ModulatorViewModel Source(PadModulationSource source, MonoSectionViewModel section, Func<ModuleVisualData> visual)
            => new((int)source, SourceName(source), string.Format(Culture, Text("Poly_TargetsOf"), SourceName(source)), section, new ModuleVisualViewModel(visual),
                () => LinksFrom(source), SourceColorKey(source));
        _sources =
        [
            Source(PadModulationSource.Velocity, velocity, () => PadsModuleVisuals.VelocityCurve(SelectedPad)),
            Source(PadModulationSource.Random, random, PadsModuleVisuals.RandomDots),
            Source(PadModulationSource.Envelope, modEnvelope, () => PadsModuleVisuals.ModEnvelope(ShownModulation)),
            Source(PadModulationSource.Lfo, lfo, () => PadsModuleVisuals.Lfo(ShownModulation)),
        ];
        ModulationGroupViewModel kit = new([], [], "Pads_KitHint", Text, () => KitMacros);
        ModulationMatrixViewModel matrix = new([.. _slots], () => VisibleSlots.Count(slot => slot.IsUsed), Text, () => VisibleSlots);
        ModulationStrip = new ModulationStripViewModel(
        [
            Tab("velocity", "Pads_TabVelocity", _sources[0], () => IsUsed(PadModulationSource.Velocity) || SelectedPad.VelocityToFilter > 0.0, _sources[0].Refresh,
                SourceColorKey(PadModulationSource.Velocity)),
            Tab("random", "Pads_TabRandom", _sources[1], () => IsUsed(PadModulationSource.Random), _sources[1].Refresh, SourceColorKey(PadModulationSource.Random)),
            Tab("envelope", "Pads_TabModEnvelope", _sources[2], () => IsUsed(PadModulationSource.Envelope), _sources[2].Refresh, SourceColorKey(PadModulationSource.Envelope)),
            Tab("lfo", "Pads_TabLfo", _sources[3], () => IsUsed(PadModulationSource.Lfo), _sources[3].Refresh, SourceColorKey(PadModulationSource.Lfo)),
            Tab("kit", "Pads_TabKit", kit, () => Definition.InstrumentMacros.Count > 0, kit.Refresh, "Brush.Track.Green"),
            Tab("recording", "Pads_TabRecording", RecordingTab, () => IsRecording, RecordingTab.Refresh),
            Tab("matrix", "Pads_TabMatrix", matrix, () => ShownModulation.HasActiveSlots, matrix.Refresh),
        ]);
        ModulationStrip.Select("velocity");
        ModulationStrip.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(ModulationStripViewModel.SelectedTab))
            {
                RefreshModulationViews();
            }
        };
    }

    private ModulationTabViewModel Tab(string id, string titleKey, object content, Func<bool> isUsed, Action? refresh = null, string colorKey = "Brush.Modulation")
        => new(_padEditor, id, titleKey, content, isUsed, tab => ModulationStrip.Select(tab), refresh, null, colorKey);

    // Ein Platz der Matrix: Quelle, Ziel, Stärke (in der Einheit des Ziels), Leeren.
    private PadsMatrixSlotViewModel CreateSlot(int index)
    {
        PadModulationSource[] sources = Enum.GetValues<PadModulationSource>();
        PadModulationTarget[] targets = Enum.GetValues<PadModulationTarget>();
        PadModulationSlot Read(PadSettings pad) => (pad.Modulation ?? DefaultModulation).SlotAt(index);
        string prefix = "mod.slot" + index.ToString(CultureInfo.InvariantCulture) + ".";
        MonoChoiceViewModel source = new(_padEditor, "Pads_SlotSource", sound => (int)Read((PadSettings)sound).Source, (sound, value) =>
            {
                PadModulationSlot slot = ((PadSettings)sound).EnsureModulation().EnsureSlot(index);
                slot.Source = sources[value];
                if (slot.Amount == 0.0 && slot.Source != PadModulationSource.None)
                {
                    slot.Amount = DefaultAmount(slot.Source, slot.Target);
                }
            }, sources.Length, value => SourceName(sources[value]), MonoControlLevel.Standard, null, null, prefix + "source");
        MonoChoiceViewModel target = new(_padEditor, "Pads_SlotTarget", sound => (int)Read((PadSettings)sound).Target, (sound, value) =>
            {
                PadModulationSlot slot = ((PadSettings)sound).EnsureModulation().EnsureSlot(index);
                slot.Target = targets[value];
                if (slot.Amount == 0.0)
                {
                    slot.Amount = DefaultAmount(slot.Source, slot.Target);
                }
            }, targets.Length, value => TargetName(targets[value]), MonoControlLevel.Standard, null, null, prefix + "target");
        MonoKnobViewModel amount = new(_padEditor, "Pads_SlotAmount", sound => Read((PadSettings)sound).Amount,
            (sound, value) => ((PadSettings)sound).EnsureModulation().EnsureSlot(index).Amount = value, new MonoKnobScale(-1.0, 1.0, Step: 0.005),
            value => AmountText(ShownModulation.SlotAt(index).Source, ShownModulation.SlotAt(index).Target, value), MonoControlLevel.Standard, null, null, prefix + "amount");
        MonoControlViewModel[] controls = [source, target, amount];
        foreach (MonoControlViewModel control in controls)
        {
            control.Requires(sound => ((PadSettings)sound).HasSound, "Pads_ReasonEmptyPad", "Pads_FixAddSynthLayer", sound => AddSynthLayer((PadSettings)sound));
        }

        return new PadsMatrixSlotViewModel(this, index, source, target, amount);
    }

    // ---- Beschreibungen (Zeile im Kopf des Detailfelds) und Werte der Felder ----

    private string PadPrefix => string.Format(Culture, Text("Pads_DescPad"), _selectedPad + 1, Pads[_selectedPad].Name);

    private string DescribePlay()
    {
        PadSettings pad = SelectedPad;
        string text = PadPrefix + " · " + EnumName(pad.PlayMode) + " · " + EnumName(pad.Articulation);
        return pad.ChokeGroup > 0 ? text + " · C" + pad.ChokeGroup.ToString(CultureInfo.InvariantCulture) : text;
    }

    private string PlayCaption()
    {
        PadSettings pad = SelectedPad;
        string articulation = pad.Articulation == PadArticulation.Roll
            ? EnumName(pad.Articulation) + " 1/" + pad.RollDivision.ToString(CultureInfo.InvariantCulture)
            : EnumName(pad.Articulation);
        return pad.ChokeGroup > 0 ? articulation + " · C" + pad.ChokeGroup.ToString(CultureInfo.InvariantCulture) : articulation;
    }

    private string DescribeLayers()
    {
        PadSettings pad = SelectedPad;
        if (SelectedLayer is not { } layer)
        {
            return PadPrefix + " · " + Text("Pads_EmptyPad");
        }

        string range = pad.LayerMode == PadLayerMode.Velocity
            ? " · " + string.Format(Culture, Text("Pads_DescVelocityRange"), layer.VelocityLow, layer.VelocityHigh)
            : string.Empty;
        return PadPrefix + " · " + string.Format(Culture, Text("Pads_DescLayer"), _selectedLayer + 1, pad.Layers.Count) + ": "
            + LayerDisplay.SourceText + range;
    }

    private string DescribePitch()
    {
        PadSettings pad = SelectedPad;
        return PadPrefix + " · " + Semitones(pad.TuneSemitones) + (pad.FineCents != 0.0 ? " " + Cents(pad.FineCents) : string.Empty) + " · " + NoteName(pad.NoteNumber);
    }

    private string DescribeFilter()
    {
        PadSettings pad = SelectedPad;
        return pad.FilterType == PadFilterType.Off
            ? PadPrefix + " · " + Text("Pads_DescFilterOff")
            : PadPrefix + " · " + EnumName(pad.FilterType) + " · " + Hertz(pad.CutoffHz) + " · " + Percent(pad.Resonance);
    }

    private string DescribeCharacter()
    {
        PadSettings pad = SelectedPad;
        return PadPrefix + " · " + Text("Pads_Drive") + " " + Percent(pad.Drive) + " · " + Text("Pads_BitDepth") + " "
            + (pad.BitDepth == 0 ? Text("Pads_BitsOff") : Count(pad.BitDepth) + " Bit");
    }

    private string DescribeEnvelope() => PadPrefix + " · " + EnvelopeDisplay.SummaryText;

    private string DescribeEffects() => PadPrefix + " · " + EffectsText();

    private string DescribeOutput()
    {
        PadSettings pad = SelectedPad;
        string target = pad.OutputBus == 0 ? Text("Pads_OutputSum") : string.Format(Culture, Text("Pads_BusName"), pad.OutputBus);
        return PadPrefix + " · " + Decibels(pad.LevelDecibels) + " · " + PanText(pad.Pan) + " · " + target;
    }

    private string EffectsText()
    {
        List<PadEffectSettings> effects = SelectedPad.Effects;
        return effects.Count == 0 ? Text("Pads_EffectNone")
            : string.Join(" · ", effects.Select(effect => Dsp.Effects.EffectCatalog.Find(effect.Kind)?.Name.ForCulture(Culture) ?? effect.Kind));
    }

    private string LayerCountText(int count) => count == 1 ? Text("Pads_OneLayer") : string.Format(Culture, Text("Pads_LayerCount"), count);

    // ---- Auffrischen ----

    // Module, Bilder, Reiter und Plätze neu lesen (nach jeder Änderung und beim Wechsel des Pads).
    private void RefreshModules()
    {
        if (SignalPath is null)
        {
            return;
        }

        foreach (MonoSectionViewModel section in AllSections)
        {
            section.Refresh();
        }

        LayerDisplay.Refresh();
        EnvelopeDisplay.Refresh();
        PlayDisplay.Refresh();
        EffectsDisplay.Refresh();
        RefreshModulationViews();
    }

    // Felder, Reiter, Plätze und modulierbare Regler (Hervorhebung beim Reiterwechsel, gewählter Platz).
    private void RefreshModulationViews()
    {
        SignalPath?.Refresh();
        ModulationStrip?.Refresh();
        foreach (PadsMatrixSlotViewModel slot in _slots)
        {
            slot.Refresh();
        }

        foreach (MonoKnobViewModel knob in LiveKnobs.Where(knob => knob.IsModulatable))
        {
            knob.Refresh();
        }

        OnPropertyChanged(nameof(VisibleSlots));
        OnPropertyChanged(nameof(KitMacros));
    }

    // Alle Regler der Module und Quellen (auch die beiden Hälften gemeinsamer Plätze).
    private List<MonoKnobViewModel> LiveKnobs => _liveKnobs ??= [.. AllSections.SelectMany(section => section.AllControls)
        .SelectMany(control => control is MonoSharedSlotViewModel shared ? [shared.Primary, shared.Alternative] : (IEnumerable<MonoControlViewModel>)[control])
        .OfType<MonoKnobViewModel>().Distinct()];

    // Nach einer Lösung „+ Synth-Ebene“: die neue Ebene wählen.
    private void ApplyPendingLayerSelection()
    {
        if (_pendingLayerSelection >= 0)
        {
            int layer = _pendingLayerSelection;
            _pendingLayerSelection = -1;
            SelectedLayerIndex = layer;
        }
    }

    // Was gerade klingt, als wandernder Punkt auf den modulierten Reglern (aus RefreshLive).
    private void RefreshLiveModulation()
    {
        if (SignalPath is null || IsBeginner)
        {
            return;
        }

        long now = Environment.TickCount64;
        foreach (MonoKnobViewModel knob in LiveKnobs.Where(knob => knob.IsModulatable))
        {
            knob.UpdateLive(now);
        }
    }
}

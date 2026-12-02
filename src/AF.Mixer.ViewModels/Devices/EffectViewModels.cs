using System.Collections.ObjectModel;
using AF.Mixer.Dsp.Analysis;
using AF.Mixer.Dsp.Effects;
using AF.Mixer.Engine.Effects;
using AF.Mixer.Model;
using AF.Mixer.ViewModels.Menus;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AF.Mixer.ViewModels.Devices;

/// <summary>Ein Regler (oder eine Auswahl) eines Effekts.</summary>
public sealed class EffectParameterViewModel : ObservableObject
{
    private readonly EffectViewModel _effect;
    private IReadOnlyList<MenuEntryViewModel> _choiceMenu = [];

    /// <summary>Erzeugt den Regler.</summary>
    public EffectParameterViewModel(EffectViewModel effect, EffectParameterInfo parameterInfo)
    {
        _effect = effect;
        Info = parameterInfo;
        RebuildChoiceMenu();
    }

    /// <summary>Beschreibung aus dem Effekt.</summary>
    public EffectParameterInfo Info { get; }

    /// <summary>Name in der aktuellen Sprache.</summary>
    public string Name => Info.Name.ForCulture(_effect.Culture);

    /// <summary>True für Auswahl-Parameter (Menü statt Drehregler).</summary>
    public bool IsChoice => Info.Unit == ParameterUnit.Choice;

    /// <summary>True für Drehregler.</summary>
    public bool IsKnob => !IsChoice;

    /// <summary>Schalter (zwei Zustände, z. B. ein Plugin-Ein/Aus): Schalter statt Drehregler.</summary>
    public bool IsToggle => Info.IsToggle;

    /// <summary>Wertebogen ab der Mitte (Bereich um null, z. B. ±12 dB).</summary>
    public bool IsBipolar => Info.Minimum < 0 && Info.Maximum > 0 && Info.Unit != ParameterUnit.Choice;

    /// <summary>Drehregler zeigen (alles, was kein Schalter ist).</summary>
    public bool IsRotary => !Info.IsToggle;

    /// <summary>Schalterstellung (oberer Wert = an).</summary>
    public bool IsOn
    {
        get => KnobPosition >= 0.5;
        set => KnobPosition = value ? 1.0 : 0.0;
    }

    /// <summary>Gespeicherter Wert.</summary>
    public double Value => _effect.Owner.AutomatedParameterValue(_effect, Info.Identifier)
        ?? Info.Clamp(_effect.Definition.Parameters.TryGetValue(Info.Identifier, out double storedValue) ? storedValue : Info.DefaultValue);

    /// <summary>Schlüssel als Ziel für Automation und Modulatoren.</summary>
    public string TargetKey => Model.RoutingKeys.EffectParameter(_effect.Definition.Identifier, Info.Identifier);

    /// <summary>True, wenn ein Modulator den Regler bewegt (violetter Punkt).</summary>
    public bool IsModulated => _effect.Target.Modulators?.Any(modulator => modulator.IsEnabled && modulator.Targets.Any(target => target.TargetKey == TargetKey)) ?? false;

    private double _liveKnobPosition = double.NaN;

    /// <summary>Stellung 0 … 1, die ein LFO gerade spielt; NaN ohne LFO. Die Ansicht zeigt sie als wandernden Punkt.</summary>
    public double LiveKnobPosition => _liveKnobPosition;

    /// <summary>True, solange ein LFO den Regler führt.</summary>
    public bool HasLiveMotion => !double.IsNaN(_liveKnobPosition);

    /// <summary>Übernimmt den Wert, den ein LFO gerade spielt (null: keiner).</summary>
    internal void UpdateLive(double? modulatedValue)
    {
        double live = modulatedValue is double value && IsRotary && double.IsFinite(value) ? Math.Clamp(Info.ToNormalized(Info.Clamp(value)), 0.0, 1.0) : double.NaN;
        bool hadLive = HasLiveMotion;
        if (hadLive == !double.IsNaN(live) && (double.IsNaN(live) || Math.Abs(live - _liveKnobPosition) < 0.002))
        {
            return;
        }

        _liveKnobPosition = live;
        OnPropertyChanged(nameof(LiveKnobPosition));
        if (hadLive != HasLiveMotion)
        {
            OnPropertyChanged(nameof(HasLiveMotion));
        }
    }

    /// <summary>True, wenn eine Automationskurve den Regler steuert.</summary>
    public bool IsAutomated => _effect.Owner.AutomatedParameterValue(_effect, Info.Identifier) is not null;

    /// <summary>Kontextmenü: Modulator zuweisen, Automation zeigen.</summary>
    public IReadOnlyList<MenuEntryViewModel> ContextMenu => _effect.IsPlugin
        ? [MenuEntryViewModel.Item(_effect.PinMenuTitle(Info.Identifier), new CommunityToolkit.Mvvm.Input.RelayCommand(() => _effect.TogglePluginPin(Info.Identifier))), MenuEntryViewModel.Separator(), .. _effect.Owner.BuildParameterMenu(_effect.Target, TargetKey)]
        : _effect.Owner.BuildParameterMenu(_effect.Target, TargetKey);

    /// <summary>Reglerstellung 0 bis 1 (logarithmisch bei Frequenzen und Zeiten).</summary>
    public double KnobPosition
    {
        get => Info.ToNormalized(Value);
        set
        {
            double newValue = Info.FromNormalized(value);
            if (Math.Abs(newValue - Value) > 1e-9)
            {
                _effect.Owner.ChangeParameter(_effect.Definition, Info.Identifier, newValue);
            }
        }
    }

    /// <summary>Reglerstellung des Standardwerts (Doppelklick).</summary>
    public double DefaultKnobPosition => Info.ToNormalized(Info.DefaultValue);

    /// <summary>Wert mit Einheit.</summary>
    public string ValueText => _effect.PluginValueText(Info, Value) ?? Info.Format(Value, _effect.Culture);

    /// <summary>Auswahlmenü (nur bei <see cref="IsChoice"/>).</summary>
    public IReadOnlyList<MenuEntryViewModel> ChoiceMenu
    {
        get => _choiceMenu;
        private set => SetProperty(ref _choiceMenu, value);
    }

    /// <summary>Nur die Beschriftung neu lesen.</summary>
    public void RefreshValueText() => OnPropertyChanged(nameof(ValueText));

    /// <summary>Liest den Wert neu (nach Rückgängig, Preset, Sprachwechsel).</summary>
    public void Refresh()
    {
        OnPropertyChanged(nameof(KnobPosition));
        OnPropertyChanged(nameof(IsOn));
        OnPropertyChanged(nameof(ValueText));
        OnPropertyChanged(nameof(Name));
        OnPropertyChanged(nameof(IsModulated));
        OnPropertyChanged(nameof(IsAutomated));
        OnPropertyChanged(nameof(ContextMenu));
        RebuildChoiceMenu();
    }

    private void RebuildChoiceMenu()
    {
        if (!IsChoice || Info.Choices is null)
        {
            return;
        }

        int selectedIndex = (int)Value;
        ChoiceMenu = [.. Info.Choices.Select((choiceName, choiceIndex) => MenuEntryViewModel.Item(
            choiceName.ForCulture(_effect.Culture),
            new RelayCommand(() => _effect.Owner.ChangeParameter(_effect.Definition, Info.Identifier, choiceIndex)),
            choiceIndex == selectedIndex))];
    }
}

/// <summary>Ein Effekt in einer Kette: Regler, Umgehen, Presets, Reihenfolge und Gain-Reduction-Anzeige.</summary>
public sealed partial class EffectViewModel : ObservableObject
{
    /// <summary>Größte angezeigte Pegelreduktion in dB (Anzeige voll).</summary>
    public const double GainReductionDisplayRangeDecibels = 24.0;

    private double _gainReductionPosition;
    private string _gainReductionText = string.Empty;
    private string _tunerNoteText = "–";
    private string _tunerDetailText = string.Empty;
    private double _tunerCentsPosition = 0.5;
    private bool _isTunerInTune;
    private long _lastTunerAnalysis;
    private IReadOnlyList<MenuEntryViewModel> _presetMenu = [];

    /// <summary>Erzeugt das Modell.</summary>
    public EffectViewModel(DevicesViewModel owner, DeviceTargetViewModel target, EffectDefinition definition, EffectKindInfo kindInfo)
    {
        Owner = owner;
        Target = target;
        Definition = definition;
        KindInfo = kindInfo;
        IReadOnlyList<EffectParameterInfo> parameterInfos = Instance?.Parameters ?? kindInfo.ResolveParameters();
        Parameters = [.. parameterInfos.Select(parameterInfo => new EffectParameterViewModel(this, parameterInfo))];
        RemoveCommand = new RelayCommand(() => Owner.RemoveEffect(Target, Definition));
        MoveUpCommand = new RelayCommand(() => Owner.MoveEffect(Target, Definition, -1));
        MoveDownCommand = new RelayCommand(() => Owner.MoveEffect(Target, Definition, +1));
        RebuildPresetMenu();
        foreach (EffectParameterViewModel parameter in Parameters)
        {
            parameter.PropertyChanged += (_, changeArguments) =>
            {
                if (changeArguments.PropertyName != nameof(EffectParameterViewModel.KnobPosition))
                {
                    return;
                }

                if (IsEqualizer)
                {
                    OnPropertyChanged(nameof(ResponseCurve));
                    OnPropertyChanged(nameof(EqBands));
                }

                InvalidateDisplay();
            };
        }
    }

    /// <summary>Frequenzen der EQ-Kurve und des Spektrums (logarithmisch 20 Hz … 20 kHz).</summary>
    public static IReadOnlyList<double> CurveFrequencies { get; } = [.. Enumerable.Range(0, 96).Select(pointIndex => 20.0 * Math.Pow(1_000.0, pointIndex / 95.0))];

    /// <summary>True für den Equalizer (Kurve mit ziehbaren Punkten und Spektrum).</summary>
    public bool IsEqualizer => KindInfo.Identifier == EqualizerEffect.Kind;

    /// <summary>Frequenzgang des Equalizers in dB an <see cref="CurveFrequencies"/>.</summary>
    public IReadOnlyList<double> ResponseCurve
    {
        get
        {
            if (!IsEqualizer)
            {
                return [];
            }

            double[] frequencies = [.. CurveFrequencies];
            double[] response = new double[frequencies.Length];
            EqualizerEffect.ComputeResponse(ParameterValue, 48_000.0, frequencies, response);
            return response;
        }
    }

    /// <summary>Spektrum hinter dem Equalizer in dB an <see cref="CurveFrequencies"/>.</summary>
    public IReadOnlyList<double> Spectrum { get; private set; } = [];

    /// <summary>Ziehbare Punkte des Equalizers (Tiefensperre, Tiefen, Mitten, Höhen, Höhensperre).</summary>
    public IReadOnlyList<EqBandPoint> EqBands => !IsEqualizer
        ? []
        :
        [
            new("lowCut", null, ParameterValue("lowCut"), 0.0),
            new("lowFrequency", "lowGain", ParameterValue("lowFrequency"), ParameterValue("lowGain")),
            new("midFrequency", "midGain", ParameterValue("midFrequency"), ParameterValue("midGain")),
            new("highFrequency", "highGain", ParameterValue("highFrequency"), ParameterValue("highGain")),
            new("highCut", null, ParameterValue("highCut"), 0.0),
        ];

    /// <summary>Verschiebt einen EQ-Punkt (Frequenz und, falls vorhanden, Verstärkung) als Rückgängig-Schritt.</summary>
    public void MoveEqBand(EqBandPoint band, double frequencyHz, double gainDecibels)
    {
        ArgumentNullException.ThrowIfNull(band);
        Dictionary<string, double> values = new(StringComparer.Ordinal)
        {
            [band.FrequencyIdentifier] = FindInfo(band.FrequencyIdentifier)?.Clamp(frequencyHz) ?? frequencyHz,
        };
        if (band.GainIdentifier is string gainIdentifier)
        {
            values[gainIdentifier] = FindInfo(gainIdentifier)?.Clamp(gainDecibels) ?? gainDecibels;
        }

        // Frequenz und Verstärkung eines Punkts sind ein Rückgängig-Schritt je Zug.
        Owner.ChangeParameters(Definition, values);
        Refresh();
    }

    /// <summary>Holt das Spektrum aus der Engine (nur Equalizer, wenn sichtbar).</summary>
    public void RefreshSpectrum(Dsp.Analysis.SpectrumAnalyzer analyzer, double sampleRate)
    {
        ArgumentNullException.ThrowIfNull(analyzer);
        if (Instance is not EqualizerEffect equalizer)
        {
            return;
        }

        double[] frequencies = [.. CurveFrequencies];
        double[] levels = new double[frequencies.Length];
        analyzer.Analyze(equalizer.OutputTap, sampleRate, frequencies, levels);
        Spectrum = levels;
        OnPropertyChanged(nameof(Spectrum));
    }

    private EffectParameterInfo? FindInfo(string identifier) => Parameters.FirstOrDefault(parameter => parameter.Info.Identifier == identifier)?.Info;

    private double ParameterValue(string identifier) => Parameters.FirstOrDefault(parameter => parameter.Info.Identifier == identifier)?.Value ?? 0.0;

    /// <summary>Besitzer (führt Änderungen mit Rückgängig aus).</summary>
    public DevicesViewModel Owner { get; }

    /// <summary>Kette, zu der der Effekt gehört.</summary>
    public DeviceTargetViewModel Target { get; }

    /// <summary>Definition im Projekt.</summary>
    public EffectDefinition Definition { get; }

    /// <summary>Art des Effekts.</summary>
    public EffectKindInfo KindInfo { get; }

    /// <summary>Laufender Effekt in der Engine.</summary>
    public AudioEffect? Instance => Target.Chain.InstanceFor(Definition);

    /// <summary>Aktuelle Sprache.</summary>
    public CultureInfo Culture => Owner.Culture;

    /// <summary>Name.</summary>
    public string Name => KindInfo.Name.ForCulture(Culture);

    /// <summary>Kurzbeschreibung (für Einsteiger).</summary>
    public string Description => KindInfo.Description.ForCulture(Culture);

    /// <summary>Regler.</summary>
    public IReadOnlyList<EffectParameterViewModel> Parameters { get; }

    /// <summary>Drehregler (ohne Auswahl-Parameter).</summary>
    public IEnumerable<EffectParameterViewModel> KnobParameters => VisibleKnobParameters();

    /// <summary>Auswahl-Parameter.</summary>
    public IEnumerable<EffectParameterViewModel> ChoiceParameters => IsPlugin ? [] : Parameters.Where(parameter => parameter.IsChoice);

    /// <summary>True, wenn der Effekt eingeschaltet ist (nicht umgangen).</summary>
    public bool IsActive
    {
        get => !Definition.IsBypassed;
        set
        {
            if (value == Definition.IsBypassed)
            {
                Owner.SetBypassed(Definition, !value);
            }
        }
    }

    /// <summary>Position in der Kette (1-basiert, für die Anzeige).</summary>
    public string PositionText => (Target.Effects.IndexOf(this) + 1).ToString(Culture);

    /// <summary>True, wenn der Effekt nach vorne geschoben werden kann.</summary>
    public bool CanMoveUp => Target.Effects.IndexOf(this) > 0;

    /// <summary>True, wenn der Effekt nach hinten geschoben werden kann.</summary>
    public bool CanMoveDown => Target.Effects.IndexOf(this) < Target.Effects.Count - 1;

    /// <summary>Entfernt den Effekt.</summary>
    public IRelayCommand RemoveCommand { get; }

    /// <summary>Schiebt den Effekt in der Kette nach vorne.</summary>
    public IRelayCommand MoveUpCommand { get; }

    /// <summary>Schiebt den Effekt nach hinten.</summary>
    public IRelayCommand MoveDownCommand { get; }

    /// <summary>Der Effekt hat Presets (Auswahl im Kopf der Karte).</summary>
    public bool HasPresets => PresetMenu.Count > 0;

    /// <summary>True, wenn dieser Effekt per Ziehen an die Stelle von <paramref name="destination"/> kann (gleiche Kette, andere Stelle).</summary>
    public bool CanMoveTo(EffectViewModel? destination)
        => destination is not null && !ReferenceEquals(destination, this) && ReferenceEquals(destination.Target, Target);

    /// <summary>Ziehen und Ablegen: an die Stelle eines anderen Effekts derselben Kette (rückgängig zu machen).</summary>
    public void MoveTo(EffectViewModel destination)
    {
        ArgumentNullException.ThrowIfNull(destination);
        if (!CanMoveTo(destination))
        {
            return;
        }

        int currentIndex = Target.ChainDefinitions.IndexOf(Definition);
        int destinationIndex = Target.ChainDefinitions.IndexOf(destination.Definition);
        if (currentIndex >= 0 && destinationIndex >= 0)
        {
            Owner.MoveEffect(Target, Definition, destinationIndex - currentIndex);
        }
    }

    /// <summary>Presets des Effekts.</summary>
    public IReadOnlyList<MenuEntryViewModel> PresetMenu
    {
        get => _presetMenu;
        private set => SetProperty(ref _presetMenu, value);
    }

    /// <summary>True für Effekte mit Pegelreduktion (Kompressor, Limiter, Gate, De-Esser, Multiband).</summary>
    public bool HasGainReduction => Instance is IGainReductionSource
        || KindInfo.Identifier is CompressorEffect.Kind or LimiterEffect.Kind or GateEffect.Kind or DeEsserEffect.Kind or MultibandCompressorEffect.Kind;

    /// <summary>True für das Stimmgerät (Tonhöhen-Anzeige).</summary>
    public bool IsTuner => KindInfo.Identifier == TunerEffect.Kind;

    /// <summary>Erkannte Note des Stimmgeräts („A4“; leer ohne klaren Ton).</summary>
    public string TunerNoteText
    {
        get => _tunerNoteText;
        private set => SetProperty(ref _tunerNoteText, value);
    }

    /// <summary>Frequenz und Abweichung als Text („440,0 Hz · +3 ct“).</summary>
    public string TunerDetailText
    {
        get => _tunerDetailText;
        private set => SetProperty(ref _tunerDetailText, value);
    }

    /// <summary>Abweichung −50…+50 Cent als Position 0…1 (0,5 = genau).</summary>
    public double TunerCentsPosition
    {
        get => _tunerCentsPosition;
        private set => SetProperty(ref _tunerCentsPosition, value);
    }

    /// <summary>True, wenn der Ton höchstens ±5 Cent abweicht.</summary>
    public bool IsTunerInTune
    {
        get => _isTunerInTune;
        private set => SetProperty(ref _isTunerInTune, value);
    }

    /// <summary>Fragt das Stimmgerät ab (UI-Thread; höchstens zehnmal pro Sekunde).</summary>
    public void RefreshTuner()
    {
        long now = Environment.TickCount64;
        if (Instance is not TunerEffect tuner || now - _lastTunerAnalysis < 100)
        {
            return;
        }

        _lastTunerAnalysis = now;
        PitchReading? reading = Definition.IsBypassed ? null : tuner.Analyze();
        _liveState.Pitch = reading;
        InvalidateDisplay();
        if (reading is not { } pitch)
        {
            TunerNoteText = "–";
            TunerDetailText = string.Empty;
            TunerCentsPosition = 0.5;
            IsTunerInTune = false;
            return;
        }

        TunerNoteText = pitch.NoteName;
        TunerDetailText = pitch.FrequencyHz.ToString("0.0", Culture) + " Hz · " + (pitch.Cents >= 0 ? "+" : "−") + Math.Abs(pitch.Cents).ToString("0", Culture) + " ct";
        TunerCentsPosition = Math.Clamp(0.5 + (pitch.Cents / 100.0), 0.0, 1.0);
        IsTunerInTune = Math.Abs(pitch.Cents) <= 5.0;
    }

    /// <summary>Pegelreduktion als Anzeige 0 bis 1.</summary>
    public double GainReductionPosition
    {
        get => _gainReductionPosition;
        private set => SetProperty(ref _gainReductionPosition, value);
    }

    /// <summary>Pegelreduktion als Text.</summary>
    public string GainReductionText
    {
        get => _gainReductionText;
        private set => SetProperty(ref _gainReductionText, value);
    }

    /// <summary>Übernimmt die Pegelreduktion aus der Engine (UI-Thread, pro Bild).</summary>
    public void RefreshMeters()
    {
        double gainReductionDecibels = Instance is IGainReductionSource source ? source.GainReductionDecibels : 0.0;
        double reductionAmount = Math.Abs(gainReductionDecibels);
        if (Definition.IsBypassed)
        {
            reductionAmount = 0.0;
        }

        GainReductionPosition = Math.Clamp(reductionAmount / GainReductionDisplayRangeDecibels, 0.0, 1.0);
        GainReductionText = "−" + reductionAmount.ToString("0.0", Culture) + " dB";
    }

    /// <summary>Liest alle Werte neu (nach Rückgängig, Preset, Sprachwechsel).</summary>
    public void Refresh()
    {
        foreach (EffectParameterViewModel parameter in Parameters)
        {
            parameter.Refresh();
        }

        OnPropertyChanged(nameof(IsActive));
        OnPropertyChanged(nameof(Name));
        OnPropertyChanged(nameof(Description));
        OnPropertyChanged(nameof(ResponseCurve));
        OnPropertyChanged(nameof(EqBands));
        OnPropertyChanged(nameof(SidechainSourceText));
        OnPropertyChanged(nameof(IsSidechainActive));
        OnPropertyChanged(nameof(SidechainSourceMenu));
        OnPropertyChanged(nameof(IsSidechainPreFader));
        OnPropertyChanged(nameof(SidechainFilterText));
        OnPropertyChanged(nameof(SidechainFilterMenu));
        RebuildPresetMenu();
        InvalidateDisplay();
    }

    /// <summary>Aktualisiert die Positionsangaben (nach Verschieben).</summary>
    public void RefreshPosition()
    {
        OnPropertyChanged(nameof(PositionText));
        OnPropertyChanged(nameof(CanMoveUp));
        OnPropertyChanged(nameof(CanMoveDown));
    }

    private void RebuildPresetMenu()
    {
        PresetMenu = [.. KindInfo.Presets.Select(preset => MenuEntryViewModel.Item(
            preset.Name.ForCulture(Culture),
            new RelayCommand(() => Owner.ApplyPreset(Definition, preset))))];
    }
}

/// <summary>Art eines Geräte-Ziels.</summary>
public enum DeviceTargetKind
{
    /// <summary>Eine Spur (Instrument, Arpeggiator, Effekte).</summary>
    Track,

    /// <summary>Ein Return-Bus (Hall, Echo).</summary>
    ReturnBus,

    /// <summary>Die Master-Summe.</summary>
    Master,

    /// <summary>Ein Gruppenbus.</summary>
    GroupBus,
}

/// <summary>Ein Kanal in der Geräte-Ansicht: Spur, Return-Bus oder Master mit seiner Effektkette.</summary>
public sealed class DeviceTargetViewModel : ObservableObject
{
    private readonly Func<string> _nameProvider;
    private IReadOnlyList<MenuEntryViewModel> _addEffectMenu = [];
    private IRelayCommand? _addModulatorCommand;
    private bool _isSelected;

    /// <summary>Erzeugt das Ziel.</summary>
    public DeviceTargetViewModel(DevicesViewModel owner, DeviceTargetKind kind, Func<string> nameProvider, string colorResourceKey, EffectChainRuntime chain, TrackViewModel? track, ArpeggiatorViewModel? arpeggiator)
    {
        Owner = owner;
        Kind = kind;
        _nameProvider = nameProvider;
        ColorResourceKey = colorResourceKey;
        Chain = chain;
        Track = track;
        Arpeggiator = arpeggiator;
        Effects.CollectionChanged += (_, _) =>
        {
            OnPropertyChanged(nameof(HasEffects));
            OnPropertyChanged(nameof(EffectCountText));
        };
    }

    /// <summary>Besitzer.</summary>
    public DevicesViewModel Owner { get; }

    /// <summary>Instrument-Karte (nur Spuren).</summary>
    public InstrumentCardViewModel? InstrumentCard { get; init; }

    /// <summary>Art.</summary>
    public DeviceTargetKind Kind { get; }

    /// <summary>Name in der aktuellen Sprache.</summary>
    public string Name => _nameProvider();

    /// <summary>Farbe (Ressourcenschlüssel).</summary>
    public string ColorResourceKey { get; }

    /// <summary>Laufende Effektkette in der Engine.</summary>
    public EffectChainRuntime Chain { get; }

    /// <summary>Effektdefinitionen im Projekt.</summary>
    public List<EffectDefinition> ChainDefinitions => Chain.Definitions;

    /// <summary>Die Spur (nur bei <see cref="DeviceTargetKind.Track"/>).</summary>
    public TrackViewModel? Track { get; }

    /// <summary>True für Spuren (Instrument- und Arpeggiator-Karte sichtbar).</summary>
    public bool IsTrack => Kind == DeviceTargetKind.Track;

    /// <summary>Arpeggiator der Spur.</summary>
    public ArpeggiatorViewModel? Arpeggiator { get; }

    /// <summary>MIDI-Effekte der Spur (vor dem Arpeggiator).</summary>
    public MidiEffectsViewModel? MidiEffects { get; init; }

    /// <summary>Humanizer der Spur (nach den MIDI-Effekten).</summary>
    public HumanizerViewModel? Humanizer { get; init; }

    /// <summary>Groove der Spur (nach den MIDI-Effekten).</summary>
    public GrooveViewModel? Groove { get; init; }

    /// <summary>Zeichnet die Bilder der MIDI-Effekte neu, wenn sich etwas bewegt hat (UI-Thread, pro Bild).</summary>
    public void RefreshMidiDisplays()
    {
        MidiEffects?.RefreshDisplay();
        Humanizer?.RefreshDisplay();
        Groove?.RefreshDisplay();
        Arpeggiator?.RefreshDisplay();
    }

    /// <summary>Effekte in Signalreihenfolge.</summary>
    public ObservableCollection<EffectViewModel> Effects { get; } = [];

    /// <summary>Kanalschlüssel (Automation, Routing).</summary>
    public string ChannelKey { get; init; } = string.Empty;

    /// <summary>Modulatoren im Modell (nur Spuren).</summary>
    public List<ModulatorDefinition>? Modulators { get; init; }

    /// <summary>Modulator-Karten (LFO).</summary>
    public ObservableCollection<ModulatorViewModel> ModulatorCards { get; } = [];

    /// <summary>True, wenn der Kanal Modulatoren haben kann.</summary>
    public bool CanHaveModulators => Modulators is not null;

    /// <summary>Fügt einen LFO hinzu.</summary>
    public IRelayCommand AddModulatorCommand => _addModulatorCommand ??= new RelayCommand(() => Owner.AddModulator(this), () => CanHaveModulators);

    /// <summary>True, wenn mindestens ein Effekt in der Kette ist.</summary>
    public bool HasEffects => Effects.Count > 0;

    /// <summary>Anzahl der Effekte als Text (für die Zielliste).</summary>
    public string EffectCountText => Effects.Count == 0 ? string.Empty : Effects.Count.ToString(Owner.Culture);

    /// <summary>Menü „+ Effekt“.</summary>
    public IReadOnlyList<MenuEntryViewModel> AddEffectMenu
    {
        get => _addEffectMenu;
        set => SetProperty(ref _addEffectMenu, value);
    }

    /// <summary>True, wenn das Ziel in der Geräte-Ansicht gewählt ist.</summary>
    public bool IsSelected
    {
        get => _isSelected;
        set => SetProperty(ref _isSelected, value);
    }

    /// <summary>Gleicht die Effekt-Modelle mit der Kette ab; vorhandene bleiben erhalten.</summary>
    public void RebuildEffects(Func<EffectDefinition, EffectViewModel?> createEffect)
    {
        Dictionary<EffectDefinition, EffectViewModel> existingByDefinition = Effects.ToDictionary<EffectViewModel, EffectDefinition>(effect => effect.Definition, ReferenceEqualityComparer.Instance);
        List<EffectViewModel> orderedEffects = [];
        foreach (EffectDefinition definition in ChainDefinitions)
        {
            EffectViewModel? effect = existingByDefinition.GetValueOrDefault(definition) ?? createEffect(definition);
            if (effect is not null)
            {
                orderedEffects.Add(effect);
            }
        }

        Effects.Clear();
        foreach (EffectViewModel effect in orderedEffects)
        {
            Effects.Add(effect);
        }

        foreach (EffectViewModel effect in Effects)
        {
            effect.RefreshPosition();
        }
    }

    /// <summary>Aktualisiert Texte nach einem Sprachwechsel.</summary>
    public void RefreshLocalization()
    {
        OnPropertyChanged(nameof(Name));
        OnPropertyChanged(nameof(EffectCountText));
        InstrumentCard?.RefreshLocalization();
        foreach (EffectViewModel effect in Effects)
        {
            effect.Refresh();
        }

        Arpeggiator?.Refresh();
        MidiEffects?.Refresh();
        Humanizer?.Refresh();
        Groove?.Refresh();
    }
}

/// <summary>Ziehbarer Punkt der EQ-Kurve.</summary>
/// <param name="FrequencyIdentifier">Parameter der Frequenz.</param>
/// <param name="GainIdentifier">Parameter der Verstärkung; null bei Sperren (nur waagerecht ziehbar).</param>
/// <param name="FrequencyHz">Frequenz.</param>
/// <param name="GainDecibels">Verstärkung.</param>
public sealed record EqBandPoint(string FrequencyIdentifier, string? GainIdentifier, double FrequencyHz, double GainDecibels);

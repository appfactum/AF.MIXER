using AF.Mixer.Dsp.Instruments.MonoSynth;
using AF.Mixer.Dsp.Instruments.Wave;
using AF.Mixer.Engine.Playback;
using AF.Mixer.Model;
using AF.Mixer.ViewModels.Devices;
using AF.Mixer.ViewModels.Editing;
using AF.Mixer.ViewModels.Services;
using AF.Mixer.ViewModels.Settings;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AF.Mixer.ViewModels.Instruments;

/// <summary>Seiten des Editors von AF Wave.</summary>
public enum WaveEditorPage
{
    /// <summary>Klang: Signalweg mit neun Modulen, Detailfeld, Pad und Modulationsleiste.</summary>
    Sound,

    /// <summary>Die vier eingebauten Effekte.</summary>
    Effects,

    /// <summary>Preset-Browser.</summary>
    Presets,

    /// <summary>Wellen-Editor (Experte).</summary>
    Tables,
}

/// <summary>
/// Editor von AF Wave im Instrument-Fenster. Einsteiger sehen die sechs großen Regler (Welle, Bewegung, Helligkeit,
/// Breite, Länge, Raum), die Wellenanzeige und das Pad. Ab Standard gibt es die Seiten Klang (Signalweg mit neun
/// Modulen, Detailfeld des gewählten Moduls, Pad, Modulationsleiste), Effekte und Klänge, Experte zusätzlich den
/// Wellen-Editor, alle Regler (der Oszillator in vier festen Gruppen) und die Matrix. Was gerade nicht wirkt, bleibt
/// gesperrt an seinem Platz und nennt Grund und Lösung. Eine Quelle auf einen Regler ziehen legt die Zuweisung an; der
/// Regler zeigt sie als Ring in der Farbe ihrer Gruppe. Jede Änderung ist sofort zu hören, landet als eigener Klang in
/// der Spur und lässt sich rückgängig machen.
/// </summary>
public sealed partial class WaveEditorViewModel : ObservableObject, ISoundPresetHost, ISoundPadHost, ISoundEditor
{
    private static readonly string[] BeginnerMacroIdentifiers = ["wave", "motion", "brightness", "width", "length", "space"];

    private readonly TrackViewModel _track;
    private readonly InstrumentCardViewModel _card;
    private readonly ILocalizationService _localizationService;
    private readonly UndoHistory _undoHistory;
    private readonly WaveEditorServices? _services;
    private WaveParameters _sound;
    private string _soundData;
    private WaveParameters _referenceSound;
    private List<InstrumentMacroViewModel>? _beginnerMacros;
    private WaveEditorPage _page;

    /// <summary>Erzeugt den Editor für eine AF-Wave-Spur.</summary>
    public WaveEditorViewModel(TrackViewModel track, InstrumentCardViewModel card, ILocalizationService localizationService, UndoHistory undoHistory, AreaLevel level, WaveEditorServices? services = null)
    {
        _track = track;
        _card = card;
        _localizationService = localizationService;
        _undoHistory = undoHistory;
        _services = services;
        Level = level;
        _sound = LoadStoredSound();
        _soundData = WaveSerializer.Encode(_sound);
        _referenceSound = LoadReferenceSound();
        RevertToPresetCommand = new RelayCommand(RevertToPreset, () => IsEdited);
        Modulation = new WaveModulationViewModel(this);
        Oscillators = [.. Enumerable.Range(0, WaveParameters.OscillatorCount).Select(index => new WaveOscillatorCardViewModel(this, index))];
        SynthSections = BuildSynthSections();
        ModulationSections = BuildModulationSections();
        EffectSections = BuildEffectSections();
        Tables = new WaveTableEditorViewModel(this);
        Pad = new SoundPadViewModel(this, track, card, Modulation.PadAssignments[0], Modulation.PadAssignments[3]);
        Presets = new SoundPresetBrowserViewModel(this, services?.Library, services?.Dialogs, services?.ReportStatus);
        BuildModules();
        level.PropertyChanged += (_, _) =>
        {
            if (!IsExpert && _page == WaveEditorPage.Tables)
            {
                _page = WaveEditorPage.Sound;
            }

            OnPropertyChanged(nameof(IsBeginner));
            OnPropertyChanged(nameof(IsExpert));
            OnPropertyChanged(nameof(ShowsPages));
            RaisePageChanged();
            RefreshAll();
        };
        card.PropertyChanged += (_, args) =>
        {
            // Schnellregler (auch Pad-Achsen, Rückgängig, Automation) geändert: Pad und Anzeigen nachziehen.
            if (args.PropertyName is nameof(InstrumentCardViewModel.IsEditedPreset) or nameof(InstrumentCardViewModel.CanCompareWithPreset))
            {
                Pad.Refresh();
                RevertToPresetCommand.NotifyCanExecuteChanged();
            }
        };
        track.SoundChanged += (_, _) => Reload();
    }

    /// <summary>Komplexitätsstufe des Bereichs „Editor“.</summary>
    public AreaLevel Level { get; }

    /// <summary>Einsteiger: große Regler, Wellenanzeige und Pad.</summary>
    public bool IsBeginner => Level.IsBeginner;

    /// <summary>Alle Regler und der Wellen-Editor.</summary>
    public bool IsExpert => Level.IsExpert;

    /// <summary>Seitenumschalter zeigen (ab Standard).</summary>
    public bool ShowsPages => !Level.IsBeginner;

    /// <summary>Seite „Klang“ zu sehen.</summary>
    public bool ShowsSoundPage => ShowsPages && _page == WaveEditorPage.Sound;

    /// <summary>Effekte zu sehen.</summary>
    public bool ShowsEffectsPage => ShowsPages && _page == WaveEditorPage.Effects;

    /// <summary>Klänge zu sehen.</summary>
    public bool ShowsPresetsPage => ShowsPages && _page == WaveEditorPage.Presets;

    /// <summary>Wellen-Editor zu sehen (Experte).</summary>
    public bool ShowsTablesPage => IsExpert && _page == WaveEditorPage.Tables;

    /// <summary>Die Zeile mit Quellen zum Ziehen zeigen (Seite Effekte; auf der Seite Klang liegt die Modulationsleiste).</summary>
    public bool ShowsSourceRow => ShowsEffectsPage;

    /// <summary>Aktuelle Sprache.</summary>
    public CultureInfo Culture => _localizationService.CurrentCulture;

    /// <summary>Bearbeiteter Klang (ohne Schnellregler). Nur lesen; ändern über die Bedienelemente.</summary>
    public WaveParameters Sound => _sound;

    /// <summary>Grundklang für „Doppelklick setzt zurück“.</summary>
    public WaveParameters ReferenceSound => _referenceSound;

    /// <summary>Die drei Oszillatoren mit Wellenanzeige.</summary>
    public IReadOnlyList<WaveOscillatorCardViewModel> Oscillators { get; }

    /// <summary>Oszillator A (Einsteiger-Ansicht).</summary>
    public WaveOscillatorCardViewModel OscillatorA => Oscillators[0];

    /// <summary>Kästen der Module (Oszillatoren, Sub und Rauschen, Filter, Verstärker, Spielweise, Ausgang).</summary>
    public IReadOnlyList<MonoSectionViewModel> SynthSections { get; }

    /// <summary>Kästen der Modulationsleiste (Hüllkurven 2–4, LFOs, Schritte, MPE, Pad).</summary>
    public IReadOnlyList<MonoSectionViewModel> ModulationSections { get; }

    /// <summary>Kästen der Effekte-Seite.</summary>
    public IReadOnlyList<MonoSectionViewModel> EffectSections { get; }

    /// <summary>Inhalte der Modulationsleiste (LFOs, Schritte, Matrix, Pad-Ziele, Morph-Ecken).</summary>
    public WaveModulationViewModel Modulation { get; }

    /// <summary>Wellen-Editor.</summary>
    public WaveTableEditorViewModel Tables { get; }

    /// <summary>Das X/Y-Pad.</summary>
    public SoundPadViewModel Pad { get; }

    /// <summary>Seite „Klänge“.</summary>
    public SoundPresetBrowserViewModel Presets { get; }

    /// <summary>Die sechs großen Regler der Einsteiger-Ansicht (dieselben wie auf der Gerätekarte, automatisierbar).</summary>
    public IReadOnlyList<InstrumentMacroViewModel> BeginnerMacros
    {
        get
        {
            List<InstrumentMacroViewModel> current = [.. BeginnerMacroIdentifiers.Select(identifier => _card.Macros.FirstOrDefault(macro => macro.Identifier == identifier)).OfType<InstrumentMacroViewModel>()];
            if (_beginnerMacros is null || !current.SequenceEqual(_beginnerMacros))
            {
                _beginnerMacros = current;
            }

            return _beginnerMacros;
        }
    }

    /// <summary>Gezeigte Seite.</summary>
    public WaveEditorPage Page
    {
        get => _page;
        set
        {
            if (value == WaveEditorPage.Tables && !IsExpert)
            {
                value = WaveEditorPage.Sound;
            }

            if (SetProperty(ref _page, value))
            {
                RaisePageChanged();
            }
        }
    }

    /// <summary>Seite „Klang“.</summary>
    public bool IsSoundPage
    {
        get => _page == WaveEditorPage.Sound;
        set => SelectPage(value, WaveEditorPage.Sound);
    }

    /// <summary>Seite „Effekte“.</summary>
    public bool IsEffectsPage
    {
        get => _page == WaveEditorPage.Effects;
        set => SelectPage(value, WaveEditorPage.Effects);
    }

    /// <summary>Seite „Klänge“.</summary>
    public bool IsPresetsPage
    {
        get => _page == WaveEditorPage.Presets;
        set => SelectPage(value, WaveEditorPage.Presets);
    }

    /// <summary>Seite „Wellen-Editor“.</summary>
    public bool IsTablesPage
    {
        get => _page == WaveEditorPage.Tables;
        set => SelectPage(value, WaveEditorPage.Tables);
    }

    /// <summary>Name des Klangs.</summary>
    public string SoundName
    {
        get => _sound.Name;
        set => Change("name", sound => sound.Name = (value ?? string.Empty).Trim());
    }

    /// <summary>Im Morph-Modus klingen die vier Ecken; die Regler bearbeiten den Grundklang.</summary>
    public bool IsMorphActive => _sound.PadMode == PadMode.Morph && _sound.MorphCorners.All(corner => corner is not null);

    /// <summary>Der Klang weicht vom Werks-Preset bzw. vom eigenen Preset ab.</summary>
    public bool IsEdited => _card.IsEditedPreset
        || (_services?.Library.Find(Definition.PresetIdentifier) is UserPreset own && !string.Equals(own.Data, Definition.InstrumentData, StringComparison.Ordinal));

    /// <summary>Zurück zum unveränderten Preset (rückgängig zu machen).</summary>
    public IRelayCommand RevertToPresetCommand { get; }

    /// <summary>Kennung des gespielten Presets.</summary>
    public string CurrentPresetIdentifier => Definition.PresetIdentifier;

    /// <summary>Das laufende Instrument der Spur (für die Wellenanzeige; null, solange ein anderes geladen ist).</summary>
    internal WavetableSynthesizer? Synthesizer => _track.Runtime.InstrumentNode.Instrument as WavetableSynthesizer;

    internal IFileDialogService? FileDialogs => _services?.FileDialogs;

    internal IDialogService? Dialogs => _services?.Dialogs;

    /// <summary>Meldung in der Statuszeile.</summary>
    internal void ReportStatus(string text) => _services?.ReportStatus(text);

    InstrumentKind ISoundPresetHost.Kind => InstrumentKind.Wavetable;

    object ISoundEditor.EditedSound => _sound;

    object ISoundEditor.ReferenceEditedSound => _referenceSound;

    void ISoundEditor.ChangeSound(string mergeKey, Action<object> apply) => Change(mergeKey, sound => apply(sound));

    bool ISoundEditor.KeepsInactiveControls => true;

    IReadOnlyList<string> ISoundPadHost.PadCornerNames => [.. _sound.MorphCorners.Select(corner => corner is null
        ? Text("Mono_CornerEmpty")
        : string.IsNullOrWhiteSpace(corner.Name) ? Text("Mono_CornerSet") : corner.Name)];

    IReadOnlyList<string> ISoundPadHost.PadTargetNames(PadAxis axis)
    {
        WaveModSource source = axis switch
        {
            PadAxis.X => WaveModSource.PadX,
            PadAxis.Y => WaveModSource.PadY,
            _ => WaveModSource.PadZ,
        };
        return [.. _sound.Matrix.Where(slot => slot.IsActive && slot.Source == source).Select(slot => DestinationName(slot.Destination))];
    }

    ILocalizationService ISoundPresetHost.Localization => _localizationService;

    private TrackDefinition Definition => _track.Runtime.Definition;

    /// <summary>Text zu einem Schlüssel.</summary>
    public string Text(string key) => _localizationService[key];

    void ISoundPresetHost.LoadSound(TrackSoundState sound, string descriptionKey) => _ = _track.ApplySoundAsync(sound, descriptionKey);

    string ISoundPresetHost.EncodeSoundForSaving(string name) => WaveSerializer.Encode(SoundWithCardMacros(name.Trim()));

    void ISoundPresetHost.UseUserPreset(UserPreset preset)
    {
        Definition.InstrumentData = preset.Data;
        Definition.PresetIdentifier = preset.Identifier;
        Definition.InstrumentMacros.Clear();
        _card.RefreshEngine();
        Reload();
    }

    /// <summary>Der Klang so, wie er gerade klingt: mit den Reglern der Karte (im Morph-Modus nur mit der Pad-Lage).</summary>
    internal WaveParameters SoundWithCardMacros(string name)
    {
        WaveParameters named = _sound.Clone();
        named.Name = name;
        Dictionary<string, double> macros = Definition.InstrumentMacros;
        double Value(string identifier, double fallback) => macros.TryGetValue(identifier, out double value) ? value : fallback;
        WaveMacros.Apply(named, Value);
        return named.Normalize();
    }

    /// <summary>
    /// Ändert den Klang: Änderung an einer Arbeitskopie, Speichern in der Spur, neu laden in die Engine, ein
    /// Rückgängig-Schritt (schnelle Folgeänderungen desselben Werts verschmelzen).
    /// </summary>
    internal void Change(string mergeKey, Action<WaveParameters> apply)
    {
        WaveParameters changed = _sound.Clone();
        apply(changed);
        changed.Normalize();
        string newData = WaveSerializer.Encode(changed);
        if (newData == _soundData)
        {
            return;
        }

        string previousData = Definition.InstrumentData;
        StoreData(newData);
        _undoHistory.Record(new InstrumentDataEdit(Definition, "wave." + mergeKey, previousData, newData, StoreData, "Edit_WaveSound"));
    }

    /// <summary>Liest den Klang neu aus der Spur (anderes Preset, Rückgängig).</summary>
    public void Reload()
    {
        _sound = LoadStoredSound();
        _soundData = WaveSerializer.Encode(_sound);
        _referenceSound = LoadReferenceSound();
        RefreshAll();
    }

    /// <summary>Fenster geschlossen: eine vom Pad gehaltene Note beenden.</summary>
    public void EndAudition() => Pad.ReleaseHeldNote();

    /// <summary>
    /// Etwa 30-mal je Sekunde (solange das Fenster offen ist): die gespielte Position der Wellenanzeigen, die Bewegung der
    /// Regler und den laufenden Schritt nachführen.
    /// </summary>
    public void RefreshLive()
    {
        for (int index = 0; index < Oscillators.Count; index++)
        {
            if (Oscillators[index].RefreshLive())
            {
                SignalPath.Modules[index].Visual.Refresh();
            }
        }

        RefreshLiveControls(Environment.TickCount64);
    }

    // ---- Namen und Farben ----

    /// <summary>Kurzname einer Quelle („LFO 1“, „Hüllk. 2“).</summary>
    internal string SourceName(WaveModSource source) => Text("Wave_WaveModSource_" + source);

    /// <summary>Name eines Ziels.</summary>
    internal string DestinationName(WaveModDestination destination) => Text("Wave_WaveModDestination_" + destination);

    /// <summary>Farbe der Quellengruppe (wie bei Pigments: Hüllkurven, LFOs, Schritte, Pad, Makros, Spielhilfen).</summary>
    internal static string SourceColorKey(WaveModSource source) => source switch
    {
        >= WaveModSource.Envelope1 and <= WaveModSource.Envelope4 => "Brush.Track.Amber",
        >= WaveModSource.Lfo1 and <= WaveModSource.Lfo4 => "Brush.Track.Violet",
        WaveModSource.StepModulator => "Brush.Track.Teal",
        WaveModSource.PadX or WaveModSource.PadY or WaveModSource.PadZ or WaveModSource.PadDistance or WaveModSource.PadAngle => "Brush.Track.Blue",
        >= WaveModSource.Macro1 and <= WaveModSource.Macro8 => "Brush.Track.Green",
        WaveModSource.None => "Brush.Track.Grey",
        _ => "Brush.Track.Orange",
    };

    // ---- Formatierung ----

    internal string Hertz(double value) => value >= 1_000.0
        ? (value / 1_000.0).ToString(value >= 10_000.0 ? "0.0" : "0.00", Culture) + " kHz"
        : value.ToString(value >= 100.0 ? "0" : "0.0", Culture) + " Hz";

    internal string Milliseconds(double value) => value >= 1_000.0
        ? (value / 1_000.0).ToString("0.00", Culture) + " s"
        : value.ToString(value >= 10.0 ? "0" : "0.0", Culture) + " ms";

    internal string Seconds(double value) => value.ToString(value >= 10.0 ? "0.0" : "0.00", Culture) + " s";

    internal string Percent(double fraction) => (fraction * 100.0).ToString("0", Culture) + " %";

    internal string SignedPercent(double fraction) => (fraction * 100.0).ToString("+0;−0;0", Culture) + " %";

    internal string Octaves(double value) => value.ToString("+0.0;−0.0;0.0", Culture) + " " + Text("Mono_UnitOctaves");

    internal string Semitones(double value) => value.ToString("+0;−0;0", Culture) + " " + Text("Mono_UnitSemitones");

    internal string Cents(double value) => value.ToString("+0;−0;0", Culture) + " ct";

    internal string Decibels(double value) => value.ToString("+0.0;−0.0;0.0", Culture) + " dB";

    internal string Plain(double value) => value.ToString("0.00", Culture);

    internal string Count(double value) => value.ToString("0", Culture);

    internal string EnumName<TEnum>(TEnum value)
        where TEnum : struct, Enum
        => Text("Wave_" + typeof(TEnum).Name + "_" + value.ToString());

    internal Func<int, string> EnumNames<TEnum>()
        where TEnum : struct, Enum
        => index => EnumName((TEnum)Enum.ToObject(typeof(TEnum), index));

    internal static int EnumCount<TEnum>()
        where TEnum : struct, Enum
        => Enum.GetValues<TEnum>().Length;

    // ---- Bausteine der Bedienelemente ----

    /// <summary>Drehregler; mit Ziel nimmt er gezogene Quellen an und zeigt ihren Ring.</summary>
    internal MonoKnobViewModel Knob(string labelKey, Func<WaveParameters, double> read, Action<WaveParameters, double> write, MonoKnobScale scale, Func<double, string> format,
        MonoControlLevel level = MonoControlLevel.Standard, string? helpKey = null, string? mergeKey = null, WaveModDestination destination = WaveModDestination.None)
    {
        MonoKnobViewModel knob = new(this, labelKey, sound => read((WaveParameters)sound), (sound, value) => write((WaveParameters)sound, value), scale, format, level, helpKey, null, mergeKey ?? labelKey);
        return destination == WaveModDestination.None ? knob : knob.ModulatedAs((int)destination);
    }

    /// <summary>Auswahl.</summary>
    internal MonoChoiceViewModel Choice(string labelKey, Func<WaveParameters, int> read, Action<WaveParameters, int> write, int optionCount, Func<int, string> optionName,
        MonoControlLevel level = MonoControlLevel.Standard, string? helpKey = null, string? mergeKey = null)
        => new(this, labelKey, sound => read((WaveParameters)sound), (sound, value) => write((WaveParameters)sound, value), optionCount, optionName, level, helpKey, null, mergeKey ?? labelKey);

    /// <summary>Schalter.</summary>
    internal MonoToggleViewModel Toggle(string labelKey, Func<WaveParameters, bool> read, Action<WaveParameters, bool> write,
        MonoControlLevel level = MonoControlLevel.Standard, string? helpKey = null, string? mergeKey = null)
        => new(this, labelKey, sound => read((WaveParameters)sound), (sound, value) => write((WaveParameters)sound, value), level, helpKey, null, mergeKey ?? labelKey);

    /// <summary>Kasten.</summary>
    internal MonoSectionViewModel Section(string titleKey, IReadOnlyList<MonoControlViewModel> controls, MonoControlLevel level = MonoControlLevel.Standard)
        => new(this, titleKey, controls, level, null);

    /// <summary>Ein Platz mit zwei Bedeutungen (Rate oder Takt, Oktave oder Verhältnis).</summary>
    internal MonoSharedSlotViewModel Shared(MonoControlViewModel primary, MonoControlViewModel alternative, Func<WaveParameters, bool> usesAlternative, MonoControlLevel level = MonoControlLevel.Standard)
        => new(this, primary, alternative, sound => usesAlternative((WaveParameters)sound), level);

    /// <summary>Bedingung mit Grund und Lösung an ein Bedienelement hängen (gesperrt, solange sie nicht erfüllt ist).</summary>
    internal static TControl When<TControl>(TControl control, Func<WaveParameters, bool> isMet, string reasonKey, string? fixKey = null, Action<WaveParameters>? fix = null)
        where TControl : MonoControlViewModel
        => control.Requires(sound => isMet((WaveParameters)sound), reasonKey, fixKey, fix is null ? null : sound => fix((WaveParameters)sound));

    /// <summary>Bedingung mit Grund und Lösung an einen Kasten hängen.</summary>
    internal static MonoSectionViewModel When(MonoSectionViewModel section, Func<WaveParameters, bool> isMet, string reasonKey, string? fixKey = null, Action<WaveParameters>? fix = null)
        => section.Requires(sound => isMet((WaveParameters)sound), reasonKey, fixKey, fix is null ? null : sound => fix((WaveParameters)sound));

    private void SelectPage(bool isSelected, WaveEditorPage page)
    {
        if (isSelected)
        {
            Page = page;
        }
    }

    private void RaisePageChanged()
    {
        OnPropertyChanged(nameof(IsSoundPage));
        OnPropertyChanged(nameof(IsEffectsPage));
        OnPropertyChanged(nameof(IsPresetsPage));
        OnPropertyChanged(nameof(IsTablesPage));
        OnPropertyChanged(nameof(ShowsSoundPage));
        OnPropertyChanged(nameof(ShowsEffectsPage));
        OnPropertyChanged(nameof(ShowsPresetsPage));
        OnPropertyChanged(nameof(ShowsTablesPage));
        OnPropertyChanged(nameof(ShowsSourceRow));
    }

    internal void RefreshAll()
    {
        foreach (WaveOscillatorCardViewModel oscillator in Oscillators ?? [])
        {
            oscillator.Refresh();
        }

        foreach (MonoSectionViewModel section in (SynthSections ?? []).Concat(ModulationSections ?? []).Concat(EffectSections ?? []))
        {
            section.Refresh();
        }

        Modulation?.Refresh();
        Tables?.Refresh();
        Pad?.Refresh();
        Presets?.Refresh();
        RefreshModuleSummaries();
        OnPropertyChanged(nameof(SoundName));
        OnPropertyChanged(nameof(IsMorphActive));
        OnPropertyChanged(nameof(IsEdited));
        OnPropertyChanged(nameof(BeginnerMacros));
        RevertToPresetCommand.NotifyCanExecuteChanged();
    }

    private WaveParameters LoadStoredSound()
    {
        TrackDefinition definition = Definition;
        if (WaveSerializer.TryDecode(definition.InstrumentData) is { } stored)
        {
            return stored.Normalize();
        }

        // Werks-Preset: der Pegelabgleich der Spur wandert in den Klang, damit er beim Bearbeiten gleich laut bleibt.
        WaveParameters preset = (WavePresets.FindByIdentifier(definition.PresetIdentifier) ?? WavePresets.Default).CreateParameters();
        preset.OutputGainDecibels += InstrumentLevelCalibration.TrimDecibels(definition);
        if (string.IsNullOrEmpty(preset.Name))
        {
            preset.Name = InstrumentCatalog.DescribeSound(definition, Culture);
        }

        return preset.Normalize();
    }

    private WaveParameters LoadReferenceSound()
    {
        if (_services?.Library.Find(Definition.PresetIdentifier) is UserPreset own && WaveSerializer.TryDecode(own.Data) is { } ownSound)
        {
            return ownSound.Normalize();
        }

        return (WavePresets.FindByIdentifier(Definition.PresetIdentifier) ?? WavePresets.Default).CreateParameters().Normalize();
    }

    private void StoreData(string instrumentData)
    {
        Definition.InstrumentData = instrumentData;
        _sound = LoadStoredSound();
        _soundData = WaveSerializer.Encode(_sound);
        _card.RefreshEngine();
        RefreshAll();
    }

    private void RevertToPreset()
    {
        if (!IsEdited)
        {
            return;
        }

        string previousData = Definition.InstrumentData;
        string presetData = _services?.Library.Find(Definition.PresetIdentifier)?.Data ?? string.Empty;
        StoreData(presetData);
        _undoHistory.Record(new InstrumentDataEdit(Definition, "wave.revert", previousData, presetData, StoreData, "Edit_WaveSound"));
    }
}

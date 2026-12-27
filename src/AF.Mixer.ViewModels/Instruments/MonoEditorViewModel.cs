using AF.Mixer.Dsp;
using AF.Mixer.Dsp.Instruments.MonoSynth;
using AF.Mixer.Engine.Playback;
using AF.Mixer.Model;
using AF.Mixer.ViewModels.Devices;
using AF.Mixer.ViewModels.Editing;
using AF.Mixer.ViewModels.Services;
using AF.Mixer.ViewModels.Settings;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AF.Mixer.ViewModels.Instruments;

/// <summary>Seiten des AF-Mono-Editors.</summary>
public enum MonoEditorPage
{
    /// <summary>Klang: Signalweg mit neun Modulen, Detailfeld, Pad und Modulationsleiste.</summary>
    Sound,

    /// <summary>Preset-Browser.</summary>
    Presets,
}

/// <summary>
/// Editor des AF Mono im Instrument-Fenster. Einsteiger sehen die sechs großen Regler der Gerätekarte und das Pad;
/// ab Standard gibt es die Seiten Klang (Signalweg mit neun Modulen nach dem Model D, Detailfeld des gewählten
/// Moduls, Pad, Modulationsleiste) und Klänge; Experte zeigt alle Regler (Mixer und Filter in festen Gruppen) und alle
/// zehn Plätze der Matrix. Was gerade nicht wirkt, bleibt gesperrt an seinem Platz und nennt Grund und Lösung. Jede
/// Änderung ist sofort zu hören, landet als eigener Klang in der Spur (<see cref="TrackDefinition.InstrumentData"/>)
/// und lässt sich rückgängig machen.
/// </summary>
public sealed partial class MonoEditorViewModel : ObservableObject, ISoundPresetHost, ISoundPadHost
{
    private static readonly string[] BeginnerMacroIdentifiers = ["cutoff", "resonance", "bite", "length", "glide", "character"];

    private readonly TrackViewModel _track;
    private readonly InstrumentCardViewModel _card;
    private readonly ILocalizationService _localizationService;
    private readonly UndoHistory _undoHistory;
    private readonly MonoEditorServices? _services;
    private readonly VocoderControls _vocoder;
    private MonoSynthParameters _sound;
    private List<InstrumentMacroViewModel>? _beginnerMacros;
    private MonoSynthParameters _referenceSound;
    private MonoEditorPage _page;

    /// <summary>Erzeugt den Editor für eine AF-Mono-Spur.</summary>
    public MonoEditorViewModel(TrackViewModel track, InstrumentCardViewModel card, ILocalizationService localizationService, UndoHistory undoHistory, AreaLevel level, MonoEditorServices? services = null)
    {
        _track = track;
        _card = card;
        _localizationService = localizationService;
        _undoHistory = undoHistory;
        _services = services;
        Level = level;
        _sound = LoadStoredSound();
        _referenceSound = LoadReferenceSound();
        RevertToPresetCommand = new RelayCommand(RevertToPreset, () => IsEdited);
        _vocoder = new VocoderControls(this, sound => ((MonoSynthParameters)sound).Vocoder, () => Culture,
            new VocoderDestinations((int)MonoModulationDestination.VocoderFormant, (int)MonoModulationDestination.VocoderClarity, (int)MonoModulationDestination.VocoderUnvoiced,
                (int)MonoModulationDestination.VocoderOriginal), true);
        SynthSections = BuildSynthSections();
        Modulation = new MonoModulationEditorViewModel(this);
        Pad = new SoundPadViewModel(this, track, card, Modulation.PadAssignments[0], Modulation.PadAssignments[3]);
        Presets = new SoundPresetBrowserViewModel(this, services?.Library, services?.Dialogs, services?.ReportStatus);
        BuildModules();
        level.PropertyChanged += (_, _) =>
        {
            OnPropertyChanged(nameof(IsBeginner));
            OnPropertyChanged(nameof(IsExpert));
            OnPropertyChanged(nameof(ShowsPages));
            RaisePageChanged();
            RefreshAll();
        };
        card.PropertyChanged += (_, args) =>
        {
            // Schnellregler (auch Pad-Achsen, Rückgängig, Automation) geändert: Makros und Pad nachziehen.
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

    /// <summary>Einsteiger: nur große Regler und Pad.</summary>
    public bool IsBeginner => Level.IsBeginner;

    /// <summary>Alle Regler zeigen.</summary>
    public bool IsExpert => Level.IsExpert;

    /// <summary>Seitenumschalter zeigen (ab Standard).</summary>
    public bool ShowsPages => !Level.IsBeginner;

    /// <summary>Seite „Klang“ zu sehen.</summary>
    public bool ShowsSoundPage => ShowsPages && IsSoundPage;

    /// <summary>Klänge-Seite zu sehen.</summary>
    public bool ShowsPresetsPage => ShowsPages && IsPresetsPage;

    /// <summary>Aktuelle Sprache.</summary>
    public CultureInfo Culture => _localizationService.CurrentCulture;

    /// <summary>Bearbeiteter Klang (ohne Schnellregler). Nur lesen; ändern über die Bedienelemente.</summary>
    public MonoSynthParameters Sound => _sound;

    /// <summary>Auswahl der Stimme für den Vocoder; null ohne Hauptfenster.</summary>
    public Voices.VoiceSourceViewModel? VoiceSource => _services?.Voice;

    /// <summary>Regler des Vocoders in der Einsteiger-Ansicht.</summary>
    public IReadOnlyList<MonoControlViewModel> VocoderBeginnerControls => _vocoder.BeginnerControls;

    /// <summary>Grundklang (Werks-Preset bzw. eigenes Preset) für „Doppelklick setzt zurück“.</summary>
    public MonoSynthParameters ReferenceSound => _referenceSound;

    /// <summary>Kästen der Module in Signalfluss-Reihenfolge (Oszillatoren, Mixer, Filter, Hüllkurven, Spielweise, Ausgang).</summary>
    public IReadOnlyList<MonoSectionViewModel> SynthSections { get; }

    /// <summary>Inhalte der Modulationsleiste (LFOs, Mod-Mix und Rad, Matrix, Pad-Ziele, Morph-Ecken).</summary>
    public MonoModulationEditorViewModel Modulation { get; }

    /// <summary>Das X/Y-Pad.</summary>
    public SoundPadViewModel Pad { get; }

    /// <summary>Seite „Klänge“.</summary>
    public SoundPresetBrowserViewModel Presets { get; }

    /// <summary>Die sechs großen Regler der Einsteiger-Ansicht (dieselben wie auf der Gerätekarte, automatisierbar).</summary>
    public IReadOnlyList<InstrumentMacroViewModel> BeginnerMacros
    {
        get
        {
            // Dieselbe Liste behalten, solange die Regler dieselben sind (sonst entstehen die Regler neu und verlieren beim Ziehen die Maus).
            List<InstrumentMacroViewModel> current = [.. BeginnerMacroIdentifiers.Select(identifier => _card.Macros.FirstOrDefault(macro => macro.Identifier == identifier)).OfType<InstrumentMacroViewModel>()];
            if (_beginnerMacros is null || !current.SequenceEqual(_beginnerMacros))
            {
                _beginnerMacros = current;
            }

            return _beginnerMacros;
        }
    }

    /// <summary>Gezeigte Seite.</summary>
    public MonoEditorPage Page
    {
        get => _page;
        set
        {
            if (SetProperty(ref _page, value))
            {
                RaisePageChanged();
            }
        }
    }

    /// <summary>Seite „Klang“ ist gewählt.</summary>
    public bool IsSoundPage
    {
        get => _page == MonoEditorPage.Sound;
        set
        {
            if (value)
            {
                Page = MonoEditorPage.Sound;
            }
        }
    }

    /// <summary>Seite „Klänge“ ist gewählt.</summary>
    public bool IsPresetsPage
    {
        get => _page == MonoEditorPage.Presets;
        set
        {
            if (value)
            {
                Page = MonoEditorPage.Presets;
            }
        }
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

    InstrumentKind ISoundPresetHost.Kind => InstrumentKind.MonoSynth;

    object ISoundEditor.EditedSound => _sound;

    object ISoundEditor.ReferenceEditedSound => _referenceSound;

    void ISoundEditor.ChangeSound(string mergeKey, Action<object> apply) => Change(mergeKey, sound => apply(sound));

    bool ISoundEditor.KeepsInactiveControls => true;

    IReadOnlyList<string> ISoundPadHost.PadCornerNames => [.. _sound.MorphCorners.Select(corner => corner is null
        ? Text("Mono_CornerEmpty")
        : string.IsNullOrWhiteSpace(corner.Name) ? Text("Mono_CornerSet") : corner.Name)];

    IReadOnlyList<string> ISoundPadHost.PadTargetNames(PadAxis axis) => [.. _sound.PadAssignments
        .Where(assignment => assignment.Axis == axis && assignment.Destination != MonoModulationDestination.None && assignment.Amount != 0.0)
        .Select(assignment => EnumName(assignment.Destination))];

    ILocalizationService ISoundPresetHost.Localization => _localizationService;

    internal ILocalizationService Localization => _localizationService;

    private TrackDefinition Definition => _track.Runtime.Definition;

    /// <summary>Text zu einem Schlüssel.</summary>
    public string Text(string key) => _localizationService[key];

    void ISoundPresetHost.LoadSound(TrackSoundState sound, string descriptionKey) => _ = _track.ApplySoundAsync(sound, descriptionKey);

    string ISoundPresetHost.EncodeSoundForSaving(string name) => MonoSynthSerializer.Encode(SoundWithCardMacros(name.Trim()));

    void ISoundPresetHost.UseUserPreset(UserPreset preset)
    {
        // Die Regler der Karte stecken jetzt im Preset: ohne Abweichungen weiterspielen.
        Definition.InstrumentData = preset.Data;
        Definition.PresetIdentifier = preset.Identifier;
        Definition.InstrumentMacros.Clear();
        _card.RefreshEngine();
        Reload();
    }

    /// <summary>
    /// Der Klang so, wie er gerade klingt: mit den Reglern der Karte. Im Morph-Modus nur mit der Pad-Lage (die Ecken
    /// bleiben erhalten).
    /// </summary>
    internal MonoSynthParameters SoundWithCardMacros(string name)
    {
        MonoSynthParameters named = _sound.Clone();
        named.Name = name;
        Dictionary<string, double> macros = Definition.InstrumentMacros;
        if (named.PadMode == PadMode.Morph)
        {
            named.PadX = macros.TryGetValue("padX", out double x) ? x / 100.0 : named.PadX;
            named.PadY = macros.TryGetValue("padY", out double y) ? y / 100.0 : named.PadY;
            named.PadZ = macros.TryGetValue("padZ", out double z) ? z / 100.0 : named.PadZ;
            return named.Normalize();
        }

        return ((MonoSynthParameters)InstrumentMacros.Apply(InstrumentKind.MonoSynth, named, macros)).Normalize();
    }

    /// <summary>
    /// Ändert den Klang: Änderung an einer Arbeitskopie, Speichern in der Spur, neu laden in die Engine, ein
    /// Rückgängig-Schritt (schnelle Folgeänderungen desselben Werts verschmelzen).
    /// </summary>
    internal void Change(string mergeKey, Action<MonoSynthParameters> apply)
    {
        MonoSynthParameters changed = _sound.Clone();
        apply(changed);
        changed.Normalize();
        string newData = MonoSynthSerializer.Encode(changed);
        string previousData = Definition.InstrumentData;
        if (newData == MonoSynthSerializer.Encode(_sound))
        {
            return;
        }

        StoreData(newData);
        _undoHistory.Record(new InstrumentDataEdit(Definition, "mono." + mergeKey, previousData, newData, StoreData, "Edit_MonoSound"));
    }

    /// <summary>Liest den Klang neu aus der Spur (anderes Preset, Rückgängig).</summary>
    public void Reload()
    {
        _sound = LoadStoredSound();
        _referenceSound = LoadReferenceSound();
        RefreshAll();
    }

    /// <summary>Fenster geschlossen: eine vom Pad gehaltene Note beenden.</summary>
    public void EndAudition() => Pad.ReleaseHeldNote();

    // ---- Formatierung ----

    internal string Hertz(double value) => value >= 1_000.0
        ? (value / 1_000.0).ToString(value >= 10_000.0 ? "0.0" : "0.00", Culture) + " kHz"
        : value.ToString(value >= 100.0 ? "0" : "0.0", Culture) + " Hz";

    internal string Milliseconds(double value) => value >= 1_000.0
        ? (value / 1_000.0).ToString("0.00", Culture) + " s"
        : value.ToString(value >= 10.0 ? "0" : "0.0", Culture) + " ms";

    internal string Percent(double fraction) => (fraction * 100.0).ToString("0", Culture) + " %";

    internal string SignedPercent(double fraction) => (fraction * 100.0).ToString("+0;−0;0", Culture) + " %";

    internal string Octaves(double value) => value.ToString("+0.0;−0.0;0.0", Culture) + " " + Text("Mono_UnitOctaves");

    internal string Semitones(double value) => value.ToString("+0;−0;0", Culture) + " " + Text("Mono_UnitSemitones");

    internal string Cents(double value) => value.ToString("+0;−0;0", Culture) + " ct";

    internal string Decibels(double value) => value.ToString("+0.0;−0.0;0.0", Culture) + " dB";

    internal string Plain(double value) => value.ToString("0.00", Culture);

    internal string EnumName<TEnum>(TEnum value)
        where TEnum : struct, Enum
        => Text("Mono_" + typeof(TEnum).Name + "_" + value.ToString());

    internal Func<int, string> EnumNames<TEnum>()
        where TEnum : struct, Enum
        => index => EnumName((TEnum)Enum.ToObject(typeof(TEnum), index));

    internal static int EnumCount<TEnum>()
        where TEnum : struct, Enum
        => Enum.GetValues<TEnum>().Length;

    private void RaisePageChanged()
    {
        OnPropertyChanged(nameof(IsSoundPage));
        OnPropertyChanged(nameof(IsPresetsPage));
        OnPropertyChanged(nameof(ShowsSoundPage));
        OnPropertyChanged(nameof(ShowsPresetsPage));
    }

    private void RefreshAll()
    {
        foreach (MonoSectionViewModel section in SynthSections.Concat(_vocoder.StripSections))
        {
            section.Refresh();
        }

        Modulation?.Refresh();
        Pad?.Refresh();
        Presets?.Refresh();
        RefreshModuleSummaries();
        OnPropertyChanged(nameof(SoundName));
        OnPropertyChanged(nameof(IsMorphActive));
        OnPropertyChanged(nameof(IsEdited));
        OnPropertyChanged(nameof(BeginnerMacros));
        RevertToPresetCommand.NotifyCanExecuteChanged();
    }

    private MonoSynthParameters LoadStoredSound()
    {
        TrackDefinition definition = Definition;
        if (MonoSynthSerializer.TryDecode(definition.InstrumentData) is { } stored)
        {
            return stored;
        }

        // Werks-Preset: der Pegelabgleich der Spur wandert in den Klang, damit er beim Bearbeiten gleich laut bleibt.
        MonoSynthParameters preset = (MonoSynthPresets.FindByIdentifier(definition.PresetIdentifier) ?? MonoSynthPresets.WarmBass).CreateParameters();
        preset.OutputGainDecibels += InstrumentLevelCalibration.TrimDecibels(definition);
        if (string.IsNullOrEmpty(preset.Name))
        {
            preset.Name = InstrumentCatalog.DescribeSound(definition, Culture);
        }

        return preset.Normalize();
    }

    private MonoSynthParameters LoadReferenceSound()
    {
        if (_services?.Library.Find(Definition.PresetIdentifier) is UserPreset own && MonoSynthSerializer.TryDecode(own.Data) is { } ownSound)
        {
            return ownSound;
        }

        MonoSynthParameters preset = (MonoSynthPresets.FindByIdentifier(Definition.PresetIdentifier) ?? MonoSynthPresets.WarmBass).CreateParameters();
        return preset.Normalize();
    }

    private void StoreData(string instrumentData)
    {
        Definition.InstrumentData = instrumentData;
        _sound = LoadStoredSound();
        _card.RefreshEngine();
        RefreshAll();
    }

    private void RevertToPreset()
    {
        if (!IsEdited)
        {
            return;
        }

        // Eigenes Preset: dessen Klangdaten; Werks-Preset: keine eigenen Daten mehr.
        string previousData = Definition.InstrumentData;
        string presetData = _services?.Library.Find(Definition.PresetIdentifier)?.Data ?? string.Empty;
        StoreData(presetData);
        _undoHistory.Record(new InstrumentDataEdit(Definition, "mono.revert", previousData, presetData, StoreData, "Edit_MonoSound"));
    }
}

/// <summary>
/// Rückgängig machbare Änderung eigener Klangdaten eines Instruments: speichert die Klangdaten der Spur vorher und
/// nachher. Schnell aufeinanderfolgende Änderungen desselben Werts (Ziehen am Regler) verschmelzen zu einem Schritt.
/// </summary>
public sealed class InstrumentDataEdit : IMergeableEdit
{
    private static readonly TimeSpan MergeWindow = TimeSpan.FromSeconds(1.5);
    private readonly TrackDefinition _definition;
    private readonly string _mergeKey;
    private readonly string _dataBefore;
    private readonly Action<string> _apply;
    private string _dataAfter;
    private DateTime _lastChangeTime = DateTime.UtcNow;

    /// <summary>Erzeugt den Schritt (die Änderung ist bereits ausgeführt).</summary>
    public InstrumentDataEdit(TrackDefinition definition, string mergeKey, string dataBefore, string dataAfter, Action<string> apply, string descriptionKey)
    {
        _definition = definition;
        _mergeKey = mergeKey;
        _dataBefore = dataBefore;
        _dataAfter = dataAfter;
        _apply = apply;
        DescriptionKey = descriptionKey;
    }

    /// <inheritdoc />
    public string DescriptionKey { get; }

    /// <inheritdoc />
    public void Undo() => _apply(_dataBefore);

    /// <inheritdoc />
    public void Redo() => _apply(_dataAfter);

    /// <inheritdoc />
    public bool TryMerge(IUndoableEdit followingEdit)
    {
        if (followingEdit is not InstrumentDataEdit following
            || !ReferenceEquals(following._definition, _definition)
            || following._mergeKey != _mergeKey
            || following._lastChangeTime - _lastChangeTime > MergeWindow)
        {
            return false;
        }

        _dataAfter = following._dataAfter;
        _lastChangeTime = following._lastChangeTime;
        return true;
    }
}

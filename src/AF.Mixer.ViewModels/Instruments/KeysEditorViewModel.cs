using AF.Mixer.Dsp.Effects;
using AF.Mixer.Dsp.Instruments.Keys;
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

/// <summary>Seiten des Editors der AF Keys.</summary>
public enum KeysEditorPage
{
    /// <summary>Klang: Signalweg mit acht Modulen, Detailfeld, Pad und Leiste (Pad-Ziele, Morph, Tastatur, Anschlag, Stimmung).</summary>
    Sound,

    /// <summary>Preset-Browser.</summary>
    Presets,
}

/// <summary>
/// Editor der AF Keys im Instrument-Fenster. Einsteiger sehen die Modelle der Schicht A, drei große Regler und das
/// Pad; ab Standard gibt es die Seiten Klang und Klänge (kompakte Oberfläche nach Variante B): die bearbeitete
/// Schicht als Segment im Kopf (A · B, „B +“ legt eine zweite an), der Signalweg mit acht Modulen in der Reihenfolge
/// des Klangs (Instrument, Mechanik, Resonanz, Geräusche, Preamp/EQ, Vari-Pan, Effekte, Raum), das Detailfeld, das
/// Pad und die Leiste mit Pad-Zielen, Morph-Ecken, Tastatur, Anschlag und Stimmung. Die Mechanik folgt dem Modell;
/// was das Modell nicht hat oder gerade nicht wirkt, bleibt gesperrt an seinem Platz und nennt Grund und Lösung.
/// Helligkeit, Ausklang, Tremolo, Raum, Lautstärke und Balance sind Regler der Gerätekarte – automatisierbar; ist
/// ein solcher Regler gesetzt, ändert der Editor ihn statt des Klangs (sonst wäre die Änderung nicht zu hören). Jede
/// Änderung ist sofort zu hören, landet als eigener Klang in der Spur und lässt sich rückgängig machen.
/// </summary>
public sealed partial class KeysEditorViewModel : ObservableObject, ISoundPresetHost, ISoundPadHost
{
    private static readonly string[] BigMacroIdentifiers = ["brightness", "room", "volume"];

    // Regler der Gerätekarte, die einen Wert des Klangs ersetzen, solange sie gesetzt sind. Helligkeit, Ausklang und
    // Tremolo setzen Schicht A; Schicht B folgt um dieselbe Änderung.
    private static readonly string[] CardBackedIdentifiers = ["brightness", "decay", "tremolo", "room", "volume", "balance"];

    private readonly TrackViewModel _track;
    private readonly InstrumentCardViewModel _card;
    private readonly ILocalizationService _localizationService;
    private readonly UndoHistory _undoHistory;
    private readonly KeysEditorServices? _services;
    private KeysParameters _sound;
    private KeysParameters _referenceSound;
    private KeysParameters _effectiveSound;
    private KeysParameters _resolvedSound;
    private KeysEditorPage _page;
    private int _selectedLayer;
    private List<InstrumentMacroViewModel>? _bigMacros;
    private List<KeysModelTileViewModel>? _modelTiles;
    private List<KeysCharacterViewModel>? _characters;

    /// <summary>Erzeugt den Editor für eine Keys-Spur.</summary>
    public KeysEditorViewModel(TrackViewModel track, InstrumentCardViewModel card, ILocalizationService localizationService, UndoHistory undoHistory, AreaLevel level, KeysEditorServices? services = null)
    {
        _track = track;
        _card = card;
        _localizationService = localizationService;
        _undoHistory = undoHistory;
        _services = services;
        Level = level;
        _sound = LoadStoredSound();
        _referenceSound = LoadReferenceSound();
        _effectiveSound = ResolveEffective();
        _resolvedSound = ResolveSounding();
        RevertToPresetCommand = new RelayCommand(RevertToPreset, () => IsEdited);

        LayerTabs = [new KeysLayerTabViewModel(this, 0), new KeysLayerTabViewModel(this, 1)];
        Families = [.. Enum.GetValues<KeysFamily>().Select(family => new KeysFamilyOptionViewModel(this, family))];
        BeginnerTiles = [.. Enum.GetValues<KeysModel>().Select(model => new KeysModelTileViewModel(this, model, beginner: true))];
        KeyTuning = new KeysKeyTuningViewModel(this);
        ClavFilterTabs =
        [
            Toggle("Keys_ClavBrilliant", layer => layer.ClavBrilliant, (layer, value) => layer.ClavBrilliant = value, "Help_Keys_ClavFilters"),
            Toggle("Keys_ClavTreble", layer => layer.ClavTreble, (layer, value) => layer.ClavTreble = value, "Help_Keys_ClavFilters"),
            Toggle("Keys_ClavMedium", layer => layer.ClavMedium, (layer, value) => layer.ClavMedium = value, "Help_Keys_ClavFilters"),
            Toggle("Keys_ClavSoft", layer => layer.ClavSoft, (layer, value) => layer.ClavSoft = value, "Help_Keys_ClavFilters"),
        ];
        RegisterTabs =
        [
            Toggle("Keys_Register8I", layer => layer.Harpsichord8I, (layer, value) => layer.Harpsichord8I = value, "Help_Keys_Registers"),
            Toggle("Keys_Register8II", layer => layer.Harpsichord8II, (layer, value) => layer.Harpsichord8II = value, "Help_Keys_Registers"),
            Toggle("Keys_Register4", layer => layer.Harpsichord4, (layer, value) => layer.Harpsichord4 = value, "Help_Keys_Registers"),
            Toggle("Keys_RegisterLute", layer => layer.HarpsichordLute, (layer, value) => layer.HarpsichordLute = value, "Help_Keys_Registers"),
        ];
        BuildSections();

        PadAssignments = [.. Enumerable.Range(0, KeysParameters.PadAssignmentCount).Select(BuildPadAssignment)];
        Pad = new SoundPadViewModel(this, track, card, PadAssignments[0], PadAssignments[3]);
        PadSettings = new MonoSectionViewModel(this, "Mono_PadSettings",
        [
            new MonoChoiceViewModel(this, "Mono_PadModeChoice", sound => (int)sound.PadMode, (sound, value) => sound.PadMode = (PadMode)value,
                Enum.GetValues<PadMode>().Length, MonoNames<PadMode>(), helpKey: "Help_Keys_PadMode"),
            new MonoChoiceViewModel(this, "Mono_PadRelease", sound => (int)sound.PadReleaseBehavior, (sound, value) => sound.PadReleaseBehavior = (PadReleaseBehavior)value,
                Enum.GetValues<PadReleaseBehavior>().Length, MonoNames<PadReleaseBehavior>()),
            When(new MonoKnobViewModel(this, "Mono_PadSpring", sound => sound.PadSpringMilliseconds, (sound, value) => sound.PadSpringMilliseconds = value,
                new MonoKnobScale(20.0, 2_000.0, true), Milliseconds), sound => sound.PadReleaseBehavior != PadReleaseBehavior.Hold, "Poly_ReasonPadHolds", "Poly_FixPadSpring",
                sound => sound.PadReleaseBehavior = PadReleaseBehavior.SpringToCenter),
        ]);
        MorphCorners = [.. Enumerable.Range(0, 4).Select(index => new KeysMorphCornerViewModel(this, index))];
        Presets = new SoundPresetBrowserViewModel(this, services?.Library, services?.Dialogs, services?.ReportStatus);
        AddLayerCommand = new RelayCommand(AddSecondLayer, () => !HasSecondLayer);
        BuildModules();
        RefreshAll();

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
            // Schnellregler (Helligkeit, Raum, Pad-Achsen, Rückgängig, Automation) geändert: Anzeige nachziehen.
            if (args.PropertyName is nameof(InstrumentCardViewModel.IsEditedPreset) or nameof(InstrumentCardViewModel.CanCompareWithPreset))
            {
                RefreshFromCard();
            }
        };
        track.SoundChanged += (_, _) => Reload();
    }

    /// <summary>Komplexitätsstufe des Bereichs „Editor“.</summary>
    public AreaLevel Level { get; }

    /// <summary>Einsteiger: Modelle, große Regler und Pad.</summary>
    public bool IsBeginner => Level.IsBeginner;

    /// <summary>Alle Bedienelemente zeigen.</summary>
    public bool IsExpert => Level.IsExpert;

    /// <summary>Seitenumschalter zeigen (ab Standard).</summary>
    public bool ShowsPages => !Level.IsBeginner;

    /// <summary>Seite „Klang“ zu sehen.</summary>
    public bool ShowsSoundPage => ShowsPages && IsSoundPage;

    /// <summary>Seite „Klänge“ zu sehen.</summary>
    public bool ShowsPresetsPage => ShowsPages && IsPresetsPage;

    /// <summary>Das Pad zu sehen (Einsteiger und die Seite Klang).</summary>
    public bool ShowsPad => !ShowsPresetsPage;

    /// <summary>Aktuelle Sprache.</summary>
    public CultureInfo Culture => _localizationService.CurrentCulture;

    /// <summary>Bearbeiteter Klang (ohne Schnellregler). Nur lesen; ändern über die Bedienelemente.</summary>
    public KeysParameters Sound => _sound;

    /// <summary>Was die Bedienelemente zeigen: der Klang mit den gesetzten Reglern der Karte (ohne Pad-Wirkung).</summary>
    public KeysParameters ShownSound => _effectiveSound;

    /// <summary>Was gerade klingt: mit Schnellreglern, Pad und Morph.</summary>
    public KeysParameters SoundingSound => _resolvedSound;

    /// <summary>Grundklang für „Doppelklick setzt zurück“.</summary>
    public KeysParameters ReferenceSound => _referenceSound;

    /// <summary>Gewählte Schicht 0 (A) oder 1 (B); bei „Einzeln“ immer A.</summary>
    public int SelectedLayer
    {
        get => _sound.Mode == KeysLayerMode.Solo ? 0 : _selectedLayer;
        set
        {
            int clamped = Math.Clamp(value, 0, 1);
            if (clamped != _selectedLayer)
            {
                _selectedLayer = clamped;
                RefreshAll();
            }
        }
    }

    /// <summary>„A“ oder „B“.</summary>
    public string CurrentLayerLetter => SelectedLayer == 0 ? "A" : "B";

    /// <summary>Die gewählte Schicht, wie die Bedienelemente sie zeigen.</summary>
    public KeysLayerParameters CurrentLayer => _effectiveSound.Layer(SelectedLayer);

    /// <summary>Familie der gewählten Schicht.</summary>
    public KeysFamily CurrentFamily => CurrentLayer.Family;

    /// <summary>Flügel oder Klavier gewählt.</summary>
    public bool IsHammered => CurrentLayer.IsHammered;

    /// <summary>E-Piano gewählt.</summary>
    public bool IsElectric => CurrentLayer.Family == KeysFamily.ElectricPiano;

    /// <summary>Clavinet gewählt.</summary>
    public bool IsClavinet => CurrentLayer.Model == KeysModel.Clavinet;

    /// <summary>Cembalo gewählt.</summary>
    public bool IsHarpsichord => CurrentLayer.Model == KeysModel.Harpsichord;

    /// <summary>Schicht B spielt mit (Layer oder Split).</summary>
    public bool HasSecondLayer => _sound.Mode != KeysLayerMode.Solo;

    /// <summary>Spielweise im Kopf („Einzeln“, „Layer“, „Split bei C4“).</summary>
    public string ModeText => _sound.Mode == KeysLayerMode.Split
        ? string.Format(Culture, Text("Keys_ModeSplitAt"), NoteName(_sound.SplitNote))
        : Text("Keys_KeysLayerMode_" + _sound.Mode);

    /// <summary>Splitpunkt (erste Note von Schicht A).</summary>
    public int SplitNote
    {
        get => _sound.SplitNote;
        set
        {
            int clamped = Math.Clamp(value, 28, 100);
            if (clamped != _sound.SplitNote)
            {
                Change("split", sound => sound.SplitNote = clamped);
            }
        }
    }

    /// <summary>Splitpunkt als Notenname („C4“).</summary>
    public string SplitNoteText => NoteName(_sound.SplitNote);

    /// <summary>Segment der Schichten im Kopf: A und B (bei „Einzeln“ „B +“).</summary>
    public IReadOnlyList<KeysLayerTabViewModel> LayerTabs { get; }

    /// <summary>„B +“: legt Schicht B an (Spielweise Layer) und wählt sie.</summary>
    public IRelayCommand AddLayerCommand { get; }

    /// <summary>Familien (Flügel, Klavier, E-Piano, Clavinet &amp; Cembalo).</summary>
    public IReadOnlyList<KeysFamilyOptionViewModel> Families { get; }

    /// <summary>Modelle der Familie der gewählten Schicht.</summary>
    public IReadOnlyList<KeysModelTileViewModel> ModelTiles
    {
        get
        {
            KeysFamily family = CurrentFamily;
            if (_modelTiles is null || _modelTiles.Count == 0 || _modelTiles[0].Family != family)
            {
                _modelTiles = [.. Enum.GetValues<KeysModel>().Where(model => KeysLayerParameters.FamilyOf(model) == family).Select(model => new KeysModelTileViewModel(this, model, beginner: false))];
            }

            return _modelTiles;
        }
    }

    /// <summary>Alle Modelle für die Einsteiger-Ansicht (Schicht A).</summary>
    public IReadOnlyList<KeysModelTileViewModel> BeginnerTiles { get; }

    /// <summary>Charakter-Voreinstellungen der Familie (wie der Smart-Modus eines Klaviertechnikers).</summary>
    public IReadOnlyList<KeysCharacterViewModel> Characters
    {
        get
        {
            KeysFamily family = CurrentFamily;
            if (_characters is null || _characters.Count == 0 || _characters[0].Family != family)
            {
                _characters = [.. KeysCharacters.For(family).Select(character => new KeysCharacterViewModel(this, character))];
            }

            return _characters;
        }
    }

    /// <summary>Große Regler der Einsteiger-Ansicht (Regler der Gerätekarte).</summary>
    public IReadOnlyList<InstrumentMacroViewModel> BigMacros
    {
        get
        {
            // Dieselbe Liste behalten, solange die Regler der Karte dieselben sind (sonst verlöre ein gezogener Regler die Maus).
            List<InstrumentMacroViewModel> current = [.. BigMacroIdentifiers.Select(identifier => _card.Macros.FirstOrDefault(macro => macro.Identifier == identifier)).OfType<InstrumentMacroViewModel>()];
            if (_bigMacros is null || !current.SequenceEqual(_bigMacros))
            {
                _bigMacros = current;
            }

            return _bigMacros;
        }
    }

    /// <summary>Filter-Wippen des Clavinets (Brilliant, Treble, Medium, Soft).</summary>
    public IReadOnlyList<MonoToggleViewModel> ClavFilterTabs { get; }

    /// <summary>Register des Cembalos (8′ I, 8′ II, 4′, Laute).</summary>
    public IReadOnlyList<MonoToggleViewModel> RegisterTabs { get; }

    /// <summary>Stimmung je Taste.</summary>
    public KeysKeyTuningViewModel KeyTuning { get; }

    /// <summary>Das X/Y-Pad.</summary>
    public SoundPadViewModel Pad { get; }

    /// <summary>Neun Pad-Ziele (je drei für X, Y, Z).</summary>
    public IReadOnlyList<MonoPadAssignmentViewModel> PadAssignments { get; }

    /// <summary>Pad-Modus, Loslassen, Federzeit.</summary>
    public MonoSectionViewModel PadSettings { get; }

    /// <summary>Die vier Morph-Ecken.</summary>
    public IReadOnlyList<KeysMorphCornerViewModel> MorphCorners { get; }

    /// <summary>Morph-Modus aktiv (alle Ecken belegt).</summary>
    public bool IsMorphActive => _sound.PadMode == PadMode.Morph && _sound.MorphCorners.All(corner => corner is not null);

    /// <summary>Morph gewählt.</summary>
    public bool IsMorphMode => _sound.PadMode == PadMode.Morph;

    /// <summary>Seite „Klänge“.</summary>
    public SoundPresetBrowserViewModel Presets { get; }

    /// <summary>Gezeigte Seite.</summary>
    public KeysEditorPage Page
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

    /// <summary>Seite „Klang“ gewählt.</summary>
    public bool IsSoundPage
    {
        get => _page == KeysEditorPage.Sound;
        set
        {
            if (value)
            {
                Page = KeysEditorPage.Sound;
            }
        }
    }

    /// <summary>Seite „Klänge“ gewählt.</summary>
    public bool IsPresetsPage
    {
        get => _page == KeysEditorPage.Presets;
        set
        {
            if (value)
            {
                Page = KeysEditorPage.Presets;
            }
        }
    }

    /// <summary>Name des Klangs.</summary>
    public string SoundName
    {
        get => _sound.Name;
        set => Change("name", sound => sound.Name = (value ?? string.Empty).Trim());
    }

    /// <summary>Der Klang weicht vom Werks-Preset bzw. vom eigenen Preset ab.</summary>
    public bool IsEdited => _card.IsEditedPreset
        || (_services?.Library.Find(Definition.PresetIdentifier) is UserPreset own && !string.Equals(own.Data, Definition.InstrumentData, StringComparison.Ordinal));

    /// <summary>Zurück zum unveränderten Preset (rückgängig zu machen).</summary>
    public IRelayCommand RevertToPresetCommand { get; }

    /// <summary>Kennung des gespielten Presets.</summary>
    public string CurrentPresetIdentifier => Definition.PresetIdentifier;

    InstrumentKind ISoundPresetHost.Kind => InstrumentKind.Keys;

    ILocalizationService ISoundPresetHost.Localization => _localizationService;

    object ISoundEditor.EditedSound => _effectiveSound;

    bool ISoundEditor.KeepsInactiveControls => true;

    object ISoundEditor.ReferenceEditedSound => _referenceSound;

    IReadOnlyList<string> ISoundPadHost.PadCornerNames => [.. _sound.MorphCorners.Select(corner => corner is null
        ? Text("Mono_CornerEmpty")
        : Describe(corner))];

    private TrackDefinition Definition => _track.Runtime.Definition;

    /// <summary>Text zu einem Schlüssel.</summary>
    public string Text(string key) => _localizationService[key];

    /// <summary>Kurzbeschreibung eines Klangs („Konzertflügel + Tine“).</summary>
    public string Describe(KeysParameters sound)
    {
        ArgumentNullException.ThrowIfNull(sound);
        string a = ModelName(sound.LayerA.Model);
        return sound.Mode switch
        {
            KeysLayerMode.Layer => a + " + " + ModelName(sound.LayerB.Model),
            KeysLayerMode.Split => ModelName(sound.LayerB.Model) + " | " + a,
            _ => a,
        };
    }

    /// <summary>Name eines Modells.</summary>
    public string ModelName(KeysModel model) => Text("Keys_KeysModel_" + model);

    IReadOnlyList<string> ISoundPadHost.PadTargetNames(PadAxis axis) => [.. _sound.PadAssignments
        .Where(assignment => assignment.Axis == axis && assignment.Target != KeysPadTarget.None && assignment.Amount != 0.0)
        .Select(assignment => Text("Keys_KeysPadTarget_" + assignment.Target))];

    void ISoundEditor.ChangeSound(string mergeKey, Action<object> apply) => ChangeShown(mergeKey, sound => apply(sound));

    void ISoundPresetHost.LoadSound(TrackSoundState sound, string descriptionKey) => _ = _track.ApplySoundAsync(sound, descriptionKey);

    string ISoundPresetHost.EncodeSoundForSaving(string name) => KeysSerializer.Encode(SoundWithCardMacros(name.Trim()));

    void ISoundPresetHost.UseUserPreset(UserPreset preset)
    {
        // Die Regler der Karte stecken jetzt im Preset: ohne Abweichungen weiterspielen.
        Definition.InstrumentData = preset.Data;
        Definition.PresetIdentifier = preset.Identifier;
        Definition.InstrumentMacros.Clear();
        _card.RefreshEngine();
        Reload();
    }

    /// <summary>Der Klang so, wie er eingestellt ist: mit den Reglern der Karte, die Pad-Lage bleibt eine Lage.</summary>
    internal KeysParameters SoundWithCardMacros(string name)
    {
        KeysParameters named = _sound.Clone();
        named.Name = name;
        return InstrumentMacros.WithKeysMacros(named, Definition.InstrumentMacros);
    }

    /// <summary>
    /// Ändert den Klang: Arbeitskopie ändern, in der Spur speichern, neu in die Engine laden, ein Rückgängig-Schritt
    /// (schnelle Folgeänderungen desselben Werts verschmelzen). Ändert den Klang ohne die Regler der Karte – für
    /// Werte, die keiner davon ersetzt.
    /// </summary>
    internal void Change(string mergeKey, Action<KeysParameters> apply)
    {
        KeysParameters changed = _sound.Clone();
        apply(changed);
        changed.Normalize();
        string newData = KeysSerializer.Encode(changed);
        string previousData = Definition.InstrumentData;
        if (newData == KeysSerializer.Encode(_sound))
        {
            return;
        }

        StoreData(newData);
        _undoHistory.Record(new InstrumentDataEdit(Definition, "keys." + mergeKey, previousData, newData, StoreData, "Edit_KeysSound"));
    }

    /// <summary>
    /// Ändert, was die Bedienelemente zeigen: Werte, die ein gesetzter Regler der Gerätekarte ersetzt (Helligkeit,
    /// Ausklang, Tremolo, Raum, Lautstärke, Balance), ändert es über die Karte – sonst wäre die Änderung nicht zu
    /// hören –, alle anderen im Klang (je ein Rückgängig-Schritt). Schicht B folgt den Reglern der Karte um dieselbe
    /// Änderung wie A; deshalb bekommt sie im Klang den Wert, mit dem sie so klingt wie gezeigt.
    /// </summary>
    internal void ChangeShown(string mergeKey, Action<KeysParameters> apply)
    {
        KeysParameters before = _effectiveSound;
        KeysParameters after = before.Clone();
        apply(after);
        after.Normalize();
        Dictionary<string, double> macros = Definition.InstrumentMacros;
        Dictionary<string, double> cardValues = [];
        foreach (string identifier in CardBackedIdentifiers)
        {
            if (macros.TryGetValue(identifier, out double current))
            {
                double wanted = CardValue(after, identifier);
                cardValues[identifier] = Math.Abs(wanted - CardValue(before, identifier)) > 1e-9 ? wanted : current;
            }
        }

        // Im Klang nur, was kein gesetzter Regler überdeckt (sonst bliebe eine unhörbare Änderung zurück).
        KeysParameters raw = _sound;
        void ApplyToRaw(KeysParameters sound)
        {
            apply(sound);
            foreach ((string identifier, double cardValue) in cardValues)
            {
                CopyCardField(raw, sound, identifier);
                bool cardMoves = Math.Abs(cardValue - macros[identifier]) > 1e-9;
                if (IsLayerCoupled(identifier) && (cardMoves || Math.Abs(LayerBValue(after, identifier) - LayerBValue(before, identifier)) > 1e-9))
                {
                    SetRawLayerB(sound, identifier, LayerBValue(after, identifier), cardValue);
                }
            }
        }

        List<(string Identifier, double Value)> cardChanges = [.. cardValues.Where(pair => Math.Abs(pair.Value - macros[pair.Key]) > 1e-9).Select(pair => (pair.Key, pair.Value))];
        if (cardChanges.Count == 0)
        {
            Change(mergeKey, ApplyToRaw);
            return;
        }

        KeysParameters changedRaw = raw.Clone();
        ApplyToRaw(changedRaw);
        if (KeysSerializer.Encode(changedRaw.Normalize()) == KeysSerializer.Encode(_sound))
        {
            // Nur Regler der Karte (Drehen am Regler): deren Schritte verschmelzen beim Ziehen.
            foreach ((string identifier, double value) in cardChanges)
            {
                _card.ChangeMacro(identifier, value);
            }
        }
        else
        {
            // Klang und Karte zugleich (Modell, Charakter, Lösung einer Sperre): ein gemeinsamer Rückgängig-Schritt.
            string previousData = Definition.InstrumentData;
            Dictionary<string, double> previousCard = cardChanges.ToDictionary(change => change.Identifier, change => macros[change.Identifier]);
            using (_undoHistory.SuspendRecording())
            {
                Change(mergeKey, ApplyToRaw);
                foreach ((string identifier, double value) in cardChanges)
                {
                    _card.ChangeMacro(identifier, value);
                }
            }

            string newData = Definition.InstrumentData;
            Dictionary<string, double> newCard = cardChanges.ToDictionary(change => change.Identifier, change => change.Value);
            _undoHistory.Record(new DelegateEdit(() => RestoreSoundAndCard(previousData, previousCard), () => RestoreSoundAndCard(newData, newCard), "Edit_KeysSound"));
        }

        RefreshFromCard();
    }

    /// <summary>Ändert die gewählte Schicht.</summary>
    internal void ChangeLayer(string mergeKey, Action<KeysLayerParameters> apply)
    {
        int index = SelectedLayer;
        ChangeShown("layer" + index.ToString(CultureInfo.InvariantCulture) + "." + mergeKey, sound => apply(sound.Layer(index)));
    }

    /// <summary>Wählt ein Modell für die gewählte (Einsteiger: erste) Schicht: Charakter des Modells, Effekte bleiben.</summary>
    internal void SelectModel(KeysModel model, bool beginner)
    {
        int index = beginner ? 0 : SelectedLayer;
        if (_sound.Layer(index).Model != model)
        {
            ChangeShown("model", sound => ApplyModel(sound, index, model));
        }
    }

    /// <summary>Wählt eine Familie: ihr erstes Modell.</summary>
    internal void SelectFamily(KeysFamily family)
    {
        if (CurrentFamily != family)
        {
            SelectModel(Enum.GetValues<KeysModel>().First(model => KeysLayerParameters.FamilyOf(model) == family), beginner: false);
        }
    }

    /// <summary>Setzt eine Charakter-Voreinstellung der gewählten Schicht.</summary>
    internal void ApplyCharacter(KeysCharacter character)
        => ChangeShown("character", sound => character.Apply(sound.Layer(SelectedLayer), sound));

    /// <summary>Wählt die Spielweise (Einzeln, Layer, Split).</summary>
    internal void SetMode(KeysLayerMode mode)
    {
        if (_sound.Mode != mode)
        {
            Change("mode", sound => sound.Mode = mode);
        }
    }

    /// <summary>Liest den Klang neu aus der Spur (anderes Preset, Rückgängig).</summary>
    public void Reload()
    {
        _sound = LoadStoredSound();
        _referenceSound = LoadReferenceSound();
        RefreshAll();
    }

    /// <summary>Fenster geschlossen: vom Pad gehaltene Noten beenden.</summary>
    public void EndAudition() => Pad.ReleaseHeldNote();

    /// <summary>Schnellregler der Karte haben sich geändert: Anzeige nachziehen.</summary>
    internal void RefreshFromCard()
    {
        _effectiveSound = ResolveEffective();
        _resolvedSound = ResolveSounding();
        RefreshControls();
        RefreshModuleSummaries();
        Pad.Refresh();
        RevertToPresetCommand.NotifyCanExecuteChanged();
        OnPropertyChanged(nameof(BigMacros));
        OnPropertyChanged(nameof(IsEdited));
        OnPropertyChanged(nameof(ShownSound));
        OnPropertyChanged(nameof(SoundingSound));
    }

    /// <summary>Legt den aktuellen Klang in eine Morph-Ecke.</summary>
    internal void StoreMorphCorner(int index)
    {
        KeysParameters corner = SoundWithCardMacros(_sound.Name);
        corner.PadX = 0.0;
        corner.PadY = 0.0;
        corner.PadZ = 0.0;
        corner.PadMode = PadMode.Assign;
        corner.MorphCorners = new KeysParameters?[4];
        Change("morph.corner", sound => sound.MorphCorners[index] = corner);
    }

    /// <summary>Leert eine Morph-Ecke.</summary>
    internal void ClearMorphCorner(int index) => Change("morph.corner", sound => sound.MorphCorners[index] = null);

    // ---- Formatierung ----

    internal string Percent(double fraction) => (fraction * 100.0).ToString("0", Culture) + " %";

    internal string SignedPercent(double fraction) => (fraction * 100.0).ToString("+0;−0;0", Culture) + " %";

    internal string Factor(double value) => "× " + value.ToString("0.00", Culture);

    internal string Milliseconds(double value) => value >= 1_000.0
        ? (value / 1_000.0).ToString("0.00", Culture) + " s"
        : value.ToString(value >= 10.0 ? "0" : "0.0", Culture) + " ms";

    internal string Hertz(double value) => value.ToString(value >= 100.0 ? "0" : "0.0", Culture) + " Hz";

    internal string ConcertPitch(double value) => value.ToString("0.0", Culture) + " Hz";

    internal string Decibels(double value) => value.ToString("+0.0;−0.0;0.0", Culture) + " dB";

    internal string Cents(double value) => value.ToString("+0.0;−0.0;0.0", Culture) + " ct";

    internal string Octaves(double value) => value.ToString("+0;−0;0", Culture);

    internal string NoteName(double noteNumber) => EditGrid.NoteName((int)noteNumber, Culture);

    internal Func<int, string> EnumNames<TEnum>()
        where TEnum : struct, Enum
        => index => Text("Keys_" + typeof(TEnum).Name + "_" + ((TEnum)Enum.ToObject(typeof(TEnum), index)).ToString());

    // Wert eines Reglers der Karte, wie er im Klang steht (Skala der Karte).
    private static double CardValue(KeysParameters sound, string identifier) => identifier switch
    {
        "brightness" => sound.LayerA.Brightness * 100.0,
        "decay" => sound.LayerA.DecayFactor * 100.0,
        "tremolo" => sound.LayerA.VariPanDepth * 100.0,
        "room" => sound.RoomAmount * 100.0,
        "volume" => sound.Volume * 100.0,
        _ => sound.Balance * 100.0,
    };

    private static bool IsLayerCoupled(string identifier) => identifier is "brightness" or "decay" or "tremolo";

    private static double LayerBValue(KeysParameters sound, string identifier) => identifier switch
    {
        "brightness" => sound.LayerB.Brightness,
        "decay" => sound.LayerB.DecayFactor,
        _ => sound.LayerB.VariPanDepth,
    };

    // Schicht B im Klang so setzen, dass sie mit dem Regler der Karte (A = Kartenwert, B um dieselbe Änderung) wie gewünscht klingt.
    private static void SetRawLayerB(KeysParameters raw, string identifier, double shown, double cardValue)
    {
        switch (identifier)
        {
            case "brightness":
                raw.LayerB.Brightness = Math.Clamp(shown - ((cardValue / 100.0) - raw.LayerA.Brightness), 0.0, 1.0);
                break;
            case "decay":
                double ratio = (cardValue / 100.0) / Math.Max(0.05, raw.LayerA.DecayFactor);
                raw.LayerB.DecayFactor = Math.Clamp(shown / Math.Max(0.05, ratio), 0.3, 3.0);
                break;
            default:
                raw.LayerB.VariPanDepth = Math.Clamp(shown - ((cardValue / 100.0) - raw.LayerA.VariPanDepth), 0.0, 1.0);
                break;
        }
    }

    private static void CopyCardField(KeysParameters from, KeysParameters to, string identifier)
    {
        switch (identifier)
        {
            case "brightness":
                to.LayerA.Brightness = from.LayerA.Brightness;
                break;
            case "decay":
                to.LayerA.DecayFactor = from.LayerA.DecayFactor;
                break;
            case "tremolo":
                to.LayerA.VariPanDepth = from.LayerA.VariPanDepth;
                break;
            case "room":
                to.RoomAmount = from.RoomAmount;
                break;
            case "volume":
                to.Volume = from.Volume;
                break;
            default:
                to.Balance = from.Balance;
                break;
        }
    }

    private Func<int, string> MonoNames<TEnum>()
        where TEnum : struct, Enum
        => index => Text("Mono_" + typeof(TEnum).Name + "_" + ((TEnum)Enum.ToObject(typeof(TEnum), index)).ToString());

    private void AddSecondLayer()
    {
        if (HasSecondLayer)
        {
            return;
        }

        _selectedLayer = 1;
        Change("mode", sound => sound.Mode = KeysLayerMode.Layer);
    }

    private void RaisePageChanged()
    {
        OnPropertyChanged(nameof(IsSoundPage));
        OnPropertyChanged(nameof(IsPresetsPage));
        OnPropertyChanged(nameof(ShowsSoundPage));
        OnPropertyChanged(nameof(ShowsPresetsPage));
        OnPropertyChanged(nameof(ShowsPad));
    }

    private void RefreshAll()
    {
        _effectiveSound = ResolveEffective();
        _resolvedSound = ResolveSounding();
        RefreshControls();
        foreach (KeysLayerTabViewModel tab in LayerTabs ?? [])
        {
            tab.Refresh();
        }

        foreach (KeysFamilyOptionViewModel family in Families ?? [])
        {
            family.Refresh();
        }

        foreach (KeysModelTileViewModel tile in (BeginnerTiles ?? []).Concat(_modelTiles ?? []))
        {
            tile.Refresh();
        }

        KeyTuning?.Refresh();
        PadSettings?.Refresh();
        foreach (MonoPadAssignmentViewModel assignment in PadAssignments ?? [])
        {
            assignment.Refresh();
        }

        foreach (KeysMorphCornerViewModel corner in MorphCorners ?? [])
        {
            corner.Refresh();
        }

        Pad?.Refresh();
        Presets?.Refresh();
        RefreshModuleSummaries();
        AddLayerCommand?.NotifyCanExecuteChanged();
        OnPropertyChanged(nameof(SoundName));
        OnPropertyChanged(nameof(ShownSound));
        OnPropertyChanged(nameof(SoundingSound));
        OnPropertyChanged(nameof(SelectedLayer));
        OnPropertyChanged(nameof(CurrentLayer));
        OnPropertyChanged(nameof(CurrentLayerLetter));
        OnPropertyChanged(nameof(CurrentFamily));
        OnPropertyChanged(nameof(IsHammered));
        OnPropertyChanged(nameof(IsElectric));
        OnPropertyChanged(nameof(IsClavinet));
        OnPropertyChanged(nameof(IsHarpsichord));
        OnPropertyChanged(nameof(HasSecondLayer));
        OnPropertyChanged(nameof(ModeText));
        OnPropertyChanged(nameof(SplitNote));
        OnPropertyChanged(nameof(SplitNoteText));
        OnPropertyChanged(nameof(ModelTiles));
        OnPropertyChanged(nameof(Characters));
        OnPropertyChanged(nameof(IsMorphActive));
        OnPropertyChanged(nameof(IsMorphMode));
        OnPropertyChanged(nameof(IsEdited));
        OnPropertyChanged(nameof(BigMacros));
        RevertToPresetCommand?.NotifyCanExecuteChanged();
    }

    private KeysParameters ResolveEffective() => InstrumentMacros.WithKeysMacros(_sound.Clone(), Definition.InstrumentMacros);

    private KeysParameters ResolveSounding() => InstrumentFactory.CreateParameters(Definition) as KeysParameters ?? _sound;

    private KeysParameters LoadStoredSound()
    {
        TrackDefinition definition = Definition;
        if (KeysSerializer.TryDecode(definition.InstrumentData) is { } stored)
        {
            return stored;
        }

        // Werks-Preset: der Pegelabgleich der Spur wandert in den Klang, damit er beim Bearbeiten gleich laut bleibt.
        KeysParameters preset = (AfKeysPresets.FindByIdentifier(definition.PresetIdentifier) ?? AfKeysPresets.ConcertGrand).CreateParameters();
        preset.Volume *= Math.Pow(10.0, InstrumentLevelCalibration.TrimDecibels(definition) / 20.0);
        if (string.IsNullOrEmpty(preset.Name))
        {
            preset.Name = InstrumentCatalog.DescribeSound(definition, Culture);
        }

        return preset.Normalize();
    }

    private KeysParameters LoadReferenceSound()
    {
        if (_services?.Library.Find(Definition.PresetIdentifier) is UserPreset own && KeysSerializer.TryDecode(own.Data) is { } ownSound)
        {
            return ownSound;
        }

        return (AfKeysPresets.FindByIdentifier(Definition.PresetIdentifier) ?? AfKeysPresets.ConcertGrand).CreateParameters().Normalize();
    }

    private void StoreData(string instrumentData)
    {
        Definition.InstrumentData = instrumentData;
        _sound = LoadStoredSound();
        _card.RefreshEngine();
        RefreshAll();
    }

    // Klang und Regler der Karte zusammen zurück- oder wiederherstellen (ein Schritt von ChangeShown).
    private void RestoreSoundAndCard(string instrumentData, Dictionary<string, double> cardValues)
    {
        foreach ((string identifier, double value) in cardValues)
        {
            Definition.InstrumentMacros[identifier] = value;
        }

        StoreData(instrumentData);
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
        _undoHistory.Record(new InstrumentDataEdit(Definition, "keys.revert", previousData, presetData, StoreData, "Edit_KeysSound"));
    }

    private MonoPadAssignmentViewModel BuildPadAssignment(int index)
    {
        string prefix = "pad" + index.ToString(CultureInfo.InvariantCulture) + ".";
        KeysPadAssignment Assignment(KeysParameters sound) => sound.PadAssignments[index];
        MonoChoiceViewModel destination = new(this, "Mono_Destination", sound => (int)Assignment(sound).Target, (sound, value) =>
            {
                // Ein neu gewähltes Ziel wirkt sofort mit voller Stärke.
                KeysPadAssignment assignment = Assignment(sound);
                assignment.Target = (KeysPadTarget)value;
                if (assignment.Target != KeysPadTarget.None && assignment.Amount == 0.0)
                {
                    assignment.Amount = 1.0;
                }
            },
            Enum.GetValues<KeysPadTarget>().Length, EnumNames<KeysPadTarget>(), helpKey: "Help_Keys_PadAssignment", mergeKey: prefix + "target");
        MonoKnobViewModel amount = new(this, "Mono_Amount", sound => Assignment(sound).Amount, (sound, value) => Assignment(sound).Amount = value,
            new MonoKnobScale(-1.0, 1.0, Step: 0.01), SignedPercent, helpKey: "Help_Keys_PadAssignment", mergeKey: prefix + "amount");
        return new MonoPadAssignmentViewModel(index, destination, amount);
    }

    // ---- Bausteine für Regler der gewählten Schicht ----

    private MonoKnobViewModel Knob(string key, Func<KeysLayerParameters, double> read, Action<KeysLayerParameters, double> write, MonoKnobScale scale, Func<double, string> format,
        MonoControlLevel level = MonoControlLevel.Standard, KeysPadTarget target = KeysPadTarget.None)
    {
        MonoKnobViewModel knob = new(this, key, sound => read(sound.Layer(SelectedLayer)), (sound, value) => write(sound.Layer(SelectedLayer), value), scale, format, level,
            mergeKey: "layer." + key);
        return target == KeysPadTarget.None ? knob : knob.ModulatedAs((int)target);
    }

    private MonoToggleViewModel Toggle(string key, Func<KeysLayerParameters, bool> read, Action<KeysLayerParameters, bool> write, string? helpKey = null,
        MonoControlLevel level = MonoControlLevel.Standard)
        => new(this, key, sound => read(sound.Layer(SelectedLayer)), (sound, value) => write(sound.Layer(SelectedLayer), value), level, helpKey, null, "layer." + key);

    private MonoChoiceViewModel Choice<TEnum>(string key, Func<KeysLayerParameters, TEnum> read, Action<KeysLayerParameters, TEnum> write,
        MonoControlLevel level = MonoControlLevel.Standard)
        where TEnum : struct, Enum
        => new(this, key, sound => Convert.ToInt32(read(sound.Layer(SelectedLayer)), CultureInfo.InvariantCulture),
            (sound, value) => write(sound.Layer(SelectedLayer), (TEnum)Enum.ToObject(typeof(TEnum), value)),
            Enum.GetValues<TEnum>().Length, EnumNames<TEnum>(), level, null, null, "layer." + key);

    private string PitchClassName(int pitchClass) => EditGrid.NoteName(60 + pitchClass, Culture).TrimEnd('0', '1', '2', '3', '4', '5', '6', '7', '8', '9', '-');
}

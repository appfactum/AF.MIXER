using AF.Mixer.Dsp.Effects;
using AF.Mixer.Dsp.Instruments.MonoSynth;
using AF.Mixer.Dsp.Instruments.Organ;
using AF.Mixer.Engine.Playback;
using AF.Mixer.Model;
using AF.Mixer.ViewModels.Devices;
using AF.Mixer.ViewModels.Editing;
using AF.Mixer.ViewModels.Services;
using AF.Mixer.ViewModels.Settings;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AF.Mixer.ViewModels.Instruments;

/// <summary>Seiten des Editors der AF Organ.</summary>
public enum OrganEditorPage
{
    /// <summary>Klang: Signalweg mit sieben Modulen, Detailfeld, Pad und Leiste (Pad-Ziele, Morph, Tastatur).</summary>
    Sound,

    /// <summary>Preset-Browser.</summary>
    Presets,
}

/// <summary>
/// Editor der AF Organ im Instrument-Fenster. Einsteiger sehen das obere Manual (Zugriegel bzw. Register), den
/// Leslie-Schalter und das Pad; ab Standard gibt es die Seiten Klang und Klänge (kompakte Oberfläche nach Variante B):
/// das Modell als Segment im Kopf, der Signalweg mit sieben Modulen (Oberes Manual, Unteres Manual, Pedal, Perkussion,
/// Vibrato, Vorstufe, Leslie), das Detailfeld, das Pad und die Leiste mit Pad-Zielen, Morph-Registrierungen und
/// Tastatur. Das obere Manual folgt dem Modell (Tonrad-Zugriegel, Vox-Zugriegel, Farfisa-Register); was das Modell
/// nicht hat oder gerade nicht wirkt, bleibt gesperrt an seinem Platz und nennt Grund und Lösung. Die Zugriegel des
/// oberen Manuals, Klick, Röhre, Schweller, Lautstärke, Perkussion, Leslie und die Pad-Achsen sind Regler der
/// Gerätekarte – automatisierbar; ist ein solcher Regler gesetzt, ändert der Editor ihn statt des Klangs. Jede Änderung
/// ist sofort zu hören, landet als eigener Klang in der Spur und lässt sich rückgängig machen.
/// </summary>
public sealed partial class OrganEditorViewModel : ObservableObject, ISoundPresetHost, ISoundPadHost
{
    private static readonly string[] Footages = ["16′", "5⅓′", "8′", "4′", "2⅔′", "2′", "1⅗′", "1⅓′", "1′"];
    private static readonly DrawbarCapColor[] FootageColors =
    [
        DrawbarCapColor.Brown, DrawbarCapColor.Brown, DrawbarCapColor.White, DrawbarCapColor.White, DrawbarCapColor.Black,
        DrawbarCapColor.White, DrawbarCapColor.Black, DrawbarCapColor.Black, DrawbarCapColor.White,
    ];

    // Regler der Gerätekarte, die einen Wert des Klangs ersetzen, solange sie gesetzt sind (die Zugriegel ändert der
    // Editor ohnehin über die Karte).
    private static readonly string[] CardBackedIdentifiers = ["keyClick", "drive", "rotary", "percussion", "volume", "expression"];

    private readonly TrackViewModel _track;
    private readonly InstrumentCardViewModel _card;
    private readonly ILocalizationService _localizationService;
    private readonly UndoHistory _undoHistory;
    private readonly OrganEditorServices? _services;
    private TonewheelOrganParameters _sound;
    private TonewheelOrganParameters _referenceSound;
    private TonewheelOrganParameters _resolvedSound;
    private TonewheelOrganParameters _effectiveSound;
    private OrganEditorPage _page;
    private IReadOnlyList<OrganPadAxisGroup>? _padAxisGroups;

    /// <summary>Erzeugt den Editor für eine Orgel-Spur.</summary>
    public OrganEditorViewModel(TrackViewModel track, InstrumentCardViewModel card, ILocalizationService localizationService, UndoHistory undoHistory, AreaLevel level, OrganEditorServices? services = null)
    {
        _track = track;
        _card = card;
        _localizationService = localizationService;
        _undoHistory = undoHistory;
        _services = services;
        Level = level;
        _sound = LoadStoredSound();
        _referenceSound = LoadReferenceSound();
        _resolvedSound = ResolveSounding();
        _effectiveSound = ResolveEffective();
        RevertToPresetCommand = new RelayCommand(RevertToPreset, () => IsEdited);

        Model = new MonoChoiceViewModel(this, "Organ_Model", sound => (int)sound.Model, (sound, value) => sound.Model = (OrganModel)value,
            Enum.GetValues<OrganModel>().Length, index => Text("Organ_ModelShort_" + (OrganModel)index));
        UpperManual = new OrganDrawbarSetViewModel(this, "Organ_UpperManual", [.. Enumerable.Range(0, 9).Select(UpperDrawbar)],
            sound => sound.IsUpperB, () => SwitchUpperRegistration());
        LowerManual = new OrganDrawbarSetViewModel(this, "Organ_LowerManual", [.. Enumerable.Range(0, 9).Select(index => SoundDrawbar(
            "lower", index, Footages[index], FootageColors[index], sound => sound.ActiveLowerDrawbars))],
            sound => sound.IsLowerB, () => Change("lower.ab", sound => sound.IsLowerB = !sound.IsLowerB));
        Pedal = new OrganDrawbarSetViewModel(this, "Organ_Pedal",
        [
            SoundDrawbar("pedal", 0, "16′", DrawbarCapColor.Brown, sound => sound.PedalDrawbars),
            SoundDrawbar("pedal", 1, "8′", DrawbarCapColor.Brown, sound => sound.PedalDrawbars),
        ]);
        VoxManual = new OrganDrawbarSetViewModel(this, "Organ_VoxManual",
        [
            SoundDrawbar("vox", 0, "16′", DrawbarCapColor.Grey, sound => sound.VoxDrawbars),
            SoundDrawbar("vox", 1, "8′", DrawbarCapColor.Grey, sound => sound.VoxDrawbars),
            SoundDrawbar("vox", 2, "4′", DrawbarCapColor.Grey, sound => sound.VoxDrawbars),
            SoundDrawbar("vox", 3, "IV", DrawbarCapColor.Grey, sound => sound.VoxDrawbars),
            SoundDrawbar("vox", 4, "∿", DrawbarCapColor.VoxTone, sound => sound.VoxDrawbars),
            SoundDrawbar("vox", 5, "∧", DrawbarCapColor.VoxTone, sound => sound.VoxDrawbars),
        ]);
        FarfisaTabs = [.. Enum.GetValues<FarfisaVoice>().Select(voice => new MonoToggleViewModel(this, "Organ_FarfisaVoice_" + voice,
            sound => sound.FarfisaVoices[(int)voice], (sound, value) => sound.FarfisaVoices[(int)voice] = value, helpKey: "Help_Organ_FarfisaVoices", mergeKey: "farfisa." + voice))];

        PercussionTabs =
        [
            new MonoToggleViewModel(this, "Organ_PercussionOn", sound => sound.IsPercussionEnabled, (sound, value) => sound.IsPercussionEnabled = value, helpKey: "Help_Organ_Percussion"),
            new MonoToggleViewModel(this, "Organ_PercussionSoft", sound => sound.IsPercussionSoft, (sound, value) => sound.IsPercussionSoft = value, helpKey: "Help_Organ_Percussion"),
            new MonoToggleViewModel(this, "Organ_PercussionFast", sound => sound.IsPercussionFast, (sound, value) => sound.IsPercussionFast = value, helpKey: "Help_Organ_Percussion"),
            new MonoToggleViewModel(this, "Organ_PercussionThird", sound => sound.IsPercussionThirdHarmonic, (sound, value) => sound.IsPercussionThirdHarmonic = value, helpKey: "Help_Organ_Percussion"),
        ];
        VibratoSwitch = new MonoChoiceViewModel(this, "Organ_Vibrato", sound => (int)sound.VibratoMode, (sound, value) => sound.VibratoMode = (OrganVibratoMode)value,
            Enum.GetValues<OrganVibratoMode>().Length, EnumNames<OrganVibratoMode>());
        VibratoTabs =
        [
            new MonoToggleViewModel(this, "Organ_VibratoUpper", sound => sound.IsUpperVibratoOn, (sound, value) => sound.IsUpperVibratoOn = value, helpKey: "Help_Organ_Vibrato"),
            new MonoToggleViewModel(this, "Organ_VibratoLower", sound => sound.IsLowerVibratoOn, (sound, value) => sound.IsLowerVibratoOn = value, helpKey: "Help_Organ_Vibrato"),
        ];
        Leslie = new OrganLeslieSwitchViewModel(this, card);
        BuildSections();

        PadAssignments = [.. Enumerable.Range(0, TonewheelOrganParameters.PadAssignmentCount).Select(BuildPadAssignment)];
        Pad = new SoundPadViewModel(this, track, card, PadAssignments[0], PadAssignments[3]);
        PadSettings = new MonoSectionViewModel(this, "Mono_PadSettings",
        [
            new MonoChoiceViewModel(this, "Mono_PadModeChoice", sound => (int)sound.PadMode, (sound, value) => sound.PadMode = (PadMode)value,
                Enum.GetValues<PadMode>().Length, MonoNames<PadMode>(), helpKey: "Help_Organ_PadMode"),
            new MonoChoiceViewModel(this, "Mono_PadRelease", sound => (int)sound.PadReleaseBehavior, (sound, value) => sound.PadReleaseBehavior = (PadReleaseBehavior)value,
                Enum.GetValues<PadReleaseBehavior>().Length, MonoNames<PadReleaseBehavior>()),
            When(new MonoKnobViewModel(this, "Mono_PadSpring", sound => sound.PadSpringMilliseconds, (sound, value) => sound.PadSpringMilliseconds = value,
                new MonoKnobScale(20.0, 2_000.0, true), Milliseconds), sound => sound.PadReleaseBehavior != PadReleaseBehavior.Hold, "Poly_ReasonPadHolds", "Poly_FixPadSpring",
                sound => sound.PadReleaseBehavior = PadReleaseBehavior.SpringToCenter),
        ]);
        MorphCorners = [.. Enumerable.Range(0, 4).Select(index => new OrganMorphCornerViewModel(this, index))];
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
            // Schnellregler (Zugriegel, Pad-Achsen, Rückgängig, Automation) geändert: Anzeige nachziehen.
            if (args.PropertyName is nameof(InstrumentCardViewModel.IsEditedPreset) or nameof(InstrumentCardViewModel.CanCompareWithPreset))
            {
                RefreshFromCard();
            }
        };
        track.SoundChanged += (_, _) => Reload();
        Pad.PropertyChanged += (_, args) =>
        {
            // Pad bewegt: klingende Zugriegel (Schatten) nachziehen.
            if (args.PropertyName is nameof(SoundPadViewModel.X) or nameof(SoundPadViewModel.Y) or nameof(SoundPadViewModel.Z))
            {
                RefreshSoundingDrawbars();
            }
        };
    }

    /// <summary>Komplexitätsstufe des Bereichs „Editor“.</summary>
    public AreaLevel Level { get; }

    /// <summary>Einsteiger: oberes Manual, Leslie-Schalter und Pad.</summary>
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
    public TonewheelOrganParameters Sound => _sound;

    /// <summary>Grundklang für „Doppelklick setzt zurück“.</summary>
    public TonewheelOrganParameters ReferenceSound => _referenceSound;

    /// <summary>Was gerade klingt: mit Schnellreglern, Pad und Morph.</summary>
    public TonewheelOrganParameters SoundingSound => _resolvedSound;

    /// <summary>Tonrad-Orgel gewählt.</summary>
    public bool IsTonewheel => _sound.Model == OrganModel.Tonewheel;

    /// <summary>Vox gewählt.</summary>
    public bool IsVox => _sound.Model == OrganModel.Vox;

    /// <summary>Farfisa gewählt.</summary>
    public bool IsFarfisa => _sound.Model == OrganModel.Farfisa;

    /// <summary>Combo-Orgel (Vox oder Farfisa).</summary>
    public bool IsCombo => !IsTonewheel;

    /// <summary>Unteres Manual und Pedal zeigen (ab Standard, nur Tonrad).</summary>
    public bool ShowsLowerManuals => ShowsPages && IsTonewheel;

    /// <summary>Modell (Tonrad, Vox, Farfisa).</summary>
    public MonoChoiceViewModel Model { get; }

    /// <summary>Oberes Manual (Zugriegel der Gerätekarte).</summary>
    public OrganDrawbarSetViewModel UpperManual { get; }

    /// <summary>Unteres Manual.</summary>
    public OrganDrawbarSetViewModel LowerManual { get; }

    /// <summary>Pedal (16′, 8′).</summary>
    public OrganDrawbarSetViewModel Pedal { get; }

    /// <summary>Zugriegel der Vox.</summary>
    public OrganDrawbarSetViewModel VoxManual { get; }

    /// <summary>Register der Farfisa (Wippschalter).</summary>
    public IReadOnlyList<MonoToggleViewModel> FarfisaTabs { get; }

    /// <summary>Wippschalter der Perkussion (an, leise, schnell, 3. Teilton).</summary>
    public IReadOnlyList<MonoToggleViewModel> PercussionTabs { get; }

    /// <summary>Drehschalter V1 … C3.</summary>
    public MonoChoiceViewModel VibratoSwitch { get; }

    /// <summary>Vibrato je Manual.</summary>
    public IReadOnlyList<MonoToggleViewModel> VibratoTabs { get; }

    /// <summary>Leslie-Halbmond.</summary>
    public OrganLeslieSwitchViewModel Leslie { get; }

    /// <summary>Das X/Y-Pad.</summary>
    public SoundPadViewModel Pad { get; }

    /// <summary>Neun Pad-Ziele (je drei für X, Y, Z).</summary>
    public IReadOnlyList<MonoPadAssignmentViewModel> PadAssignments { get; }

    /// <summary>Die Pad-Ziele nach Achsen gruppiert: X, Y und Z nebeneinander (breit statt hoch).</summary>
    public IReadOnlyList<OrganPadAxisGroup> PadAxisGroups => _padAxisGroups ??=
        [.. Enumerable.Range(0, 3).Select(axis => new OrganPadAxisGroup(((PadAxis)axis).ToString(), [.. PadAssignments.Skip(axis * 3).Take(3)], PadSource((PadAxis)axis)))];

    /// <summary>Pad-Modus, Loslassen, Federzeit.</summary>
    public MonoSectionViewModel PadSettings { get; }

    /// <summary>Die vier Morph-Ecken.</summary>
    public IReadOnlyList<OrganMorphCornerViewModel> MorphCorners { get; }

    /// <summary>Morph-Modus aktiv (alle Ecken belegt).</summary>
    public bool IsMorphActive => _sound.PadMode == PadMode.Morph && _sound.MorphCorners.All(corner => corner is not null);

    /// <summary>Morph gewählt.</summary>
    public bool IsMorphMode => _sound.PadMode == PadMode.Morph;

    /// <summary>Seite „Klänge“.</summary>
    public SoundPresetBrowserViewModel Presets { get; }

    /// <summary>Gezeigte Seite.</summary>
    public OrganEditorPage Page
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
        get => _page == OrganEditorPage.Sound;
        set
        {
            if (value)
            {
                Page = OrganEditorPage.Sound;
            }
        }
    }

    /// <summary>Seite „Klänge“ gewählt.</summary>
    public bool IsPresetsPage
    {
        get => _page == OrganEditorPage.Presets;
        set
        {
            if (value)
            {
                Page = OrganEditorPage.Presets;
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

    InstrumentKind ISoundPresetHost.Kind => InstrumentKind.Organ;

    ILocalizationService ISoundPresetHost.Localization => _localizationService;

    // Was die Bedienelemente zeigen: der Klang mit den gesetzten Reglern der Karte (ohne Pad-Wirkung).
    object ISoundEditor.EditedSound => _effectiveSound;

    bool ISoundEditor.KeepsInactiveControls => true;

    object ISoundEditor.ReferenceEditedSound => _referenceSound;

    IReadOnlyList<string> ISoundPadHost.PadCornerNames => [.. _sound.MorphCorners.Select(corner => corner is null
        ? Text("Mono_CornerEmpty")
        : Readout(corner.ActiveUpperDrawbars))];

    private TrackDefinition Definition => _track.Runtime.Definition;

    /// <summary>Registrierung als Ziffern („88 8600 004“).</summary>
    public static string Readout(IReadOnlyList<double> drawbars)
    {
        ArgumentNullException.ThrowIfNull(drawbars);
        string digits = string.Concat(drawbars.Select(value => Math.Round(value).ToString("0", CultureInfo.InvariantCulture)));
        return digits.Length == 9 ? digits[..2] + " " + digits[2..6] + " " + digits[6..] : digits;
    }

    /// <summary>Text zu einem Schlüssel.</summary>
    public string Text(string key) => _localizationService[key];

    IReadOnlyList<string> ISoundPadHost.PadTargetNames(PadAxis axis) => [.. _sound.PadAssignments
        .Where(assignment => assignment.Axis == axis && assignment.Target != OrganPadTarget.None && assignment.Amount != 0.0)
        .Select(assignment => Text("Organ_OrganPadTarget_" + assignment.Target))];

    /// <summary>
    /// Ändert, was ein Bedienelement zeigt: Werte, die ein gesetzter Regler der Gerätekarte ersetzt (Klick, Röhre,
    /// Schweller, Lautstärke, Perkussion, Leslie), ändert es über die Karte – sonst wäre die Änderung nicht zu hören –,
    /// alle anderen im Klang (je ein Rückgängig-Schritt).
    /// </summary>
    void ISoundEditor.ChangeSound(string mergeKey, Action<object> apply)
    {
        TonewheelOrganParameters before = _effectiveSound;
        TonewheelOrganParameters after = before.Clone();
        apply(after);
        after.Normalize();
        List<(string Identifier, double Value)> cardChanges = [];
        foreach (string identifier in CardBackedIdentifiers)
        {
            if (Definition.InstrumentMacros.ContainsKey(identifier) && Math.Abs(CardValue(after, identifier) - CardValue(before, identifier)) > 1e-9)
            {
                cardChanges.Add((identifier, CardValue(after, identifier)));
            }
        }

        // Im Klang nur, was kein gesetzter Regler überdeckt (sonst bliebe eine unhörbare Änderung zurück).
        TonewheelOrganParameters raw = _sound;
        void ApplyToRaw(TonewheelOrganParameters sound)
        {
            apply(sound);
            foreach (string identifier in CardBackedIdentifiers)
            {
                if (Definition.InstrumentMacros.ContainsKey(identifier))
                {
                    CopyCardField(raw, sound, identifier);
                }
            }
        }

        if (cardChanges.Count == 0)
        {
            Change(mergeKey, ApplyToRaw);
            return;
        }

        TonewheelOrganParameters changedRaw = raw.Clone();
        ApplyToRaw(changedRaw);
        if (OrganSerializer.Encode(changedRaw.Normalize()) == OrganSerializer.Encode(_sound))
        {
            // Nur Regler der Karte (Drehen am Regler): deren Schritte verschmelzen beim Ziehen.
            foreach ((string identifier, double value) in cardChanges)
            {
                _card.ChangeMacro(identifier, value);
            }
        }
        else
        {
            // Klang und Karte zugleich (Modell, Lösung einer Sperre): ein gemeinsamer Rückgängig-Schritt.
            string previousData = Definition.InstrumentData;
            Dictionary<string, double> previousCard = cardChanges.ToDictionary(change => change.Identifier, change => Definition.InstrumentMacros[change.Identifier]);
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
            _undoHistory.Record(new DelegateEdit(() => RestoreSoundAndCard(previousData, previousCard), () => RestoreSoundAndCard(newData, newCard), "Edit_OrganSound"));
        }

        RefreshFromCard();
    }

    // Klang und Regler der Karte zusammen zurück- oder wiederherstellen (ein Schritt von ChangeSound).
    private void RestoreSoundAndCard(string instrumentData, Dictionary<string, double> cardValues)
    {
        foreach ((string identifier, double value) in cardValues)
        {
            Definition.InstrumentMacros[identifier] = value;
        }

        StoreData(instrumentData);
    }

    void ISoundPresetHost.LoadSound(TrackSoundState sound, string descriptionKey) => _ = _track.ApplySoundAsync(sound, descriptionKey);

    string ISoundPresetHost.EncodeSoundForSaving(string name) => OrganSerializer.Encode(SoundWithCardMacros(name.Trim()));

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
    internal TonewheelOrganParameters SoundWithCardMacros(string name)
    {
        TonewheelOrganParameters named = _sound.Clone();
        named.Name = name;
        return InstrumentMacros.WithOrganMacros(named, Definition.InstrumentMacros);
    }

    /// <summary>
    /// Ändert den Klang: Arbeitskopie ändern, in der Spur speichern, neu in die Engine laden, ein Rückgängig-Schritt
    /// (schnelle Folgeänderungen desselben Werts verschmelzen).
    /// </summary>
    internal void Change(string mergeKey, Action<TonewheelOrganParameters> apply)
    {
        TonewheelOrganParameters changed = _sound.Clone();
        apply(changed);
        changed.Normalize();
        string newData = OrganSerializer.Encode(changed);
        string previousData = Definition.InstrumentData;
        if (newData == OrganSerializer.Encode(_sound))
        {
            return;
        }

        StoreData(newData);
        _undoHistory.Record(new InstrumentDataEdit(Definition, "organ." + mergeKey, previousData, newData, StoreData, "Edit_OrganSound"));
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

    /// <summary>Schnellregler der Karte haben sich geändert (Zugriegel, Leslie, Pad): Anzeige nachziehen.</summary>
    internal void RefreshFromCard()
    {
        _resolvedSound = ResolveSounding();
        _effectiveSound = ResolveEffective();
        RefreshControls();
        UpperManual.Refresh();
        LowerManual.Refresh();
        Pedal.Refresh();
        VoxManual.Refresh();
        Leslie.Refresh();
        Pad.Refresh();
        RefreshModuleSummaries();
        RevertToPresetCommand.NotifyCanExecuteChanged();
        OnPropertyChanged(nameof(IsEdited));
        OnPropertyChanged(nameof(SoundingSound));
    }

    private void RefreshSoundingDrawbars()
    {
        _resolvedSound = ResolveSounding();
        UpperManual.Refresh();
        LowerManual.Refresh();
        Pedal.Refresh();
        VoxManual.Refresh();
        OnPropertyChanged(nameof(SoundingSound));
    }

    /// <summary>Legt die aktuelle Registrierung in eine Morph-Ecke.</summary>
    internal void StoreMorphCorner(int index)
    {
        TonewheelOrganParameters corner = SoundWithCardMacros(_sound.Name);
        corner.PadX = 0.0;
        corner.PadY = 0.0;
        corner.PadZ = 0.0;
        corner.PadMode = PadMode.Assign;
        corner.MorphCorners = new TonewheelOrganParameters?[4];
        Change("morph.corner", sound => sound.MorphCorners[index] = corner);
    }

    /// <summary>Leert eine Morph-Ecke.</summary>
    internal void ClearMorphCorner(int index) => Change("morph.corner", sound => sound.MorphCorners[index] = null);

    // ---- Formatierung ----

    internal string Percent(double fraction) => (fraction * 100.0).ToString("0", Culture) + " %";

    internal string SignedPercent(double fraction) => (fraction * 100.0).ToString("+0;−0;0", Culture) + " %";

    internal string Milliseconds(double value) => value >= 1_000.0
        ? (value / 1_000.0).ToString("0.00", Culture) + " s"
        : value.ToString(value >= 10.0 ? "0" : "0.0", Culture) + " ms";

    internal string Seconds(double value) => value.ToString("0.00", Culture) + " s";

    internal string Rpm(double value) => value.ToString("0", Culture) + " " + Text("Organ_UnitRpm");

    internal string Hertz(double value) => value.ToString("0.0", Culture) + " Hz";

    internal Func<int, string> EnumNames<TEnum>()
        where TEnum : struct, Enum
        => index => Text("Organ_" + typeof(TEnum).Name + "_" + ((TEnum)Enum.ToObject(typeof(TEnum), index)).ToString());

    private Func<int, string> MonoNames<TEnum>()
        where TEnum : struct, Enum
        => index => Text("Mono_" + typeof(TEnum).Name + "_" + ((TEnum)Enum.ToObject(typeof(TEnum), index)).ToString());

    private void RaisePageChanged()
    {
        OnPropertyChanged(nameof(IsSoundPage));
        OnPropertyChanged(nameof(IsPresetsPage));
        OnPropertyChanged(nameof(ShowsSoundPage));
        OnPropertyChanged(nameof(ShowsPresetsPage));
        OnPropertyChanged(nameof(ShowsPad));
        OnPropertyChanged(nameof(ShowsLowerManuals));
    }

    private void RefreshAll()
    {
        _resolvedSound = ResolveSounding();
        _effectiveSound = ResolveEffective();
        Model?.Refresh();
        UpperManual?.Refresh();
        LowerManual?.Refresh();
        Pedal?.Refresh();
        VoxManual?.Refresh();
        foreach (MonoToggleViewModel tab in (FarfisaTabs ?? []).Concat(PercussionTabs ?? []).Concat(VibratoTabs ?? []))
        {
            tab.Refresh();
        }

        VibratoSwitch?.Refresh();
        Leslie?.Refresh();
        RefreshControls();
        PadSettings?.Refresh();
        foreach (MonoPadAssignmentViewModel assignment in PadAssignments ?? [])
        {
            assignment.Refresh();
        }

        foreach (OrganMorphCornerViewModel corner in MorphCorners ?? [])
        {
            corner.Refresh();
        }

        Pad?.Refresh();
        Presets?.Refresh();
        RefreshModuleSummaries();
        OnPropertyChanged(nameof(SoundName));
        OnPropertyChanged(nameof(IsTonewheel));
        OnPropertyChanged(nameof(IsVox));
        OnPropertyChanged(nameof(IsFarfisa));
        OnPropertyChanged(nameof(IsCombo));
        OnPropertyChanged(nameof(ShowsLowerManuals));
        OnPropertyChanged(nameof(IsMorphActive));
        OnPropertyChanged(nameof(IsMorphMode));
        OnPropertyChanged(nameof(IsEdited));
        OnPropertyChanged(nameof(SoundingSound));
        RevertToPresetCommand?.NotifyCanExecuteChanged();
    }

    private TonewheelOrganParameters ResolveSounding()
        => InstrumentFactory.CreateParameters(Definition) as TonewheelOrganParameters ?? _sound;

    private TonewheelOrganParameters ResolveEffective() => InstrumentMacros.WithOrganMacros(_sound.Clone(), Definition.InstrumentMacros);

    // Wert eines Reglers der Karte, wie er im Klang steht (Skala der Karte).
    private static double CardValue(TonewheelOrganParameters sound, string identifier) => identifier switch
    {
        "keyClick" => sound.KeyClick * 100.0,
        "drive" => sound.Drive * 100.0,
        "rotary" => OrganLeslieSwitchViewModel.PositionOf(sound),
        "percussion" => sound.IsPercussionEnabled ? (sound.IsPercussionThirdHarmonic ? 2 : 1) : 0,
        "volume" => sound.Volume * 100.0,
        _ => sound.Expression * 100.0,
    };

    private static void CopyCardField(TonewheelOrganParameters from, TonewheelOrganParameters to, string identifier)
    {
        switch (identifier)
        {
            case "keyClick":
                to.KeyClick = from.KeyClick;
                break;
            case "drive":
                to.Drive = from.Drive;
                break;
            case "rotary":
                to.IsRotarySpeakerEnabled = from.IsRotarySpeakerEnabled;
                to.RotarySpeed = from.RotarySpeed;
                break;
            case "percussion":
                to.IsPercussionEnabled = from.IsPercussionEnabled;
                to.IsPercussionThirdHarmonic = from.IsPercussionThirdHarmonic;
                break;
            case "volume":
                to.Volume = from.Volume;
                break;
            default:
                to.Expression = from.Expression;
                break;
        }
    }

    private TonewheelOrganParameters LoadStoredSound()
    {
        TrackDefinition definition = Definition;
        if (OrganSerializer.TryDecode(definition.InstrumentData) is { } stored)
        {
            return stored;
        }

        // Werks-Preset: der Pegelabgleich der Spur wandert in den Klang, damit er beim Bearbeiten gleich laut bleibt.
        TonewheelOrganParameters preset = (OrganPresets.FindByIdentifier(definition.PresetIdentifier) ?? OrganPresets.JazzPercussion).CreateParameters();
        preset.Volume *= Math.Pow(10.0, InstrumentLevelCalibration.TrimDecibels(definition) / 20.0);
        if (string.IsNullOrEmpty(preset.Name))
        {
            preset.Name = InstrumentCatalog.DescribeSound(definition, Culture);
        }

        return preset.Normalize();
    }

    private TonewheelOrganParameters LoadReferenceSound()
    {
        if (_services?.Library.Find(Definition.PresetIdentifier) is UserPreset own && OrganSerializer.TryDecode(own.Data) is { } ownSound)
        {
            return ownSound;
        }

        return (OrganPresets.FindByIdentifier(Definition.PresetIdentifier) ?? OrganPresets.JazzPercussion).CreateParameters().Normalize();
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

        string previousData = Definition.InstrumentData;
        string presetData = _services?.Library.Find(Definition.PresetIdentifier)?.Data ?? string.Empty;
        StoreData(presetData);
        _undoHistory.Record(new InstrumentDataEdit(Definition, "organ.revert", previousData, presetData, StoreData, "Edit_OrganSound"));
    }

    // Registrierung A/B des oberen Manuals: die Zugriegel der Karte wandern in die bisherige Registrierung, die neue
    // spielt aus dem Klang (die Zugriegel-Regler der Karte werden dafür zurückgesetzt).
    private void SwitchUpperRegistration()
    {
        double[] current = [.. Enumerable.Range(0, 9).Select(index => MacroValue(DrawbarMacro(index)) ?? _sound.ActiveUpperDrawbars[index])];
        Change("upper.ab", sound =>
        {
            current.CopyTo(sound.ActiveUpperDrawbars, 0);
            sound.IsUpperB = !sound.IsUpperB;
        });
        bool removed = false;
        for (int index = 0; index < 9; index++)
        {
            removed |= Definition.InstrumentMacros.Remove(DrawbarMacro(index));
        }

        if (removed)
        {
            _card.RefreshEngine();
            foreach (InstrumentMacroViewModel macro in _card.Macros)
            {
                macro.Refresh();
            }
        }

        RefreshFromCard();
    }

    private static string DrawbarMacro(int index) => "drawbar" + (index + 1).ToString(CultureInfo.InvariantCulture);

    private double? MacroValue(string identifier) => _card.Macros.FirstOrDefault(macro => macro.Identifier == identifier)?.Value;

    // Zugriegel des oberen Manuals = Schnellregler der Karte (automatisierbar, auf der Karte zu sehen).
    private OrganDrawbarViewModel UpperDrawbar(int index)
    {
        string identifier = DrawbarMacro(index);
        return new OrganDrawbarViewModel(Footages[index], FootageColors[index], "Help_Organ_Drawbar",
            () => MacroValue(identifier) ?? _sound.ActiveUpperDrawbars[index],
            () => _resolvedSound.ActiveUpperDrawbars[index],
            value =>
            {
                _card.ChangeMacro(identifier, value);
                RefreshFromCard();
            },
            () => _card.Macros.FirstOrDefault(macro => macro.Identifier == identifier)?.ContextMenu ?? []);
    }

    private OrganDrawbarViewModel SoundDrawbar(string group, int index, string footage, DrawbarCapColor color, Func<TonewheelOrganParameters, double[]> select)
        => new(footage, color, group == "vox" ? "Help_Organ_VoxDrawbar" : group == "pedal" ? "Help_Organ_PedalDrawbar" : "Help_Organ_Drawbar",
            () => select(_sound)[index],
            () => select(_resolvedSound)[index],
            value => Change("drawbars." + group, sound => select(sound)[index] = value));

    private MonoPadAssignmentViewModel BuildPadAssignment(int index)
    {
        string prefix = "pad" + index.ToString(CultureInfo.InvariantCulture) + ".";
        OrganPadAssignment Assignment(TonewheelOrganParameters sound) => sound.PadAssignments[index];
        // Im Morph blenden X und Y zwischen den Ecken: ihre Ziele wirken dann nicht, nur die von Z.
        bool Applies(TonewheelOrganParameters sound) => index / 3 == (int)PadAxis.Z || sound.PadMode != PadMode.Morph || sound.MorphCorners.Any(corner => corner is null);
        void Assign(TonewheelOrganParameters sound) => sound.PadMode = PadMode.Assign;
        MonoChoiceViewModel destination = new(this, "Mono_Destination", sound => (int)Assignment(sound).Target, (sound, value) =>
            {
                // Ein neu gewähltes Ziel wirkt sofort mit voller Stärke.
                OrganPadAssignment assignment = Assignment(sound);
                assignment.Target = (OrganPadTarget)value;
                if (assignment.Target != OrganPadTarget.None && assignment.Amount == 0.0)
                {
                    assignment.Amount = 1.0;
                }
            },
            Enum.GetValues<OrganPadTarget>().Length, EnumNames<OrganPadTarget>(), helpKey: "Help_Organ_PadAssignment", mergeKey: prefix + "target");
        MonoKnobViewModel amount = new(this, "Mono_Amount", sound => Assignment(sound).Amount, (sound, value) => Assignment(sound).Amount = value,
            new MonoKnobScale(-1.0, 1.0, Step: 0.01), SignedPercent, helpKey: "Help_Organ_PadAssignment", mergeKey: prefix + "amount");
        return new MonoPadAssignmentViewModel(index, When(destination, Applies, "Pad_ReasonMorphXY", "Pad_FixAssign", Assign),
            When(amount, Applies, "Pad_ReasonMorphXY", "Pad_FixAssign", Assign));
    }

    private string NoteName(double noteNumber) => EditGrid.NoteName((int)noteNumber, Culture);

    /// <summary>Name einer Note („C4“).</summary>
    internal string NoteText(int noteNumber) => EditGrid.NoteName(noteNumber, Culture);
}

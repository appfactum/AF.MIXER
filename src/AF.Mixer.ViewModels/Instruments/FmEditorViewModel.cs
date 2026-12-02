using AF.Mixer.Dsp.Instruments.Fm;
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

/// <summary>Seiten des FM-Editors.</summary>
public enum FmEditorPage
{
    /// <summary>Klang: Signalweg mit elf Feldern, Detailfeld, Pad und Leiste.</summary>
    Sound,

    /// <summary>Preset-Browser mit den DX7-Bänken.</summary>
    Presets,
}

/// <summary>
/// FM-Editor im Instrument-Fenster (kompakte Oberfläche nach Variante B, wie AF Poly, AF Wave, AF Mono, AF Organ und AF
/// Keys). Einsteiger sehen die großen Regler der Gerätekarte (Helligkeit, Rückkopplung, Ausklang, Makro 1–4) und das Pad;
/// ab Standard gibt es die Seiten Klang und Klänge: elf Felder in der Reihenfolge des Signals (Algorithmus, OP 1–8 als
/// Operator-Mixer mit Ratio und Pegel, Filter, Ausgang), das Detailfeld des gewählten Felds, das Pad und die Leiste
/// (Hüllkurven, LFO 1–3, Makros, Spielhilfen, Matrix, Pad-Ziele, Morph-Ecken). Was gerade nicht wirkt, bleibt gesperrt
/// an seinem Platz und nennt Grund und Lösung. Rückkopplung, Helligkeit und Ausklang sind Regler der Gerätekarte; ist einer
/// gesetzt, ändert der Editor die Karte bzw. rechnet sie heraus, damit zu hören ist, was er zeigt. Jede Änderung ist sofort
/// zu hören, landet als eigener Klang in der Spur und lässt sich rückgängig machen.
/// </summary>
public sealed partial class FmEditorViewModel : ObservableObject, ISoundPresetHost, ISoundPadHost
{
    // Große Regler der Einsteiger-Ansicht (Regler der Gerätekarte, automatisierbar).
    private static readonly string[] BigMacroIdentifiers = ["brightness", "feedback", "release", "macro1", "macro2", "macro3", "macro4"];

    private readonly TrackViewModel _track;
    private readonly InstrumentCardViewModel _card;
    private readonly ILocalizationService _localizationService;
    private readonly UndoHistory _undoHistory;
    private readonly FmEditorServices? _services;
    private FmPatch _sound;
    private string _soundData;
    private FmPatch _referenceSound;
    private FmPatch _effectiveSound;
    private FmEditorPage _page;
    private List<InstrumentMacroViewModel>? _bigMacros;
    private FmOperatorDisplayViewModel? _soloOperator;

    /// <summary>Erzeugt den Editor für eine FM-Spur.</summary>
    public FmEditorViewModel(TrackViewModel track, InstrumentCardViewModel card, ILocalizationService localizationService, UndoHistory undoHistory, AreaLevel level, FmEditorServices? services = null)
    {
        _track = track;
        _card = card;
        _localizationService = localizationService;
        _undoHistory = undoHistory;
        _services = services;
        Level = level;
        _sound = LoadStoredSound();
        _soundData = FmPatchSerializer.Encode(_sound);
        _referenceSound = LoadReferenceSound();
        _effectiveSound = ResolveEffective();
        RevertToPresetCommand = new RelayCommand(RevertToPreset, () => IsEdited);
        BuildSections();
        Slots = [.. Enumerable.Range(0, FmPatch.ModulationSlotCount).Select(index => new FmMatrixSlotViewModel(this, index))];
        PadAssignments = [.. Enumerable.Range(0, 9).Select(CreatePadAssignment)];
        Pad = new SoundPadViewModel(this, track, card, PadAssignments[0], PadAssignments[3]);
        MorphCorners = [.. Enumerable.Range(0, 4).Select(index => new FmMorphCornerViewModel(this, index))];
        Presets = new SoundPresetBrowserViewModel(this, services?.Library, services?.Dialogs, services?.ReportStatus, services?.FileDialogs);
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
            // Regler der Karte geändert (Helligkeit, Rückkopplung, Ausklang, Makros, Pad, Rückgängig, Automation): nachziehen.
            if (args.PropertyName is nameof(InstrumentCardViewModel.IsEditedPreset) or nameof(InstrumentCardViewModel.CanCompareWithPreset))
            {
                RefreshFromCard();
            }
        };
        track.SoundChanged += (_, _) => Reload();
    }

    /// <summary>Komplexitätsstufe des Bereichs „Editor“.</summary>
    public AreaLevel Level { get; }

    /// <summary>Einsteiger: große Regler der Karte und Pad.</summary>
    public bool IsBeginner => Level.IsBeginner;

    /// <summary>Alle Bedienelemente (Gruppen, Modus, 16 Plätze der Matrix, LFO 3, 8 × 8-Verschaltung).</summary>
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

    /// <summary>Bearbeiteter Klang (ohne Regler der Karte). Nur lesen; ändern über die Bedienelemente.</summary>
    public FmPatch Patch => _sound;

    /// <summary>Was die Bedienelemente zeigen: der Klang mit den gesetzten Reglern der Karte (ohne Morph).</summary>
    public FmPatch ShownSound => _effectiveSound;

    /// <summary>Grundklang für „Doppelklick setzt zurück“.</summary>
    public FmPatch ReferenceSound => _referenceSound;

    /// <summary>Gezeigte Seite.</summary>
    public FmEditorPage Page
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
        get => _page == FmEditorPage.Sound;
        set
        {
            if (value)
            {
                Page = FmEditorPage.Sound;
            }
        }
    }

    /// <summary>Seite „Klänge“ gewählt.</summary>
    public bool IsPresetsPage
    {
        get => _page == FmEditorPage.Presets;
        set
        {
            if (value)
            {
                Page = FmEditorPage.Presets;
            }
        }
    }

    /// <summary>Große Regler der Einsteiger-Ansicht (Helligkeit, Rückkopplung, Ausklang, Makro 1–4 der Gerätekarte).</summary>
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

    /// <summary>Das X/Y-Pad.</summary>
    public SoundPadViewModel Pad { get; }

    /// <summary>Neun Pad-Ziele (je drei für X, Y, Z; als Plätze der Matrix gespeichert).</summary>
    public IReadOnlyList<MonoPadAssignmentViewModel> PadAssignments { get; }

    /// <summary>Die vier Morph-Ecken.</summary>
    public IReadOnlyList<FmMorphCornerViewModel> MorphCorners { get; }

    /// <summary>Die 16 Plätze der Modulationsmatrix.</summary>
    public IReadOnlyList<FmMatrixSlotViewModel> Slots { get; }

    /// <summary>Morph-Modus gewählt.</summary>
    public bool IsMorphMode => _sound.PadMode == PadMode.Morph;

    /// <summary>Morph wirkt (alle vier Ecken belegt).</summary>
    public bool IsMorphActive => _sound.IsMorphActive;

    /// <summary>Seite „Klänge“.</summary>
    public SoundPresetBrowserViewModel Presets { get; }

    /// <summary>Name des Klangs (wie die DX7-Voice, bis 10 Zeichen beim Export).</summary>
    public string SoundName
    {
        get => _sound.Name;
        set => Change("name", sound => sound.Name = (value ?? string.Empty).Trim());
    }

    /// <summary>Herkunft des Klangs im Kopf („ROM 1A“, „AF.MIXER · Keys“, „eigener Klang“).</summary>
    public string SourceText
    {
        get
        {
            string identifier = Definition.PresetIdentifier;
            if (_services?.Library.Find(identifier) is UserPreset)
            {
                return Text("Fm_SourceOwn");
            }

            return FmPresets.FindPatch(identifier) is not null ? FmPresets.CategoryOf(identifier) : Text("Fm_SourceOwn");
        }
    }

    /// <summary>Der Klang weicht vom Werks-Preset bzw. vom eigenen Preset ab.</summary>
    public bool IsEdited => _card.IsEditedPreset
        || (_services?.Library.Find(Definition.PresetIdentifier) is UserPreset own && !string.Equals(own.Data, Definition.InstrumentData, StringComparison.Ordinal));

    /// <summary>Zurück zum unveränderten Preset (rückgängig zu machen).</summary>
    public IRelayCommand RevertToPresetCommand { get; }

    /// <summary>Kennung des gespielten Presets („fm8.saw-lead“, „user:…“, „syx“).</summary>
    public string CurrentPresetIdentifier => Definition.PresetIdentifier;

    /// <summary>Gerade allein gehörter Operator (nur zum Hören, nicht gespeichert).</summary>
    public FmOperatorDisplayViewModel? SoloOperator => _soloOperator;

    InstrumentKind ISoundPresetHost.Kind => InstrumentKind.FmSynth;

    ILocalizationService ISoundPresetHost.Localization => _localizationService;

    object ISoundEditor.EditedSound => _effectiveSound;

    object ISoundEditor.ReferenceEditedSound => _referenceSound;

    bool ISoundEditor.KeepsInactiveControls => true;

    IReadOnlyList<string> ISoundPadHost.PadCornerNames => [.. _sound.MorphCorners.Select(corner => corner is null
        ? Text("Mono_CornerEmpty")
        : string.IsNullOrWhiteSpace(corner.Name) ? Text("Mono_CornerSet") : corner.Name)];

    internal ILocalizationService Localization => _localizationService;

    private TrackDefinition Definition => _track.Runtime.Definition;

    /// <summary>Text zu einem Schlüssel.</summary>
    public string Text(string key) => _localizationService[key];

    IReadOnlyList<string> ISoundPadHost.PadTargetNames(PadAxis axis)
    {
        FmModulationSource source = PadSource(axis);
        return [.. _sound.ModulationSlots.Where(slot => slot.IsActive && slot.Source == source).Select(slot => DestinationName(slot.Destination))];
    }

    void ISoundEditor.ChangeSound(string mergeKey, Action<object> apply) => ChangeShown(mergeKey, sound => apply(sound));

    void ISoundPresetHost.LoadSound(TrackSoundState sound, string descriptionKey) => _ = _track.ApplySoundAsync(sound, descriptionKey);

    string ISoundPresetHost.EncodeSoundForSaving(string name) => FmPatchSerializer.Encode(SoundWithCardMacros(name.Trim()));

    void ISoundPresetHost.UseUserPreset(UserPreset preset)
    {
        // Die Regler der Karte stecken jetzt im Preset: ohne Abweichungen weiterspielen.
        Definition.InstrumentData = preset.Data;
        Definition.PresetIdentifier = preset.Identifier;
        Definition.InstrumentMacros.Clear();
        _card.RefreshEngine();
        Reload();
    }

    /// <summary>Der Klang so, wie er eingestellt ist: mit den Reglern der Karte, ohne den Morph aufzulösen.</summary>
    internal FmPatch SoundWithCardMacros(string name)
    {
        FmPatch named = InstrumentMacros.WithFmMacros(_sound, Definition.InstrumentMacros);
        named.Name = name;
        return named;
    }

    /// <summary>
    /// Ändert den Klang: Arbeitskopie ändern, in der Spur speichern, neu in die Engine laden, ein Rückgängig-Schritt
    /// (schnelle Folgeänderungen desselben Werts verschmelzen). Ändert den Klang ohne die Regler der Karte.
    /// </summary>
    internal void Change(string mergeKey, Action<FmPatch> apply)
    {
        FmPatch changed = _sound.Clone();
        apply(changed);
        changed.Normalize();
        string newData = FmPatchSerializer.Encode(changed);
        if (newData == _soundData)
        {
            return;
        }

        string previousData = Definition.InstrumentData;
        StoreData(newData);
        _undoHistory.Record(new InstrumentDataEdit(Definition, "fm." + mergeKey, previousData, newData, StoreData, "Edit_FmPatch"));
    }

    /// <summary>
    /// Ändert, was die Bedienelemente zeigen. Die Rückkopplung ändert es über die Karte, solange dort ein Wert gesetzt ist
    /// (sonst wäre die Änderung nicht zu hören); Helligkeit und Ausklang der Karte verschieben die Pegel der Modulatoren bzw.
    /// die Release-Raten – die rechnet es heraus, damit klingt, was der Regler zeigt. Klang und Karte zusammen sind ein
    /// Rückgängig-Schritt.
    /// </summary>
    internal void ChangeShown(string mergeKey, Action<FmPatch> apply)
    {
        FmPatch before = _effectiveSound;
        FmPatch after = before.Clone();
        apply(after);
        after.Normalize();
        Dictionary<string, double> macros = Definition.InstrumentMacros;
        bool cardFeedback = macros.TryGetValue("feedback", out double currentFeedback);
        double? newFeedback = cardFeedback && Math.Abs(after.FeedbackAmount - before.FeedbackAmount) > 1e-9 ? Math.Round(after.FeedbackAmount, 1) : null;
        int levelOffset = FmPatchTweaks.LevelOffset((macros.TryGetValue("brightness", out double brightness) ? brightness : 0.0) / 100.0);
        int rateOffset = FmPatchTweaks.ReleaseRateOffset((macros.TryGetValue("release", out double release) ? release : 0.0) / 100.0);
        FmPatch raw = _sound;

        // Im Klang nur, was kein gesetzter Regler der Karte überdeckt; verschobene Werte so, dass sie wie gezeigt klingen.
        void ApplyToRaw(FmPatch sound)
        {
            apply(sound);
            if (cardFeedback)
            {
                sound.FeedbackAmount = raw.FeedbackAmount;
            }

            for (int macroIndex = 0; macroIndex < FmPatch.MacroCount; macroIndex++)
            {
                if (macros.ContainsKey(InstrumentMacros.FmMacroIdentifier(macroIndex)))
                {
                    sound.MacroValues[macroIndex] = raw.MacroValues[macroIndex];
                }
            }

            for (int index = 0; index < FmPatch.OperatorCount; index++)
            {
                FmOperatorSettings shownBefore = before.Operators[index];
                FmOperatorSettings shownAfter = after.Operators[index];
                FmOperatorSettings target = sound.Operators[index];
                FmOperatorSettings stored = raw.Operators[index];
                if (levelOffset != 0)
                {
                    target.OutputLevel = shownAfter.OutputLevel == shownBefore.OutputLevel
                        ? stored.OutputLevel
                        : shownAfter.IsCarrier ? shownAfter.OutputLevel : Math.Clamp(shownAfter.OutputLevel - levelOffset, 0, 99);
                }

                if (rateOffset != 0)
                {
                    target.Rates[3] = shownAfter.Rates[3] == shownBefore.Rates[3] ? stored.Rates[3] : Math.Clamp(shownAfter.Rates[3] - rateOffset, 0, 99);
                }
            }
        }

        if (newFeedback is not double feedback)
        {
            Change(mergeKey, ApplyToRaw);
            return;
        }

        FmPatch changedRaw = raw.Clone();
        ApplyToRaw(changedRaw);
        if (FmPatchSerializer.Encode(changedRaw.Normalize()) == _soundData)
        {
            // Nur der Regler der Karte (Drehen am Regler): seine Schritte verschmelzen beim Ziehen.
            _card.ChangeMacro("feedback", feedback);
        }
        else
        {
            // Klang und Karte zugleich (Vorlage, Lösung einer Sperre): ein gemeinsamer Rückgängig-Schritt.
            string previousData = Definition.InstrumentData;
            using (_undoHistory.SuspendRecording())
            {
                Change(mergeKey, ApplyToRaw);
                _card.ChangeMacro("feedback", feedback);
            }

            string newData = Definition.InstrumentData;
            _undoHistory.Record(new DelegateEdit(() => RestoreSoundAndFeedback(previousData, currentFeedback), () => RestoreSoundAndFeedback(newData, feedback), "Edit_FmPatch"));
        }

        RefreshFromCard();
    }

    /// <summary>Hört nur diesen Operator (alle anderen Träger stumm) bzw. beendet das Solo.</summary>
    internal void ToggleSolo(FmOperatorDisplayViewModel op)
    {
        _soloOperator = ReferenceEquals(_soloOperator, op) ? null : op;
        if (_soloOperator is null)
        {
            _card.RefreshEngine();
        }

        ApplySolo();
        foreach (FmOperatorDisplayViewModel each in OperatorDisplays)
        {
            each.Refresh();
        }

        OnPropertyChanged(nameof(SoloOperator));
    }

    /// <summary>Liest den Klang neu aus der Spur (anderes Preset, Rückgängig).</summary>
    public void Reload()
    {
        _sound = LoadStoredSound();
        _soundData = FmPatchSerializer.Encode(_sound);
        _referenceSound = LoadReferenceSound();
        RefreshAll();
    }

    /// <summary>Fenster geschlossen: Solo beenden, eine vom Pad gehaltene Note loslassen.</summary>
    public void EndAudition()
    {
        if (_soloOperator is not null)
        {
            ToggleSolo(_soloOperator);
        }

        Pad.ReleaseHeldNote();
    }

    /// <summary>Regler der Karte haben sich geändert: Anzeige nachziehen.</summary>
    internal void RefreshFromCard()
    {
        _effectiveSound = ResolveEffective();
        RefreshControls();
        RefreshModuleSummaries();
        Pad.Refresh();
        RevertToPresetCommand.NotifyCanExecuteChanged();
        OnPropertyChanged(nameof(BigMacros));
        OnPropertyChanged(nameof(IsEdited));
        OnPropertyChanged(nameof(ShownSound));
    }

    /// <summary>Legt den aktuellen Klang (mit den Reglern der Karte) in eine Morph-Ecke.</summary>
    internal void StoreMorphCorner(int index)
    {
        FmPatch corner = SoundWithCardMacros(_sound.Name);
        corner.PadX = 0.0;
        corner.PadY = 0.0;
        corner.PadZ = 0.0;
        corner.PadMode = PadMode.Assign;
        corner.MorphCorners = new FmPatch?[4];
        Change("morph.corner", sound => sound.MorphCorners[index] = corner);
    }

    /// <summary>Leert eine Morph-Ecke.</summary>
    internal void ClearMorphCorner(int index) => Change("morph.corner", sound => sound.MorphCorners[index] = null);

    // ---- Namen ----

    /// <summary>Name einer Quelle („LFO 1“, „Pad X“).</summary>
    internal string SourceName(FmModulationSource source) => Text("FmSource_" + source);

    /// <summary>Name eines Ziels („OP 3 Pegel“).</summary>
    internal string DestinationName(FmModulationDestination destination) => destination switch
    {
        >= FmModulationDestination.Operator1Level and <= FmModulationDestination.Operator8Level
            => string.Format(Culture, Text("FmDestination_OperatorLevel"), (int)destination - (int)FmModulationDestination.Operator1Level + 1),
        >= FmModulationDestination.Operator1Pitch and <= FmModulationDestination.Operator8Pitch
            => string.Format(Culture, Text("FmDestination_OperatorPitch"), (int)destination - (int)FmModulationDestination.Operator1Pitch + 1),
        _ => Text("FmDestination_" + destination),
    };

    /// <summary>Stärke in der Einheit des Ziels: „+1,2 HT“, „−18 dB“, „+2,4 Okt.“, „+40 %“.</summary>
    internal string AmountText(FmModulationDestination destination, double amount)
    {
        (double factor, string unitKey, string format) = destination switch
        {
            FmModulationDestination.Pitch => (12.0, "FmUnit_Semitones", "0.00"),
            >= FmModulationDestination.Operator1Pitch and <= FmModulationDestination.Operator8Pitch => (12.0, "FmUnit_Semitones", "0.00"),
            FmModulationDestination.FilterCutoff => (8.0, "FmUnit_Octaves", "0.0"),
            FmModulationDestination.Lfo2Rate or FmModulationDestination.Lfo3Rate => (4.0, "FmUnit_Octaves", "0.0"),
            FmModulationDestination.Volume => (36.0, "FmUnit_Decibels", "0.0"),
            FmModulationDestination.ModulatorLevels => (48.0, "FmUnit_Decibels", "0.0"),
            >= FmModulationDestination.Operator1Level and <= FmModulationDestination.Operator8Level => (48.0, "FmUnit_Decibels", "0.0"),
            FmModulationDestination.Feedback => (7.0, "FmUnit_None", "0.0"),
            _ => (100.0, "FmUnit_Percent", "0"),
        };
        string number = FmKnobScales.FormatSigned(amount * factor, format, Culture);
        return unitKey == "FmUnit_None" ? number : number + " " + Text(unitKey);
    }

    /// <summary>Farbe der Quellengruppe: Hüllkurven bernstein, LFOs violett, Makros grün, Pad blau, Spielhilfen orange.</summary>
    internal static string SourceColorKey(FmModulationSource source) => source switch
    {
        FmModulationSource.ModEnvelope1 or FmModulationSource.ModEnvelope2 => "Brush.Track.Amber",
        FmModulationSource.Lfo1 or FmModulationSource.Lfo2 or FmModulationSource.Lfo3 => "Brush.Track.Violet",
        >= FmModulationSource.Macro1 and <= FmModulationSource.Macro4 => "Brush.Track.Green",
        FmModulationSource.PadX or FmModulationSource.PadY or FmModulationSource.PadZ => "Brush.Track.Blue",
        FmModulationSource.None => "Brush.Track.Grey",
        _ => "Brush.Track.Orange",
    };

    /// <summary>Quelle einer Pad-Achse.</summary>
    internal static FmModulationSource PadSource(PadAxis axis) => axis switch
    {
        PadAxis.X => FmModulationSource.PadX,
        PadAxis.Y => FmModulationSource.PadY,
        _ => FmModulationSource.PadZ,
    };

    // ---- Formatierung ----

    internal string Percent(double fraction) => (fraction * 100.0).ToString("0", Culture) + " %";

    internal string SignedPercent(double fraction) => (fraction * 100.0).ToString("+0;−0;0", Culture) + " %";

    internal string Count(double value) => value.ToString("0", Culture);

    internal string SignedCount(double value) => value.ToString("+0;−0;0", Culture);

    internal string Decibels(double value) => FmKnobScales.FormatSigned(value, "0.0", Culture) + " dB";

    internal string Seconds(double seconds) => FmKnobScales.FormatSeconds(seconds, Culture);

    internal string Hertz(double hertz) => FmKnobScales.FormatHertz(hertz, Culture);

    internal string Milliseconds(double seconds) => seconds <= 0.0 ? Text("FmPlay_Off") : FmKnobScales.FormatSeconds(seconds, Culture);

    internal string PanText(double pan) => Math.Abs(pan) < 0.005 ? Text("FmEditor_PanCenter")
        : (pan < 0 ? "L " : "R ") + Math.Round(Math.Abs(pan) * 100).ToString(CultureInfo.InvariantCulture);

    internal string Semitones(double value) => value.ToString("+0;−0;0", Culture) + " " + Text("FmUnit_Semitones");

    internal Func<int, string> Names(string prefix, Array values) => index => Text(prefix + values.GetValue(index));

    // ---- Bausteine der Bedienelemente ----

    /// <summary>Drehregler; mit Ziel nimmt er gezogene Quellen an und zeigt ihren Ring.</summary>
    internal MonoKnobViewModel Knob(string labelKey, Func<FmPatch, double> read, Action<FmPatch, double> write, MonoKnobScale scale, Func<double, string> format,
        MonoControlLevel level = MonoControlLevel.Standard, string? helpKey = null, string? mergeKey = null, FmModulationDestination destination = FmModulationDestination.None)
    {
        MonoKnobViewModel knob = new(this, labelKey, sound => read((FmPatch)sound), (sound, value) => write((FmPatch)sound, value), scale, format, level, helpKey, null, mergeKey ?? labelKey);
        return destination == FmModulationDestination.None ? knob : knob.ModulatedAs((int)destination);
    }

    /// <summary>Auswahl.</summary>
    internal MonoChoiceViewModel Choice(string labelKey, Func<FmPatch, int> read, Action<FmPatch, int> write, int optionCount, Func<int, string> optionName,
        MonoControlLevel level = MonoControlLevel.Standard, string? helpKey = null, string? mergeKey = null)
        => new(this, labelKey, sound => read((FmPatch)sound), (sound, value) => write((FmPatch)sound, value), optionCount, optionName, level, helpKey, null, mergeKey ?? labelKey);

    /// <summary>Schalter.</summary>
    internal MonoToggleViewModel Toggle(string labelKey, Func<FmPatch, bool> read, Action<FmPatch, bool> write,
        MonoControlLevel level = MonoControlLevel.Standard, string? helpKey = null, string? mergeKey = null)
        => new(this, labelKey, sound => read((FmPatch)sound), (sound, value) => write((FmPatch)sound, value), level, helpKey, null, mergeKey ?? labelKey);

    /// <summary>Kasten.</summary>
    internal MonoSectionViewModel Section(string titleKey, IReadOnlyList<MonoControlViewModel> controls, MonoControlLevel level = MonoControlLevel.Standard)
        => new(this, titleKey, controls, level, null);

    /// <summary>Ein Platz mit zwei Bedeutungen (Ratio oder Frequenz, Tempo oder Takt).</summary>
    internal MonoSharedSlotViewModel Shared(MonoControlViewModel primary, MonoControlViewModel alternative, Func<FmPatch, bool> usesAlternative, MonoControlLevel level = MonoControlLevel.Standard)
        => new(this, primary, alternative, sound => usesAlternative((FmPatch)sound), level);

    /// <summary>Bedingung mit Grund und Lösung an ein Bedienelement hängen (gesperrt, solange sie nicht erfüllt ist).</summary>
    internal static TControl When<TControl>(TControl control, Func<FmPatch, bool> isMet, string reasonKey, string? fixKey = null, Action<FmPatch>? fix = null)
        where TControl : MonoControlViewModel
        => control.Requires(sound => isMet((FmPatch)sound), reasonKey, fixKey, fix is null ? null : sound => fix((FmPatch)sound));

    /// <summary>Bedingung mit Grund und Lösung an einen Kasten hängen.</summary>
    internal static MonoSectionViewModel When(MonoSectionViewModel section, Func<FmPatch, bool> isMet, string reasonKey, string? fixKey = null, Action<FmPatch>? fix = null)
        => section.Requires(sound => isMet((FmPatch)sound), reasonKey, fixKey, fix is null ? null : sound => fix((FmPatch)sound));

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
        RefreshControls();
        foreach (FmMatrixSlotViewModel slot in Slots ?? [])
        {
            slot.Refresh();
        }

        foreach (MonoPadAssignmentViewModel assignment in PadAssignments ?? [])
        {
            assignment.Refresh();
        }

        foreach (FmMorphCornerViewModel corner in MorphCorners ?? [])
        {
            corner.Refresh();
        }

        Pad?.Refresh();
        Presets?.Refresh();
        RefreshModuleSummaries();
        OnPropertyChanged(nameof(SoundName));
        OnPropertyChanged(nameof(SourceText));
        OnPropertyChanged(nameof(ShownSound));
        OnPropertyChanged(nameof(IsMorphMode));
        OnPropertyChanged(nameof(IsMorphActive));
        OnPropertyChanged(nameof(IsEdited));
        OnPropertyChanged(nameof(BigMacros));
        RevertToPresetCommand?.NotifyCanExecuteChanged();
    }

    private FmPatch ResolveEffective() => InstrumentMacros.WithFmMacros(_sound, Definition.InstrumentMacros);

    private FmPatch LoadStoredSound()
    {
        TrackDefinition definition = Definition;
        if (InstrumentCatalog.TryDecodeFmPatch(definition.InstrumentData) is { } stored)
        {
            return stored.Normalize();
        }

        // Werks-Preset: der Pegelabgleich der Spur wandert in den Klang, damit er beim Bearbeiten gleich laut bleibt.
        FmPatch preset = (FmPresets.FindPatch(definition.PresetIdentifier) ?? FmPresets.Catalog[0]).CreateParameters();
        preset.VolumeDecibels += InstrumentLevelCalibration.TrimDecibels(definition);
        return preset.Normalize();
    }

    private FmPatch LoadReferenceSound()
    {
        if (_services?.Library.Find(Definition.PresetIdentifier) is UserPreset own && InstrumentCatalog.TryDecodeFmPatch(own.Data) is { } ownSound)
        {
            return ownSound.Normalize();
        }

        return (FmPresets.FindPatch(Definition.PresetIdentifier) ?? FmPresets.Catalog[0]).CreateParameters().Normalize();
    }

    private void StoreData(string instrumentData)
    {
        Definition.InstrumentData = instrumentData;
        _sound = LoadStoredSound();
        _soundData = FmPatchSerializer.Encode(_sound);
        _card.RefreshEngine();
        ApplySolo();
        RefreshAll();
    }

    // Klang und Rückkopplung der Karte zusammen zurück- oder wiederherstellen (ein Schritt von ChangeShown).
    private void RestoreSoundAndFeedback(string instrumentData, double feedback)
    {
        Definition.InstrumentMacros["feedback"] = feedback;
        StoreData(instrumentData);
    }

    private void ApplySolo()
    {
        if (_soloOperator is null)
        {
            return;
        }

        FmPatch solo = InstrumentMacros.WithFmMacros(_sound, Definition.InstrumentMacros);
        int number = _soloOperator.Number;
        foreach (FmOperatorSettings op in solo.Operators.Where(op => op.IsCarrier && !ReferenceEquals(op, solo.Operator(number))))
        {
            op.OutputLevel = 0;
        }

        FmOperatorSettings soloSettings = solo.Operator(number);
        soloSettings.IsCarrier = true;
        soloSettings.IsEnabled = true;
        solo.PadMode = PadMode.Assign;
        _card.AuditionSound(FmPatchSerializer.Encode(solo));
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
        _undoHistory.Record(new InstrumentDataEdit(Definition, "fm.revert", previousData, presetData, StoreData, "Edit_FmPatch"));
    }
}

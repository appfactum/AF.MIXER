using AF.Mixer.Model;
using AF.Mixer.ViewModels.Editing;
using AF.Mixer.ViewModels.Menus;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AF.Mixer.ViewModels.Rondo;

/// <summary>Ein Ring in der Liste links: Schrittzahl, Drehen, Halten und seltenere Einstellungen im Menü.</summary>
public sealed class RondoRingViewModel : ObservableObject
{
    private static readonly (double StepBeats, string Key)[] s_rates =
        [(1.0, "Rondo_Rate_Quarter"), (0.5, "Rondo_Rate_Eighth"), (1.0 / 3.0, "Rondo_Rate_EighthTriplet"), (0.25, "Rondo_Rate_Sixteenth"), (1.0 / 6.0, "Rondo_Rate_SixteenthTriplet"), (0.125, "Rondo_Rate_ThirtySecond")];

    private readonly RondoViewModel _rondo;
    private readonly int _index;

    /// <summary>Erzeugt die Zeile.</summary>
    internal RondoRingViewModel(RondoViewModel rondo, int index)
    {
        _rondo = rondo;
        _index = index;
        FewerStepsCommand = new RelayCommand(() => changeStepCount(-1), () => Ring.ActiveStepCount > RondoRing.MinimumStepCount);
        MoreStepsCommand = new RelayCommand(() => changeStepCount(1), () => Ring.ActiveStepCount < RondoRing.MaximumStepCount);
        RotateCommand = new RelayCommand(() => _rondo.edit(pattern => pattern.Rings[_index].Rotate(1), "Edit_RondoRotate"));
    }

    private RondoRing Ring => _index < _rondo.Pattern.Rings.Count ? _rondo.Pattern.Rings[_index] : s_missingRing;

    private static readonly RondoRing s_missingRing = new();

    /// <summary>Nummer des Rings.</summary>
    public int Index => _index;

    /// <summary>Aufgabe.</summary>
    public RondoRingKind Kind => Ring.Kind;

    /// <summary>Name.</summary>
    public string Name => _rondo.ringName(_index);

    /// <summary>Farbe.</summary>
    public string Color => RondoColors.ToHex(RondoColors.ForRing(Ring.Kind, _index));

    /// <summary>Schrittzahl.</summary>
    public string StepCountText => Ring.ActiveStepCount.ToString(CultureInfo.InvariantCulture);

    /// <summary>Tempo des Rings, wenn es vom Üblichen abweicht („1/8“); sonst leer.</summary>
    public string RateText => Math.Abs(Ring.SafeStepBeats - 0.25) < 1e-6 ? string.Empty : _rondo.text(rateKey());

    /// <summary>Variationen lassen den Ring in Ruhe.</summary>
    public bool IsHeld
    {
        get => Ring.IsHeld;
        set
        {
            if (value != Ring.IsHeld)
            {
                _rondo.edit(pattern => pattern.Rings[_index].IsHeld = value, "Edit_RondoHold");
                _rondo.NewVariationsCommand.Execute(null);
            }
        }
    }

    /// <summary>Ein Schritt weniger.</summary>
    public IRelayCommand FewerStepsCommand { get; }

    /// <summary>Ein Schritt mehr.</summary>
    public IRelayCommand MoreStepsCommand { get; }

    /// <summary>Um einen Schritt drehen.</summary>
    public IRelayCommand RotateCommand { get; }

    /// <summary>Weitere Einstellungen.</summary>
    public IReadOnlyList<MenuEntryViewModel> Menu
    {
        get
        {
            List<MenuEntryViewModel> entries =
            [
                MenuEntryViewModel.Submenu(_rondo.text("Rondo_Rate"), [.. s_rates.Select(rate => MenuEntryViewModel.Item(
                    _rondo.text(rate.Key),
                    new RelayCommand(() => _rondo.edit(pattern => pattern.Rings[_index].StepBeats = rate.StepBeats, "Edit_RondoRate")),
                    Math.Abs(Ring.SafeStepBeats - rate.StepBeats) < 1e-6))]),
                MenuEntryViewModel.Submenu(_rondo.text("Rondo_Direction"), [.. Enum.GetValues<RondoDirection>().Select(direction => MenuEntryViewModel.Item(
                    _rondo.text("Rondo_Direction_" + direction),
                    new RelayCommand(() => _rondo.edit(pattern => pattern.Rings[_index].Direction = direction, "Edit_RondoDirection")),
                    Ring.Direction == direction))]),
            ];
            if (Ring.Kind is RondoRingKind.Rhythm or RondoRingKind.Drum)
            {
                // Schläge möglichst gleichmäßig verteilen (euklidisch).
                entries.Add(MenuEntryViewModel.Submenu(_rondo.text("Rondo_Spread"), [.. Enumerable.Range(1, Math.Min(16, Ring.ActiveStepCount)).Select(hitCount => MenuEntryViewModel.Item(
                    _rondo.format("Rondo_SpreadHits", hitCount),
                    new RelayCommand(() => _rondo.edit(pattern => spread(pattern.Rings[_index], hitCount), "Edit_RondoSpread"))))]));
            }

            entries.Add(MenuEntryViewModel.Item(_rondo.text("Rondo_RotateBack"), new RelayCommand(() => _rondo.edit(pattern => pattern.Rings[_index].Rotate(-1), "Edit_RondoRotate"))));
            entries.Add(MenuEntryViewModel.Item(_rondo.text("Rondo_ClearRing"), new RelayCommand(() => _rondo.edit(pattern => clear(pattern.Rings[_index]), "Edit_RondoClear"))));
            if (Ring.Kind == RondoRingKind.Drum)
            {
                entries.Add(MenuEntryViewModel.Separator());
                entries.Add(MenuEntryViewModel.Submenu(_rondo.text("Rondo_DrumSound"), [.. Enumerable.Range(35, 47)
                    .Where(noteNumber => _rondo.Track?.DrumNoteName(noteNumber) is not null || Dsp.Instruments.Pads.PadsKits.GeneralMidiName(noteNumber).Length > 0)
                    .Select(noteNumber => MenuEntryViewModel.Item(
                        _rondo.drumName(noteNumber),
                        new RelayCommand(() => _rondo.edit(pattern => pattern.Rings[_index].NoteNumber = noteNumber, "Edit_RondoDrumSound")),
                        Ring.NoteNumber == noteNumber))]));
                entries.Add(MenuEntryViewModel.Item(_rondo.text("Rondo_MuteRing"), new RelayCommand(() => _rondo.edit(pattern => pattern.Rings[_index].IsMuted = !pattern.Rings[_index].IsMuted, "Edit_RondoMute")), Ring.IsMuted));
                entries.Add(MenuEntryViewModel.Item(
                    _rondo.text("Rondo_RemoveRing"),
                    new RelayCommand(() => _rondo.edit(pattern => pattern.Rings.RemoveAt(_index), "Edit_RondoRing"), () => _rondo.Pattern.Rings.Count > 1)));
            }

            return entries;
        }
    }

    /// <summary>Anzeigen auffrischen.</summary>
    internal void Refresh()
    {
        OnPropertyChanged(string.Empty);
        FewerStepsCommand.NotifyCanExecuteChanged();
        MoreStepsCommand.NotifyCanExecuteChanged();
    }

    private string rateKey() => s_rates.MinBy(rate => Math.Abs(rate.StepBeats - Ring.SafeStepBeats)).Key;

    private void changeStepCount(int change)
        => _rondo.edit(pattern => pattern.Rings[_index].StepCount = Math.Clamp(pattern.Rings[_index].ActiveStepCount + change, RondoRing.MinimumStepCount, RondoRing.MaximumStepCount), "Edit_RondoSteps");

    private static void spread(RondoRing ring, int hitCount)
    {
        int count = ring.ActiveStepCount;
        for (int stepIndex = 0; stepIndex < count; stepIndex++)
        {
            bool isHit = stepIndex * hitCount % count < hitCount;
            RondoStep existing = ring.StepAt(stepIndex);
            ring.SetStep(stepIndex, !isHit ? new RondoStep(0.0) : existing.IsOn ? existing : new RondoStep(ring.Kind == RondoRingKind.Drum ? 0.8 : 1.0));
        }
    }

    private static void clear(RondoRing ring)
    {
        for (int stepIndex = 0; stepIndex < ring.ActiveStepCount; stepIndex++)
        {
            ring.SetStep(stepIndex, ring.DefaultStep);
        }
    }
}

/// <summary>Einer der vier großen Regler.</summary>
public sealed class RondoMacroViewModel : ObservableObject
{
    private readonly RondoViewModel _rondo;
    private readonly RondoMacro _macro;

    /// <summary>Erzeugt den Regler.</summary>
    internal RondoMacroViewModel(RondoViewModel rondo, RondoMacro macro)
    {
        _rondo = rondo;
        _macro = macro;
    }

    /// <summary>Regler.</summary>
    public RondoMacro Macro => _macro;

    /// <summary>Kennung („Density“).</summary>
    public string Identifier => _macro.ToString();

    /// <summary>Name.</summary>
    public string Name => _rondo.text("Rondo_Macro_" + _macro);

    /// <summary>Wert 0 … 1.</summary>
    public double Value
    {
        get => _rondo.Pattern.MacroValue(_macro);
        set
        {
            if (!_rondo.IsRefreshingView && Math.Abs(value - Value) > 1e-6)
            {
                _rondo.changeLive(pattern => pattern.SetMacroValue(_macro, value), "Edit_RondoMacro_" + _macro);
                OnPropertyChanged();
                OnPropertyChanged(nameof(ValueText));
            }
        }
    }

    /// <summary>Grundstellung für den Doppelklick.</summary>
    public double DefaultValue => _macro is RondoMacro.Density or RondoMacro.Range ? 0.5 : 0.0;

    /// <summary>Wert als Text.</summary>
    public string ValueText => _rondo.percent(HasLiveMotion ? LivePosition : Value);

    /// <summary>Eine Automation oder ein LFO führt den Regler; seine Stellung gilt dann nur als Grundwert.</summary>
    public bool IsAutomated
    {
        get
        {
            if (_rondo.Track?.Runtime.Definition is not TrackDefinition track || _rondo.IsLauncherClip)
            {
                return false;
            }

            string targetKey = RoutingKeys.RondoMacro(_macro);
            return track.AutomationLanes.Exists(lane => lane.TargetKey == targetKey && lane.Points.Count > 0)
                || track.Modulators.Exists(modulator => modulator.IsEnabled && modulator.Targets.Exists(target => target.TargetKey == targetKey));
        }
    }

    /// <summary>Stellung, die Automation oder LFO gerade vorgibt (0 … 1); NaN ohne Führung oder bei stehendem Song.</summary>
    public double LivePosition
    {
        get;
        private set => SetProperty(ref field, value);
    } = double.NaN;

    /// <summary>Automation oder LFO bewegt den Regler gerade.</summary>
    public bool HasLiveMotion
    {
        get;
        private set => SetProperty(ref field, value);
    }

    /// <summary>Übernimmt die gerade geltende Stellung.</summary>
    internal void Follow(double position)
    {
        bool isLive = !double.IsNaN(position);
        if (isLive != HasLiveMotion || (isLive && Math.Abs(position - LivePosition) > 0.004))
        {
            LivePosition = position;
            HasLiveMotion = isLive;
            OnPropertyChanged(nameof(ValueText));
        }
    }

    /// <summary>Automation und LFO.</summary>
    public IReadOnlyList<MenuEntryViewModel> ContextMenu => _rondo.Track is TrackViewModel track ? _rondo.Services.ParameterMenu(track, RoutingKeys.RondoMacro(_macro)) : [];

    /// <summary>Anzeigen auffrischen.</summary>
    internal void Refresh() => OnPropertyChanged(string.Empty);
}

/// <summary>Ein Vorschlag.</summary>
public sealed class RondoVariationViewModel : ObservableObject
{
    /// <summary>Erzeugt die Kachel.</summary>
    internal RondoVariationViewModel(RondoViewModel rondo, int number)
    {
        Number = number;
        ChooseCommand = new RelayCommand(() => rondo.ChooseVariation(this));
        Name = () => rondo.format("Rondo_VariationName", number);
    }

    private Func<string> Name { get; }

    /// <summary>Nummer 1 … 6.</summary>
    public int Number { get; }

    /// <summary>Beschreibung für Hilfsmittel („Variation 1“).</summary>
    public string Title => Name();

    /// <summary>Muster des Vorschlags.</summary>
    public RondoPattern? Pattern
    {
        get;
        internal set => SetProperty(ref field, value);
    }

    /// <summary>Gewählt, übernimmt am nächsten Taktanfang.</summary>
    public bool IsPending
    {
        get;
        internal set => SetProperty(ref field, value);
    }

    /// <summary>Wählt den Vorschlag.</summary>
    public IRelayCommand ChooseCommand { get; }
}

/// <summary>Ein Stand im Stammbaum.</summary>
public sealed class RondoTreeNodeViewModel
{
    /// <summary>Erzeugt den Knoten.</summary>
    internal RondoTreeNodeViewModel(RondoViewModel rondo, RondoTreeNode node, bool isCurrent, double left, double top, double parentLeft, double parentTop)
    {
        Number = node.Number;
        Pattern = node.Pattern;
        IsCurrent = isCurrent;
        Left = left;
        Top = top;
        ParentLeft = parentLeft + 14.0;
        ParentTop = parentTop + 14.0;
        HasParent = parentLeft != 0.0 || parentTop != 0.0;
        ReturnCommand = new RelayCommand(() => rondo.ReturnTo(Number));
        Title = rondo.format("Rondo_TreeNode", Number);
    }

    /// <summary>Nummer.</summary>
    public int Number { get; }

    /// <summary>Beschreibung.</summary>
    public string Title { get; }

    /// <summary>Muster (für das kleine Bild im Hinweis).</summary>
    public RondoPattern Pattern { get; }

    /// <summary>Aktueller Stand.</summary>
    public bool IsCurrent { get; }

    /// <summary>Linker Rand.</summary>
    public double Left { get; }

    /// <summary>Oberer Rand.</summary>
    public double Top { get; }

    /// <summary>Es gibt einen Vorgänger (Linie zeichnen).</summary>
    public bool HasParent { get; }

    /// <summary>Mitte des Vorgängers, relativ zum Knoten.</summary>
    public double ParentLeft { get; }

    /// <summary>Mitte des Vorgängers, relativ zum Knoten.</summary>
    public double ParentTop { get; }

    /// <summary>Dorthin zurück.</summary>
    public IRelayCommand ReturnCommand { get; }
}

/// <summary>Ein Akkord im Kopf des Fensters.</summary>
public sealed class RondoChordViewModel : ObservableObject
{
    private readonly RondoViewModel _rondo;
    private readonly int _index;

    /// <summary>Erzeugt den Akkord.</summary>
    internal RondoChordViewModel(RondoViewModel rondo, int index, string name, double startBeat, bool canEdit)
    {
        _rondo = rondo;
        _index = index;
        Name = name;
        StartBeat = startBeat;
        CanEdit = canEdit;
    }

    /// <summary>Name („Am“).</summary>
    public string Name { get; }

    /// <summary>Beginn im Clip (bei der eigenen Folge: in der Folge).</summary>
    public double StartBeat { get; }

    /// <summary>Akkord der eigenen Folge: lässt sich ändern.</summary>
    public bool CanEdit { get; }

    /// <summary>Klingt gerade (hervorgehoben).</summary>
    public bool IsSelected
    {
        get;
        internal set => SetProperty(ref field, value);
    }

    /// <summary>Andere Akkorde der Tonart, Entfernen.</summary>
    public IReadOnlyList<MenuEntryViewModel> Menu
    {
        get
        {
            if (!CanEdit)
            {
                return [];
            }

            List<MenuEntryViewModel> entries = [.. _rondo.diatonicChords().Select(chord => MenuEntryViewModel.Item(
                chord.Name(CultureInfo.CurrentUICulture) + "   " + chord.RomanNumeral,
                new RelayCommand(() => _rondo.edit(pattern => pattern.Progression[_index] = chord.Degree, "Edit_RondoChords")),
                _index < _rondo.Pattern.Progression.Count && _rondo.Pattern.Progression[_index] == chord.Degree))];
            entries.Add(MenuEntryViewModel.Separator());
            entries.Add(MenuEntryViewModel.Item(
                _rondo.text("Rondo_RemoveChord"),
                new RelayCommand(() => _rondo.edit(pattern => pattern.Progression.RemoveAt(_index), "Edit_RondoChords"), () => _rondo.Pattern.Progression.Count > 1)));
            return entries;
        }
    }
}

/// <summary>Ein Klangregler, den der Ring „Bewegung“ führen kann (Klick oder Ziehen des Rings darauf).</summary>
public sealed class RondoMotionTargetViewModel : ObservableObject
{
    private readonly RondoViewModel _rondo;

    /// <summary>Erzeugt das Ziel.</summary>
    internal RondoMotionTargetViewModel(RondoViewModel rondo, string identifier, string name, bool isSelected)
    {
        _rondo = rondo;
        Identifier = identifier;
        Name = name;
        IsSelected = isSelected;
        ToggleCommand = new RelayCommand(() => assign(IsSelected ? string.Empty : Identifier));
    }

    /// <summary>Kennung des Schnellreglers.</summary>
    public string Identifier { get; }

    /// <summary>Name.</summary>
    public string Name { get; }

    /// <summary>Der Ring führt diesen Regler.</summary>
    public bool IsSelected
    {
        get;
        internal set => SetProperty(ref field, value);
    }

    /// <summary>Verbindet oder löst.</summary>
    public IRelayCommand ToggleCommand { get; }

    /// <summary>Der Ring wurde auf diesen Regler gezogen.</summary>
    public void Drop() => assign(Identifier);

    private void assign(string identifier) => _rondo.edit(pattern => pattern.MotionTarget = identifier, "Edit_RondoMotion");
}

/// <summary>Eine Regel als Satz: Bedingung, Quelle und Wirkung sind je ein Menü.</summary>
public sealed class RondoRuleViewModel : ObservableObject
{
    private static readonly RondoAction[] s_drumActions = [RondoAction.Rest, RondoAction.Roll, RondoAction.Accent, RondoAction.Fill];
    private static readonly int[] s_passIntervals = [2, 3, 4, 8, 16];
    private static readonly int[] s_drumSources = [36, 38, 42, 46, 39];

    private readonly RondoViewModel _rondo;
    private readonly int _index;
    private double _heat;

    /// <summary>Erzeugt die Zeile.</summary>
    internal RondoRuleViewModel(RondoViewModel rondo, int index)
    {
        _rondo = rondo;
        _index = index;
        RemoveCommand = new RelayCommand(() => _rondo.edit(pattern => pattern.Rules.RemoveAt(_index), "Edit_RondoRule"));
    }

    private RondoRule Rule => _index < _rondo.Pattern.Rules.Count ? _rondo.Pattern.Rules[_index] : s_missingRule;

    private static readonly RondoRule s_missingRule = new();

    /// <summary>Eingeschaltet.</summary>
    public bool IsEnabled
    {
        get => Rule.IsEnabled;
        set
        {
            if (value != Rule.IsEnabled)
            {
                change(rule => rule.IsEnabled = value);
            }
        }
    }

    /// <summary>Bedingung („Jeden 4. Durchlauf am Ende“).</summary>
    public string ConditionText => Rule.Condition == RondoCondition.EveryNthPass
        ? _rondo.format("Rondo_When_EveryNthPass", Rule.PassInterval)
        : _rondo.text("Rondo_When_" + Rule.Condition);

    /// <summary>Quelle („Kick“); leer ohne Quelle.</summary>
    public string SourceText
    {
        get
        {
            if (!Rule.NeedsSource)
            {
                return string.Empty;
            }

            TrackDefinition? source = _rondo.Services.Project().Tracks.Find(track => track.Identifier == Rule.SourceTrackIdentifier);
            return source is null ? _rondo.text("Rondo_ChooseSource")
                : Rule.SourceNoteNumber == RondoRule.AnyNote ? source.Name
                : source.Name + ": " + sourceNoteName(Rule.SourceNoteNumber);
        }
    }

    /// <summary>Die Bedingung braucht eine andere Spur.</summary>
    public bool NeedsSource => Rule.NeedsSource;

    /// <summary>Wirkung („ein Wirbel“).</summary>
    public string ActionText => _rondo.text("Rondo_Then_" + Rule.Action);

    /// <summary>Warum die Regel nicht wirkt (keine Spur gewählt, Launcher); leer = sie wirkt.</summary>
    public string ProblemText => !Rule.IsEnabled || !Rule.NeedsSource ? string.Empty
        : _rondo.IsLauncherClip ? _rondo.text("Rondo_RuleNotInLauncher")
        : Rule.SourceTrackIdentifier != Guid.Empty && _rondo.Track is TrackViewModel track && _rondo.Services.Conductor.WouldCreateCycle(track.Runtime.Definition.Identifier, Rule.SourceTrackIdentifier)
            ? _rondo.text("Rondo_RuleCycle")
            : string.Empty;

    /// <summary>Es gibt einen Hinweis.</summary>
    public bool HasProblem => ProblemText.Length > 0;

    /// <summary>Die Regel hat gerade gewirkt (leuchtet auf).</summary>
    public bool IsHit
    {
        get;
        private set => SetProperty(ref field, value);
    }

    /// <summary>Auswahl der Bedingung.</summary>
    public IReadOnlyList<MenuEntryViewModel> ConditionMenu =>
    [
        MenuEntryViewModel.Submenu(_rondo.text("Rondo_PassMenu"), [.. s_passIntervals.Select(interval => MenuEntryViewModel.Item(
            _rondo.format("Rondo_When_EveryNthPass", interval),
            new RelayCommand(() => change(rule =>
            {
                rule.Condition = RondoCondition.EveryNthPass;
                rule.PassInterval = interval;
            })),
            Rule.Condition == RondoCondition.EveryNthPass && Rule.PassInterval == interval))]),
        .. Enum.GetValues<RondoCondition>().Where(condition => condition != RondoCondition.EveryNthPass && (!_rondo.IsDrums || condition != RondoCondition.NewChord)).Select(condition => MenuEntryViewModel.Item(
            _rondo.text("Rondo_When_" + condition) + (condition is RondoCondition.SourcePlays or RondoCondition.SourceSilent ? " …" : string.Empty),
            new RelayCommand(() => change(rule =>
            {
                rule.Condition = condition;
                if (rule.NeedsSource && rule.SourceTrackIdentifier == Guid.Empty)
                {
                    chooseLikelySource(rule);
                }
            })),
            Rule.Condition == condition)),
    ];

    /// <summary>Auswahl der Wirkung.</summary>
    public IReadOnlyList<MenuEntryViewModel> ActionMenu => [.. (_rondo.IsDrums ? s_drumActions : Enum.GetValues<RondoAction>()).Select(action => MenuEntryViewModel.Item(
        _rondo.text("Rondo_Then_" + action), new RelayCommand(() => change(rule => rule.Action = action)), Rule.Action == action))];

    /// <summary>Auswahl der Spur; Spuren, die selbst schon auf diese hören, sind gesperrt.</summary>
    public IReadOnlyList<MenuEntryViewModel> SourceMenu
    {
        get
        {
            Guid ownIdentifier = _rondo.Track?.Runtime.Definition.Identifier ?? Guid.Empty;
            List<MenuEntryViewModel> entries = [];
            foreach (TrackDefinition track in _rondo.Services.Project().Tracks.Where(track => track.Identifier != ownIdentifier))
            {
                bool isBlocked = _rondo.Services.Conductor.WouldCreateCycle(ownIdentifier, track.Identifier);
                if (track.IsDrumTrack() && !isBlocked)
                {
                    entries.Add(MenuEntryViewModel.Submenu(track.Name,
                    [
                        sourceEntry(_rondo.text("Rondo_AnyDrum"), track, RondoRule.AnyNote, isBlocked: false),
                        .. s_drumSources.Select(noteNumber => sourceEntry(sourceNoteName(noteNumber), track, noteNumber, isBlocked: false)),
                    ]));
                }
                else
                {
                    entries.Add(sourceEntry(isBlocked ? track.Name + "   (" + _rondo.text("Rondo_RuleCycleShort") + ")" : track.Name, track, RondoRule.AnyNote, isBlocked));
                }
            }

            return entries.Count > 0 ? entries : [MenuEntryViewModel.Item(_rondo.text("Rondo_NoOtherTracks"), new RelayCommand(() => { }, () => false))];
        }
    }

    /// <summary>Löscht die Regel.</summary>
    public IRelayCommand RemoveCommand { get; }

    /// <summary>Die Regel wirkt gerade.</summary>
    internal void Flash()
    {
        _heat = 0.35;
        IsHit = true;
    }

    /// <summary>Lässt das Leuchten verklingen.</summary>
    internal void Cool(double elapsedSeconds)
    {
        if (_heat > 0.0 && (_heat -= elapsedSeconds) <= 0.0)
        {
            IsHit = false;
        }
    }

    /// <summary>Anzeigen auffrischen.</summary>
    internal void Refresh() => OnPropertyChanged(string.Empty);

    private void change(Action<RondoRule> apply) => _rondo.edit(pattern => apply(pattern.Rules[_index]), "Edit_RondoRule");

    private MenuEntryViewModel sourceEntry(string title, TrackDefinition track, int noteNumber, bool isBlocked) => MenuEntryViewModel.Item(
        title,
        new RelayCommand(
            () => change(rule =>
            {
                rule.SourceTrackIdentifier = track.Identifier;
                rule.SourceNoteNumber = noteNumber;
            }),
            () => !isBlocked),
        Rule.SourceTrackIdentifier == track.Identifier && Rule.SourceNoteNumber == noteNumber);

    private void chooseLikelySource(RondoRule rule)
    {
        if (RondoFactory.LikelyKick(_rondo.Services.Project(), _rondo.Track?.Runtime.Definition) is (Guid trackIdentifier, int noteNumber))
        {
            rule.SourceTrackIdentifier = trackIdentifier;
            rule.SourceNoteNumber = noteNumber;
        }
    }

    private static string sourceNoteName(int noteNumber) => Dsp.Instruments.Pads.PadsKits.GeneralMidiName(noteNumber) is { Length: > 0 } name ? name : EditGrid.NoteName(noteNumber, CultureInfo.CurrentUICulture);
}

/// <summary>Legt neue Rondo-Clips an: passendes Startmuster, brauchbare Regeln (ausgeschaltet) und Akkorde.</summary>
public static class RondoFactory
{
    /// <summary>Neuer Rondo-Clip für eine Spur.</summary>
    /// <param name="project">Projekt.</param>
    /// <param name="track">Spur.</param>
    /// <param name="name">Name des Clips.</param>
    /// <param name="startBeat">Beginn.</param>
    /// <param name="lengthBeats">Länge.</param>
    public static MidiClipDefinition CreateClip(ProjectDocument project, TrackDefinition track, string name, double startBeat, double lengthBeats)
    {
        ArgumentNullException.ThrowIfNull(project);
        ArgumentNullException.ThrowIfNull(track);
        RondoPattern pattern = RondoPresets.CreateFor(track);
        if (LikelyKick(project, track) is (Guid kickTrack, int kickNote))
        {
            pattern.Rules.Add(new RondoRule { IsEnabled = false, Condition = RondoCondition.SourcePlays, SourceTrackIdentifier = kickTrack, SourceNoteNumber = kickNote, Action = RondoAction.Rest });
        }

        pattern.Rules.Add(new RondoRule { IsEnabled = false, Condition = RondoCondition.EveryNthPass, PassInterval = 4, Action = RondoAction.Roll });
        if (!pattern.IsDrums)
        {
            pattern.Rules.Add(new RondoRule { IsEnabled = false, Condition = RondoCondition.AfterRest, Action = RondoAction.OctaveUp });
        }

        // Noch keine Akkorde im Song: mit einer bekannten Folge beginnen, damit es sofort nach Musik klingt.
        bool hasSongNotes = project.Tracks.Exists(other => !other.IsDrumTrack() && other.Clips.Exists(clip => !clip.IsAudio && !clip.IsRondo && clip.Notes.Count > 0));
        pattern.Progression = [.. ChordTheory.SuggestProgression(project.KeyRootPitchClass, project.KeyIsMinor).Select(chord => chord.Degree)];
        pattern.HarmonySource = hasSongNotes ? RondoHarmonySource.Song : RondoHarmonySource.Own;
        RondoContent content = new() { Pattern = pattern };
        content.KeepCurrent();
        return new MidiClipDefinition { Name = name, StartBeat = startBeat, LengthBeats = lengthBeats, Rondo = content };
    }

    /// <summary>Wahrscheinliche Kick im Song: Spur und Note der ersten anderen Schlagzeug-Spur; null ohne Schlagzeug.</summary>
    public static (Guid TrackIdentifier, int NoteNumber)? LikelyKick(ProjectDocument project, TrackDefinition? listener)
    {
        ArgumentNullException.ThrowIfNull(project);
        TrackDefinition? drums = project.Tracks.Find(track => track.IsDrumTrack() && !ReferenceEquals(track, listener));
        return drums is null ? null : (drums.Identifier, 36);
    }
}

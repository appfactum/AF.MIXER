using AF.Mixer.Dsp.Instruments.MonoSynth;
using AF.Mixer.ViewModels.Devices;
using AF.Mixer.ViewModels.Menus;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AF.Mixer.ViewModels.Instruments;

/// <summary>Was das Pad vom Editor seines Instruments braucht (AF Mono, AF Organ).</summary>
internal interface ISoundPadHost : ISoundEditor
{
    /// <summary>Aktuelle Sprache.</summary>
    CultureInfo Culture { get; }

    /// <summary>Namen der vier Morph-Ecken.</summary>
    IReadOnlyList<string> PadCornerNames { get; }

    /// <summary>Namen der wirksamen Ziele einer Achse (leer = nichts zugewiesen).</summary>
    IReadOnlyList<string> PadTargetNames(PadAxis axis);
}

/// <summary>
/// Das X/Y-Pad von AF Mono und AF Organ: Ziehen steuert X und Y, das Mausrad Z. Die drei Achsen sind Regler der Gerätekarte –
/// automatisierbar, mit LFO belegbar und rückgängig zu machen. „Pad spielt“ hält eine Note oder wählt mit X Noten aus
/// einer Tonleiter über zwei Oktaven (Wechsel gebunden, also mit Glide). Die Modulation beginnt links unten (0); ein
/// Klick setzt sie sofort auf den Punkt. Mit HOLD bleibt der Punkt beim Loslassen stehen, sonst verschwindet er und
/// die Modulation läuft in kurzer Zeit auf links unten zurück (die Ansicht führt das aus).
/// </summary>
public sealed partial class SoundPadViewModel : ObservableObject
{
    private const string XIdentifier = "padX";
    private const string YIdentifier = "padY";
    private const string ZIdentifier = "padZ";
    private const int MinimumNote = 24;
    private const int MaximumNote = 96;

    private readonly ISoundPadHost _editor;
    private readonly TrackViewModel _track;
    private readonly InstrumentCardViewModel _card;
    private readonly List<int> _heldNotes = [];
    private bool _isPressed;

    internal SoundPadViewModel(ISoundPadHost editor, TrackViewModel track, InstrumentCardViewModel card, MonoPadAssignmentViewModel xAssignment, MonoPadAssignmentViewModel yAssignment)
    {
        _editor = editor;
        _track = track;
        _card = card;
        XAssignment = xAssignment;
        YAssignment = yAssignment;
        static IPadSoundSettings Pad(object sound) => (IPadSoundSettings)sound;
        PlayMode = new MonoChoiceViewModel(editor, "Mono_PadPlays", sound => (int)Pad(sound).PadPlayMode, (sound, value) => Pad(sound).PadPlayMode = (PadPlayMode)value,
            Enum.GetValues<PadPlayMode>().Length, EnumNames<PadPlayMode>(), MonoControlLevel.Standard, null, null, "pad.play");
        Scale = new MonoChoiceViewModel(editor, "Mono_PadScaleChoice", sound => (int)Pad(sound).PadScale, (sound, value) => Pad(sound).PadScale = (PadScale)value,
            Enum.GetValues<PadScale>().Length, EnumNames<PadScale>(), MonoControlLevel.Standard, "Help_Mono_PadPlays", null, "pad.scale");
        Root = new MonoChoiceViewModel(editor, "Mono_PadRoot", sound => Pad(sound).PadNoteNumber % 12,
            (sound, value) => Pad(sound).PadNoteNumber = ((Pad(sound).PadNoteNumber / 12) * 12) + value, 12, PitchName, MonoControlLevel.Standard, "Help_Mono_PadPlays", null, "pad.root");
        OctaveDownCommand = new RelayCommand(() => ShiftOctave(-1), () => Settings.PadNoteNumber - 12 >= MinimumNote);
        OctaveUpCommand = new RelayCommand(() => ShiftOctave(+1), () => Settings.PadNoteNumber + 12 <= MaximumNote);
        InitializePhysics(editor);
        card.LiveMacrosChanged += (_, _) =>
        {
            OnPropertyChanged(nameof(DisplayX));
            OnPropertyChanged(nameof(DisplayY));
            OnPropertyChanged(nameof(DisplayZ));
        };
    }

    /// <summary>Erstes Ziel der X-Achse (Auswahl und Stärke im Pad-Kasten).</summary>
    public MonoPadAssignmentViewModel XAssignment { get; }

    /// <summary>Erstes Ziel der Y-Achse.</summary>
    public MonoPadAssignmentViewModel YAssignment { get; }

    /// <summary>Was das Pad spielt: aus, Note, Tonleiter.</summary>
    public MonoChoiceViewModel PlayMode { get; }

    /// <summary>Tonleiter.</summary>
    public MonoChoiceViewModel Scale { get; }

    /// <summary>Grundton (ohne Oktave).</summary>
    public MonoChoiceViewModel Root { get; }

    /// <summary>Eine Oktave tiefer.</summary>
    public IRelayCommand OctaveDownCommand { get; }

    /// <summary>Eine Oktave höher.</summary>
    public IRelayCommand OctaveUpCommand { get; }

    /// <summary>Gespielte Note bzw. tiefste Note der Tonleiter („C3“).</summary>
    public string NoteText => Editing.EditGrid.NoteName(Settings.PadNoteNumber, _editor.Culture);

    /// <summary>Das Pad spielt Noten (Grundton und Oktave zeigen).</summary>
    public bool PlaysNotes => Settings.PadPlayMode != PadPlayMode.Off;

    /// <summary>Tonleiter- oder Akkord-Modus (Tonleiter wählen, Felder im Pad zeigen).</summary>
    public bool IsScaleMode => Settings.PadPlayMode is PadPlayMode.Scale or PadPlayMode.Chord;

    /// <summary>Akkord-Modus: X wählt Dreiklänge der Tonleiter.</summary>
    public bool IsChordMode => Settings.PadPlayMode == PadPlayMode.Chord;

    /// <summary>Gerade vom Pad gehaltene Noten.</summary>
    public IReadOnlyList<int> HeldNotes => _heldNotes;

    /// <summary>HOLD: der Punkt bleibt beim Loslassen stehen; aus = er federt zurück.</summary>
    public bool IsHold
    {
        get => Settings.PadReleaseBehavior == PadReleaseBehavior.Hold;
        set
        {
            if (value != IsHold)
            {
                _editor.ChangeSound("pad.hold", sound => ((IPadSoundSettings)sound).PadReleaseBehavior = value ? PadReleaseBehavior.Hold : PadReleaseBehavior.SpringToStart);
            }
        }
    }

    /// <summary>Den Punkt zeigen: mit HOLD immer, sonst nur solange gedrückt ist.</summary>
    public bool ShowsPoint => IsHold || _isPressed || IsPhysics;

    /// <summary>Beschriftung im Pad oben links („Y Resonanz“).</summary>
    public string YLabel => AxisLabel(PadAxis.Y);

    /// <summary>Beschriftung im Pad unten rechts („X Cutoff“; im Tonleiter-Modus „X Tonleiter“).</summary>
    public string XLabel => IsScaleMode && !IsMorph ? "X  " + _editor.Text(IsChordMode ? "Mono_PadAxisChords" : "Mono_PadAxisNotes") : AxisLabel(PadAxis.X);

    /// <summary>Hinweis in der Mitte, solange nicht gezogen wird.</summary>
    public string HintText => _editor.Text("Mono_PadHint");

    /// <summary>Felder im Tonleiter-Modus (true = Grundton); leer in den anderen Modi.</summary>
    public IReadOnlyList<bool> ScaleZones => IsScaleMode
        ? [.. Enumerable.Range(0, PadScales.ZoneCount(Settings.PadScale)).Select(zone => PadScales.IsRootZone(Settings.PadScale, zone))]
        : [];

    /// <summary>Waagerecht 0 … 1.</summary>
    public double X
    {
        get => Read(XIdentifier);
        set => Write(XIdentifier, value);
    }

    /// <summary>Senkrecht 0 … 1 (0 = unten).</summary>
    public double Y
    {
        get => Read(YIdentifier);
        set => Write(YIdentifier, value);
    }

    /// <summary>Dritte Achse 0 … 1 (Mausrad), als Ring um den Punkt gezeigt.</summary>
    public double Z
    {
        get => Read(ZIdentifier);
        set => Write(ZIdentifier, value);
    }

    /// <summary>Gezeigte Lage waagerecht: beim Abspielen die der Automation, sonst <see cref="X"/>.</summary>
    public double DisplayX => Shown(XIdentifier);

    /// <summary>Gezeigte Lage senkrecht.</summary>
    public double DisplayY => Shown(YIdentifier);

    /// <summary>Gezeigte dritte Achse.</summary>
    public double DisplayZ => Shown(ZIdentifier);

    /// <summary>Morph-Modus: die Ecken zeigen ihre Klänge.</summary>
    public bool IsMorph => Settings.PadMode == PadMode.Morph;

    /// <summary>Zeit des Zurückfederns.</summary>
    public double SpringMilliseconds => Settings.PadSpringMilliseconds;

    /// <summary>Verhalten beim Loslassen.</summary>
    public PadReleaseBehavior ReleaseBehavior => Settings.PadReleaseBehavior;

    /// <summary>„X: Cutoff, Resonanz“ (bzw. „X: Morph“).</summary>
    public string XText => AxisText(PadAxis.X);

    /// <summary>„Y: …“.</summary>
    public string YText => AxisText(PadAxis.Y);

    /// <summary>„Z (Mausrad): …“.</summary>
    public string ZText => AxisText(PadAxis.Z);

    /// <summary>Namen der Ecken im Morph-Modus (links unten, rechts unten, links oben, rechts oben).</summary>
    public IReadOnlyList<string> CornerNames => _editor.PadCornerNames;

    /// <summary>Menü (Rechtsklick): Automation und LFO für X, Y und Z.</summary>
    public IReadOnlyList<MenuEntryViewModel> ContextMenu
    {
        get
        {
            List<MenuEntryViewModel> entries = [];
            foreach (string identifier in (string[])[XIdentifier, YIdentifier, ZIdentifier])
            {
                if (Macro(identifier) is { } macro && macro.ContextMenu.Count > 0)
                {
                    entries.Add(MenuEntryViewModel.Submenu(macro.Name, macro.ContextMenu));
                }
            }

            return entries;
        }
    }

    /// <summary>Setzt X und Y zugleich (Ziehen).</summary>
    public void MoveTo(double x, double y)
    {
        PlaceBall(x, y);
        X = x;
        Y = y;
        if (_heldNotes.Count > 0 && IsScaleMode)
        {
            int[] notes = NotesFor(x);
            if (!notes.SequenceEqual(_heldNotes))
            {
                // Erst die neuen Noten, dann die alten los: gebunden (der Mono-Synth gleitet, gemeinsame Akkordtöne klingen weiter).
                int[] previous = [.. _heldNotes];
                _heldNotes.Clear();
                _heldNotes.AddRange(notes);
                foreach (int note in notes.Except(previous))
                {
                    _track.SendLiveNote(true, note, 0.8);
                }

                foreach (int note in previous.Except(notes))
                {
                    _track.SendLiveNote(false, note, 0.0);
                }
            }
        }
    }

    /// <summary>Mausrad: Z in Schritten von 5 %.</summary>
    public void NudgeZ(int steps) => Z = Math.Clamp(Z + (steps * 0.05), 0.0, 1.0);

    /// <summary>Maus gedrückt: Startpunkt merken, mit „Pad spielt“ die Note starten.</summary>
    public void Press(double x, double y)
    {
        _isPressed = true;
        OnPropertyChanged(nameof(ShowsPoint));
        HoldBall(x, y);
        MoveTo(x, y);
        if (PlaysNotes && _heldNotes.Count == 0)
        {
            _heldNotes.AddRange(NotesFor(x));
            foreach (int note in _heldNotes)
            {
                _track.SendLiveNote(true, note, 0.8);
            }
        }
    }

    /// <summary>
    /// Maus losgelassen: Note beenden. Ohne HOLD liefert es das Ziel des Rücklaufs (links unten), mit HOLD null
    /// (der Punkt bleibt stehen).
    /// </summary>
    public (double X, double Y)? Release()
    {
        ReleaseHeldNote();
        _isPressed = false;
        OnPropertyChanged(nameof(ShowsPoint));
        if (IsPhysics)
        {
            // Physik: die Kugel rollt mit dem Schwung des Zugs weiter (Schnippen) statt zurückzufedern.
            _ball.Release();
            return null;
        }

        return IsHold ? null : (0.0, 0.0);
    }

    /// <summary>Beendet eine vom Pad gehaltene Note (Loslassen, Fenster zu).</summary>
    public void ReleaseHeldNote()
    {
        int[] notes = [.. _heldNotes];
        _heldNotes.Clear();
        foreach (int note in notes)
        {
            _track.SendLiveNote(false, note, 0.0);
        }
    }

    internal void Refresh()
    {
        RefreshPhysics();
        PlayMode.Refresh();
        Scale.Refresh();
        Root.Refresh();
        OctaveDownCommand.NotifyCanExecuteChanged();
        OctaveUpCommand.NotifyCanExecuteChanged();
        OnPropertyChanged(string.Empty);
    }

    private IPadSoundSettings Settings => (IPadSoundSettings)_editor.EditedSound;

    // Noten zur Lage: feste Note, Tonleiterton oder Dreiklang unter dem Finger.
    private int[] NotesFor(double x) => Settings.PadPlayMode switch
    {
        PadPlayMode.Scale => [PadScales.NoteAt(Settings.PadScale, Settings.PadNoteNumber, x)],
        PadPlayMode.Chord => [.. PadScales.ChordAt(Settings.PadScale, Settings.PadNoteNumber, x).Distinct()],
        _ => [Settings.PadNoteNumber],
    };

    private Func<int, string> EnumNames<TEnum>()
        where TEnum : struct, Enum
        => index => _editor.Text("Mono_" + typeof(TEnum).Name + "_" + ((TEnum)Enum.ToObject(typeof(TEnum), index)).ToString());

    private void ShiftOctave(int direction)
        => _editor.ChangeSound("pad.octave", sound =>
        {
            IPadSoundSettings pad = (IPadSoundSettings)sound;
            pad.PadNoteNumber = Math.Clamp(pad.PadNoteNumber + (12 * direction), MinimumNote, MaximumNote);
        });

    private string PitchName(int pitchClass)
        => Editing.EditGrid.NoteName(60 + pitchClass, _editor.Culture).TrimEnd('0', '1', '2', '3', '4', '5', '6', '7', '8', '9', '-');

    private string AxisLabel(PadAxis axis)
    {
        string axisName = axis.ToString();
        if (IsMorph)
        {
            return axisName + "  " + _editor.Text("Mono_PadMorph");
        }

        IReadOnlyList<string> targets = _editor.PadTargetNames(axis);
        return axisName + "  " + (targets.Count == 0 ? "–" : targets[0]);
    }

    private InstrumentMacroViewModel? Macro(string identifier) => _card.Macros.FirstOrDefault(macro => macro.Identifier == identifier);

    private double Read(string identifier) => Macro(identifier)?.KnobPosition ?? 0.5;

    private double Shown(string identifier) => Macro(identifier) is { HasLiveMotion: true } macro ? macro.LiveKnobPosition : Read(identifier);

    private void Write(string identifier, double value)
    {
        if (Macro(identifier) is not { } macro)
        {
            return;
        }

        double clamped = Math.Round(Math.Clamp(value, 0.0, 1.0), 3);
        if (Math.Abs(macro.KnobPosition - clamped) > 1e-6)
        {
            macro.KnobPosition = clamped;
            macro.Refresh();
            OnPropertyChanged(identifier switch
            {
                XIdentifier => nameof(X),
                YIdentifier => nameof(Y),
                _ => nameof(Z),
            });
            OnPropertyChanged(identifier switch
            {
                XIdentifier => nameof(DisplayX),
                YIdentifier => nameof(DisplayY),
                _ => nameof(DisplayZ),
            });
        }
    }

    private string AxisText(PadAxis axis)
    {
        string axisName = axis == PadAxis.Z ? _editor.Text("Mono_PadAxisZ") : axis.ToString();
        if (IsMorph && axis != PadAxis.Z)
        {
            return axisName + ": " + _editor.Text("Mono_PadMorph");
        }

        IReadOnlyList<string> targets = _editor.PadTargetNames(axis);
        return axisName + ": " + (targets.Count == 0 ? _editor.Text("Mono_PadUnassigned") : string.Join(", ", targets));
    }
}

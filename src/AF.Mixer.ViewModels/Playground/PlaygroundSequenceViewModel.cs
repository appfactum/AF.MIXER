using AF.Mixer.Dsp.Instruments.Drums;
using AF.Mixer.Dsp.Instruments.Pads;
using AF.Mixer.Model;
using AF.Mixer.ViewModels.Drums;
using AF.Mixer.ViewModels.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AF.Mixer.ViewModels.Playground;

/// <summary>
/// Reiter Sequenz: bearbeitet den Loop eines Platzes in derselben Piano-Roll wie im Arrangement (mit Akkord-Helfer,
/// Raster, Anschlag, Werkzeugen). Die Piano-Roll arbeitet auf einer Kopie; jede abgeschlossene Bearbeitung geht in den
/// Platz zurück und klingt ab dem nächsten Durchlauf. Dazu kommen die Spielplatz-Werkzeuge: Länge, Swing, Würfeln,
/// Verschieben, halbe und doppelte Zeit, „Folgt den Akkorden“ und ein eigenes Rückgängig.
/// </summary>
public sealed class PlaygroundSequenceViewModel : ObservableObject
{
    /// <summary>Schritte je Takt (Sechzehntel).</summary>
    public const int StepsPerBar = 16;

    private const double StepBeats = 0.25;
    private const int MaximumUndoSteps = 64;

    private readonly PlaygroundViewModel _owner;
    private readonly ILocalizationService _localization;
    private readonly Stack<(List<NoteDefinition> Notes, List<DrumLanePattern>? DrumLanes, DrumRowSettings[]? DrumRows, int Bars)> _undo = new();
    private readonly Random _random = new(1234);

    internal PlaygroundSequenceViewModel(PlaygroundViewModel owner, ILocalizationService localization)
    {
        _owner = owner;
        _localization = localization;
        RandomizeCommand = new RelayCommand(Randomize);
        HalfTimeCommand = new RelayCommand(() => Stretch(2.0));
        DoubleTimeCommand = new RelayCommand(() => Stretch(0.5));
        ShiftLeftCommand = new RelayCommand(() => Shift(-1));
        ShiftRightCommand = new RelayCommand(() => Shift(1));
        UndoCommand = new RelayCommand(Undo);
        ClearCommand = new RelayCommand(Clear);
        SetBarsCommand = new RelayCommand<int>(bars => Bars = bars);
        DrumEditor = new DrumEditorViewModel(PianoRoll, localization, () => _owner.Project.TempoBeatsPerMinute);
        Audio = new PlaygroundAudioSlotEditorViewModel(owner, localization);
    }

    /// <summary>Die Piano-Roll des Spielplatzes (dieselbe Ansicht wie im Arrangement, eigene Instanz).</summary>
    public PianoRollViewModel PianoRoll { get; } = new();

    /// <summary>Einstellungen eines Audio-Loops (Audio-Körper).</summary>
    public PlaygroundAudioSlotEditorViewModel Audio { get; }

    /// <summary>Der Drum-Editor über derselben Piano-Roll (für Schlagzeug-Körper, wie im Arrangement).</summary>
    public DrumEditorViewModel DrumEditor { get; }

    /// <summary>True für einen Schlagzeug-Körper (Drum-Editor statt Piano-Roll; Swing sitzt dann im Drum-Editor).</summary>
    public bool IsDrumBody => Body?.IsDrumKit == true;

    /// <summary>True für einen Audio-Körper (statt Piano-Roll die Einstellungen des Audio-Loops).</summary>
    public bool IsAudioBody => Body?.IsAudio == true;

    /// <summary>Werkzeuge für Noten (Zufall, Verschieben, halbe/doppelte Zeit): nicht bei Audio-Körpern.</summary>
    public bool ShowsNoteTools => !IsAudioBody;

    /// <summary>Swing und Akkorde folgen: nur bei melodischen Instrumenten.</summary>
    public bool ShowsMelodyOptions => !IsAudioBody && !IsDrumBody;

    /// <summary>Klangkörper.</summary>
    public PlaygroundBodyViewModel? Body { get; private set => SetProperty(ref field, value); }

    /// <summary>Bearbeiteter Platz.</summary>
    public PlaygroundSlotViewModel? Slot { get; private set => SetProperty(ref field, value); }

    /// <summary>True, wenn ein Platz offen ist.</summary>
    public bool HasSlot => Slot is not null;

    /// <summary>Kopfzeile („Bass · Platz 3 · Groove B“).</summary>
    public string Title { get; private set => SetProperty(ref field, value); } = string.Empty;

    /// <summary>Schritte insgesamt (Takte × 16).</summary>
    public int StepCount => Bars * StepsPerBar;

    /// <summary>Länge des Loops in Takten (1, 2, 4 oder 8).</summary>
    public int Bars
    {
        get => Slot?.Definition.Bars ?? 1;
        set
        {
            int clamped = barsFor(value);
            if (Slot is { } slot && slot.Definition.Bars != clamped)
            {
                remember();
                slot.Definition.Bars = clamped;
                slot.Definition.Notes.RemoveAll(note => note.StartBeat >= slot.Definition.LengthBeats);
                if (slot.Definition.DrumLanes is not null)
                {
                    // Kurze Drum-Spuren füllen die neue Länge von selbst.
                    MidiClipDefinition refilled = clipOf(slot.Definition);
                    slot.Definition.Notes = refilled.Notes;
                    slot.Definition.DrumLanes = refilled.DrumLanes;
                }

                commit();
            }
        }
    }

    /// <summary>Swing 0 … 0,5.</summary>
    public double Swing
    {
        get => Slot?.Definition.Swing ?? 0.0;
        set
        {
            if (Slot is { } slot && Math.Abs(slot.Definition.Swing - value) > 1e-6)
            {
                slot.Definition.Swing = Math.Clamp(value, 0.0, 0.5);
                _owner.SlotContentChanged(slot);
                PianoRoll.ReloadExternal(clipOf(slot.Definition));
                OnPropertyChanged();
                OnPropertyChanged(nameof(SwingPercent));
            }
        }
    }

    /// <summary>Swing in Prozent (Anzeige).</summary>
    public int SwingPercent => (int)Math.Round(Swing * 200.0);

    /// <summary>Transponiert mit der Akkordfolge.</summary>
    public bool FollowsChords
    {
        get => Slot?.Definition.FollowsChords ?? false;
        set
        {
            if (Slot is { } slot && slot.Definition.FollowsChords != value)
            {
                slot.Definition.FollowsChords = value;
                _owner.SlotContentChanged(slot);
                OnPropertyChanged();
            }
        }
    }

    /// <summary>Variation würfeln.</summary>
    public IRelayCommand RandomizeCommand { get; }

    /// <summary>Halbe Zeit (doppelt so lang).</summary>
    public IRelayCommand HalfTimeCommand { get; }

    /// <summary>Doppelte Zeit (halb so lang).</summary>
    public IRelayCommand DoubleTimeCommand { get; }

    /// <summary>Um ein Sechzehntel nach links schieben.</summary>
    public IRelayCommand ShiftLeftCommand { get; }

    /// <summary>Um ein Sechzehntel nach rechts schieben.</summary>
    public IRelayCommand ShiftRightCommand { get; }

    /// <summary>Rückgängig.</summary>
    public IRelayCommand UndoCommand { get; }

    /// <summary>Alle Noten löschen.</summary>
    public IRelayCommand ClearCommand { get; }

    /// <summary>Länge in Takten setzen.</summary>
    public IRelayCommand<int> SetBarsCommand { get; }

    /// <summary>Öffnet einen Platz in der Piano-Roll (null = nichts).</summary>
    public void Open(PlaygroundBodyViewModel? body, PlaygroundSlotViewModel? slot)
    {
        if (Slot is { } previous)
        {
            previous.IsEditing = false;
        }

        Body = body;
        Slot = slot;
        if (slot is not null)
        {
            slot.IsEditing = true;
        }

        _undo.Clear();
        if (slot is null || !ReferenceEquals(body, Body))
        {
            DrumEditor.StopPreview();
        }

        OnPropertyChanged(nameof(HasSlot));
        openPianoRoll();
        Audio.Open(slot);
        raiseSlotProperties();
    }

    /// <summary>Liest den Platz neu (nach einer Änderung von außen, z. B. ein Loop aus dem Browser).</summary>
    public void Reload()
    {
        if (Slot is { } slot)
        {
            PianoRoll.ReloadExternal(clipOf(slot.Definition));
        }

        Audio.Open(Slot);
        raiseSlotProperties();
    }

    /// <summary>Tonart oder Körper geändert: die Piano-Roll neu öffnen (Zeilen der Tonart, Schlagzeugnamen).</summary>
    public void RefreshKey() => openPianoRoll();

    // Die Piano-Roll bekommt eine Kopie des Loops; Bearbeitungen kommen über Commit zurück.
    private void openPianoRoll()
    {
        if (Body is not { } body || Slot is not { } slot)
        {
            PianoRoll.Close();
            Title = string.Empty;
            return;
        }

        PlaygroundSlotViewModel editedSlot = slot;
        bool isDrum = body.IsDrumKit;
        InstrumentKind kind = body.Kind;
        PianoRollExternalClip external = new()
        {
            Title = () => Title,
            ColorResourceKey = body.ColorResourceKey,
            IsDrum = isDrum,
            DrumNoteName = note => drumNoteName(kind, note),
            SendLiveNote = (isOn, note, velocity) => body.Runtime?.SendLiveNote(isOn, note, (float)velocity),
            PlayheadBeat = () => editedSlot.IsPlaying ? editedSlot.Phase * editedSlot.Definition.LengthBeats : -1.0,
            Sound = body.Definition.ToSoundDefinition(),
            Commit = (clip, _) => takeFromPianoRoll(editedSlot, clip),
            SoloChanged = solo => takeSolo(editedSlot, solo),
            TrialChanged = trialNotes =>
            {
                // Nur die Muster: Ein Schlag zur Probe ändert das Projekt nicht.
                editedSlot.Definition.TrialNotes = trialNotes;
                _owner.PushPatterns(editedSlot.Body);
            },
        };
        refreshTitle();
        PianoRoll.OpenExternal(external, clipOf(slot.Definition), _owner.Project);
    }

    // Schlagzeugnamen: AF Drum mit eigenen Klängen, sonst nach General MIDI (Pads und die Werks-Loops nutzen GM).
    private string? drumNoteName(InstrumentKind kind, int noteNumber)
    {
        if (kind == InstrumentKind.DrumMachine && DrumMachine.SoundForNote(noteNumber) is DrumSoundKind sound)
        {
            return DrumKitPresets.SoundName(sound).ForCulture(_localization.CurrentCulture);
        }

        return PadsKits.GeneralMidiName(noteNumber) is { Length: > 0 } name ? name : null;
    }

    // Swing des Platzes (0 … 0,5 eines Sechzehntels) entspricht dem Swing des Clips (50 … 75 %).
    private static MidiClipDefinition clipOf(PlaygroundSlotDefinition slot)
    {
        MidiClipDefinition clip = createClip(slot);
        DrumLanes.Settle(clip);
        return clip;
    }

    private static MidiClipDefinition createClip(PlaygroundSlotDefinition slot) => new()
    {
        Name = slot.Name,
        StartBeat = 0,
        LengthBeats = slot.LengthBeats,
        SwingPercent = NoteTiming.StraightSwingPercent + (Math.Clamp(slot.Swing, 0.0, 0.5) * 50.0),
        SoloNoteNumbers = [.. slot.SoloNoteNumbers],
        Notes = [.. slot.Notes.Select(note => note.Clone())],
        DrumLanes = slot.DrumLanes is null ? null : [.. slot.DrumLanes.Select(lane => lane.Clone())],
        DrumRows = slot.DrumRows,
    };

    // Solo aus dem Drum-Editor: wirkt sofort im Spielplatz, ohne Rückgängig-Schritt.
    private void takeSolo(PlaygroundSlotViewModel slot, HashSet<int> solo)
    {
        slot.Definition.SoloNoteNumbers = [.. solo];
        _owner.SlotContentChanged(slot);
    }

    // Eine Bearbeitung in der Piano-Roll ist fertig: Noten in den Platz. Die Länge des Loops ändert nur „Länge“ –
    // Noten hinter dem Ende fallen weg, überstehende werden am Ende gekürzt.
    private void takeFromPianoRoll(PlaygroundSlotViewModel slot, MidiClipDefinition clip)
    {
        if (!ReferenceEquals(slot, Slot))
        {
            return;
        }

        remember();
        PlaygroundSlotDefinition definition = slot.Definition;
        double lengthBeats = definition.LengthBeats;
        bool isTrimmed = false;
        List<NoteDefinition> notes = new(clip.Notes.Count);
        foreach (NoteDefinition note in clip.Notes)
        {
            if (note.StartBeat >= lengthBeats - 1e-9)
            {
                isTrimmed = true;
                continue;
            }

            NoteDefinition copy = note.Clone();
            if (copy.StartBeat + copy.LengthBeats > lengthBeats + 1e-9)
            {
                copy.LengthBeats = lengthBeats - copy.StartBeat;
                isTrimmed = true;
            }

            notes.Add(copy);
        }

        definition.Notes = notes;
        definition.DrumLanes = clip.DrumLanes is null ? null : [.. clip.DrumLanes.Select(lane => lane.Clone())];
        definition.DrumRows = clip.DrumRows;
        definition.Swing = Math.Clamp((clip.SwingPercent - NoteTiming.StraightSwingPercent) / 50.0, 0.0, 0.5);
        commit(reloadPianoRoll: isTrimmed || Math.Abs(clip.LengthBeats - lengthBeats) > 1e-9);
    }

    private static int barsFor(int value) => value switch { <= 1 => 1, 2 => 2, <= 4 => 4, _ => 8 };

    /// <summary>
    /// Variation: gleicher Groove, neue Perlen. Schlagzeug: einzelne Schläge wandern oder kommen dazu; Melodie: einige
    /// Töne gehen eine Stufe der Tonleiter hoch oder runter.
    /// </summary>
    public void Randomize()
    {
        if (Slot is not { } slot || slot.Definition.Notes.Count == 0)
        {
            return;
        }

        remember();
        List<NoteDefinition> notes = slot.Definition.Notes;
        double lastStart = slot.Definition.LengthBeats - StepBeats;
        foreach (NoteDefinition note in notes.ToList())
        {
            double roll = _random.NextDouble();
            if (Body?.IsDrumKit == true)
            {
                if (roll < 0.15)
                {
                    note.StartBeat = Math.Clamp(note.StartBeat + (_random.Next(2) == 0 ? -StepBeats : StepBeats), 0.0, lastStart);
                }
                else if (roll < 0.25 && notes.Count < 256)
                {
                    notes.Add(new NoteDefinition { StartBeat = Math.Min(lastStart, note.StartBeat + (2 * StepBeats)), LengthBeats = note.LengthBeats, NoteNumber = note.NoteNumber, Velocity = Math.Max(0.3, note.Velocity * 0.6) });
                }
            }
            else if (roll < 0.3)
            {
                note.NoteNumber = scaleNeighbour(note.NoteNumber, _random.Next(2) == 0 ? -1 : 1);
            }
        }

        commit();
    }

    // Nächster Ton der Tonart nach oben oder unten.
    private int scaleNeighbour(int noteNumber, int direction)
    {
        int candidate = noteNumber;
        for (int step = 0; step < 3; step++)
        {
            candidate = Math.Clamp(candidate + direction, 0, 127);
            if (PlaygroundMusic.IsInScale(candidate, _owner.KeyRoot, _owner.KeyIsMinor))
            {
                return candidate;
            }
        }

        return noteNumber;
    }

    /// <summary>Dehnt (2 = halbe Zeit) oder staucht (0,5 = doppelte Zeit) den Loop; die Länge folgt.</summary>
    public void Stretch(double factor)
    {
        if (Slot is not { } slot || slot.Definition.Notes.Count == 0)
        {
            return;
        }

        remember();
        int bars = Math.Clamp((int)Math.Round(slot.Definition.Bars * factor), 1, 8);
        foreach (NoteDefinition note in slot.Definition.Notes)
        {
            note.StartBeat *= factor;
            note.LengthBeats = Math.Max(StepBeats / 2, note.LengthBeats * factor);
        }

        slot.Definition.Bars = bars;
        slot.Definition.Notes.RemoveAll(note => note.StartBeat >= bars * 4.0);
        commit();
    }

    /// <summary>Verschiebt alle Noten um Sechzehntel (rundherum).</summary>
    public void Shift(int steps)
    {
        if (Slot is not { } slot || slot.Definition.Notes.Count == 0)
        {
            return;
        }

        remember();
        double length = slot.Definition.LengthBeats;
        foreach (NoteDefinition note in slot.Definition.Notes)
        {
            note.StartBeat = (((note.StartBeat + (steps * StepBeats)) % length) + length) % length;
        }

        commit();
    }

    /// <summary>Löscht alle Noten des Platzes.</summary>
    public void Clear()
    {
        if (Slot is not { } slot || slot.Definition.Notes.Count == 0)
        {
            return;
        }

        remember();
        slot.Definition.Notes.Clear();
        commit();
    }

    /// <summary>Strg+Z im Reiter Sequenz.</summary>
    public void Undo()
    {
        if (Slot is not { } slot || _undo.Count == 0)
        {
            return;
        }

        (List<NoteDefinition> notes, List<DrumLanePattern>? drumLanes, DrumRowSettings[]? drumRows, int bars) = _undo.Pop();
        slot.Definition.Notes = notes;
        slot.Definition.DrumLanes = drumLanes;
        slot.Definition.DrumRows = drumRows;
        slot.Definition.Bars = bars;
        commit(fromUndo: true);
    }

    private void remember()
    {
        if (Slot is not { } slot)
        {
            return;
        }

        _undo.Push(([.. slot.Definition.Notes.Select(note => note.Clone())],
            slot.Definition.DrumLanes is null ? null : [.. slot.Definition.DrumLanes.Select(lane => lane.Clone())], slot.Definition.DrumRows, slot.Definition.Bars));
        if (_undo.Count > MaximumUndoSteps)
        {
            List<(List<NoteDefinition>, List<DrumLanePattern>?, DrumRowSettings[]?, int)> kept = [.. _undo.Take(MaximumUndoSteps)];
            _undo.Clear();
            for (int index = kept.Count - 1; index >= 0; index--)
            {
                _undo.Push(kept[index]);
            }
        }
    }

    // Änderung übernehmen: Herkunft und Name eines neuen Platzes, Engine, Anzeige.
    private void commit(bool fromUndo = false, bool reloadPianoRoll = true)
    {
        if (Slot is not { } slot)
        {
            return;
        }

        PlaygroundSlotDefinition definition = slot.Definition;
        if (definition.Notes.Count > 0 && definition.Source == PlaygroundSlotSource.None)
        {
            definition.Source = PlaygroundSlotSource.Drawn;
            definition.Name = string.IsNullOrEmpty(definition.Name) ? string.Format(_localization.CurrentCulture, _localization["Play_DrawnName"], slot.Index + 1) : definition.Name;
        }

        if (definition.Notes.Count == 0 && !definition.IsAudio && !fromUndo)
        {
            definition.IsActive = false;
        }

        _owner.SlotContentChanged(slot);
        if (definition.IsAudio)
        {
            Audio.Open(slot);
        }

        if (reloadPianoRoll)
        {
            PianoRoll.ReloadExternal(clipOf(definition));
        }

        raiseSlotProperties();
    }

    private void refreshTitle()
        => Title = Body is { } body && Slot is { } slot
            ? string.Format(_localization.CurrentCulture, _localization["Play_SequenceTitle"], body.Name, slot.Index + 1, slot.Name)
            : string.Empty;

    private void raiseSlotProperties()
    {
        refreshTitle();
        OnPropertyChanged(nameof(Bars));
        OnPropertyChanged(nameof(StepCount));
        OnPropertyChanged(nameof(Swing));
        OnPropertyChanged(nameof(SwingPercent));
        OnPropertyChanged(nameof(FollowsChords));
        OnPropertyChanged(nameof(IsDrumBody));
        OnPropertyChanged(nameof(IsAudioBody));
        OnPropertyChanged(nameof(ShowsNoteTools));
        OnPropertyChanged(nameof(ShowsMelodyOptions));
        OnPropertyChanged(nameof(PianoRoll));
    }
}

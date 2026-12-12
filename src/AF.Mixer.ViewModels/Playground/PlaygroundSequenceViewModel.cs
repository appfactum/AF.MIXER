using System.Collections.ObjectModel;
using System.Globalization;
using AF.Mixer.Model;
using AF.Mixer.ViewModels.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AF.Mixer.ViewModels.Playground;

/// <summary>Eine Zeile des Sequenz-Editors (Ton der Tonart oder Schlagzeugklang), von oben nach unten.</summary>
/// <param name="Index">Zeile von oben.</param>
/// <param name="NoteNumber">MIDI-Note.</param>
/// <param name="Name">Name („A“, „Snare“).</param>
/// <param name="IsRoot">Grundton der Tonart.</param>
/// <param name="IsChordTone">Gehört zum Grundakkord (hell hinterlegt).</param>
/// <param name="IsInScale">Ton der Tonleiter (sonst ein Fremdton aus einer Schleife).</param>
public sealed record PlaygroundSequenceRow(int Index, int NoteNumber, string Name, bool IsRoot, bool IsChordTone, bool IsInScale);

/// <summary>Eine Note im Raster des Sequenz-Editors.</summary>
public sealed class PlaygroundSequenceNoteViewModel : ObservableObject
{
    internal PlaygroundSequenceNoteViewModel(NoteDefinition note, int row, int step, int lengthSteps)
    {
        Note = note;
        Row = row;
        Step = step;
        LengthSteps = lengthSteps;
    }

    /// <summary>Note im Projekt.</summary>
    public NoteDefinition Note { get; }

    /// <summary>Zeile von oben.</summary>
    public int Row { get; }

    /// <summary>Schritt (Sechzehntel) ab Schleifenanfang.</summary>
    public int Step { get; }

    /// <summary>Länge in Schritten.</summary>
    public int LengthSteps { get; }

    /// <summary>Anschlag 0 … 1.</summary>
    public double Velocity => Note.Velocity;

    /// <summary>Wahrscheinlichkeit 0 … 1.</summary>
    public double Probability => Note.Probability;

    /// <summary>Gleitet zur nächsten Note.</summary>
    public bool Glides => Note.Glides;

    /// <summary>Wahrscheinlichkeit als Text („50 %“), leer bei 100 %.</summary>
    public string ProbabilityText => Note.Probability >= 0.999 ? string.Empty : Math.Round(Note.Probability * 100.0).ToString(CultureInfo.CurrentCulture) + " %";
}

/// <summary>
/// Sequenz-Editor (Reiter Sequenz): eine Schleife als Raster – Zeilen nur in der Tonart (Schlagzeug: Klänge), Spalten
/// in Sechzehnteln. Darunter Anschlag, Wahrscheinlichkeit und Gleiten. Jede Änderung klingt ab dem nächsten Durchlauf.
/// </summary>
public sealed class PlaygroundSequenceViewModel : ObservableObject
{
    /// <summary>Schritte je Takt.</summary>
    public const int StepsPerBar = 16;

    private const double StepBeats = 0.25;
    private const int MaximumUndoSteps = 64;
    private static readonly double[] ProbabilitySteps = [1.0, 0.75, 0.5, 0.25];

    private readonly PlaygroundViewModel _owner;
    private readonly ILocalizationService _localization;
    private readonly Stack<(List<NoteDefinition> Notes, int Bars)> _undo = new();
    private readonly Random _random = new(1234);

    internal PlaygroundSequenceViewModel(PlaygroundViewModel owner, ILocalizationService localization)
    {
        _owner = owner;
        _localization = localization;
        ToggleCommand = new RelayCommand<(int Row, int Step)>(cell => Toggle(cell.Row, cell.Step));
        RandomizeCommand = new RelayCommand(Randomize);
        HalfTimeCommand = new RelayCommand(() => Stretch(2.0));
        DoubleTimeCommand = new RelayCommand(() => Stretch(0.5));
        ShiftLeftCommand = new RelayCommand(() => Shift(-1));
        ShiftRightCommand = new RelayCommand(() => Shift(1));
        UndoCommand = new RelayCommand(Undo);
        ClearCommand = new RelayCommand(Clear);
        SetBarsCommand = new RelayCommand<int>(bars => Bars = bars);
    }

    /// <summary>Klangkörper.</summary>
    public PlaygroundBodyViewModel? Body { get; private set => SetProperty(ref field, value); }

    /// <summary>Bearbeiteter Platz.</summary>
    public PlaygroundSlotViewModel? Slot { get; private set => SetProperty(ref field, value); }

    /// <summary>True, wenn ein Platz offen ist.</summary>
    public bool HasSlot => Slot is not null;

    /// <summary>Kopfzeile („Bass · Platz 3 · Groove B“).</summary>
    public string Title { get; private set => SetProperty(ref field, value); } = string.Empty;

    /// <summary>Zeilen von oben nach unten.</summary>
    public ObservableCollection<PlaygroundSequenceRow> Rows { get; } = [];

    /// <summary>Noten im Raster.</summary>
    public ObservableCollection<PlaygroundSequenceNoteViewModel> Notes { get; } = [];

    /// <summary>Schritte insgesamt (Takte × 16).</summary>
    public int StepCount => Bars * StepsPerBar;

    /// <summary>Länge der Schleife in Takten (1, 2, 4 oder 8).</summary>
    public int Bars
    {
        get => Slot?.Definition.Bars ?? 1;
        set
        {
            int clamped = value switch { <= 1 => 1, 2 or 3 => 2, >= 4 and < 8 => 4, _ => 8 };
            if (Slot is { } slot && slot.Definition.Bars != clamped)
            {
                remember();
                slot.Definition.Bars = clamped;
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
                commit();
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
                commit();
            }
        }
    }

    /// <summary>Zeile des Tastatur-Cursors.</summary>
    public int CursorRow { get; private set => SetProperty(ref field, value); }

    /// <summary>Schritt des Tastatur-Cursors.</summary>
    public int CursorStep { get; private set => SetProperty(ref field, value); }

    /// <summary>Zählt bei jeder Änderung hoch (Raster neu zeichnen).</summary>
    public int Revision { get; private set => SetProperty(ref field, value); }

    /// <summary>Note setzen oder löschen.</summary>
    public IRelayCommand<(int Row, int Step)> ToggleCommand { get; }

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

    /// <summary>Öffnet einen Platz (null = nichts).</summary>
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
        OnPropertyChanged(nameof(HasSlot));
        RebuildRows();
        Reload();
        CursorRow = Math.Clamp(CursorRow, 0, Math.Max(0, Rows.Count - 1));
        CursorStep = Math.Clamp(CursorStep, 0, StepCount - 1);
    }

    /// <summary>Liest den Platz neu (nach Änderung von außen, z. B. Bibliothek).</summary>
    public void Reload()
    {
        if (Rows.Count == 0)
        {
            RebuildRows();
        }

        Notes.Clear();
        if (Slot is { } slot)
        {
            foreach (NoteDefinition note in slot.Definition.Notes.OrderBy(note => note.StartBeat))
            {
                int row = rowOf(note.NoteNumber);
                if (row < 0)
                {
                    RebuildRows();
                    row = rowOf(note.NoteNumber);
                }

                int step = (int)Math.Round(note.StartBeat / StepBeats);
                int length = Math.Max(1, (int)Math.Round(note.LengthBeats / StepBeats));
                Notes.Add(new PlaygroundSequenceNoteViewModel(note, row, step, length));
            }

            Title = Body is null ? string.Empty : string.Format(_localization.CurrentCulture, _localization["Play_SequenceTitle"], Body.Name, slot.Index + 1, slot.Name);
        }
        else
        {
            Title = string.Empty;
        }

        OnPropertyChanged(nameof(Bars));
        OnPropertyChanged(nameof(StepCount));
        OnPropertyChanged(nameof(Swing));
        OnPropertyChanged(nameof(SwingPercent));
        OnPropertyChanged(nameof(FollowsChords));
        Revision++;
    }

    /// <summary>Zeilen neu bilden (Tonart, Körper oder Noten außerhalb der Zeilen).</summary>
    public void RebuildRows()
    {
        Rows.Clear();
        if (Body is not { } body)
        {
            return;
        }

        CultureInfo culture = _localization.CurrentCulture;
        if (body.IsDrumKit)
        {
            List<PlaygroundPitch> drums = [.. PlaygroundMusic.DrumPitches(culture)];
            foreach (int extra in Slot?.Definition.Notes.Select(note => note.NoteNumber).Distinct().Where(note => drums.All(drum => drum.NoteNumber != note)) ?? [])
            {
                drums.Add(new PlaygroundPitch(extra, extra.ToString(culture), false));
            }

            for (int drumIndex = 0; drumIndex < drums.Count; drumIndex++)
            {
                Rows.Add(new PlaygroundSequenceRow(drumIndex, drums[drumIndex].NoteNumber, drums[drumIndex].Name, drumIndex == 0, false, true));
            }

            return;
        }

        int root = _owner.KeyRoot;
        bool isMinor = _owner.KeyIsMinor;
        int baseNote = PlaygroundMusic.SurfaceBaseNote(body.Kind, root, body.IsBass);
        int low = baseNote;
        int high = baseNote + 12;
        foreach (NoteDefinition note in Slot?.Definition.Notes ?? [])
        {
            low = Math.Min(low, note.NoteNumber);
            high = Math.Max(high, note.NoteNumber);
        }

        HashSet<int> present = [.. Slot?.Definition.Notes.Select(note => note.NoteNumber) ?? []];
        IReadOnlyList<int> chord = PlaygroundMusic.ChordPitchClasses(root, isMinor, 0);
        int index = 0;
        for (int note = high; note >= low; note--)
        {
            bool inScale = PlaygroundMusic.IsInScale(note, root, isMinor);
            if (!inScale && !present.Contains(note))
            {
                continue;
            }

            // Wie im Entwurf: Notenname ohne Oktave, der unterste Grundton heißt „A Grundton“.
            string name = PlaygroundMusic.NoteName(note, culture);
            if (note % 12 == root && note - low < 12)
            {
                name += " " + _localization["Play_SeqRoot"];
            }

            Rows.Add(new PlaygroundSequenceRow(index++, note, name, note % 12 == root, chord.Contains(note % 12), inScale));
        }
    }

    private int rowOf(int noteNumber)
    {
        foreach (PlaygroundSequenceRow row in Rows)
        {
            if (row.NoteNumber == noteNumber)
            {
                return row.Index;
            }
        }

        return -1;
    }

    private NoteDefinition? noteAt(int row, int step)
    {
        if (Slot is not { } slot || (uint)row >= (uint)Rows.Count)
        {
            return null;
        }

        int noteNumber = Rows[row].NoteNumber;
        return slot.Definition.Notes.FirstOrDefault(note => note.NoteNumber == noteNumber && step >= (int)Math.Round(note.StartBeat / StepBeats) && step < (int)Math.Round(note.StartBeat / StepBeats) + Math.Max(1, (int)Math.Round(note.LengthBeats / StepBeats)));
    }

    /// <summary>Setzt eine Note (ein Sechzehntel) oder löscht die Note an dieser Stelle.</summary>
    public void Toggle(int row, int step)
    {
        if (Slot is not { } slot || (uint)row >= (uint)Rows.Count || (uint)step >= (uint)StepCount)
        {
            return;
        }

        remember();
        if (noteAt(row, step) is { } existing)
        {
            slot.Definition.Notes.Remove(existing);
        }
        else
        {
            slot.Definition.Notes.Add(new NoteDefinition { StartBeat = step * StepBeats, LengthBeats = StepBeats, NoteNumber = Rows[row].NoteNumber, Velocity = 0.8 });
        }

        CursorRow = row;
        CursorStep = step;
        commit();
    }

    /// <summary>Verschiebt eine Note auf Zeile und Schritt (Ziehen nach oben/unten = Tonhöhe).</summary>
    public void Move(PlaygroundSequenceNoteViewModel note, int row, int step)
    {
        ArgumentNullException.ThrowIfNull(note);
        if ((uint)row >= (uint)Rows.Count)
        {
            return;
        }

        remember();
        note.Note.NoteNumber = Rows[row].NoteNumber;
        note.Note.StartBeat = Math.Clamp(step, 0, StepCount - 1) * StepBeats;
        commit();
    }

    /// <summary>Setzt die Länge einer Note in Schritten (Ziehen nach rechts).</summary>
    public void SetLength(PlaygroundSequenceNoteViewModel note, int lengthSteps)
    {
        ArgumentNullException.ThrowIfNull(note);
        remember();
        note.Note.LengthBeats = Math.Clamp(lengthSteps, 1, StepCount) * StepBeats;
        commit();
    }

    /// <summary>Setzt den Anschlag (Bahn Anschlag).</summary>
    public void SetVelocity(PlaygroundSequenceNoteViewModel note, double velocity)
    {
        ArgumentNullException.ThrowIfNull(note);
        note.Note.Velocity = Math.Clamp(velocity, 0.05, 1.0);
        commit();
    }

    /// <summary>Schaltet die Wahrscheinlichkeit weiter (100, 75, 50, 25 %).</summary>
    public void CycleProbability(PlaygroundSequenceNoteViewModel note)
    {
        ArgumentNullException.ThrowIfNull(note);
        remember();
        int current = Array.FindIndex(ProbabilitySteps, value => Math.Abs(value - note.Note.Probability) < 0.01);
        note.Note.Probability = ProbabilitySteps[(current + 1) % ProbabilitySteps.Length];
        commit();
    }

    /// <summary>Gleiten zur nächsten Note an oder aus.</summary>
    public void ToggleGlide(PlaygroundSequenceNoteViewModel note)
    {
        ArgumentNullException.ThrowIfNull(note);
        remember();
        note.Note.Glides = !note.Note.Glides;
        commit();
    }

    /// <summary>Bewegt den Tastatur-Cursor.</summary>
    public void MoveCursor(int rowDelta, int stepDelta)
    {
        if (Rows.Count == 0)
        {
            return;
        }

        CursorRow = Math.Clamp(CursorRow + rowDelta, 0, Rows.Count - 1);
        CursorStep = ((CursorStep + stepDelta) % StepCount + StepCount) % StepCount;
    }

    /// <summary>Enter: Note am Cursor setzen oder löschen.</summary>
    public void ToggleAtCursor() => Toggle(CursorRow, CursorStep);

    /// <summary>Entf: Note am Cursor löschen (leere Zelle: nichts).</summary>
    public void DeleteAtCursor()
    {
        if (noteAt(CursorRow, CursorStep) is not null)
        {
            Toggle(CursorRow, CursorStep);
        }
    }

    /// <summary>Umschalt+Pfeil: Länge der Note am Cursor ändern.</summary>
    public void ChangeLengthAtCursor(int delta)
    {
        if (noteAt(CursorRow, CursorStep) is { } note)
        {
            remember();
            note.LengthBeats = Math.Clamp(Math.Round(note.LengthBeats / StepBeats) + delta, 1, StepCount) * StepBeats;
            commit();
        }
    }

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
        foreach (NoteDefinition note in notes.ToList())
        {
            double roll = _random.NextDouble();
            if (Body?.IsDrumKit == true)
            {
                if (roll < 0.15)
                {
                    note.StartBeat = Math.Clamp(note.StartBeat + (_random.Next(2) == 0 ? -StepBeats : StepBeats), 0.0, (StepCount - 1) * StepBeats);
                }
                else if (roll < 0.25 && notes.Count < 256)
                {
                    notes.Add(new NoteDefinition { StartBeat = Math.Min((StepCount - 1) * StepBeats, note.StartBeat + (2 * StepBeats)), LengthBeats = note.LengthBeats, NoteNumber = note.NoteNumber, Velocity = Math.Max(0.3, note.Velocity * 0.6) });
                }
            }
            else if (roll < 0.3)
            {
                int row = rowOf(note.NoteNumber) + (_random.Next(2) == 0 ? -1 : 1);
                if ((uint)row < (uint)Rows.Count && Rows[row].IsInScale)
                {
                    note.NoteNumber = Rows[row].NoteNumber;
                }
            }
        }

        commit();
    }

    /// <summary>Dehnt (2 = halbe Zeit) oder staucht (0,5 = doppelte Zeit) die Schleife; die Länge folgt.</summary>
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

    /// <summary>Verschiebt alle Noten um Schritte (rundherum).</summary>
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

    /// <summary>Strg+Z im Editor.</summary>
    public void Undo()
    {
        if (Slot is not { } slot || _undo.Count == 0)
        {
            return;
        }

        (List<NoteDefinition> notes, int bars) = _undo.Pop();
        slot.Definition.Notes = notes;
        slot.Definition.Bars = bars;
        commit(fromUndo: true);
    }

    private void remember()
    {
        if (Slot is not { } slot)
        {
            return;
        }

        _undo.Push(([.. slot.Definition.Notes.Select(note => note.Clone())], slot.Definition.Bars));
        if (_undo.Count > MaximumUndoSteps)
        {
            List<(List<NoteDefinition>, int)> kept = [.. _undo.Take(MaximumUndoSteps)];
            _undo.Clear();
            for (int index = kept.Count - 1; index >= 0; index--)
            {
                _undo.Push(kept[index]);
            }
        }
    }

    // Änderung übernehmen: Herkunft und Name eines neuen Platzes, Engine, Anzeige.
    private void commit(bool fromUndo = false)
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

        if (definition.Notes.Count == 0 && !fromUndo)
        {
            definition.IsActive = false;
        }

        _owner.SlotContentChanged(slot);
        Reload();
    }
}

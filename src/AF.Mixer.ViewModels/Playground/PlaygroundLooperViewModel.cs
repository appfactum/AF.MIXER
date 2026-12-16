using System.Collections.ObjectModel;
using AF.Mixer.Engine.Playground;
using AF.Mixer.Model;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AF.Mixer.ViewModels.Playground;

/// <summary>Eine Note in der Kachel eines Takts: Lage und Länge im Takt (0 … 1), Höhe (0 unten … 1 oben).</summary>
/// <param name="Start">Beginn im Takt, 0 … 1.</param>
/// <param name="Length">Länge im Takt (kann über den Takt hinausreichen; die Ansicht schneidet ab).</param>
/// <param name="Height">Tonhöhe als Anteil der Spielfläche, 0 unten … 1 oben.</param>
/// <param name="IsFresh">True, wenn die Note vor weniger als einer Loop-Länge gespielt wurde (hell dargestellt).</param>
public readonly record struct PlaygroundLoopNoteMark(double Start, double Length, double Height, bool IsFresh);

/// <summary>Ein Takt der Loop-Aufnahme im Play-Bereich (eine Kachel).</summary>
public sealed class PlaygroundLoopBarViewModel : ObservableObject
{
    /// <summary>Erzeugt die Kachel.</summary>
    /// <param name="index">Takt im Loop ab 0.</param>
    public PlaygroundLoopBarViewModel(int index) => Index = index;

    /// <summary>Takt im Loop ab 0.</summary>
    public int Index { get; }

    /// <summary>Nummer für die Anzeige (ab 1).</summary>
    public int Number => Index + 1;

    /// <summary>True, solange der Abspielkopf in diesem Takt steht.</summary>
    public bool IsCurrent { get; internal set => SetProperty(ref field, value); }

    /// <summary>Stelle des Abspielkopfs im Takt (0 … 1); nur gültig, wenn <see cref="IsCurrent"/>.</summary>
    public double Playhead { get; internal set => SetProperty(ref field, value); }

    /// <summary>True, wenn der Takt vor dem Überschreiben geschützt ist.</summary>
    public bool IsLocked { get; internal set => SetProperty(ref field, value); }

    /// <summary>Noten, die in diesem Takt beginnen.</summary>
    public IReadOnlyList<PlaygroundLoopNoteMark> Notes { get; internal set => SetProperty(ref field, value); } = [];

    /// <summary>Wellenform des Takts (Audio-Aufnahme): Min/Max-Paare −1 … 1; leer = keine.</summary>
    public IReadOnlyList<float> Peaks { get; internal set => SetProperty(ref field, value); } = [];

    /// <summary>True, wenn die Wellenform vor weniger als einer Loop-Länge aufgenommen wurde (hell).</summary>
    public bool IsFreshAudio { get; internal set => SetProperty(ref field, value); }

    /// <summary>True, solange dieser Takt gerade mitgeschnitten wird und schon Signal hatte (wird ersetzt).</summary>
    public bool IsRecordingPlayed { get; internal set => SetProperty(ref field, value); }

    /// <summary>True, wenn der Takt Noten oder Audio enthält (dann lässt er sich leeren).</summary>
    public bool HasNotes => Notes.Count > 0 || Peaks.Count > 0;

    /// <summary>True, solange dieser Takt gerade vom Mikrofon aufgenommen wird (Record an, Abspielkopf darin).</summary>
    public bool IsRecordingNow { get; internal set => SetProperty(ref field, value); }

    /// <summary>Live-Wellenform des laufenden Durchlaufs (Min/Max-Paare); gültig sind die ersten <see cref="LiveCount"/> Spalten.</summary>
    public float[] LivePeaks { get; } = new float[AF.Mixer.Engine.Playground.PlaygroundAudioCapture.LivePeakCount * 2];

    /// <summary>Wie viele Spalten der Live-Wellenform schon aufgenommen sind (0: keine).</summary>
    public int LiveCount { get; internal set => SetProperty(ref field, value); }

    /// <summary>True, wenn der Takt leer ist und nicht gerade aufgenommen wird (gestrichelte Fläche).</summary>
    public bool IsEmpty => !HasNotes && !IsRecordingNow;

    internal void RaiseHasNotes()
    {
        OnPropertyChanged(nameof(HasNotes));
        OnPropertyChanged(nameof(IsEmpty));
    }

    /// <summary>Meldet, dass sich die Live-Wellenform geändert hat (gleiche Spaltenzahl, neue Werte).</summary>
    internal void RaiseLivePeaks() => OnPropertyChanged(nameof(LivePeaks));
}

/// <summary>Ein Platz in der Zielauswahl der Loop-Aufnahme.</summary>
public sealed class PlaygroundLoopTargetViewModel : ObservableObject
{
    /// <summary>Erzeugt den Eintrag.</summary>
    /// <param name="index">Platz ab 0.</param>
    public PlaygroundLoopTargetViewModel(int index) => Index = index;

    /// <summary>Platz ab 0.</summary>
    public int Index { get; }

    /// <summary>Nummer für die Anzeige (ab 1).</summary>
    public int Number => Index + 1;

    /// <summary>True, wenn der Platz schon einen Loop hat (nicht wählbar).</summary>
    public bool IsFilled { get; internal set => SetProperty(ref field, value); }

    /// <summary>True für den Platz, in den „Speichern“ schreibt.</summary>
    public bool IsTarget { get; internal set => SetProperty(ref field, value); }
}

/// <summary>
/// Loop-Aufnahme im Play-Bereich: Was auf dem gewählten Klangkörper gespielt wird, landet in einem Endlos-Loop über
/// 1, 2, 4 oder 8 Takte. Läuft ein Takt durch, ohne dass gespielt wird, behält er seine Noten. Wird in einem Durchlauf
/// des Takts gespielt, fliegen alle Noten aus dem Takt, die nicht in diesem Durchlauf gespielt wurden – so lässt sich
/// jeder Takt immer wieder neu aufbauen. Geschützte Takte bleiben unberührt. „Speichern“ schreibt den Loop in den
/// Ziel-Platz. Jeder Klangkörper hat seine eigene Aufnahme.
/// </summary>
public sealed class PlaygroundLooperViewModel : ObservableObject, IPlaygroundLooper
{
    private const double MinimumNoteBeats = 0.0625;
    private const double OverlapEpsilon = 1e-6;

    private readonly Lock _lock = new();
    private readonly Dictionary<Guid, Take> _takes = [];
    private Take? _take;
    private PlaygroundBodyViewModel? _body;
    private PlaygroundBodyRuntime? _patternRuntime;
    private readonly List<TakeNote> _heldScratch = [];
    private bool _isRecording;
    private bool _isPatternDirty;
    private bool _isDirty;
    private double _lastBeat;
    private double _previousRefreshBeat;
    private int _preferredBarCount = 2;
    private Func<int, double> _heightOf = _ => 0.5;

    /// <summary>Erzeugt die Loop-Aufnahme.</summary>
    public PlaygroundLooperViewModel()
    {
        for (int slotIndex = 0; slotIndex < PlaygroundDefinition.SlotCount; slotIndex++)
        {
            Targets.Add(new PlaygroundLoopTargetViewModel(slotIndex));
        }

        ToggleBarLockCommand = new RelayCommand<PlaygroundLoopBarViewModel>(ToggleBarLock);
        ClearBarCommand = new RelayCommand<PlaygroundLoopBarViewModel>(ClearBar);
        ClearCommand = new RelayCommand(Clear, () => HasNotes);
        SaveCommand = new RelayCommand(RequestSave, () => CanSave);
        SelectTargetCommand = new RelayCommand<PlaygroundLoopTargetViewModel>(target => SelectTarget(target?.Index ?? -1));
        rebuildBars();
    }

    /// <summary>Wird ausgelöst, wenn „Speichern“ gedrückt wurde (der Spielplatz schreibt den Platz).</summary>
    internal event EventHandler? SaveRequested;

    /// <summary>Kacheln, ein Takt je Kachel.</summary>
    public ObservableCollection<PlaygroundLoopBarViewModel> Bars { get; } = [];

    /// <summary>Die acht Plätze des Klangkörpers als Zielauswahl.</summary>
    public ObservableCollection<PlaygroundLoopTargetViewModel> Targets { get; } = [];

    /// <summary>Länge des Loops in Takten (1, 2, 4 oder 8).</summary>
    public int BarCount
    {
        get => _take?.BarCount ?? _preferredBarCount;
        set
        {
            int bars = value switch { <= 1 => 1, <= 2 => 2, <= 4 => 4, _ => 8 };
            _preferredBarCount = bars;
            lock (_lock)
            {
                if (_take is { } take && take.BarCount != bars)
                {
                    take.BarCount = bars;
                    double length = bars * PlaygroundEngine.BeatsPerBar;
                    take.Notes.RemoveAll(note => note.Start >= length);
                    foreach (TakeNote note in take.Notes)
                    {
                        note.Length = Math.Min(note.Length, length - note.Start);
                    }

                    markChanged();
                }
            }

            OnPropertyChanged();
            OnPropertyChanged(nameof(LengthBeats));
            rebuildBars();
            pushPattern(force: false);
            refreshVisuals(_lastBeat);
        }
    }

    /// <summary>Platz, in den „Speichern“ schreibt (−1: kein freier Platz).</summary>
    public int TargetIndex { get; private set => SetProperty(ref field, value); } = -1;

    /// <summary>Nummer des Ziel-Platzes (ab 1; 0 ohne freien Platz).</summary>
    public int TargetNumber => TargetIndex + 1;

    /// <summary>True, wenn der Loop Noten hat.</summary>
    public bool HasNotes { get; private set => SetProperty(ref field, value); }

    /// <summary>True, wenn gespeichert werden kann (Noten und ein freier Platz).</summary>
    public bool CanSave => HasNotes && TargetIndex >= 0;

    /// <summary>True, solange gespielte Noten aufgenommen werden (Play-Bereich sichtbar).</summary>
    public bool IsRecording => _isRecording;

    /// <summary>Schützt einen Takt vor dem Überschreiben oder gibt ihn frei.</summary>
    public IRelayCommand<PlaygroundLoopBarViewModel> ToggleBarLockCommand { get; }

    /// <summary>Leert einen Takt.</summary>
    public IRelayCommand<PlaygroundLoopBarViewModel> ClearBarCommand { get; }

    /// <summary>Leert den ganzen Loop.</summary>
    public IRelayCommand ClearCommand { get; }

    /// <summary>„Speichern“: schreibt den Loop in den Ziel-Platz.</summary>
    public IRelayCommand SaveCommand { get; }

    /// <summary>Wählt einen freien Platz als Ziel.</summary>
    public IRelayCommand<PlaygroundLoopTargetViewModel> SelectTargetCommand { get; }

    /// <summary>Länge des Loops in Schlägen.</summary>
    public double LengthBeats => BarCount * PlaygroundEngine.BeatsPerBar;

    /// <summary>Wählt einen freien Platz als Ziel (belegte werden ignoriert).</summary>
    public void SelectTarget(int slotIndex)
    {
        if (_body is null || (uint)slotIndex >= (uint)_body.Slots.Count || _body.Slots[slotIndex].HasLoop)
        {
            return;
        }

        if (_take is { } take)
        {
            take.TargetIndex = slotIndex;
        }

        refreshTargets();
    }

    /// <summary>Schützt einen Takt vor dem Überschreiben oder gibt ihn wieder frei.</summary>
    public void ToggleBarLock(PlaygroundLoopBarViewModel? bar)
    {
        if (bar is null || _take is not { } take)
        {
            return;
        }

        lock (_lock)
        {
            take.LockedBars[bar.Index] = !take.LockedBars[bar.Index];
        }

        bar.IsLocked = take.LockedBars[bar.Index];
    }

    /// <summary>Entfernt alle Noten, die in diesem Takt beginnen (auch in geschützten Takten).</summary>
    public void ClearBar(PlaygroundLoopBarViewModel? bar)
    {
        if (bar is null || _take is not { } take)
        {
            return;
        }

        double start = bar.Index * PlaygroundEngine.BeatsPerBar;
        lock (_lock)
        {
            take.Notes.RemoveAll(note => !note.IsHeld && note.Start >= start && note.Start < start + PlaygroundEngine.BeatsPerBar);
            markChanged();
        }

        pushPattern(force: false);
        refreshVisuals(_lastBeat);
    }

    /// <summary>Leert den ganzen Loop (Schutz der Takte bleibt).</summary>
    public void Clear()
    {
        if (_take is not { } take)
        {
            return;
        }

        lock (_lock)
        {
            take.Notes.RemoveAll(note => !note.IsHeld);
            markChanged();
        }

        pushPattern(force: false);
        refreshVisuals(_lastBeat);
    }

    /// <summary>Fordert „Speichern“ an (der Spielplatz schreibt den Ziel-Platz und leert danach den Loop).</summary>
    public void RequestSave() => SaveRequested?.Invoke(this, EventArgs.Empty);

    /// <summary>
    /// Wechselt zum Klangkörper (jeder hat seine eigene Aufnahme) und legt fest, ob aufgenommen und abgespielt wird.
    /// </summary>
    /// <param name="body">Gewählter Körper (null: keiner).</param>
    /// <param name="isRecording">True, solange der Play-Bereich sichtbar ist.</param>
    /// <param name="heightOf">Höhe einer Note (MIDI-Nummer) in der Kachel, 0 unten … 1 oben.</param>
    internal void Attach(PlaygroundBodyViewModel? body, bool isRecording, Func<int, double> heightOf)
    {
        _heightOf = heightOf;
        bool bodyChanged = !ReferenceEquals(body, _body);
        lock (_lock)
        {
            _isRecording = isRecording && body is not null;
            if (bodyChanged)
            {
                _body = body;
                if (body is null)
                {
                    _take = null;
                }
                else if (!_takes.TryGetValue(body.Identifier, out _take))
                {
                    _take = new Take { BarCount = _preferredBarCount };
                    _takes[body.Identifier] = _take;
                }

                markChanged();
            }
        }

        if (bodyChanged)
        {
            OnPropertyChanged(nameof(BarCount));
            OnPropertyChanged(nameof(LengthBeats));
            rebuildBars();
        }

        refreshTargets();
        pushPattern(force: true);
        refreshVisuals(_lastBeat);
    }

    /// <summary>Vergisst die Aufnahme eines entfernten Klangkörpers.</summary>
    internal void Forget(Guid bodyIdentifier)
    {
        lock (_lock)
        {
            _takes.Remove(bodyIdentifier);
        }
    }

    /// <summary>Nach einer Änderung an den Plätzen des Körpers: Zielauswahl neu bestimmen.</summary>
    internal void RefreshTargets() => refreshTargets();

    /// <summary>Note an (beliebiger Thread): beginnt eine Note im Loop und ersetzt, was an dieser Stelle lag.</summary>
    internal void NoteOn(double beat, int noteNumber, float velocity)
    {
        lock (_lock)
        {
            if (!_isRecording || _take is not { } take)
            {
                return;
            }

            double length = take.BarCount * PlaygroundEngine.BeatsPerBar;
            double position = wrap(beat, length);
            if (take.LockedBars[(int)(position / PlaygroundEngine.BeatsPerBar)])
            {
                return;
            }

            // Gleiche Taste noch gehalten (verpasstes Note-Off): erst beenden.
            finishHeld(take, beat, noteNumber, length);

            // Erste Note in diesem Durchlauf des Takts: alles, was bisher im Takt lag, fliegt raus.
            int barIndex = (int)(position / PlaygroundEngine.BeatsPerBar);
            long pass = (long)Math.Floor(beat / PlaygroundEngine.BeatsPerBar);
            if (take.BarPasses[barIndex] != pass)
            {
                take.BarPasses[barIndex] = pass;
                double barStart = barIndex * PlaygroundEngine.BeatsPerBar;
                take.Notes.RemoveAll(note => !note.IsHeld && note.Start >= barStart && note.Start < barStart + PlaygroundEngine.BeatsPerBar);
            }
            take.Notes.Add(new TakeNote { Start = position, Length = MinimumNoteBeats, NoteNumber = noteNumber, Velocity = velocity, PlayedAt = beat, IsHeld = true });
            markChanged();
        }
    }

    /// <summary>Note aus (beliebiger Thread): legt die Länge fest und ersetzt, was unter der Note lag.</summary>
    internal void NoteOff(double beat, int noteNumber)
    {
        lock (_lock)
        {
            if (_take is { } take)
            {
                finishHeld(take, beat, noteNumber, take.BarCount * PlaygroundEngine.BeatsPerBar);
            }
        }
    }

    /// <summary>Einmal je Bild: gehaltene Noten wachsen lassen, Engine und Kacheln aktualisieren.</summary>
    internal void Refresh(double beat)
    {
        _lastBeat = beat;
        lock (_lock)
        {
            if (_take is { } take)
            {
                double length = take.BarCount * PlaygroundEngine.BeatsPerBar;
                _heldScratch.Clear();
                _heldScratch.AddRange(take.Notes.Where(note => note.IsHeld));
                foreach (TakeNote note in _heldScratch)
                {
                    double grown = noteLength(beat - note.PlayedAt, note.Start, length);
                    if (grown > note.Length + OverlapEpsilon)
                    {
                        note.Length = grown;
                        _isDirty = true;
                    }
                }
            }
        }

        pushPattern(force: false);
        refreshVisuals(beat);
    }

    /// <summary>
    /// Noten des Loops für einen Platz: leicht ins Sechzehntel-Raster gezogen, gehaltene mit ihrer bisherigen Länge.
    /// </summary>
    internal List<NoteDefinition> TakeNotes()
    {
        const double sixteenth = 0.25;
        lock (_lock)
        {
            if (_take is not { } take)
            {
                return [];
            }

            double length = take.BarCount * PlaygroundEngine.BeatsPerBar;
            List<NoteDefinition> notes = new(take.Notes.Count);
            foreach (TakeNote note in take.Notes.OrderBy(note => note.Start))
            {
                double snapped = Math.Round(note.Start / sixteenth) * sixteenth;
                double start = Math.Clamp(note.Start + ((snapped - note.Start) * 0.5), 0.0, length - MinimumNoteBeats);
                notes.Add(new NoteDefinition
                {
                    StartBeat = start,
                    LengthBeats = Math.Max(MinimumNoteBeats, Math.Min(note.Length, length - start)),
                    NoteNumber = note.NoteNumber,
                    Velocity = note.Velocity,
                });
            }

            return notes;
        }
    }

    /// <summary>Nach dem Speichern: Loop leeren und das nächste freie Ziel wählen.</summary>
    internal void Saved()
    {
        lock (_lock)
        {
            if (_take is { } take)
            {
                take.Notes.Clear();
                take.TargetIndex = -1;
                markChanged();
            }
        }

        refreshTargets();
        pushPattern(force: false);
        refreshVisuals(_lastBeat);
    }

    // Beendet eine gehaltene Note: Länge festlegen und ersetzen, was darunter lag.
    private void finishHeld(Take take, double beat, int noteNumber, double length)
    {
        TakeNote? held = take.Notes.FindLast(note => note.IsHeld && note.NoteNumber == noteNumber);
        if (held is null)
        {
            return;
        }

        held.IsHeld = false;
        held.Length = noteLength(beat - held.PlayedAt, held.Start, length);
        markChanged();
    }

    // Inhalt geändert: Engine-Schleife und Kacheln neu (Aufruf unter der Sperre).
    private void markChanged()
    {
        _isPatternDirty = true;
        _isDirty = true;
    }

    private static double wrap(double beat, double length) => ((beat % length) + length) % length;

    // Länge einer Note: mindestens ein 64stel, höchstens bis zum Ende des Loops (beginnt sie kurz davor, entsprechend kürzer).
    private static double noteLength(double playedBeats, double start, double loopLength)
        => Math.Min(Math.Max(playedBeats, MinimumNoteBeats), Math.Max(loopLength - start, OverlapEpsilon));

    // Engine: die Aufnahme (ohne gehaltene Noten) als Schleife des Körpers, solange aufgenommen wird.
    private void pushPattern(bool force)
    {
        PlaygroundBodyRuntime? runtime = _isRecording ? _body?.Runtime : null;
        if (!ReferenceEquals(runtime, _patternRuntime))
        {
            _patternRuntime?.SetTakePattern(null);
            _patternRuntime = runtime;
            force = true;
        }

        PlaygroundPattern? pattern = null;
        lock (_lock)
        {
            if (!_isPatternDirty && !force)
            {
                return;
            }

            _isPatternDirty = false;
            if (_take is { } take && take.Notes.Exists(note => !note.IsHeld))
            {
                PlaygroundSlotDefinition definition = new()
                {
                    Bars = take.BarCount,
                    Notes = [.. take.Notes.Where(note => !note.IsHeld).Select(note => new NoteDefinition
                    {
                        StartBeat = note.Start,
                        LengthBeats = note.Length,
                        NoteNumber = note.NoteNumber,
                        Velocity = note.Velocity,
                    })],
                };
                pattern = new PlaygroundPattern(definition);
            }
        }

        runtime?.SetTakePattern(pattern);
    }

    // Kacheln (Noten nur nach Änderungen, Abspielkopf jedes Bild) und Knöpfe.
    private void refreshVisuals(double beat)
    {
        double length = LengthBeats;
        double position = wrap(beat, length);
        int currentBar = Math.Clamp((int)(position / PlaygroundEngine.BeatsPerBar), 0, Math.Max(0, Bars.Count - 1));
        bool notesChanged;
        List<PlaygroundLoopNoteMark>[]? marks = null;
        bool[] locks = new bool[Bars.Count];
        int noteCount;
        lock (_lock)
        {
            noteCount = _take?.Notes.Count ?? 0;
            // Frische Noten werden nach einer Runde gedeckt: dafür einmal je Schlag neu einfärben.
            notesChanged = _isDirty || (noteCount > 0 && Math.Floor(beat) != Math.Floor(_previousRefreshBeat));
            _isDirty = false;
            if (_take is { } take)
            {
                for (int barIndex = 0; barIndex < locks.Length; barIndex++)
                {
                    locks[barIndex] = take.LockedBars[barIndex];
                }

                if (notesChanged)
                {
                    marks = new List<PlaygroundLoopNoteMark>[Bars.Count];
                    for (int barIndex = 0; barIndex < marks.Length; barIndex++)
                    {
                        marks[barIndex] = [];
                    }

                    foreach (TakeNote note in take.Notes)
                    {
                        int barIndex = (int)(note.Start / PlaygroundEngine.BeatsPerBar);
                        if ((uint)barIndex < (uint)marks.Length)
                        {
                            marks[barIndex].Add(new PlaygroundLoopNoteMark(
                                (note.Start / PlaygroundEngine.BeatsPerBar) - barIndex,
                                note.Length / PlaygroundEngine.BeatsPerBar,
                                _heightOf(note.NoteNumber),
                                note.IsHeld || note.PlayedAt > beat - length));
                        }
                    }
                }
            }
        }

        for (int barIndex = 0; barIndex < Bars.Count; barIndex++)
        {
            PlaygroundLoopBarViewModel bar = Bars[barIndex];
            bar.IsCurrent = _isRecording && barIndex == currentBar;
            bar.Playhead = (position / PlaygroundEngine.BeatsPerBar) - barIndex;
            bar.IsLocked = locks[barIndex];
            if (marks is not null)
            {
                bar.Notes = marks[barIndex];
                bar.RaiseHasNotes();
            }
        }

        _previousRefreshBeat = beat;
        HasNotes = noteCount > 0;
        OnPropertyChanged(nameof(CanSave));
        ClearCommand.NotifyCanExecuteChanged();
        SaveCommand.NotifyCanExecuteChanged();
    }

    // Kacheln passend zur Länge (Schutz aus der Aufnahme).
    private void rebuildBars()
    {
        int count = BarCount;
        if (Bars.Count == count)
        {
            return;
        }

        Bars.Clear();
        for (int barIndex = 0; barIndex < count; barIndex++)
        {
            Bars.Add(new PlaygroundLoopBarViewModel(barIndex));
        }

        lock (_lock)
        {
            _isDirty = true;
        }
    }

    // Zielauswahl: belegte Plätze, Ziel = gewählter freier Platz oder der erste freie.
    private void refreshTargets()
    {
        int target = -1;
        if (_body is { } body)
        {
            int wanted = _take?.TargetIndex ?? -1;
            target = (uint)wanted < (uint)body.Slots.Count && !body.Slots[wanted].HasLoop
                ? wanted
                : PlaygroundViewModel.FirstEmptySlot(body)?.Index ?? -1;
        }

        for (int slotIndex = 0; slotIndex < Targets.Count; slotIndex++)
        {
            Targets[slotIndex].IsFilled = _body is { } current && slotIndex < current.Slots.Count && current.Slots[slotIndex].HasLoop;
            Targets[slotIndex].IsTarget = slotIndex == target;
        }

        TargetIndex = target;
        OnPropertyChanged(nameof(TargetNumber));
        OnPropertyChanged(nameof(CanSave));
        SaveCommand.NotifyCanExecuteChanged();
    }

    // Aufnahme eines Klangkörpers.
    private sealed class Take
    {
        public int BarCount { get; set; } = 2;

        public List<TakeNote> Notes { get; } = [];

        public bool[] LockedBars { get; } = new bool[8];

        // Je Takt: Durchlauf (Takt der Spielplatz-Uhr), in dem zuletzt gespielt wurde.
        public long[] BarPasses { get; } = [-1, -1, -1, -1, -1, -1, -1, -1];

        public int TargetIndex { get; set; } = -1;
    }

    // Eine aufgenommene Note: Lage im Loop, Länge, wann sie gespielt wurde (Schlag der Spielplatz-Uhr).
    private sealed class TakeNote
    {
        public double Start { get; set; }

        public double Length { get; set; }

        public int NoteNumber { get; init; }

        public float Velocity { get; init; }

        public double PlayedAt { get; init; }

        public bool IsHeld { get; set; }
    }
}

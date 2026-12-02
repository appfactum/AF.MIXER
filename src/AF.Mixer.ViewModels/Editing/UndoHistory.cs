using CommunityToolkit.Mvvm.ComponentModel;

namespace AF.Mixer.ViewModels.Editing;

/// <summary>Eine rückgängig machbare Änderung. Sie ist beim Eintragen bereits ausgeführt.</summary>
public interface IUndoableEdit
{
    /// <summary>Ressourcenschlüssel der Beschreibung („Edit_MoveClip“ …) für Statusleiste und Tooltips.</summary>
    string DescriptionKey { get; }

    /// <summary>Macht die Änderung rückgängig.</summary>
    void Undo();

    /// <summary>Führt die Änderung erneut aus.</summary>
    void Redo();
}

/// <summary>
/// Eine Änderung, die mit der direkt folgenden gleichartigen verschmelzen kann – z. B. alle Schritte einer
/// Reglerbewegung zu einem einzigen Rückgängig-Schritt.
/// </summary>
public interface IMergeableEdit : IUndoableEdit
{
    /// <summary>Übernimmt das Ergebnis von <paramref name="followingEdit"/>, wenn beide zusammengehören.</summary>
    bool TryMerge(IUndoableEdit followingEdit);
}

/// <summary>
/// Ein Schritt, der einen ganzen Projektstand setzt (Strukturänderungen, Zeitreise). Er hängt an keiner Oberfläche und
/// übersteht deshalb den Neuaufbau des Projekts; alle anderen Schritte werden vor einem Neuaufbau in solche
/// Zustandsschritte umgewandelt („eingefroren“).
/// </summary>
public interface IStateEdit : IUndoableEdit;

/// <summary>Ein Eintrag im Verlauf: die Änderung, ihre Uhrzeit und – bei zusammengefassten Schritten – was darin steckt.</summary>
public sealed class HistoryStep
{
    internal HistoryStep(IUndoableEdit edit, DateTime time, IReadOnlyList<string>? innerDescriptionKeys = null)
    {
        Edit = edit;
        Time = time;
        InnerDescriptionKeys = innerDescriptionKeys ?? [edit.DescriptionKey];
    }

    /// <summary>Die Änderung.</summary>
    public IUndoableEdit Edit { get; }

    /// <summary>Uhrzeit (lokal) der letzten Änderung in diesem Schritt.</summary>
    public DateTime Time { get; internal set; }

    /// <summary>Beschreibungen der enthaltenen Einzelschritte (ein Eintrag bei gewöhnlichen Schritten).</summary>
    public IReadOnlyList<string> InnerDescriptionKeys { get; }

    /// <summary>True, wenn mehrere frühere Schritte zu diesem zusammengefasst wurden.</summary>
    public bool IsCollapsed => InnerDescriptionKeys.Count > 1;

    /// <summary>True für Strukturänderungen und eingefrorene Schritte.</summary>
    public bool IsStateStep => Edit is IStateEdit;
}

/// <summary>
/// Verlauf für Rückgängig und Wiederholen. Jede Bearbeitung im Projekt wird hier eingetragen,
/// damit Ausprobieren nie etwas kaputt macht. Etappe 17: mit Uhrzeit je Schritt, Sprung zu jedem Schritt und
/// Zustandsschritten, die den Neuaufbau des Projekts überstehen.
/// </summary>
public sealed class UndoHistory : ObservableObject
{
    /// <summary>Maximale Anzahl gespeicherter Schritte.</summary>
    public const int MaximumDepth = 500;

    private readonly LinkedList<HistoryStep> _undoSteps = new();
    private readonly List<HistoryStep> _redoSteps = [];
    private int _suspendDepth;
    private int _eventDepth;

    /// <summary>Wird nach jeder Änderung des Verlaufs ausgelöst.</summary>
    public event EventHandler? HistoryChanged;

    /// <summary>Uhr für die Zeitangaben (Tests setzen eine feste Zeit).</summary>
    public TimeProvider Clock { get; set; } = TimeProvider.System;

    /// <summary>True, wenn etwas rückgängig gemacht werden kann.</summary>
    public bool CanUndo => _undoSteps.Count > 0;

    /// <summary>True, wenn etwas wiederholt werden kann.</summary>
    public bool CanRedo => _redoSteps.Count > 0;

    /// <summary>Beschreibung des nächsten Rückgängig-Schritts; leer, wenn keiner da ist.</summary>
    public string NextUndoDescriptionKey => _undoSteps.Last?.Value.Edit.DescriptionKey ?? string.Empty;

    /// <summary>Beschreibung des nächsten Wiederholen-Schritts.</summary>
    public string NextRedoDescriptionKey => _redoSteps.Count > 0 ? _redoSteps[^1].Edit.DescriptionKey : string.Empty;

    /// <summary>Anzahl der Rückgängig-Schritte.</summary>
    public int UndoCount => _undoSteps.Count;

    /// <summary>Anzahl der Wiederholen-Schritte.</summary>
    public int RedoCount => _redoSteps.Count;

    /// <summary>Erledigte Schritte, ältester zuerst.</summary>
    public IReadOnlyList<HistoryStep> UndoSteps => [.. _undoSteps];

    /// <summary>Wiederholbare Schritte, der nächste zuerst.</summary>
    public IReadOnlyList<HistoryStep> RedoSteps => [.. Enumerable.Reverse(_redoSteps)];

    /// <summary>Zeitpunkt, ab dem der Verlauf zählt (Projekt geöffnet).</summary>
    public DateTime StartedAt { get; private set; } = DateTime.Now;

    /// <summary>True, wenn wegen <see cref="MaximumDepth"/> schon die ältesten Schritte weggefallen sind.</summary>
    public bool HasDroppedOldestSteps { get; private set; }

    /// <summary>True, solange Änderungen nicht eingetragen werden (Neuaufbau, Zeitreise).</summary>
    public bool IsRecordingSuspended => _suspendDepth > 0;

    /// <summary>Anzahl der Schritte am Ende des Rückgängig-Verlaufs, die noch an der aktuellen Oberfläche hängen.</summary>
    public int TrailingLiveUndoCount
    {
        get
        {
            int count = 0;
            for (LinkedListNode<HistoryStep>? node = _undoSteps.Last; node is not null && !node.Value.IsStateStep; node = node.Previous)
            {
                count++;
            }

            return count;
        }
    }

    /// <summary>Anzahl der nächsten Wiederholen-Schritte, die noch an der aktuellen Oberfläche hängen.</summary>
    public int LeadingLiveRedoCount
    {
        get
        {
            int count = 0;
            for (int index = _redoSteps.Count - 1; index >= 0 && !_redoSteps[index].IsStateStep; index--)
            {
                count++;
            }

            return count;
        }
    }

    /// <summary>Unterdrückt das Eintragen, bis das zurückgegebene Objekt freigegeben wird (Neuaufbau, Messungen).</summary>
    public IDisposable SuspendRecording()
    {
        _suspendDepth++;
        return new Releaser(() => _suspendDepth--);
    }

    /// <summary>Trägt eine bereits ausgeführte Änderung ein; der Wiederholen-Verlauf wird verworfen.</summary>
    public void Record(IUndoableEdit completedEdit)
    {
        ArgumentNullException.ThrowIfNull(completedEdit);
        if (_suspendDepth > 0)
        {
            return;
        }

        DateTime now = Now;
        if (_redoSteps.Count == 0 && _undoSteps.Last?.Value is { Edit: IMergeableEdit previousEdit } previousStep && previousEdit.TryMerge(completedEdit))
        {
            previousStep.Time = now;
            RaiseHistoryChanged();
            return;
        }

        _undoSteps.AddLast(new HistoryStep(completedEdit, now));
        TrimToMaximumDepth();
        _redoSteps.Clear();
        RaiseHistoryChanged();
    }

    /// <summary>Macht den letzten Schritt rückgängig; liefert seine Beschreibung oder null.</summary>
    public string? Undo()
    {
        HistoryStep? undoneStep = UndoCore();
        RaiseHistoryChanged();
        return undoneStep?.Edit.DescriptionKey;
    }

    /// <summary>Wiederholt den zuletzt rückgängig gemachten Schritt; liefert seine Beschreibung oder null.</summary>
    public string? Redo()
    {
        HistoryStep? redoneStep = RedoCore();
        RaiseHistoryChanged();
        return redoneStep?.Edit.DescriptionKey;
    }

    /// <summary>
    /// Springt zu einem Stand im Verlauf: <paramref name="undoCount"/> erledigte Schritte (0 = Projekt geöffnet).
    /// Macht dafür beliebig viele Schritte rückgängig oder wiederholt sie; liefert die Anzahl bewegter Schritte.
    /// </summary>
    public int JumpTo(int undoCount)
    {
        int target = Math.Clamp(undoCount, 0, _undoSteps.Count + _redoSteps.Count);
        int movedSteps = 0;
        _eventDepth++;
        try
        {
            while (_undoSteps.Count > target && UndoCore() is not null)
            {
                movedSteps++;
            }

            while (_undoSteps.Count < target && RedoCore() is not null)
            {
                movedSteps++;
            }
        }
        finally
        {
            _eventDepth--;
        }

        RaiseHistoryChanged();
        return movedSteps;
    }

    /// <summary>Leert den Verlauf (beim Laden eines anderen Projekts).</summary>
    public void Clear()
    {
        _undoSteps.Clear();
        _redoSteps.Clear();
        StartedAt = Now;
        HasDroppedOldestSteps = false;
        RaiseHistoryChanged();
    }

    /// <summary>
    /// Wandelt die an der Oberfläche hängenden Schritte am Ende des Rückgängig-Verlaufs in Zustandsschritte um (vor
    /// einem Neuaufbau). Die letzten <paramref name="maximumSeparateSteps"/> bleiben einzeln: dafür werden sie
    /// nacheinander zurückgenommen, jeder Stand gemessen und alles wiederholt. Ältere werden zu einem Schritt zusammengefasst.
    /// </summary>
    /// <param name="currentState">Stand jetzt (nach allen Schritten).</param>
    /// <param name="segmentStart">Stand beim letzten Neuaufbau (vor allen diesen Schritten).</param>
    /// <param name="captureState">Misst den aktuellen Stand.</param>
    /// <param name="createStateEdit">Erzeugt einen Zustandsschritt (vorher, nachher, Beschreibung).</param>
    /// <param name="maximumSeparateSteps">Höchstens so viele Schritte bleiben einzeln.</param>
    public void FreezeLiveUndo<TState>(TState currentState, TState segmentStart, Func<TState> captureState, Func<TState, TState, string, IStateEdit> createStateEdit, int maximumSeparateSteps)
    {
        ArgumentNullException.ThrowIfNull(captureState);
        ArgumentNullException.ThrowIfNull(createStateEdit);
        int liveCount = TrailingLiveUndoCount;
        if (liveCount == 0)
        {
            return;
        }

        HistoryStep[] liveSteps = [.. _undoSteps.Skip(_undoSteps.Count - liveCount)];
        int separateCount = Math.Clamp(maximumSeparateSteps, 1, liveCount);
        int firstSeparate = liveCount - separateCount;
        TState[] statesAfter = new TState[separateCount];
        statesAfter[separateCount - 1] = currentState;
        TState separateStart;
        using (SuspendRecording())
        {
            for (int index = separateCount - 1; index >= 0; index--)
            {
                liveSteps[firstSeparate + index].Edit.Undo();
                if (index > 0)
                {
                    statesAfter[index - 1] = captureState();
                }
            }

            separateStart = captureState();
            for (int index = 0; index < separateCount; index++)
            {
                liveSteps[firstSeparate + index].Edit.Redo();
            }
        }

        for (int index = 0; index < liveCount; index++)
        {
            _undoSteps.RemoveLast();
        }

        if (firstSeparate > 0)
        {
            HistoryStep[] olderSteps = liveSteps[..firstSeparate];
            _undoSteps.AddLast(CollapsedStep(createStateEdit, segmentStart, separateStart, olderSteps));
        }

        TState before = separateStart;
        for (int index = 0; index < separateCount; index++)
        {
            HistoryStep liveStep = liveSteps[firstSeparate + index];
            _undoSteps.AddLast(new HistoryStep(createStateEdit(before, statesAfter[index], liveStep.Edit.DescriptionKey), liveStep.Time));
            before = statesAfter[index];
        }

        RaiseHistoryChanged();
    }

    /// <summary>
    /// Wandelt die an der Oberfläche hängenden nächsten Wiederholen-Schritte in Zustandsschritte um. Dafür werden sie
    /// kurz wiederholt, jeder Stand gemessen und alles wieder zurückgenommen.
    /// </summary>
    public void FreezeLiveRedo<TState>(TState currentState, Func<TState> captureState, Func<TState, TState, string, IStateEdit> createStateEdit, int maximumSeparateSteps)
    {
        ArgumentNullException.ThrowIfNull(captureState);
        ArgumentNullException.ThrowIfNull(createStateEdit);
        int liveCount = LeadingLiveRedoCount;
        if (liveCount == 0)
        {
            return;
        }

        // Nächster Schritt zuerst.
        HistoryStep[] liveSteps = [.. _redoSteps.Skip(_redoSteps.Count - liveCount).Reverse()];
        int separateCount = Math.Clamp(maximumSeparateSteps, 1, liveCount);
        TState[] statesAfter = new TState[separateCount];
        TState endState;
        using (SuspendRecording())
        {
            for (int index = 0; index < liveCount; index++)
            {
                liveSteps[index].Edit.Redo();
                if (index < separateCount)
                {
                    statesAfter[index] = captureState();
                }
            }

            endState = liveCount > separateCount ? captureState() : statesAfter[separateCount - 1];
            for (int index = liveCount - 1; index >= 0; index--)
            {
                liveSteps[index].Edit.Undo();
            }
        }

        _redoSteps.RemoveRange(_redoSteps.Count - liveCount, liveCount);

        // Der Stapel wird von unten nach oben befüllt: zuerst der zusammengefasste Rest, zuletzt der nächste Schritt.
        if (liveCount > separateCount)
        {
            _redoSteps.Add(CollapsedStep(createStateEdit, statesAfter[separateCount - 1], endState, liveSteps[separateCount..]));
        }

        for (int index = separateCount - 1; index >= 0; index--)
        {
            TState before = index == 0 ? currentState : statesAfter[index - 1];
            _redoSteps.Add(new HistoryStep(createStateEdit(before, statesAfter[index], liveSteps[index].Edit.DescriptionKey), liveSteps[index].Time));
        }

        RaiseHistoryChanged();
    }

    /// <summary>Verwirft die an der Oberfläche hängenden nächsten Wiederholen-Schritte (eine neue Änderung folgt ohnehin).</summary>
    public void DropLiveRedo()
    {
        int liveCount = LeadingLiveRedoCount;
        if (liveCount > 0)
        {
            _redoSteps.RemoveRange(_redoSteps.Count - liveCount, liveCount);
            RaiseHistoryChanged();
        }
    }

    private DateTime Now => Clock.GetLocalNow().DateTime;

    private static HistoryStep CollapsedStep<TState>(Func<TState, TState, string, IStateEdit> createStateEdit, TState before, TState after, HistoryStep[] innerSteps)
    {
        string descriptionKey = innerSteps.Length == 1 ? innerSteps[0].Edit.DescriptionKey : "Edit_SeveralSteps";
        return new HistoryStep(createStateEdit(before, after, descriptionKey), innerSteps[^1].Time, [.. innerSteps.SelectMany(step => step.InnerDescriptionKeys)]);
    }

    private HistoryStep? UndoCore()
    {
        LinkedListNode<HistoryStep>? lastNode = _undoSteps.Last;
        if (lastNode is null)
        {
            return null;
        }

        _undoSteps.RemoveLast();
        using (SuspendRecording())
        {
            lastNode.Value.Edit.Undo();
        }

        _redoSteps.Add(lastNode.Value);
        return lastNode.Value;
    }

    private HistoryStep? RedoCore()
    {
        if (_redoSteps.Count == 0)
        {
            return null;
        }

        HistoryStep redoneStep = _redoSteps[^1];
        _redoSteps.RemoveAt(_redoSteps.Count - 1);
        using (SuspendRecording())
        {
            redoneStep.Edit.Redo();
        }

        _undoSteps.AddLast(redoneStep);
        TrimToMaximumDepth();
        return redoneStep;
    }

    private void TrimToMaximumDepth()
    {
        while (_undoSteps.Count > MaximumDepth)
        {
            _undoSteps.RemoveFirst();
            HasDroppedOldestSteps = true;
        }
    }

    private void RaiseHistoryChanged()
    {
        if (_eventDepth > 0)
        {
            return;
        }

        OnPropertyChanged(nameof(CanUndo));
        OnPropertyChanged(nameof(CanRedo));
        OnPropertyChanged(nameof(NextUndoDescriptionKey));
        OnPropertyChanged(nameof(NextRedoDescriptionKey));
        OnPropertyChanged(nameof(UndoCount));
        OnPropertyChanged(nameof(RedoCount));
        HistoryChanged?.Invoke(this, EventArgs.Empty);
    }

    private sealed class Releaser(Action release) : IDisposable
    {
        private Action? _release = release;

        public void Dispose()
        {
            _release?.Invoke();
            _release = null;
        }
    }
}

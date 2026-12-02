using AF.Mixer.Model;
using AF.Mixer.ViewModels.Editing;

namespace AF.Mixer.ViewModels.Automation;

/// <summary>Zustand einer Automationsspur für Rückgängig: Punkte und Trim.</summary>
/// <param name="Points">Punkte (Kopien).</param>
/// <param name="TrimOffset">Trim-Versatz.</param>
public sealed record AutomationLaneState(IReadOnlyList<AutomationPoint> Points, double TrimOffset)
{
    /// <summary>Liest den Zustand einer Spur.</summary>
    public static AutomationLaneState Of(AutomationLaneDefinition lane) => new([.. lane.Points.Select(point => point.Clone())], lane.TrimOffset);

    /// <summary>Schreibt den Zustand in eine Spur.</summary>
    public void ApplyTo(AutomationLaneDefinition lane)
    {
        lane.Points = [.. Points.Select(point => point.Clone()).OrderBy(point => point.Beat)];
        lane.TrimOffset = TrimOffset;
    }

    /// <summary>True, wenn beide Zustände gleich sind.</summary>
    public bool IsEquivalentTo(AutomationLaneState other)
        => Math.Abs(TrimOffset - other.TrimOffset) < 1e-12
            && Points.Count == other.Points.Count
            && Points.Zip(other.Points).All(pair => Math.Abs(pair.First.Beat - pair.Second.Beat) < 1e-9
                && Math.Abs(pair.First.Value - pair.Second.Value) < 1e-9
                && pair.First.Shape == pair.Second.Shape
                && Math.Abs(pair.First.Tension - pair.Second.Tension) < 1e-9);
}

/// <summary>Änderung an einer oder mehreren Automationsspuren (Punkte, Aufnahme-Durchgang, Trim).</summary>
public sealed class AutomationLaneEdit : IUndoableEdit
{
    private readonly IReadOnlyList<(AutomationLaneDefinition Lane, AutomationLaneState Before, AutomationLaneState After)> _changes;
    private readonly Action _afterApply;

    /// <summary>Erzeugt den Schritt (die Änderung ist bereits ausgeführt).</summary>
    public AutomationLaneEdit(IReadOnlyList<(AutomationLaneDefinition Lane, AutomationLaneState Before, AutomationLaneState After)> changes, Action afterApply, string descriptionKey)
    {
        _changes = changes;
        _afterApply = afterApply;
        DescriptionKey = descriptionKey;
    }

    /// <inheritdoc />
    public string DescriptionKey { get; }

    /// <inheritdoc />
    public void Undo()
    {
        foreach ((AutomationLaneDefinition lane, AutomationLaneState before, _) in _changes)
        {
            before.ApplyTo(lane);
        }

        _afterApply();
    }

    /// <inheritdoc />
    public void Redo()
    {
        foreach ((AutomationLaneDefinition lane, _, AutomationLaneState after) in _changes)
        {
            after.ApplyTo(lane);
        }

        _afterApply();
    }
}

/// <summary>Spuren eines Kanals hinzugefügt, ausgeblendet oder entfernt (Liste als Ganzes).</summary>
public sealed class AutomationLaneListEdit : IUndoableEdit
{
    private readonly List<AutomationLaneDefinition> _lanes;
    private readonly AutomationLaneDefinition[] _before;
    private readonly AutomationLaneDefinition[] _after;
    private readonly (AutomationLaneDefinition Lane, bool IsVisible)[] _visibilityBefore;
    private readonly (AutomationLaneDefinition Lane, bool IsVisible)[] _visibilityAfter;
    private readonly Action _afterApply;

    /// <summary>Erzeugt den Schritt (die Änderung ist bereits ausgeführt).</summary>
    public AutomationLaneListEdit(List<AutomationLaneDefinition> lanes, AutomationLaneDefinition[] before, (AutomationLaneDefinition, bool)[] visibilityBefore, Action afterApply, string descriptionKey)
    {
        _lanes = lanes;
        _before = before;
        _after = [.. lanes];
        _visibilityBefore = visibilityBefore;
        _visibilityAfter = [.. _after.Concat(before).Distinct().Select(lane => (lane, lane.IsVisible))];
        _afterApply = afterApply;
        DescriptionKey = descriptionKey;
    }

    /// <inheritdoc />
    public string DescriptionKey { get; }

    /// <inheritdoc />
    public void Undo() => Apply(_before, _visibilityBefore);

    /// <inheritdoc />
    public void Redo() => Apply(_after, _visibilityAfter);

    private void Apply(AutomationLaneDefinition[] lanes, (AutomationLaneDefinition Lane, bool IsVisible)[] visibility)
    {
        _lanes.Clear();
        _lanes.AddRange(lanes);
        foreach ((AutomationLaneDefinition lane, bool isVisible) in visibility)
        {
            lane.IsVisible = isVisible;
        }

        _afterApply();
    }
}

/// <summary>Mehrere Schritte als einer (z. B. Clip verschieben und die Automation mitnehmen).</summary>
public sealed class CompositeEdit : IUndoableEdit
{
    private readonly IReadOnlyList<IUndoableEdit> _edits;

    /// <summary>Erzeugt den Schritt.</summary>
    public CompositeEdit(IReadOnlyList<IUndoableEdit> edits, string descriptionKey)
    {
        _edits = edits;
        DescriptionKey = descriptionKey;
    }

    /// <inheritdoc />
    public string DescriptionKey { get; }

    /// <inheritdoc />
    public void Undo()
    {
        for (int editIndex = _edits.Count - 1; editIndex >= 0; editIndex--)
        {
            _edits[editIndex].Undo();
        }
    }

    /// <inheritdoc />
    public void Redo()
    {
        foreach (IUndoableEdit edit in _edits)
        {
            edit.Redo();
        }
    }
}

/// <summary>Ein verschobener Clip (für „Automation folgt Clips“).</summary>
/// <param name="OldStartBeat">Anfang vorher.</param>
/// <param name="LengthBeats">Länge.</param>
/// <param name="NewStartBeat">Anfang nachher.</param>
public readonly record struct ClipMove(double OldStartBeat, double LengthBeats, double NewStartBeat);

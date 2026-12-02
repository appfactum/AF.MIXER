using AF.Mixer.Model;
using AF.Mixer.ViewModels.Menus;
using CommunityToolkit.Mvvm.Input;

namespace AF.Mixer.ViewModels;

/// <summary>Wohin eine gezogene Spur relativ zur Zeile unter dem Mauszeiger fällt.</summary>
public enum TrackDropPlacement
{
    /// <summary>Kein Ablegen an dieser Zeile.</summary>
    None,

    /// <summary>Vor die Zeile.</summary>
    Before,

    /// <summary>Hinter die Zeile.</summary>
    After,

    /// <summary>In den Gruppenbus hinein (nur Bus-Zeilen).</summary>
    Into,
}

/// <summary>Ergebnis eines Verschiebens: neue Stelle in der Spurliste und der Ausgang, in den die Spur danach läuft.</summary>
/// <param name="Index">Neue Stelle in der Spurliste.</param>
/// <param name="OutputBusIdentifier">Gruppenbus oder <see cref="Guid.Empty"/> für die Summe.</param>
public readonly record struct TrackMoveTarget(int Index, Guid OutputBusIdentifier);

/// <summary>
/// Reihenfolge der Spuren per Ziehen ändern – im Arrangement und im Mixer. Im Arrangement gehört zur Stelle auch der
/// Ausgang: Wer eine Spur zwischen die Spuren eines Gruppenbusses oder auf den Bus zieht, leitet sie in diesen Bus;
/// wer sie herauszieht, leitet sie dorthin, wohin die Nachbarn an der neuen Stelle laufen. Im Mixer ändert das Ziehen
/// nur die Reihenfolge.
/// </summary>
public sealed partial class MainViewModel
{
    private TrackViewModel? _movingTrack;
    private object? _moveTargetRow;
    private TrackDropPlacement _movePlacement;
    private bool _moveAdoptsRouting;
    private bool _isTrackDropAtEnd;
    private string _trackMoveHint = string.Empty;

    /// <summary>True, solange eine Spur gezogen wird.</summary>
    public bool IsTrackMoveActive => _movingTrack is not null;

    /// <summary>Die gezogene Spur würde ans Ende der Liste fallen (Marke unter der letzten Zeile).</summary>
    public bool IsTrackDropAtEnd
    {
        get => _isTrackDropAtEnd;
        private set => SetProperty(ref _isTrackDropAtEnd, value);
    }

    /// <summary>
    /// Hinweis neben der gezogenen Spur: wohin sie nach dem Ablegen läuft („→ Schlagzeug“), wenn sich der Ausgang
    /// ändert; sonst leer.
    /// </summary>
    public string TrackMoveHint
    {
        get => _trackMoveHint;
        private set => SetProperty(ref _trackMoveHint, value);
    }

    /// <summary>
    /// Bestimmt, wohin eine Spur fiele: <paramref name="targetRow"/> ist eine Spur, eine Bus-Zeile des Arrangements oder
    /// null (unter der letzten Zeile). Null als Ergebnis: dort ändert sich nichts oder das Ablegen ist nicht möglich.
    /// </summary>
    public TrackMoveTarget? ResolveTrackMove(TrackViewModel track, object? targetRow, TrackDropPlacement placement, bool adoptRouting)
    {
        ArgumentNullException.ThrowIfNull(track);
        int from = Tracks.IndexOf(track);
        if (from < 0 || placement == TrackDropPlacement.None)
        {
            return null;
        }

        Guid currentBus = track.Runtime.Definition.OutputBusIdentifier;
        Guid bus = currentBus;
        int index;
        switch (targetRow)
        {
            case TrackViewModel target when !ReferenceEquals(target, track) && placement is TrackDropPlacement.Before or TrackDropPlacement.After && Tracks.Contains(target):
                index = Tracks.IndexOf(target) + (placement == TrackDropPlacement.After ? 1 : 0);
                if (adoptRouting)
                {
                    bus = target.Runtime.Definition.OutputBusIdentifier;
                }

                break;

            case ArrangementBusRowViewModel busRow:
            {
                List<int> members = [.. busRow.MemberTracks.Where(member => !ReferenceEquals(member, track)).Select(member => Tracks.IndexOf(member)).Where(memberIndex => memberIndex >= 0)];
                int first = members.Count > 0 ? members.Min() : Tracks.Count;
                int afterLast = members.Count > 0 ? members.Max() + 1 : Tracks.Count;
                index = placement == TrackDropPlacement.After ? afterLast : first;
                bus = placement == TrackDropPlacement.Into ? busRow.Definition.Identifier : busRow.Definition.OutputBusIdentifier;
                break;
            }

            case null when placement == TrackDropPlacement.After:
                index = Tracks.Count;
                if (adoptRouting)
                {
                    bus = Guid.Empty;
                }

                break;

            default:
                return null;
        }

        // Die Spur wird erst herausgenommen, dann eingefügt.
        if (from < index)
        {
            index--;
        }

        index = Math.Clamp(index, 0, Tracks.Count - 1);
        return index == from && bus == currentBus ? null : new TrackMoveTarget(index, bus);
    }

    /// <summary>Verschiebt eine Spur an die Stelle unter dem Mauszeiger (ein Rückgängig-Schritt). False: nichts geändert.</summary>
    public bool MoveTrack(TrackViewModel track, object? targetRow, TrackDropPlacement placement, bool adoptRouting)
    {
        if (ResolveTrackMove(track, targetRow, placement, adoptRouting) is not { } target)
        {
            return false;
        }

        TrackDefinition definition = track.Runtime.Definition;
        string name = track.Name;
        bool isRerouted = definition.OutputBusIdentifier != target.OutputBusIdentifier;
        ChangeStructure(
            "Edit_TrackMove",
            () =>
            {
                _project.Tracks.Remove(definition);
                _project.Tracks.Insert(Math.Clamp(target.Index, 0, _project.Tracks.Count), definition);
                definition.OutputBusIdentifier = target.OutputBusIdentifier;
            },
            () => target.Index);

        string destination = _project.GroupBuses.FirstOrDefault(bus => bus.Identifier == target.OutputBusIdentifier)?.Name ?? _localizationService["Master_Label"];
        StatusText = isRerouted
            ? string.Format(_localizationService.CurrentCulture, _localizationService["TrackMove_Rerouted"], name, destination)
            : string.Format(_localizationService.CurrentCulture, _localizationService["TrackMove_Moved"], name);
        return true;
    }

    /// <summary>Verschiebt eine Spur um eine Stelle nach oben (−1) oder unten (+1); der Ausgang bleibt (Menü, Tastatur).</summary>
    public bool MoveTrackBy(TrackViewModel track, int direction)
    {
        ArgumentNullException.ThrowIfNull(track);
        int from = Tracks.IndexOf(track);
        int to = from + Math.Sign(direction);
        if (from < 0 || to < 0 || to >= Tracks.Count || to == from)
        {
            return false;
        }

        return MoveTrack(track, Tracks[to], direction < 0 ? TrackDropPlacement.Before : TrackDropPlacement.After, adoptRouting: false);
    }

    /// <summary>Beginnt das Ziehen einer Spur: sie wird als „in Bewegung“ markiert.</summary>
    public void BeginTrackMove(TrackViewModel track)
    {
        ArgumentNullException.ThrowIfNull(track);
        EndTrackMove(commit: false);
        _movingTrack = track;
        track.IsBeingMoved = true;
        OnPropertyChanged(nameof(IsTrackMoveActive));
    }

    /// <summary>
    /// Meldet die Zeile unter dem Mauszeiger: Die Marke (Linie vor/hinter der Zeile, Rahmen um den Bus) erscheint nur,
    /// wenn das Ablegen dort etwas ändert. Gibt zurück, ob abgelegt werden kann.
    /// </summary>
    public bool UpdateTrackMove(object? targetRow, TrackDropPlacement placement, bool adoptRouting)
    {
        if (_movingTrack is null)
        {
            return false;
        }

        TrackMoveTarget? destination = ResolveTrackMove(_movingTrack, targetRow, placement, adoptRouting);
        bool isValid = destination is not null;
        ClearMoveMarks();
        TrackMoveHint = destination is { } resolved && resolved.OutputBusIdentifier != _movingTrack.Runtime.Definition.OutputBusIdentifier
            ? "→ " + (_project.GroupBuses.FirstOrDefault(bus => bus.Identifier == resolved.OutputBusIdentifier)?.Name ?? _localizationService["Master_Label"])
            : string.Empty;
        _moveTargetRow = isValid ? targetRow : null;
        _movePlacement = isValid ? placement : TrackDropPlacement.None;
        _moveAdoptsRouting = adoptRouting;
        if (isValid)
        {
            switch (targetRow)
            {
                case TrackViewModel target:
                    target.MoveDrop = placement;
                    break;
                case ArrangementBusRowViewModel busRow:
                    busRow.MoveDrop = placement;
                    break;
                default:
                    IsTrackDropAtEnd = true;
                    break;
            }
        }

        return isValid;
    }

    /// <summary>Beendet das Ziehen; mit <paramref name="commit"/> wird die Spur an die markierte Stelle verschoben.</summary>
    public bool EndTrackMove(bool commit)
    {
        if (_movingTrack is not { } track)
        {
            return false;
        }

        object? targetRow = _moveTargetRow;
        TrackDropPlacement placement = _movePlacement;
        ClearMoveMarks();
        TrackMoveHint = string.Empty;
        track.IsBeingMoved = false;
        _movingTrack = null;
        _moveTargetRow = null;
        _movePlacement = TrackDropPlacement.None;
        OnPropertyChanged(nameof(IsTrackMoveActive));
        return commit && placement != TrackDropPlacement.None && MoveTrack(track, targetRow, placement, _moveAdoptsRouting);
    }

    // Einträge im Menü des Spurkopfs: dieselbe Funktion ohne Maus. Am Rand der Liste sind sie ausgegraut
    // (das Menü entsteht, bevor die Spur ihren Platz in der Liste hat – geprüft wird deshalb beim Öffnen).
    private IEnumerable<MenuEntryViewModel> TrackOrderMenuEntries(TrackViewModel track)
    {
        yield return MenuEntryViewModel.Item(_localizationService["Track_MoveUp"], new RelayCommand(() => MoveTrackBy(track, -1), () => Tracks.IndexOf(track) > 0));
        yield return MenuEntryViewModel.Item(
            _localizationService["Track_MoveDown"], new RelayCommand(() => MoveTrackBy(track, 1), () => Tracks.IndexOf(track) is var index && index >= 0 && index < Tracks.Count - 1));
    }

    // ===== Neue Spur zwischen zwei Spuren (Ablegen aus dem Browser an der Kante einer Zeile) =====

    private (TrackViewModel Target, TrackDropPlacement Placement, long Tick)? _newTrackPlacement;

    /// <summary>
    /// Zeigt die Einfügemarke vor bzw. hinter einer Spur: Dort entstünde die neue Spur, wenn jetzt abgelegt wird.
    /// </summary>
    public void ShowNewTrackMark(TrackViewModel target, TrackDropPlacement placement)
    {
        ArgumentNullException.ThrowIfNull(target);
        if (_movingTrack is not null || target.MoveDrop == placement)
        {
            return;
        }

        ClearMoveMarks();
        target.MoveDrop = placement is TrackDropPlacement.Before or TrackDropPlacement.After ? placement : TrackDropPlacement.None;
    }

    /// <summary>Nimmt die Einfügemarke weg (die Maus ist nicht mehr an einer Kante oder das Ziehen ist vorbei).</summary>
    public void ClearNewTrackMark()
    {
        if (_movingTrack is null && (IsTrackDropAtEnd || Tracks.Any(track => track.MoveDrop != TrackDropPlacement.None)))
        {
            ClearMoveMarks();
        }
    }

    /// <summary>
    /// Merkt vor, wo die nächste neue Spur entsteht: vor bzw. hinter <paramref name="target"/>, im selben Gruppenbus.
    /// Die Vormerkung gilt für genau eine neue Spur und verfällt nach kurzer Zeit (ein Loop wird vor dem Einfügen erst
    /// gerechnet). Mit null wird sie gelöscht.
    /// </summary>
    public void SetNewTrackPlacement(TrackViewModel? target, TrackDropPlacement placement)
        => _newTrackPlacement = target is not null && placement is TrackDropPlacement.Before or TrackDropPlacement.After
            ? (target, placement, Environment.TickCount64)
            : null;

    // Stelle für eine neue Spur: die vorgemerkte (dann übernimmt die Spur auch den Bus der Nachbarspur), sonst das Ende.
    private int TakeNewTrackIndex(TrackDefinition newTrack)
    {
        (TrackViewModel Target, TrackDropPlacement Placement, long Tick)? pending = _newTrackPlacement;
        _newTrackPlacement = null;
        if (pending is not { } placement || Environment.TickCount64 - placement.Tick > NewTrackPlacementLifetimeMilliseconds)
        {
            return _project.Tracks.Count;
        }

        int targetIndex = _project.Tracks.IndexOf(placement.Target.Runtime.Definition);
        if (targetIndex < 0)
        {
            return _project.Tracks.Count;
        }

        newTrack.OutputBusIdentifier = placement.Target.Runtime.Definition.OutputBusIdentifier;
        return targetIndex + (placement.Placement == TrackDropPlacement.After ? 1 : 0);
    }

    // Fügt eine neue Spur ein (am Ende oder an der vorgemerkten Stelle) und liefert sie; ein Rückgängig-Schritt.
    private TrackViewModel? AddNewTrackDefinition(TrackDefinition newTrack)
    {
        int index = TakeNewTrackIndex(newTrack);
        ChangeStructure("Edit_AddTrack", () => _project.Tracks.Insert(Math.Clamp(index, 0, _project.Tracks.Count), newTrack), () => Math.Clamp(index, 0, _project.Tracks.Count - 1));
        return Tracks.FirstOrDefault(track => ReferenceEquals(track.Runtime.Definition, newTrack));
    }

    private const long NewTrackPlacementLifetimeMilliseconds = 15_000;

    private void ClearMoveMarks()
    {
        foreach (TrackViewModel track in Tracks)
        {
            track.MoveDrop = TrackDropPlacement.None;
        }

        foreach (ArrangementBusRowViewModel busRow in Arrangement.Rows.OfType<ArrangementBusRowViewModel>())
        {
            busRow.MoveDrop = TrackDropPlacement.None;
        }

        IsTrackDropAtEnd = false;
    }
}

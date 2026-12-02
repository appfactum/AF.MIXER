using AF.Mixer.Engine.Automation;
using AF.Mixer.Engine.Playback;
using AF.Mixer.Model;
using AF.Mixer.ViewModels.Devices;
using AF.Mixer.ViewModels.Editing;
using AF.Mixer.ViewModels.Services;

namespace AF.Mixer.ViewModels.Automation;

/// <summary>Wie eine Reglerbewegung unter Automation behandelt wurde.</summary>
public enum AutomationControlResult
{
    /// <summary>Keine Automation: der Regler gilt.</summary>
    Free,

    /// <summary>Lesen mit Kurve: der Regler ist gesperrt und folgt der Kurve.</summary>
    Locked,

    /// <summary>Touch, Latch oder Schreiben: der Regler gilt und wird aufgezeichnet.</summary>
    Recording,

    /// <summary>Trim: die Kurve wurde verschoben, der Regler selbst bleibt.</summary>
    Trimmed,
}

/// <summary>
/// Zentrale der Automation: Modi je Kanal, Automationsspuren, Aufnahme von Reglerbewegungen (Touch, Latch,
/// Schreiben, Trim) mit einem Rückgängig-Schritt je Durchgang, „Automation folgt Clips“ und die Übergabe an die Engine.
/// </summary>
public sealed class AutomationHub
{
    /// <summary>Touch endet, wenn der Regler so lange nicht bewegt wurde.</summary>
    public static readonly TimeSpan TouchReleaseDelay = TimeSpan.FromMilliseconds(400);

    // Mindestabstand zwischen zwei aufgezeichneten Punkten in Schlägen (1/32 Takt bei 4/4).
    private const double MinimumPointSpacingBeats = 1.0 / 32.0;

    // Rückkehr zur alten Kurve nach dem Loslassen im Touch-Modus.
    private const double TouchReturnBeats = 1.0 / 8.0;

    private readonly PlaybackEngine _playbackEngine;
    private readonly ProjectDocument _project;
    private readonly UndoHistory _undoHistory;
    private readonly ILocalizationService _localizationService;
    private readonly Dictionary<(string ChannelKey, string TargetKey), RecordingPass> _passes = [];
    private readonly List<AutomationChannel> _channels = [];
    private bool _wasPlaying;

    /// <summary>Erzeugt die Zentrale.</summary>
    public AutomationHub(PlaybackEngine playbackEngine, ProjectDocument project, UndoHistory undoHistory, ILocalizationService localizationService)
    {
        _playbackEngine = playbackEngine;
        _project = project;
        _undoHistory = undoHistory;
        _localizationService = localizationService;
    }

    /// <summary>Spuren, Busse oder Punkte haben sich geändert (Ansicht neu zeichnen).</summary>
    public event EventHandler? LanesChanged;

    /// <summary>Ein Regler oder Schalter wurde in der Oberfläche bedient (für MIDI-Learn).</summary>
    public event EventHandler<ControlTouchedEventArgs>? ControlTouched;

    /// <summary>Meldet die Bedienung eines Reglers oder Schalters (Stumm, Solo, Aufnahme) für MIDI-Learn.</summary>
    public void NotifyControlTouched(string channelKey, string targetKey) => ControlTouched?.Invoke(this, new ControlTouchedEventArgs(channelKey, targetKey));

    /// <summary>Kanäle in Anzeigereihenfolge (Spuren, Gruppenbusse, Return-Busse, Master).</summary>
    public IReadOnlyList<AutomationChannel> Channels => _channels;

    /// <summary>Anzahl automatisierter Ziele im Projekt (Kurven mit Punkten und modulierte Ziele).</summary>
    public int AutomationCount => _channels.Sum(channel =>
        channel.Lanes.Count(lane => lane.Points.Count > 0)
        + (channel.Modulators?.Where(modulator => modulator.IsEnabled).SelectMany(modulator => modulator.Targets).Select(target => target.TargetKey)
            .Count(targetKey => channel.LaneFor(targetKey) is not { Points.Count: > 0 }) ?? 0));

    /// <summary>True, solange mindestens ein Durchgang aufgezeichnet wird.</summary>
    public bool IsRecording => _passes.Values.Any(pass => pass.IsWriting);

    /// <summary>Setzt die Kanäle (nach dem Laden des Projekts).</summary>
    public void SetChannels(IEnumerable<AutomationChannel> channels)
    {
        _passes.Clear();
        _channels.Clear();
        _channels.AddRange(channels);
        LanesChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Kanal zu einem Schlüssel.</summary>
    public AutomationChannel? FindChannel(string channelKey) => _channels.FirstOrDefault(channel => channel.Key == channelKey);

    /// <summary>Alle Ziele eines Kanals in der aktuellen Sprache.</summary>
    public IReadOnlyList<AutomationTargetInfo> TargetsFor(AutomationChannel channel)
    {
        ArgumentNullException.ThrowIfNull(channel);
        return channel.Targets(key => _localizationService[key], _localizationService.CurrentCulture);
    }

    /// <summary>Ziel eines Kanals oder null.</summary>
    public AutomationTargetInfo? TargetInfo(AutomationChannel channel, string targetKey) => TargetsFor(channel).FirstOrDefault(target => target.TargetKey == targetKey);

    /// <summary>Modus eines Kanals.</summary>
    public AutomationMode ModeOf(string channelKey) => _project.AutomationModes.GetValueOrDefault(channelKey, AutomationMode.Read);

    /// <summary>Setzt den Modus eines Kanals und aller seiner Spuren (Rückgängig-Schritt).</summary>
    public void SetMode(string channelKey, AutomationMode mode)
    {
        AutomationMode modeBefore = ModeOf(channelKey);
        if (modeBefore == mode)
        {
            return;
        }

        ApplyMode(channelKey, mode);
        _undoHistory.Record(new ValueEdit<AutomationMode>(_project.AutomationModes, "mode:" + channelKey, modeBefore, mode, value => ApplyMode(channelKey, value), "Edit_AutomationMode"));
    }

    /// <summary>Zeigt die Spur eines Ziels an und legt sie bei Bedarf an (Rückgängig-Schritt).</summary>
    public AutomationLaneDefinition ShowLane(AutomationChannel channel, string targetKey)
    {
        ArgumentNullException.ThrowIfNull(channel);
        AutomationLaneDefinition? lane = channel.LaneFor(targetKey);
        if (lane is { IsVisible: true })
        {
            return lane;
        }

        AutomationLaneDefinition[] before = [.. channel.Lanes];
        (AutomationLaneDefinition, bool)[] visibilityBefore = [.. channel.Lanes.Select(existing => (existing, existing.IsVisible))];
        if (lane is null)
        {
            lane = new AutomationLaneDefinition { TargetKey = targetKey, Mode = ModeOf(channel.Key) };
            channel.Lanes.Add(lane);
        }

        lane.IsVisible = true;
        AfterLaneListChanged();
        _undoHistory.Record(new AutomationLaneListEdit(channel.Lanes, before, visibilityBefore, AfterLaneListChanged, "Edit_AutomationShow"));
        return lane;
    }

    /// <summary>Blendet eine Spur aus; die Kurve bleibt wirksam (Rückgängig-Schritt).</summary>
    public void HideLane(AutomationChannel channel, string targetKey)
    {
        ArgumentNullException.ThrowIfNull(channel);
        if (channel.LaneFor(targetKey) is not { IsVisible: true } lane)
        {
            return;
        }

        AutomationLaneDefinition[] before = [.. channel.Lanes];
        (AutomationLaneDefinition, bool)[] visibilityBefore = [.. channel.Lanes.Select(existing => (existing, existing.IsVisible))];
        if (lane.Points.Count == 0)
        {
            channel.Lanes.Remove(lane);
        }
        else
        {
            lane.IsVisible = false;
        }

        AfterLaneListChanged();
        _undoHistory.Record(new AutomationLaneListEdit(channel.Lanes, before, visibilityBefore, AfterLaneListChanged, "Edit_AutomationHide"));
    }

    /// <summary>Löscht eine Spur mit ihrer Kurve (Rückgängig-Schritt).</summary>
    public void DeleteLane(AutomationChannel channel, AutomationLaneDefinition lane)
    {
        ArgumentNullException.ThrowIfNull(channel);
        AutomationLaneDefinition[] before = [.. channel.Lanes];
        (AutomationLaneDefinition, bool)[] visibilityBefore = [.. channel.Lanes.Select(existing => (existing, existing.IsVisible))];
        if (channel.Lanes.Remove(lane))
        {
            AfterLaneListChanged();
            _undoHistory.Record(new AutomationLaneListEdit(channel.Lanes, before, visibilityBefore, AfterLaneListChanged, "Edit_AutomationDelete"));
        }
    }

    /// <summary>Ersetzt die Punkte einer Spur (Zeichnen, Verschieben, Löschen) als Rückgängig-Schritt.</summary>
    public void CommitLaneChange(AutomationLaneDefinition lane, AutomationLaneState before, string descriptionKey)
    {
        ArgumentNullException.ThrowIfNull(lane);
        ArgumentNullException.ThrowIfNull(before);
        lane.Points.Sort((first, second) => first.Beat.CompareTo(second.Beat));
        AutomationLaneState after = AutomationLaneState.Of(lane);
        RefreshEngine();
        if (!before.IsEquivalentTo(after))
        {
            _undoHistory.Record(new AutomationLaneEdit([(lane, before, after)], RefreshEngine, descriptionKey));
        }
    }

    /// <summary>Übergibt alle Kurven an die Engine und meldet die Änderung.</summary>
    public void RefreshEngine()
    {
        _playbackEngine.RefreshAutomation();
        LanesChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Wert an der Abspielposition (Kurve, Trim, Modulatoren) oder der Reglerwert ohne Automation.</summary>
    public double CurrentValue(AutomationChannel channel, string targetKey)
    {
        ArgumentNullException.ThrowIfNull(channel);
        ParameterAutomation? automation = _playbackEngine.FindAutomation(channel.Key, targetKey);
        return automation is { IsActive: true } ? automation.LastValue : channel.ManualValue(targetKey);
    }

    /// <summary>Wert, den ein Regler anzeigen soll, wenn die Automation ihn steuert; sonst null.</summary>
    public double? AutomatedValue(string channelKey, string targetKey)
    {
        ParameterAutomation? automation = _playbackEngine.FindAutomation(channelKey, targetKey);
        return automation is { IsActive: true, IsOverridden: false } && automation.Curve is { PointCount: > 0 } ? automation.LastValue : null;
    }

    /// <summary>
    /// Wert, den ein LFO dem Regler gerade gibt (zuletzt im Audio-Thread gerechnet); null, wenn kein eingeschalteter LFO
    /// auf den Regler wirkt. Die Regler zeigen ihn als wandernden Punkt, ihre eingestellte Stellung bleibt stehen.
    /// </summary>
    public double? ModulatedValue(string channelKey, string targetKey)
    {
        ParameterAutomation? automation = _playbackEngine.FindAutomation(channelKey, targetKey);
        return automation is { IsActive: true } && automation.Modulators.Count > 0 ? automation.LastValue : null;
    }

    /// <summary>
    /// Wird von den Reglern aufgerufen, bevor sie einen Wert übernehmen. Lesen mit Kurve sperrt den Regler,
    /// Trim verschiebt die Kurve, Touch/Latch/Schreiben zeichnen während der Wiedergabe auf.
    /// </summary>
    public AutomationControlResult HandleControlChange(string channelKey, string targetKey, double value)
    {
        NotifyControlTouched(channelKey, targetKey);
        AutomationChannel? channel = FindChannel(channelKey);
        AutomationLaneDefinition? lane = channel?.LaneFor(targetKey);
        AutomationMode mode = ModeOf(channelKey);
        bool hasCurve = lane is { Points.Count: > 0 };
        ParameterAutomation? automation = _playbackEngine.FindAutomation(channelKey, targetKey);
        if (channel is null)
        {
            return AutomationControlResult.Free;
        }

        switch (mode)
        {
            case AutomationMode.Read:
                return hasCurve ? AutomationControlResult.Locked : AutomationControlResult.Free;

            case AutomationMode.Trim:
                if (!hasCurve || lane is null)
                {
                    return AutomationControlResult.Free;
                }

                ApplyTrim(lane, automation, value);
                return AutomationControlResult.Trimmed;

            default:
                if (!_playbackEngine.IsPlaying)
                {
                    // Angehalten: der Regler gilt zum Ausprobieren, aufgezeichnet wird erst beim Abspielen.
                    if (automation is not null && hasCurve)
                    {
                        automation.IsOverridden = true;
                        GetOrCreatePass(channel, targetKey, lane).MarkPreview();
                    }

                    return AutomationControlResult.Recording;
                }

                lane ??= CreateLaneSilently(channel, targetKey);
                RecordingPass pass = GetOrCreatePass(channel, targetKey, lane);
                pass.Write(_playbackEngine.EstimateAudiblePositionBeats(), value);
                if (_playbackEngine.FindAutomation(channelKey, targetKey) is ParameterAutomation newAutomation)
                {
                    newAutomation.IsOverridden = true;
                    pass.Automation = newAutomation;
                }

                return AutomationControlResult.Recording;
        }
    }

    /// <summary>Einmal pro Bild aufrufen: beendet Touch nach dem Loslassen, führt Latch und Schreiben fort, schließt bei Stopp ab.</summary>
    public void Tick()
    {
        bool isPlaying = _playbackEngine.IsPlaying;
        double beat = isPlaying ? _playbackEngine.EstimateAudiblePositionBeats() : _playbackEngine.PositionBeats;
        if (isPlaying && !_wasPlaying)
        {
            BeginWritePasses(beat);
        }

        long now = Stopwatch.GetTimestamp();
        foreach (((string channelKey, string targetKey), RecordingPass pass) in _passes.ToList())
        {
            AutomationMode mode = ModeOf(channelKey);
            bool isIdle = Stopwatch.GetElapsedTime(pass.LastChangeTimestamp, now) > TouchReleaseDelay;
            if (!isPlaying)
            {
                if (_wasPlaying || pass.IsWriting || (pass.IsPreviewOnly && isIdle))
                {
                    FinishPass(channelKey, targetKey, pass, beat, returnToCurve: false);
                }

                continue;
            }

            if (pass.IsPreviewOnly)
            {
                if (isIdle)
                {
                    FinishPass(channelKey, targetKey, pass, beat, returnToCurve: false);
                }

                continue;
            }

            if (mode == AutomationMode.Touch && isIdle)
            {
                FinishPass(channelKey, targetKey, pass, beat, returnToCurve: true);
            }
            else if (mode is AutomationMode.Latch or AutomationMode.Write)
            {
                double value = FindChannel(channelKey)?.ManualValue(targetKey) ?? pass.LastValue;
                pass.Write(beat, value, isContinuation: true);
            }
        }

        _wasPlaying = isPlaying;
    }

    /// <summary>
    /// „Automation folgt Clips“: verschiebt die Punkte im Bereich verschobener Clips mit. Liefert den Rückgängig-Schritt
    /// (wird mit dem Clip-Schritt verbunden) oder null.
    /// </summary>
    public IUndoableEdit? FollowClipMoves(string channelKey, IReadOnlyList<ClipMove> moves)
    {
        ArgumentNullException.ThrowIfNull(moves);
        if (!_project.IsAutomationFollowingClips || FindChannel(channelKey) is not AutomationChannel channel || moves.Count == 0)
        {
            return null;
        }

        List<(AutomationLaneDefinition Lane, AutomationLaneState Before, AutomationLaneState After)> changes = [];
        foreach (AutomationLaneDefinition lane in channel.Lanes.Where(lane => lane.Points.Count > 0))
        {
            AutomationLaneState before = AutomationLaneState.Of(lane);
            AutomationCurve oldCurve = new(lane.Points);
            List<AutomationPoint> movedPoints = [];
            List<AutomationPoint> remainingPoints = [.. lane.Points];
            foreach (ClipMove move in moves.Where(move => Math.Abs(move.NewStartBeat - move.OldStartBeat) > 1e-9))
            {
                double oldEnd = move.OldStartBeat + move.LengthBeats;
                List<AutomationPoint> inside = [.. remainingPoints.Where(point => point.Beat >= move.OldStartBeat - 1e-9 && point.Beat < oldEnd - 1e-9)];
                if (inside.Count == 0)
                {
                    continue;
                }

                double offset = move.NewStartBeat - move.OldStartBeat;
                remainingPoints.RemoveAll(inside.Contains);

                // Rand-Punkte halten die Kurve außerhalb unverändert.
                movedPoints.Add(new AutomationPoint { Beat = move.OldStartBeat - 1e-6, Value = oldCurve.ValueAt(move.OldStartBeat - 1e-6) });
                movedPoints.Add(new AutomationPoint { Beat = oldEnd, Value = oldCurve.ValueAt(oldEnd) });
                foreach (AutomationPoint point in inside)
                {
                    AutomationPoint moved = point.Clone();
                    moved.Beat = Math.Max(0.0, point.Beat + offset);
                    movedPoints.Add(moved);
                }

                double newEnd = move.NewStartBeat + move.LengthBeats;
                remainingPoints.RemoveAll(point => point.Beat >= move.NewStartBeat - 1e-9 && point.Beat < newEnd - 1e-9);
            }

            if (movedPoints.Count == 0)
            {
                continue;
            }

            lane.Points = [.. remainingPoints.Concat(movedPoints).OrderBy(point => point.Beat)];
            changes.Add((lane, before, AutomationLaneState.Of(lane)));
        }

        if (changes.Count == 0)
        {
            return null;
        }

        RefreshEngine();
        return new AutomationLaneEdit(changes, RefreshEngine, "Edit_AutomationFollow");
    }

    private void ApplyMode(string channelKey, AutomationMode mode)
    {
        if (mode == AutomationMode.Read)
        {
            _project.AutomationModes.Remove(channelKey);
        }
        else
        {
            _project.AutomationModes[channelKey] = mode;
        }

        if (FindChannel(channelKey) is AutomationChannel channel)
        {
            foreach (AutomationLaneDefinition lane in channel.Lanes)
            {
                lane.Mode = mode;
            }
        }

        LanesChanged?.Invoke(this, EventArgs.Empty);
    }

    private void AfterLaneListChanged() => RefreshEngine();

    private AutomationLaneDefinition CreateLaneSilently(AutomationChannel channel, string targetKey)
    {
        AutomationLaneDefinition lane = new() { TargetKey = targetKey, Mode = ModeOf(channel.Key) };
        channel.Lanes.Add(lane);
        _playbackEngine.RefreshAutomation();
        return lane;
    }

    private RecordingPass GetOrCreatePass(AutomationChannel channel, string targetKey, AutomationLaneDefinition? lane)
    {
        if (!_passes.TryGetValue((channel.Key, targetKey), out RecordingPass? pass))
        {
            pass = new RecordingPass(lane, _playbackEngine.FindAutomation(channel.Key, targetKey));
            _passes[(channel.Key, targetKey)] = pass;
        }
        else if (lane is not null && pass.Lane is null)
        {
            pass.AttachLane(lane);
        }

        return pass;
    }

    private void BeginWritePasses(double beat)
    {
        foreach (AutomationChannel channel in _channels.Where(channel => ModeOf(channel.Key) == AutomationMode.Write))
        {
            foreach (AutomationLaneDefinition lane in channel.Lanes.Where(lane => lane.IsVisible))
            {
                RecordingPass pass = GetOrCreatePass(channel, lane.TargetKey, lane);
                pass.Write(beat, channel.ManualValue(lane.TargetKey));
                if (_playbackEngine.FindAutomation(channel.Key, lane.TargetKey) is ParameterAutomation automation)
                {
                    automation.IsOverridden = true;
                    pass.Automation = automation;
                }
            }
        }
    }

    private void FinishPass(string channelKey, string targetKey, RecordingPass pass, double beat, bool returnToCurve)
    {
        _passes.Remove((channelKey, targetKey));
        if (pass.Automation is not null)
        {
            pass.Automation.IsOverridden = false;
        }

        if (pass.IsPreviewOnly || pass.Lane is null || pass.StateBefore is null)
        {
            if (pass.IsPreviewOnly)
            {
                _playbackEngine.RefreshAutomation();
            }

            return;
        }

        pass.Finish(beat, returnToCurve ? TouchReturnBeats : 0.0);
        CommitLaneChange(pass.Lane, pass.StateBefore, "Edit_AutomationRecord");
    }

    private void ApplyTrim(AutomationLaneDefinition lane, ParameterAutomation? automation, double value)
    {
        double beat = _playbackEngine.IsPlaying ? _playbackEngine.EstimateAudiblePositionBeats() : _playbackEngine.PositionBeats;
        double curveValue = new AutomationCurve(lane.Points).ValueAt(beat);
        double offsetBefore = lane.TrimOffset;
        double offsetAfter = double.IsFinite(curveValue) ? value - curveValue : 0.0;
        void Apply(double offset)
        {
            lane.TrimOffset = offset;
            if (_playbackEngine.FindAutomation(automation?.ChannelKey ?? string.Empty, lane.TargetKey) is ParameterAutomation currentAutomation)
            {
                currentAutomation.TrimOffset = offset;
            }

            LanesChanged?.Invoke(this, EventArgs.Empty);
        }

        Apply(offsetAfter);
        _undoHistory.Record(new ValueEdit<double>(lane, nameof(AutomationLaneDefinition.TrimOffset), offsetBefore, offsetAfter, Apply, "Edit_AutomationTrim"));
    }

    // Ein Aufnahme-Durchgang einer Spur: Punkte im überschriebenen Bereich werden ersetzt.
    private sealed class RecordingPass
    {
        private readonly List<AutomationPoint> _writtenPoints = [];
        private AutomationCurve? _curveBefore;
        private double _passStartBeat = double.NaN;
        private double _lastWrittenBeat = double.NaN;

        public RecordingPass(AutomationLaneDefinition? lane, ParameterAutomation? automation)
        {
            Automation = automation;
            if (lane is not null)
            {
                AttachLane(lane);
            }

            LastChangeTimestamp = Stopwatch.GetTimestamp();
        }

        public AutomationLaneDefinition? Lane { get; private set; }

        public AutomationLaneState? StateBefore { get; private set; }

        public ParameterAutomation? Automation { get; set; }

        public long LastChangeTimestamp { get; private set; }

        public double LastValue { get; private set; }

        public bool IsPreviewOnly { get; private set; }

        public bool IsWriting => !double.IsNaN(_passStartBeat);

        public void AttachLane(AutomationLaneDefinition lane)
        {
            Lane = lane;
            StateBefore = AutomationLaneState.Of(lane);
            _curveBefore = new AutomationCurve(lane.Points);
        }

        public void MarkPreview()
        {
            if (!IsWriting)
            {
                IsPreviewOnly = true;
            }

            LastChangeTimestamp = Stopwatch.GetTimestamp();
        }

        public void Write(double beat, double value, bool isContinuation = false)
        {
            if (Lane is null)
            {
                return;
            }

            IsPreviewOnly = false;
            if (!isContinuation)
            {
                LastChangeTimestamp = Stopwatch.GetTimestamp();
            }

            // Schleifensprung: den alten Abschnitt stehen lassen und neu ansetzen.
            if (IsWriting && beat < _lastWrittenBeat - 0.01)
            {
                _passStartBeat = double.NaN;
            }

            if (!IsWriting)
            {
                _passStartBeat = beat;
                _lastWrittenBeat = beat;
                if (_curveBefore is { PointCount: > 0 } && beat > 1e-6)
                {
                    AddPoint(beat - 1e-4, _curveBefore.ValueAt(beat - 1e-4));
                }

                RemoveOverwritten(beat - 1e-9, beat + 1e-9);
                AddPoint(beat, value);
                LastValue = value;
                return;
            }

            RemoveOverwritten(_lastWrittenBeat, beat);
            AutomationPoint? lastPoint = _writtenPoints.Count > 0 ? _writtenPoints[^1] : null;
            if (lastPoint is not null && beat - lastPoint.Beat < MinimumPointSpacingBeats)
            {
                if (Math.Abs(lastPoint.Value - value) > 1e-9 && lastPoint.Beat > _passStartBeat + 1e-9)
                {
                    lastPoint.Value = value;
                }
                else if (Math.Abs(lastPoint.Value - value) > 1e-9)
                {
                    AddPoint(beat, value);
                }
            }
            else if (lastPoint is null || Math.Abs(lastPoint.Value - value) > 1e-9 || beat - lastPoint.Beat >= 1.0)
            {
                AddPoint(beat, value);
            }

            _lastWrittenBeat = Math.Max(_lastWrittenBeat, beat);
            LastValue = value;
        }

        public void Finish(double beat, double returnBeats)
        {
            if (Lane is null || !IsWriting)
            {
                return;
            }

            double endBeat = Math.Max(beat, _lastWrittenBeat);
            RemoveOverwritten(_lastWrittenBeat, endBeat);
            AddPoint(endBeat, LastValue);
            if (returnBeats > 0.0 && _curveBefore is { PointCount: > 0 })
            {
                double returnBeat = endBeat + returnBeats;
                RemoveOverwritten(endBeat, returnBeat);
                AddPoint(returnBeat, _curveBefore.ValueAt(returnBeat));
            }

            _passStartBeat = double.NaN;
        }

        private void RemoveOverwritten(double fromBeat, double toBeat)
            => Lane!.Points.RemoveAll(point => point.Beat > fromBeat && point.Beat <= toBeat && !_writtenPoints.Contains(point));

        private void AddPoint(double beat, double value)
        {
            AutomationPoint point = new() { Beat = Math.Max(0.0, beat), Value = value };
            Lane!.Points.Add(point);
            _writtenPoints.Add(point);
        }
    }
}

/// <summary>Bedienter Regler: Kanal und Ziel.</summary>
public sealed class ControlTouchedEventArgs : EventArgs
{
    /// <summary>Erzeugt die Angaben.</summary>
    /// <param name="channelKey">Kanal („track:…“, „master“ …).</param>
    /// <param name="targetKey">Ziel („volume“, „pan“, „fx:…“, „mute“ …).</param>
    public ControlTouchedEventArgs(string channelKey, string targetKey)
    {
        ChannelKey = channelKey;
        TargetKey = targetKey;
    }

    /// <summary>Kanal.</summary>
    public string ChannelKey { get; }

    /// <summary>Ziel.</summary>
    public string TargetKey { get; }
}

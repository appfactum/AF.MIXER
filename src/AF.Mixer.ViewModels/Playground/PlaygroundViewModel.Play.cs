using System.Globalization;
using AF.Mixer.Engine.Playground;
using AF.Mixer.Model;

namespace AF.Mixer.ViewModels.Playground;

/// <summary>Spielfläche, MIDI-Keyboard, „Das war gut!“ und Rückblick.</summary>
public sealed partial class PlaygroundViewModel
{
    private const int MaximumCapturedNotes = 4_096;
    private const double CaptureHistoryBeats = 4.0 * 16.0;
    private const double MinimumCapturedLength = 0.125;
    private const double SixteenthBeats = 0.25;

    /// <summary>Tasten der Computertastatur für die Spielfläche (untere Reihe, dann obere; deutsches Layout).</summary>
    public static IReadOnlyList<string> ComputerKeys { get; } = ["Y", "X", "C", "V", "B", "N", "M", "A", "S", "D", "F", "G", "H", "J", "K"];

    private readonly Lock _captureLock = new();
    private readonly List<(Guid Body, int Note, double OnBeat, double OffBeat, float Velocity)> _captured = [];
    private PlaygroundBodyRuntime? _liveTarget;
    private Guid _liveTargetIdentifier;

    private void RebuildKeys()
    {
        Keys.Clear();
        PlaygroundBodyViewModel? body = SelectedBody;
        Volatile.Write(ref _liveTarget, body?.Runtime);
        _liveTargetIdentifier = body?.Identifier ?? Guid.Empty;
        if (body is null)
        {
            return;
        }

        CultureInfo culture = _localization.CurrentCulture;
        IReadOnlyList<PlaygroundPitch> pitches = body.IsDrumKit
            ? PlaygroundMusic.DrumPitches(culture)
            : PlaygroundMusic.ScalePitches(PlaygroundMusic.SurfaceBaseNote(body.Kind, KeyRoot, body.IsBass), KeyRoot, _keyIsMinor, culture);
        for (int index = 0; index < pitches.Count && index < ComputerKeys.Count; index++)
        {
            Keys.Add(new PlaygroundKeyViewModel(index, pitches[index], ComputerKeys[index]));
        }

        RefreshChordTones(-1);
    }

    // Tasten, die zum laufenden Akkord gehören, leuchten (Schlagzeug: keine).
    private void RefreshChordTones(int chordIndex)
    {
        if (SelectedBody is not { IsDrumKit: false })
        {
            foreach (PlaygroundKeyViewModel key in Keys)
            {
                key.IsChordTone = false;
            }

            return;
        }

        int degree = _definition.ChordDegrees.Count == 0 ? 0 : _definition.ChordDegrees[Math.Clamp(chordIndex, 0, _definition.ChordDegrees.Count - 1)];
        IReadOnlyList<int> classes = PlaygroundMusic.ChordPitchClasses(KeyRoot, _keyIsMinor, degree);
        foreach (PlaygroundKeyViewModel key in Keys)
        {
            key.IsChordTone = classes.Contains(key.Pitch.NoteNumber % 12);
        }
    }

    /// <summary>Spielt eine Taste der Spielfläche (Maus oder Computertastatur).</summary>
    /// <param name="index">Taste von links.</param>
    /// <param name="isOn">Gedrückt oder losgelassen.</param>
    /// <param name="velocity">Anschlag 0 … 1 (Höhe im Feld).</param>
    public void PlayKey(int index, bool isOn, double velocity = 0.85)
    {
        if ((uint)index >= (uint)Keys.Count)
        {
            return;
        }

        PlaygroundKeyViewModel key = Keys[index];
        if (key.IsPressed == isOn)
        {
            return;
        }

        key.IsPressed = isOn;
        HandleExternalNote(isOn, key.Pitch.NoteNumber, velocity);
    }

    /// <summary>Lässt alle gedrückten Tasten los (Fokus verloren, Körper gewechselt).</summary>
    public void ReleaseAllKeys()
    {
        foreach (PlaygroundKeyViewModel key in Keys.Where(key => key.IsPressed))
        {
            PlayKey(key.Index, false);
        }
    }

    /// <summary>
    /// Note vom MIDI-Keyboard (beliebiger Thread): spielt den gewählten Klangkörper und merkt sie für „Das war gut!“.
    /// </summary>
    public void HandleExternalNote(bool isOn, int noteNumber, double velocity)
    {
        PlaygroundBodyRuntime? target = Volatile.Read(ref _liveTarget);
        if (target is null || _attachedEngine is not { } engine)
        {
            return;
        }

        target.SendLiveNote(isOn, noteNumber, (float)velocity);
        double beat = engine.Playground.CurrentBeat;
        lock (_captureLock)
        {
            if (isOn)
            {
                _captured.Add((target.Identifier, noteNumber, beat, double.NaN, (float)Math.Clamp(velocity, 0.05, 1.0)));
                if (_captured.Count > MaximumCapturedNotes || (_captured.Count > 0 && beat - _captured[0].OnBeat > CaptureHistoryBeats * 2))
                {
                    _captured.RemoveAll(entry => beat - entry.OnBeat > CaptureHistoryBeats);
                }
            }
            else
            {
                int index = _captured.FindLastIndex(entry => entry.Body == target.Identifier && entry.Note == noteNumber && double.IsNaN(entry.OffBeat));
                if (index >= 0)
                {
                    _captured[index] = _captured[index] with { OffBeat = beat };
                }
            }
        }
    }

    /// <summary>
    /// „Das war gut!“: macht aus den zuletzt gespielten Takten des gewählten Körpers eine Schleife im ersten freien
    /// Platz, glättet das Timing leicht und schaltet sie ein (sie setzt am nächsten Takt ein).
    /// </summary>
    public void Capture()
    {
        if (SelectedBody is not { } body || _attachedEngine is not { } engine)
        {
            return;
        }

        double beat = engine.Playground.CurrentBeat;
        double bar = PlaygroundEngine.BeatsPerBar;
        // Kurz nach einem Taktanfang meint man die vollen Takte davor, sonst den laufenden Takt mit.
        double end = beat - (Math.Floor(beat / bar) * bar) < 1.0 ? Math.Floor(beat / bar) * bar : Math.Ceiling(beat / bar) * bar;
        double start = end - (CaptureBars * bar);
        List<NoteDefinition> notes = [];
        lock (_captureLock)
        {
            foreach ((Guid bodyIdentifier, int note, double onBeat, double offBeat, float velocity) in _captured)
            {
                if (bodyIdentifier != body.Identifier || onBeat < start - (SixteenthBeats / 2) || onBeat >= end)
                {
                    continue;
                }

                double off = double.IsNaN(offBeat) ? Math.Min(beat, end) : offBeat;
                double position = Math.Max(0.0, onBeat - start);
                double snapped = Math.Round(position / SixteenthBeats) * SixteenthBeats;
                position += (snapped - position) * 0.5;
                double length = Math.Max(MinimumCapturedLength, off - onBeat);
                notes.Add(new NoteDefinition
                {
                    StartBeat = Math.Clamp(position, 0.0, (CaptureBars * bar) - MinimumCapturedLength),
                    LengthBeats = length,
                    NoteNumber = note,
                    Velocity = velocity,
                });
            }
        }

        if (notes.Count == 0)
        {
            _context.ShowStatus(_localization["Play_NothingToCapture"]);
            return;
        }

        if (FirstEmptySlot(body) is not { } slot)
        {
            _context.ShowStatus(_localization["Play_NoFreeSlot"]);
            return;
        }

        DateTime now = DateTime.Now;
        PlaygroundSlotDefinition definition = slot.Definition;
        definition.Notes = [.. notes.OrderBy(note => note.StartBeat)];
        definition.Bars = CaptureBars;
        definition.Name = string.Format(_localization.CurrentCulture, _localization["Play_CapturedName"], now.ToString("t", _localization.CurrentCulture));
        definition.Source = PlaygroundSlotSource.Captured;
        definition.CreatedAt = now;
        definition.Swing = 0;
        definition.IsMuted = false;
        definition.FollowsChords = false;
        definition.IsActive = body.Definition.Slots.Count(candidate => candidate.IsActive) < PlaygroundDefinition.MaximumActiveSlots;
        SlotContentChanged(slot);
        _context.ShowStatus(string.Format(_localization.CurrentCulture, _localization["Play_Captured"], notes.Count, CaptureBars, slot.Index + 1));
    }

    /// <summary>Sichert die letzten 60 Sekunden des Spielplatzes als Clip auf der Spielplatz-Spur.</summary>
    public void SaveRetro()
    {
        if (_attachedEngine is not { } engine)
        {
            return;
        }

        (float[] left, float[] right) = engine.Playground.CopyRetro(PlaygroundEngine.RetroSeconds);
        float peak = 0f;
        foreach (float sample in left)
        {
            peak = MathF.Max(peak, MathF.Abs(sample));
        }

        if (left.Length == 0 || peak < 1e-4f)
        {
            _context.ShowStatus(_localization["Play_RetroEmpty"]);
            return;
        }

        // Stille am Anfang weglassen: der Clip beginnt kurz vor dem ersten Ton.
        int first = Array.FindIndex(left, sample => MathF.Abs(sample) > 1e-4f);
        int keepFrom = Math.Max(0, first - (int)(0.05 * engine.Playground.SampleRate));
        _context.SaveRetroClip(left[keepFrom..], right[keepFrom..], engine.Playground.SampleRate);
    }
}

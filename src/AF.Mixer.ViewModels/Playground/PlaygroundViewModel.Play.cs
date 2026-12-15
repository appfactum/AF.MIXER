using System.Collections.ObjectModel;
using System.Globalization;
using AF.Mixer.Engine.Playground;
using AF.Mixer.Model;

namespace AF.Mixer.ViewModels.Playground;

/// <summary>Spielfläche, MIDI-Keyboard, Loop-Aufnahme und Rückblick.</summary>
public sealed partial class PlaygroundViewModel
{
    /// <summary>Tasten der Computertastatur für die Spielfläche (untere Reihe, dann obere; deutsches Layout).</summary>
    public static IReadOnlyList<string> ComputerKeys { get; } = ["Y", "X", "C", "V", "B", "N", "M", "A", "S", "D", "F", "G", "H", "J", "K"];

    private PlaygroundBodyRuntime? _liveTarget;
    private Guid _liveTargetIdentifier;

    private void RebuildKeys()
    {
        Keys.Clear();
        PlaygroundBodyViewModel? body = SelectedBody;
        Volatile.Write(ref _liveTarget, body?.Runtime);
        _liveTargetIdentifier = body?.Identifier ?? Guid.Empty;
        if (body is null || body.IsAudio)
        {
            // Audio-Körper: keine Spielfläche (der Play-Bereich nimmt dort vom Mikrofon auf).
            attachLooper();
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
        attachLooper();
    }

    // Loop-Aufnahme an den gewählten Körper hängen; sie nimmt nur auf, solange der Play-Bereich zu sehen ist.
    private void attachLooper()
    {
        PlaygroundBodyViewModel? body = SelectedBody;
        bool isPlayArea = IsActive && SelectedTab == PlaygroundTab.Play;
        Looper.Attach(body is { IsAudio: false } ? body : null, isPlayArea, heightInSurface);
        attachAudioLooper(body is { IsAudio: true } ? body : null, isPlayArea);
    }

    // Höhe einer Note in den Kacheln: Lage ihrer Taste auf der Spielfläche (andere Noten nach Tonhöhe dazwischen).
    private double heightInSurface(int noteNumber)
    {
        ObservableCollection<PlaygroundKeyViewModel> keys = Keys;
        int count = keys.Count;
        if (count == 0)
        {
            return 0.5;
        }

        for (int index = 0; index < count; index++)
        {
            if (keys[index].Pitch.NoteNumber == noteNumber)
            {
                return (index + 0.5) / count;
            }
        }

        int lowest = keys[0].Pitch.NoteNumber;
        int highest = keys[count - 1].Pitch.NoteNumber;
        return highest <= lowest ? 0.5 : Math.Clamp((noteNumber - lowest + 0.5) / (highest - lowest + 1.0), 0.02, 0.98);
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
    /// Note vom MIDI-Keyboard oder der Spielfläche (beliebiger Thread): spielt den gewählten Klangkörper und nimmt sie
    /// in den Loop auf, solange der Play-Bereich zu sehen ist.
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
        if (isOn)
        {
            Looper.NoteOn(beat, noteNumber, (float)Math.Clamp(velocity, 0.05, 1.0));
        }
        else
        {
            Looper.NoteOff(beat, noteNumber);
        }
    }

    /// <summary>
    /// „Speichern“: schreibt den Loop des gewählten Körpers in den Ziel-Platz (gewählt oder erster freier), schaltet ihn
    /// ein (er setzt am nächsten Einsatzpunkt ein) und beginnt einen leeren Loop.
    /// </summary>
    public void SaveTake()
    {
        if (SelectedBody is not { } body)
        {
            return;
        }

        List<NoteDefinition> notes = Looper.TakeNotes();
        if (notes.Count == 0)
        {
            _context.ShowStatus(_localization["Play_NothingToCapture"]);
            return;
        }

        if ((uint)Looper.TargetIndex >= (uint)body.Slots.Count || body.Slots[Looper.TargetIndex].HasLoop)
        {
            _context.ShowStatus(_localization["Play_NoFreeSlot"]);
            return;
        }

        PlaygroundSlotViewModel slot = body.Slots[Looper.TargetIndex];
        DateTime now = DateTime.Now;
        PlaygroundSlotDefinition definition = slot.Definition;
        definition.Notes = notes;
        definition.Bars = Looper.BarCount;
        definition.Name = string.Format(_localization.CurrentCulture, _localization["Play_CapturedName"], now.ToString("t", _localization.CurrentCulture));
        definition.Source = PlaygroundSlotSource.Captured;
        definition.CreatedAt = now;
        definition.Swing = 0;
        definition.IsMuted = false;
        definition.FollowsChords = false;
        definition.IsActive = body.Definition.Slots.Count(candidate => candidate.IsActive) < PlaygroundDefinition.MaximumActiveSlots;
        Looper.Saved();
        SlotContentChanged(slot);
        _context.ShowStatus(string.Format(_localization.CurrentCulture, _localization["Play_Captured"], notes.Count, Looper.BarCount, slot.Index + 1));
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

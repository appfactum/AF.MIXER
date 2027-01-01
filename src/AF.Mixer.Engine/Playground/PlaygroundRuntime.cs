using System.Collections.Concurrent;
using AF.Mixer.Dsp;
using AF.Mixer.Dsp.Instruments;
using AF.Mixer.Engine.Audio;
using AF.Mixer.Model;

namespace AF.Mixer.Engine.Playground;

/// <summary>Eine Note einer Schleife, wie der Audio-Thread sie liest (unveränderlich).</summary>
/// <param name="StartBeat">Start ab Schleifenanfang in Schlägen (Swing schon eingerechnet).</param>
/// <param name="LengthBeats">Länge in Schlägen (Gleiten schon eingerechnet).</param>
/// <param name="NoteNumber">MIDI-Note.</param>
/// <param name="Velocity">Anschlag 0 … 1.</param>
/// <param name="Probability">Wahrscheinlichkeit 0 … 1.</param>
public readonly record struct PlaygroundPatternNote(double StartBeat, double LengthBeats, int NoteNumber, float Velocity, float Probability);

/// <summary>Eine Schleife, wie der Audio-Thread sie liest: Länge, Noten nach Start sortiert, Akkordfolge.</summary>
public sealed class PlaygroundPattern
{
    // Sechzehntel auf der „und“-Position werden beim Swing nach hinten geschoben.
    private const double SixteenthBeats = 0.25;
    private const double GlideOverlapBeats = 0.08;
    private const double MinimumLengthBeats = 0.02;

    /// <summary>Erzeugt die Schleife aus einem Platz des Fachs.</summary>
    public PlaygroundPattern(PlaygroundSlotDefinition slot)
    {
        ArgumentNullException.ThrowIfNull(slot);
        LengthBeats = slot.LengthBeats;
        FollowsChords = slot.FollowsChords;
        IsMuted = slot.IsMuted;
        double slotSwing = Math.Clamp(slot.Swing, 0.0, 0.5);
        HashSet<int> solo = slot.SoloNoteNumbers;
        List<NoteDefinition> ordered = [.. (slot.TrialNotes is { } trialNotes ? slot.Notes.Concat(trialNotes) : slot.Notes)
            .Where(note => !note.IsMuted && note.StartBeat < LengthBeats && (solo.Count == 0 || solo.Contains(note.NoteNumber)))
            .OrderBy(note => note.StartBeat)];
        List<PlaygroundPatternNote> notes = new(ordered.Count);
        for (int noteIndex = 0; noteIndex < ordered.Count; noteIndex++)
        {
            NoteDefinition note = ordered[noteIndex];
            double start = Math.Max(0.0, note.StartBeat);
            double sixteenth = start / SixteenthBeats;
            // Eigener Swing einer Drum-Zeile (50 … 75 %) geht vor.
            double swing = DrumRows.Find(slot.DrumRows, note.NoteNumber)?.SwingPercent is double rowSwing
                ? Math.Clamp((rowSwing - NoteTiming.StraightSwingPercent) / 50.0, 0.0, 0.5)
                : slotSwing;
            if (swing > 0.0 && Math.Abs(sixteenth - Math.Round(sixteenth)) < 1e-6 && ((long)Math.Round(sixteenth) % 2) == 1)
            {
                start += swing * SixteenthBeats;
            }

            double length = Math.Max(MinimumLengthBeats, note.LengthBeats);
            if (note.Glides)
            {
                // Gleiten: Die Note reicht in die nächste hinein; Mono-Synths mit Legato-Glide gleiten dann.
                double nextStart = noteIndex + 1 < ordered.Count ? ordered[noteIndex + 1].StartBeat : LengthBeats + ordered[0].StartBeat;
                length = Math.Max(length, nextStart - note.StartBeat + GlideOverlapBeats);
            }

            // Wirbel (Drum-Editor): die Note in gleich lange Schläge teilen, wie bei der Wiedergabe im Arrangement.
            int repeats = NoteTiming.RepeatCount(note);
            double repeatLength = length / repeats;
            for (int repeatIndex = 0; repeatIndex < repeats; repeatIndex++)
            {
                double repeatStart = start + (repeatIndex * repeatLength);
                double repeatDuration = repeatIndex == repeats - 1 ? repeatLength : Math.Max(MinimumLengthBeats, repeatLength * 0.9);
                notes.Add(new PlaygroundPatternNote(repeatStart, repeatDuration, Math.Clamp(note.NoteNumber, 0, 127), (float)Math.Clamp(note.Velocity, 0.0, 1.0), (float)Math.Clamp(note.Probability, 0.0, 1.0)));
            }
        }

        Notes = [.. notes];
    }

    /// <summary>Länge in Schlägen.</summary>
    public double LengthBeats { get; }

    /// <summary>Noten nach Start sortiert.</summary>
    public PlaygroundPatternNote[] Notes { get; }

    /// <summary>Transponiert mit der Akkordfolge.</summary>
    public bool FollowsChords { get; }

    /// <summary>Stumm.</summary>
    public bool IsMuted { get; }
}

/// <summary>
/// Ein Klangkörper zur Laufzeit: eigenes Instrument, Schleifen, gewünschte und laufende Plätze, Pegel. Der Bedien-Thread
/// setzt Wünsche (Plätze, Lage, Live-Noten); der Audio-Thread spielt sie taktgenau ab. Keine Allokation im Audio-Thread.
/// </summary>
public sealed class PlaygroundBodyRuntime
{
    /// <summary>Höchstzahl gleichzeitig klingender Schleifen-Noten je Körper.</summary>
    internal const int MaximumHeldNotes = 96;

    /// <summary>Höchstzahl der Ereignisse je Block.</summary>
    internal const int MaximumEventsPerBlock = 256;

    /// <summary>Platznummer, unter der die Noten der Loop-Aufnahme gehalten werden (hinter den acht Plätzen).</summary>
    internal const int TakeSlotIndex = PlaygroundDefinition.SlotCount;

    private readonly ConcurrentQueue<MidiEvent> _liveEvents = new();
    private PlaygroundPattern?[] _patterns = new PlaygroundPattern?[PlaygroundDefinition.SlotCount];
    private PlaygroundPattern? _takePattern;
    private PlaygroundAudioClip?[] _audioClips = new PlaygroundAudioClip?[PlaygroundDefinition.SlotCount];
    private PlaygroundAudioClip? _takeAudio;
    private int _desiredMask;
    private float _targetLeftGain;
    private float _targetRightGain;
    private float _peakLeft;
    private float _peakRight;
    private int _isStopRequested;

    /// <summary>Erzeugt den Körper mit einem vorbereiteten Instrument.</summary>
    /// <param name="identifier">Kennung des Klangkörpers.</param>
    /// <param name="instrument">Instrument (schon vorbereitet).</param>
    /// <param name="isDrumKit">True für Schlagzeug (folgt nie den Akkorden).</param>
    /// <param name="levelTrim">Pegelabgleich des Presets (linear).</param>
    public PlaygroundBodyRuntime(Guid identifier, IInstrument instrument, bool isDrumKit, float levelTrim)
    {
        ArgumentNullException.ThrowIfNull(instrument);
        Identifier = identifier;
        Instrument = instrument;
        IsDrumKit = isDrumKit;
        LevelTrim = levelTrim;
        Output.Configure(2);
    }

    /// <summary>Kennung des Klangkörpers.</summary>
    public Guid Identifier { get; }

    /// <summary>Instrument.</summary>
    public IInstrument Instrument { get; }

    /// <summary>Schlagzeug.</summary>
    public bool IsDrumKit { get; }

    /// <summary>Pegelabgleich des Presets.</summary>
    public float LevelTrim { get; }

    /// <summary>Einzelausgabe dieses Körpers (Aufnahmequelle einer Einzelspur).</summary>
    public LiveInputBuffer Output { get; } = new(2);

    /// <summary>Laufende Plätze (Bit je Platz), vom Audio-Thread gesetzt.</summary>
    public int ActiveMask => Volatile.Read(ref ActiveMaskField);

    /// <summary>Plätze, die beim nächsten Wechsel laufen werden (Bit je Platz); gleich <see cref="ActiveMask"/> = kein Wechsel.</summary>
    public int DesiredMask => Volatile.Read(ref _desiredMask);

    /// <summary>Schlag, an dem der nächste Wechsel stattfindet (NaN = keiner geplant).</summary>
    public double PendingSwitchBeat => Volatile.Read(ref PendingSwitchBeatField);

    /// <summary>Startschlag eines laufenden Platzes (für die Phase des Rings).</summary>
    public double SlotStartBeat(int slotIndex) => (uint)slotIndex < (uint)SlotStartBeats.Length ? Volatile.Read(ref SlotStartBeats[slotIndex]) : 0.0;

    /// <summary>Länge der Schleife eines Platzes in Schlägen (0 = leer).</summary>
    public double SlotLengthBeats(int slotIndex) => (uint)slotIndex < (uint)PlaygroundDefinition.SlotCount && Volatile.Read(ref _patterns)[slotIndex] is { } pattern ? pattern.LengthBeats : 0.0;

    /// <summary>Höchster Pegel links seit der letzten Abfrage (setzt zurück).</summary>
    public float TakePeakLeft() => Interlocked.Exchange(ref _peakLeft, 0f);

    /// <summary>Höchster Pegel rechts seit der letzten Abfrage (setzt zurück).</summary>
    public float TakePeakRight() => Interlocked.Exchange(ref _peakRight, 0f);

    /// <summary>Ersetzt die Schleifen aller Plätze (Bedien-Thread); laufende Plätze spielen die neue Fassung ab ihrer Stelle weiter.</summary>
    public void SetPatterns(IReadOnlyList<PlaygroundPattern?> patterns)
    {
        ArgumentNullException.ThrowIfNull(patterns);
        PlaygroundPattern?[] copy = new PlaygroundPattern?[PlaygroundDefinition.SlotCount];
        for (int slotIndex = 0; slotIndex < copy.Length && slotIndex < patterns.Count; slotIndex++)
        {
            copy[slotIndex] = patterns[slotIndex];
        }

        Volatile.Write(ref _patterns, copy);
    }

    /// <summary>
    /// Setzt die Loop-Aufnahme des Play-Bereichs (null: keine). Sie läuft unabhängig von den Plätzen ab Schlag 0 im
    /// Raster ihrer Länge immer wieder durch, solange sie gesetzt ist.
    /// </summary>
    public void SetTakePattern(PlaygroundPattern? pattern) => Volatile.Write(ref _takePattern, pattern);

    /// <summary>
    /// Ersetzt die Audio-Loops der Plätze (Bedien- oder Hintergrund-Thread; Audio-Körper). Ein Platz ohne fertigen Clip
    /// bleibt still, bis er da ist; laufende Plätze spielen die neue Fassung ab ihrer Stelle weiter.
    /// </summary>
    public void SetAudioClip(int slotIndex, PlaygroundAudioClip? clip)
    {
        if ((uint)slotIndex >= (uint)PlaygroundDefinition.SlotCount)
        {
            return;
        }

        // Kopieren statt Ändern: Der Audio-Thread sieht immer einen vollständigen Stand.
        lock (_audioClipLock)
        {
            PlaygroundAudioClip?[] copy = (PlaygroundAudioClip?[])Volatile.Read(ref _audioClips).Clone();
            copy[slotIndex] = clip;
            Volatile.Write(ref _audioClips, copy);
        }
    }

    /// <summary>Audio-Loop eines Platzes (null = keiner oder noch nicht gerechnet).</summary>
    public PlaygroundAudioClip? AudioClip(int slotIndex) => (uint)slotIndex < (uint)PlaygroundDefinition.SlotCount ? Volatile.Read(ref _audioClips)[slotIndex] : null;

    /// <summary>Setzt die Mikrofon-Aufnahme des Play-Bereichs (null: keine); sie läuft ab Schlag 0 im Raster ihrer Länge.</summary>
    public void SetTakeAudio(PlaygroundAudioClip? clip) => Volatile.Write(ref _takeAudio, clip);

    /// <summary>Setzt die gewünschten Plätze (Bit je Platz); sie wechseln am nächsten Einsatzpunkt.</summary>
    public void SetDesiredMask(int mask) => Volatile.Write(ref _desiredMask, mask & ((1 << PlaygroundDefinition.SlotCount) - 1));

    /// <summary>Setzt die Ziel-Verstärkung links und rechts (Lage, Tiefe, Lautstärke); der Audio-Thread gleitet dorthin.</summary>
    public void SetTargetGains(float leftGain, float rightGain)
    {
        Volatile.Write(ref _targetLeftGain, leftGain);
        Volatile.Write(ref _targetRightGain, rightGain);
    }

    /// <summary>Spielt eine Note sofort (Spielfläche, MIDI-Keyboard).</summary>
    public void SendLiveNote(bool isNoteOn, int noteNumber, float velocity)
        => _liveEvents.Enqueue(new MidiEvent(0, isNoteOn ? MidiEventType.NoteOn : MidiEventType.NoteOff, Math.Clamp(noteNumber, 0, 127), isNoteOn ? Math.Clamp(velocity, 0f, 1f) : 0f));

    /// <summary>
    /// Übernimmt laufende Plätze und ihre Startschläge eines Vorgängers (neues Instrument, gleiche Schleifen): Aufruf,
    /// bevor dieser Körper der Engine übergeben wird.
    /// </summary>
    public void AdoptPlaybackStateFrom(PlaygroundBodyRuntime previous)
    {
        ArgumentNullException.ThrowIfNull(previous);
        Volatile.Write(ref ActiveMaskField, previous.ActiveMask);
        for (int slotIndex = 0; slotIndex < SlotStartBeats.Length; slotIndex++)
        {
            Volatile.Write(ref SlotStartBeats[slotIndex], previous.SlotStartBeat(slotIndex));
        }
    }

    /// <summary>Beendet alle Schleifen-Noten sofort (Bedien-Thread; wirkt im nächsten Block).</summary>
    public void RequestStop() => Volatile.Write(ref _isStopRequested, 1);

    // ===== Zustand des Audio-Threads =====
    internal int ActiveMaskField;
    internal double PendingSwitchBeatField = double.NaN;
    internal readonly double[] SlotStartBeats = new double[PlaygroundDefinition.SlotCount];
    internal readonly int[] HeldNotes = new int[MaximumHeldNotes];
    internal readonly double[] HeldOffBeats = new double[MaximumHeldNotes];
    internal readonly int[] HeldSlots = new int[MaximumHeldNotes];
    internal int HeldCount;
    internal readonly MidiEvent[] Events = new MidiEvent[MaximumEventsPerBlock];
    internal int EventCount;
    internal float CurrentLeftGain;
    internal float CurrentRightGain;
    internal float[] ScratchLeft = [];
    internal float[] ScratchRight = [];

    internal PlaygroundPattern?[] Patterns => Volatile.Read(ref _patterns);

    internal PlaygroundPattern? TakePattern => Volatile.Read(ref _takePattern);

    internal PlaygroundAudioClip?[] AudioClips => Volatile.Read(ref _audioClips);

    internal PlaygroundAudioClip? TakeAudio => Volatile.Read(ref _takeAudio);

    // Pegel je Audio-Platz (acht Plätze und die Aufnahme) für weiche Ein- und Ausblenden (Audio-Thread).
    internal readonly float[] AudioSlotGains = new float[PlaygroundDefinition.SlotCount + 1];
    private readonly Lock _audioClipLock = new();

    // Zuletzt gespielte Fassung der Loop-Aufnahme (Audio-Thread): endet die Aufnahme, verstummen ihre Noten.
    internal PlaygroundPattern? PlayedTakePattern;

    internal float TargetLeftGain => Volatile.Read(ref _targetLeftGain);

    internal float TargetRightGain => Volatile.Read(ref _targetRightGain);

    internal bool TakeStopRequest() => Interlocked.Exchange(ref _isStopRequested, 0) != 0;

    internal bool TryDequeueLiveEvent(out MidiEvent midiEvent) => _liveEvents.TryDequeue(out midiEvent);

    internal void ReportPeaks(float left, float right)
    {
        if (left > Volatile.Read(ref _peakLeft))
        {
            Volatile.Write(ref _peakLeft, left);
        }

        if (right > Volatile.Read(ref _peakRight))
        {
            Volatile.Write(ref _peakRight, right);
        }
    }

    internal void EnsureScratch(int frameCount)
    {
        if (ScratchLeft.Length < frameCount)
        {
            ScratchLeft = new float[frameCount];
            ScratchRight = new float[frameCount];
        }
    }
}

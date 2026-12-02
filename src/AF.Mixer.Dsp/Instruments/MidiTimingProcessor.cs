namespace AF.Mixer.Dsp.Instruments;

/// <summary>Richtung, in der ein Akkord angeschlagen wird.</summary>
public enum StrumDirection
{
    /// <summary>Von unten nach oben (tiefster Ton zuerst).</summary>
    Up,

    /// <summary>Von oben nach unten.</summary>
    Down,

    /// <summary>Abwechselnd ab und auf, wie mit dem Plektrum.</summary>
    Alternate,
}

/// <summary>Groove-Vorlage: wohin die Sechzehntel eines Takts rücken und wie stark sie betont werden.</summary>
public enum GrooveTemplate
{
    /// <summary>Achtel-Swing: die „Und“ rückt nach hinten (voll = Triole).</summary>
    Swing8,

    /// <summary>Sechzehntel-Swing: jede zweite Sechzehntel rückt nach hinten.</summary>
    Swing16,

    /// <summary>Shuffle: Achtel-Swing mit betonten Zählzeiten.</summary>
    Shuffle,

    /// <summary>Zurückgelehnt: 2 und 4 kommen einen Hauch zu spät und sind betont.</summary>
    LaidBack,

    /// <summary>Funk: leichter Sechzehntel-Swing, die 1 stark, Zwischentöne leise.</summary>
    Funk,

    /// <summary>Backbeat: nur Betonung auf 2 und 4, kein Verschieben.</summary>
    Backbeat,
}

/// <summary>Einstellungen für Humanizer, Groove und das Anschlagen von Akkorden (unveränderlich; als Ganzes ausgetauscht).</summary>
/// <param name="IsHumanizerEnabled">Humanizer ein.</param>
/// <param name="HumanizeTimingMilliseconds">Größte zufällige Verspätung eines Tons, 0 … 50 ms.</param>
/// <param name="HumanizeVelocity">Zufällige Anschlag-Abweichung 0 … 1 (1 = ±30 %).</param>
/// <param name="HumanizeLength">Zufällig längere Töne 0 … 1 (1 = bis 60 ms).</param>
/// <param name="IsGrooveEnabled">Groove ein.</param>
/// <param name="Groove">Vorlage.</param>
/// <param name="GrooveAmount">Stärke des Verschiebens 0 … 1.</param>
/// <param name="GrooveAccent">Stärke der Betonung 0 … 1.</param>
/// <param name="StrumMilliseconds">Abstand zwischen den Tönen eines Akkords, 0 … 120 ms (0 = gleichzeitig).</param>
/// <param name="Strum">Richtung des Anschlags.</param>
public sealed record MidiTimingSettings(
    bool IsHumanizerEnabled,
    double HumanizeTimingMilliseconds,
    double HumanizeVelocity,
    double HumanizeLength,
    bool IsGrooveEnabled,
    GrooveTemplate Groove,
    double GrooveAmount,
    double GrooveAccent,
    double StrumMilliseconds,
    StrumDirection Strum)
{
    /// <summary>Alles aus.</summary>
    public static MidiTimingSettings Neutral { get; } = new(false, 0.0, 0.0, 0.0, false, GrooveTemplate.Swing8, 0.0, 0.0, 0.0, StrumDirection.Up);

    /// <summary>True, wenn irgendetwas Töne verschiebt oder ihren Anschlag ändert.</summary>
    public bool IsActive => IsHumanizerEnabled || IsGrooveEnabled || StrumMilliseconds > 0.0;
}

/// <summary>Ein Ton, wie ihn Humanizer und Groove verändert haben – für die Displays.</summary>
/// <param name="Serial">Laufende Nummer (0 = leer).</param>
/// <param name="Step">Sechzehntel im Takt 0 … 15 oder −1 ohne Raster (angehaltene Wiedergabe).</param>
/// <param name="HumanizeMilliseconds">Zufällige Verspätung.</param>
/// <param name="GrooveSteps">Verschiebung durch den Groove in Sechzehnteln.</param>
/// <param name="StrumMilliseconds">Verspätung durch das Anschlagen des Akkords.</param>
/// <param name="VelocityBefore">Anschlag vorher 0 … 1.</param>
/// <param name="VelocityAfter">Anschlag nachher 0 … 1.</param>
public readonly record struct TimedNote(long Serial, int Step, float HumanizeMilliseconds, float GrooveSteps, float StrumMilliseconds, float VelocityBefore, float VelocityAfter);

/// <summary>
/// Verschiebt Töne in der Zeit, nach den MIDI-Effekten und vor dem Arpeggiator: Akkorde anschlagen (Strumming),
/// Groove (Swing und Betonung nach einer Vorlage, am Raster der Wiedergabe) und Humanizer (kleine zufällige
/// Abweichungen). In Echtzeit kann ein Ton nur später kommen, nie früher – alle Verschiebungen gehen nach hinten.
/// Das Ende eines Tons wandert mit seinem Anfang mit, damit die Länge bleibt. Ohne Allokation (Audio-Thread).
/// </summary>
public sealed class MidiTimingProcessor
{
    /// <summary>So viele Töne merkt sich die Anzeige.</summary>
    public const int RecentNoteCount = 32;

    /// <summary>Sechzehntel je Takt der Groove-Vorlagen.</summary>
    public const int StepsPerBar = 16;

    private const int QueueCapacity = 512;
    private const int KeyCount = 16 * 128;
    private const int MaximumChordSize = 16;

    // Verschiebung je Sechzehntel im Takt, in Sechzehnteln (voll aufgedreht).
    private static readonly double[][] TimingTemplates =
    [
        [0, 0, 0.667, 0.667, 0, 0, 0.667, 0.667, 0, 0, 0.667, 0.667, 0, 0, 0.667, 0.667],
        [0, 0.333, 0, 0.333, 0, 0.333, 0, 0.333, 0, 0.333, 0, 0.333, 0, 0.333, 0, 0.333],
        [0, 0, 0.667, 0.667, 0, 0, 0.667, 0.667, 0, 0, 0.667, 0.667, 0, 0, 0.667, 0.667],
        [0, 0.08, 0.05, 0.1, 0.22, 0.08, 0.05, 0.1, 0, 0.08, 0.05, 0.1, 0.22, 0.08, 0.05, 0.1],
        [0, 0.2, 0, 0.2, 0, 0.2, 0, 0.2, 0, 0.2, 0, 0.2, 0, 0.2, 0, 0.2],
        [0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0],
    ];

    // Betonung je Sechzehntel im Takt als Faktor (voll aufgedreht).
    private static readonly double[][] AccentTemplates =
    [
        [1.1, 0.8, 0.9, 0.8, 1.0, 0.8, 0.9, 0.8, 1.05, 0.8, 0.9, 0.8, 1.0, 0.8, 0.9, 0.8],
        [1.1, 0.75, 0.95, 0.75, 1.0, 0.75, 0.95, 0.75, 1.05, 0.75, 0.95, 0.75, 1.0, 0.75, 0.95, 0.75],
        [1.2, 0.65, 0.85, 0.65, 1.1, 0.65, 0.85, 0.65, 1.15, 0.65, 0.85, 0.65, 1.1, 0.65, 0.85, 0.65],
        [0.95, 0.75, 0.85, 0.75, 1.2, 0.75, 0.85, 0.75, 0.95, 0.75, 0.85, 0.75, 1.2, 0.75, 0.85, 0.8],
        [1.25, 0.6, 0.8, 0.9, 0.95, 0.6, 0.85, 0.7, 1.05, 0.6, 0.8, 0.9, 0.95, 0.6, 0.9, 0.75],
        [0.9, 0.85, 0.9, 0.85, 1.25, 0.85, 0.9, 0.85, 0.9, 0.85, 0.9, 0.85, 1.25, 0.85, 0.9, 0.85],
    ];

    private readonly MidiEvent[] _queue = new MidiEvent[QueueCapacity];
    private readonly long[] _queueDue = new long[QueueCapacity];

    // Je Taste (Kanal · 128 + Note) die Verspätung ihres letzten Anschlags in Samples (für das Loslassen), −1 = keine.
    private readonly int[] _noteDelays = new int[KeyCount];
    private readonly TimedNote[] _recentNotes = new TimedNote[RecentNoteCount];
    private int _queueCount;
    private long _clock;
    private long _noteSerial;
    private uint _randomState = 0x9E3779B9;
    private bool _nextStrumIsDown;
    private int _delayedKeyCount;

    /// <summary>Legt den Prozessor an.</summary>
    public MidiTimingProcessor() => Array.Fill(_noteDelays, -1);

    /// <summary>True, solange Ereignisse warten oder Töne mit Verspätung klingen (dann muss weiter verarbeitet werden).</summary>
    public bool HasPending => _queueCount > 0 || _delayedKeyCount > 0;

    /// <summary>Laufende Nummer des zuletzt verarbeiteten Tons (für die Anzeige; beliebiger Thread).</summary>
    public long NoteSerial => Volatile.Read(ref _noteSerial);

    /// <summary>Verschiebung eines Sechzehntels im Takt in Sechzehnteln bei voller Stärke (für die Anzeige).</summary>
    public static double TimingOf(GrooveTemplate template, int step) => TimingTemplates[TemplateIndex(template)][((step % StepsPerBar) + StepsPerBar) % StepsPerBar];

    /// <summary>Betonung eines Sechzehntels im Takt als Faktor bei voller Stärke (für die Anzeige).</summary>
    public static double AccentOf(GrooveTemplate template, int step) => AccentTemplates[TemplateIndex(template)][((step % StepsPerBar) + StepsPerBar) % StepsPerBar];

    /// <summary>Kopiert die zuletzt verarbeiteten Töne, den neuesten zuerst (für die Anzeige; beliebiger Thread).</summary>
    public int CopyRecentNotes(Span<TimedNote> destination)
    {
        long newest = Volatile.Read(ref _noteSerial);
        int count = 0;
        for (long serial = newest; serial > 0 && serial > newest - RecentNoteCount && count < destination.Length; serial--)
        {
            TimedNote note = _recentNotes[serial % RecentNoteCount];
            if (note.Serial == serial)
            {
                destination[count++] = note;
            }
        }

        return count;
    }

    /// <summary>Vergisst alle wartenden Ereignisse und Verspätungen (nach „alle Töne aus“).</summary>
    public void Reset()
    {
        _queueCount = 0;
        _delayedKeyCount = 0;
        Array.Fill(_noteDelays, -1);
    }

    /// <summary>
    /// Verarbeitet die Ereignisse eines Blocks und gibt die fälligen in der Reihenfolge ihrer Zeit aus.
    /// <paramref name="startBeat"/> und <paramref name="isPlaying"/> bestimmen das Raster des Grooves.
    /// </summary>
    public int Process(ReadOnlySpan<MidiEvent> input, int frameCount, MidiTimingSettings settings, double sampleRate, double samplesPerBeat, double startBeat, bool isPlaying, Span<MidiEvent> output)
    {
        ArgumentNullException.ThrowIfNull(settings);
        Span<int> chordOrder = stackalloc int[MaximumChordSize];
        double strumSamples = Math.Clamp(settings.StrumMilliseconds, 0.0, 120.0) * 0.001 * sampleRate;
        int index = 0;
        while (index < input.Length)
        {
            ref readonly MidiEvent midiEvent = ref input[index];
            if (midiEvent.EventType == MidiEventType.NoteOn && midiEvent.Velocity > 0f)
            {
                // Gleichzeitige Anschläge bilden einen Akkord: sie werden gemeinsam nach Tonhöhe gereiht.
                int groupLength = 1;
                while (index + groupLength < input.Length && groupLength < MaximumChordSize
                    && input[index + groupLength].EventType == MidiEventType.NoteOn && input[index + groupLength].Velocity > 0f
                    && input[index + groupLength].SampleOffset == midiEvent.SampleOffset && input[index + groupLength].Channel == midiEvent.Channel)
                {
                    groupLength++;
                }

                bool isStrummed = strumSamples > 0.0 && groupLength > 1;
                bool isDownStroke = settings.Strum == StrumDirection.Down || (settings.Strum == StrumDirection.Alternate && _nextStrumIsDown);
                if (isStrummed)
                {
                    RankByPitch(input.Slice(index, groupLength), chordOrder, isDownStroke);
                    _nextStrumIsDown = !_nextStrumIsDown;
                }

                for (int member = 0; member < groupLength; member++)
                {
                    double strumDelay = isStrummed ? chordOrder[member] * strumSamples : 0.0;
                    EnqueueNoteOn(in input[index + member], settings, sampleRate, samplesPerBeat, startBeat, isPlaying, strumDelay);
                }

                index += groupLength;
                continue;
            }

            switch (midiEvent.EventType)
            {
                case MidiEventType.NoteOn:
                case MidiEventType.NoteOff:
                {
                    int key = ((midiEvent.Channel & 15) * 128) + Math.Clamp(midiEvent.NoteNumber, 0, 127);
                    int delay = _noteDelays[key];
                    if (delay >= 0)
                    {
                        _noteDelays[key] = -1;
                        _delayedKeyCount = Math.Max(0, _delayedKeyCount - 1);
                    }

                    Enqueue(in midiEvent, Math.Max(0, delay));
                    break;
                }

                case MidiEventType.AllNotesOff:
                    Reset();
                    Enqueue(in midiEvent, 0);
                    break;

                default:
                    Enqueue(in midiEvent, 0);
                    break;
            }

            index++;
        }

        // Fällige Ereignisse ausgeben (die Warteschlange ist nach Zeit geordnet).
        long blockEnd = _clock + frameCount;
        int written = 0;
        int emitted = 0;
        while (emitted < _queueCount && _queueDue[emitted] < blockEnd && written < output.Length)
        {
            int offset = (int)Math.Clamp(_queueDue[emitted] - _clock, 0, Math.Max(0, frameCount - 1));
            output[written++] = _queue[emitted] with { SampleOffset = offset };
            emitted++;
        }

        if (emitted > 0)
        {
            Array.Copy(_queue, emitted, _queue, 0, _queueCount - emitted);
            Array.Copy(_queueDue, emitted, _queueDue, 0, _queueCount - emitted);
            _queueCount -= emitted;
        }

        _clock = blockEnd;
        return written;
    }

    private static int TemplateIndex(GrooveTemplate template) => Math.Clamp((int)template, 0, TimingTemplates.Length - 1);

    // Rang jedes Tons im Akkord: 0 = wird zuerst angeschlagen.
    private static void RankByPitch(ReadOnlySpan<MidiEvent> chord, Span<int> ranks, bool isDownStroke)
    {
        for (int member = 0; member < chord.Length; member++)
        {
            int rank = 0;
            for (int other = 0; other < chord.Length; other++)
            {
                int difference = chord[other].NoteNumber - chord[member].NoteNumber;
                if (isDownStroke ? difference > 0 || (difference == 0 && other < member) : difference < 0 || (difference == 0 && other < member))
                {
                    rank++;
                }
            }

            ranks[member] = rank;
        }
    }

    private void EnqueueNoteOn(in MidiEvent midiEvent, MidiTimingSettings settings, double sampleRate, double samplesPerBeat, double startBeat, bool isPlaying, double strumDelay)
    {
        double delay = strumDelay;
        double velocity = Math.Clamp(midiEvent.Velocity, 0f, 1f);
        int step = -1;
        double grooveSteps = 0.0;
        if (settings.IsGrooveEnabled && isPlaying && samplesPerBeat > 0.0)
        {
            // Nur Töne nahe am Sechzehntel-Raster folgen dem Groove; frei gespielte Zwischentöne bleiben, wo sie sind.
            double stepPosition = (startBeat + (midiEvent.SampleOffset / samplesPerBeat)) * 4.0;
            double nearest = Math.Round(stepPosition);
            if (Math.Abs(stepPosition - nearest) <= 0.25)
            {
                step = (int)(((nearest % StepsPerBar) + StepsPerBar) % StepsPerBar);
                int template = TemplateIndex(settings.Groove);
                grooveSteps = TimingTemplates[template][step] * Math.Clamp(settings.GrooveAmount, 0.0, 1.0);
                delay += grooveSteps * samplesPerBeat / 4.0;
                velocity *= 1.0 + ((AccentTemplates[template][step] - 1.0) * Math.Clamp(settings.GrooveAccent, 0.0, 1.0));
            }
        }

        double humanizeMilliseconds = 0.0;
        double lengthSamples = 0.0;
        if (settings.IsHumanizerEnabled)
        {
            humanizeMilliseconds = NextRandom() * Math.Clamp(settings.HumanizeTimingMilliseconds, 0.0, 50.0);
            delay += humanizeMilliseconds * 0.001 * sampleRate;
            velocity *= 1.0 + (((NextRandom() * 2.0) - 1.0) * Math.Clamp(settings.HumanizeVelocity, 0.0, 1.0) * 0.3);
            lengthSamples = NextRandom() * Math.Clamp(settings.HumanizeLength, 0.0, 1.0) * 0.06 * sampleRate;
        }

        float shapedVelocity = (float)Math.Clamp(velocity, 1.0 / 127.0, 1.0);
        int delaySamples = (int)Math.Round(delay);
        int key = ((midiEvent.Channel & 15) * 128) + Math.Clamp(midiEvent.NoteNumber, 0, 127);
        if (_noteDelays[key] < 0)
        {
            _delayedKeyCount++;
        }

        // Das Loslassen kommt um dieselbe Zeit später (plus die zufällige Verlängerung).
        _noteDelays[key] = delaySamples + (int)Math.Round(lengthSamples);
        Enqueue(midiEvent with { Velocity = shapedVelocity }, delaySamples);

        long serial = _noteSerial + 1;
        _recentNotes[serial % RecentNoteCount] = new TimedNote(
            serial, step, (float)humanizeMilliseconds, (float)grooveSteps, (float)(strumDelay / sampleRate * 1_000.0), midiEvent.Velocity, shapedVelocity);
        Volatile.Write(ref _noteSerial, serial);
    }

    // Reiht ein Ereignis nach seiner Zeit ein; gleiche Zeiten bleiben in der Reihenfolge ihres Eintreffens.
    private void Enqueue(in MidiEvent midiEvent, int delaySamples)
    {
        if (_queueCount >= QueueCapacity)
        {
            // Voll (sehr dichte Passagen mit langer Verspätung): das älteste Ereignis macht Platz.
            Array.Copy(_queue, 1, _queue, 0, _queueCount - 1);
            Array.Copy(_queueDue, 1, _queueDue, 0, _queueCount - 1);
            _queueCount--;
        }

        long due = _clock + Math.Max(0, midiEvent.SampleOffset) + delaySamples;
        int position = _queueCount;
        while (position > 0 && _queueDue[position - 1] > due)
        {
            _queue[position] = _queue[position - 1];
            _queueDue[position] = _queueDue[position - 1];
            position--;
        }

        _queue[position] = midiEvent;
        _queueDue[position] = due;
        _queueCount++;
    }

    private double NextRandom()
    {
        _randomState ^= _randomState << 13;
        _randomState ^= _randomState >> 17;
        _randomState ^= _randomState << 5;
        return _randomState / (double)uint.MaxValue;
    }
}

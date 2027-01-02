namespace AF.Mixer.Dsp.Instruments;

/// <summary>Akkord-Art des MIDI-Effekts.</summary>
public enum MidiChordMode
{
    /// <summary>Kein Akkord (nur die gespielte Note).</summary>
    Off,

    /// <summary>Dur-Dreiklang (0, 4, 7).</summary>
    Major,

    /// <summary>Moll-Dreiklang (0, 3, 7).</summary>
    Minor,

    /// <summary>Quinte mit Oktave (Power-Chord: 0, 7, 12).</summary>
    Power,

    /// <summary>Oktave (0, 12).</summary>
    Octave,

    /// <summary>Quartvorhalt (0, 5, 7).</summary>
    Suspended4,

    /// <summary>Dreiklang aus der Tonart (Terzen der Skala auf der gespielten Stufe).</summary>
    DiatonicTriad,

    /// <summary>Vierklang aus der Tonart (Septakkord der Stufe).</summary>
    DiatonicSeventh,
}

/// <summary>Einstellungen der MIDI-Effekte einer Spur (unveränderlich; als Ganzes ausgetauscht).</summary>
/// <param name="IsEnabled">Ein.</param>
/// <param name="TransposeSemitones">Transponieren in Halbtönen (−24 … +24).</param>
/// <param name="Chord">Akkord pro Note.</param>
/// <param name="IsScaleLocked">Noten auf die Tonart einrasten (nächster Skalenton).</param>
/// <param name="KeyRootPitchClass">Grundton der Tonart (0 = C).</param>
/// <param name="KeyIsMinor">Moll statt Dur.</param>
/// <param name="VelocityCurve">Anschlagkurve −1 (weicher, mehr Mitte) … +1 (härter, mehr Kontrast).</param>
/// <param name="VelocityRandom">Zufällige Abweichung 0 … 1 (Anteil von ±0,25).</param>
/// <param name="VelocityMinimum">Kleinster Anschlag 0 … 1 (der Bereich 0 … 1 wird auf Minimum … Maximum abgebildet).</param>
/// <param name="VelocityMaximum">Größter Anschlag 0 … 1.</param>
public sealed record MidiEffectSettings(
    bool IsEnabled,
    int TransposeSemitones,
    MidiChordMode Chord,
    bool IsScaleLocked,
    int KeyRootPitchClass,
    bool KeyIsMinor,
    double VelocityCurve,
    double VelocityRandom,
    double VelocityMinimum,
    double VelocityMaximum)
{
    /// <summary>Ausgeschaltet.</summary>
    public static MidiEffectSettings Disabled { get; } = new(false, 0, MidiChordMode.Off, false, 0, false, 0.0, 0.0, 0.0, 1.0);
}

/// <summary>
/// MIDI-Effekte vor dem Instrument (und vor dem Arpeggiator): Transponieren, Einrasten auf die Tonart, Akkorde und
/// Anschlag (Kurve, Zufall, Grenzen). Merkt sich zu jeder gedrückten Taste die erzeugten Noten, damit das Loslassen
/// genau diese beendet – auch wenn die Einstellungen inzwischen geändert wurden. Zählt gleiche Ausgangsnoten mehrerer
/// Tasten mit, damit eine geteilte Note erst mit der letzten Taste endet. Ohne Allokation (Audio-Thread).
/// </summary>
public sealed class MidiEffectProcessor
{
    /// <summary>Höchstens so viele Noten pro gedrückter Taste.</summary>
    public const int MaximumNotesPerKey = 4;

    private const int KeyCount = 16 * 128;
    private static readonly int[] MajorScale = [0, 2, 4, 5, 7, 9, 11];
    private static readonly int[] MinorScale = [0, 2, 3, 5, 7, 8, 10];

    // Pro Eingangstaste (Kanal · 128 + Note) die Ausgangsnoten, −1 = frei.
    private readonly short[] _mappedNotes = new short[KeyCount * MaximumNotesPerKey];
    private readonly byte[] _outputCounts = new byte[KeyCount];
    private readonly bool[] _isKeyMapped = new bool[KeyCount];
    private uint _randomState = 0x2545F491;
    private int _heldKeyCount;
    private int _lastInputNote = -1;
    private float _lastInputVelocity;
    private float _lastOutputVelocity;
    private int _noteOnSerial;

    /// <summary>Legt den Prozessor an.</summary>
    public MidiEffectProcessor() => Array.Fill(_mappedNotes, (short)-1);

    /// <summary>
    /// Verarbeitet die Ereignisse eines Blocks. Gibt die Anzahl der geschriebenen Ereignisse zurück
    /// (<paramref name="output"/> muss mindestens <see cref="MaximumNotesPerKey"/> × Eingang fassen).
    /// </summary>
    public int Process(ReadOnlySpan<MidiEvent> input, MidiEffectSettings settings, Span<MidiEvent> output)
    {
        int written = 0;
        Span<int> notes = stackalloc int[MaximumNotesPerKey];
        foreach (ref readonly MidiEvent midiEvent in input)
        {
            int channel = midiEvent.Channel & 15;
            switch (midiEvent.EventType)
            {
                case MidiEventType.NoteOn when settings.IsEnabled:
                {
                    int key = (channel * 128) + Math.Clamp(midiEvent.NoteNumber, 0, 127);
                    written += ReleaseKey(key, midiEvent.SampleOffset, channel, output[written..]);
                    int count = MapNote(midiEvent.NoteNumber, settings, notes);
                    float velocity = ShapeVelocity(midiEvent.Velocity, settings);
                    for (int index = 0; index < count; index++)
                    {
                        if (written >= output.Length)
                        {
                            break;
                        }

                        int outputKey = (channel * 128) + notes[index];
                        _outputCounts[outputKey] = (byte)Math.Min(255, _outputCounts[outputKey] + 1);
                        _mappedNotes[(key * MaximumNotesPerKey) + index] = (short)notes[index];
                        output[written++] = midiEvent with { NoteNumber = notes[index], Velocity = velocity };
                    }

                    _isKeyMapped[key] = true;
                    _heldKeyCount++;
                    Volatile.Write(ref _lastInputNote, midiEvent.NoteNumber);
                    Volatile.Write(ref _lastInputVelocity, midiEvent.Velocity);
                    Volatile.Write(ref _lastOutputVelocity, velocity);
                    Volatile.Write(ref _noteOnSerial, unchecked(_noteOnSerial + 1));
                    break;
                }

                case MidiEventType.NoteOn:
                {
                    // Ausgeschaltet: noch gemerkte Töne dieser Taste zuerst beenden, dann unverändert weitergeben.
                    int key = (channel * 128) + Math.Clamp(midiEvent.NoteNumber, 0, 127);
                    written += ReleaseKey(key, midiEvent.SampleOffset, channel, output[written..]);
                    if (written < output.Length)
                    {
                        output[written++] = midiEvent;
                    }

                    break;
                }

                case MidiEventType.NoteOff:
                {
                    int key = (channel * 128) + Math.Clamp(midiEvent.NoteNumber, 0, 127);
                    if (_isKeyMapped[key])
                    {
                        written += ReleaseKey(key, midiEvent.SampleOffset, channel, output[written..], midiEvent.Velocity);
                    }
                    else if (written < output.Length)
                    {
                        output[written++] = midiEvent;
                    }

                    break;
                }

                case MidiEventType.AllNotesOff:
                    Reset();
                    if (written < output.Length)
                    {
                        output[written++] = midiEvent;
                    }

                    break;

                case MidiEventType.PolyPressure or MidiEventType.NotePitch or MidiEventType.NoteTimbre or MidiEventType.NoteVolume or MidiEventType.NotePan when settings.IsEnabled:
                {
                    // Regler einer einzelnen Taste folgen den Noten, die aus der Taste entstehen.
                    int count = MapNote(midiEvent.NoteNumber, settings, notes);
                    for (int index = 0; index < count && written < output.Length; index++)
                    {
                        output[written++] = midiEvent with { NoteNumber = notes[index] };
                    }

                    break;
                }

                default:
                    if (written < output.Length)
                    {
                        output[written++] = midiEvent;
                    }

                    break;
            }
        }

        return written;
    }

    /// <summary>Zuletzt gespielte Taste (vor dem Umrechnen) oder −1 (für die Anzeige; beliebiger Thread).</summary>
    public int LastInputNote => Volatile.Read(ref _lastInputNote);

    /// <summary>Anschlag der zuletzt gespielten Taste vor dem Formen, 0 … 1.</summary>
    public float LastInputVelocity => Volatile.Read(ref _lastInputVelocity);

    /// <summary>Anschlag der zuletzt gespielten Taste nach dem Formen, 0 … 1.</summary>
    public float LastOutputVelocity => Volatile.Read(ref _lastOutputVelocity);

    /// <summary>Zählt jeden verarbeiteten Anschlag (für die Anzeige: „es wurde gerade gespielt“).</summary>
    public int NoteOnSerial => Volatile.Read(ref _noteOnSerial);

    /// <summary>Kopiert die gerade klingenden Ausgangsnoten (aufsteigend) für die Anzeige; gibt ihre Zahl zurück.</summary>
    public int CopySoundingNotes(Span<int> destination)
    {
        int count = 0;
        for (int key = 0; key < KeyCount && count < destination.Length; key++)
        {
            if (_outputCounts[key] > 0)
            {
                destination[count++] = key % 128;
            }
        }

        return count;
    }

    /// <summary>True, solange Tasten mit umgerechneten Noten gedrückt sind.</summary>
    public bool HasHeldKeys => _heldKeyCount > 0;

    /// <summary>Vergisst alle gedrückten Tasten (nach „alle Töne aus“).</summary>
    public void Reset()
    {
        Array.Fill(_mappedNotes, (short)-1);
        Array.Clear(_outputCounts);
        Array.Clear(_isKeyMapped);
        _heldKeyCount = 0;
    }

    /// <summary>Ausgangsnoten einer gespielten Note (ohne Zustand; auch für die Anzeige).</summary>
    public static int MapNote(int noteNumber, MidiEffectSettings settings, Span<int> notes)
    {
        int root = noteNumber + settings.TransposeSemitones;
        int[] scale = settings.KeyIsMinor ? MinorScale : MajorScale;
        int keyRoot = ((settings.KeyRootPitchClass % 12) + 12) % 12;
        if (settings.IsScaleLocked)
        {
            root = SnapToScale(root, scale, keyRoot);
        }

        Span<int> intervals = stackalloc int[MaximumNotesPerKey];
        int intervalCount = settings.Chord switch
        {
            MidiChordMode.Major => Fill(intervals, 0, 4, 7),
            MidiChordMode.Minor => Fill(intervals, 0, 3, 7),
            MidiChordMode.Power => Fill(intervals, 0, 7, 12),
            MidiChordMode.Octave => Fill(intervals, 0, 12),
            MidiChordMode.Suspended4 => Fill(intervals, 0, 5, 7),
            MidiChordMode.DiatonicTriad => DiatonicIntervals(root, scale, keyRoot, 3, intervals),
            MidiChordMode.DiatonicSeventh => DiatonicIntervals(root, scale, keyRoot, 4, intervals),
            _ => Fill(intervals, 0),
        };

        int count = 0;
        for (int index = 0; index < intervalCount && count < notes.Length; index++)
        {
            int note = root + intervals[index];
            if (note is < 0 or > 127 || notes[..count].Contains(note))
            {
                continue;
            }

            notes[count++] = note;
        }

        return count;
    }

    /// <summary>Nächster Ton der Skala (bei gleichem Abstand der tiefere).</summary>
    public static int SnapToScale(int noteNumber, IReadOnlyList<int> scale, int keyRootPitchClass)
    {
        ArgumentNullException.ThrowIfNull(scale);
        for (int distance = 0; distance <= 6; distance++)
        {
            if (IsInScale(noteNumber - distance, scale, keyRootPitchClass))
            {
                return noteNumber - distance;
            }

            if (IsInScale(noteNumber + distance, scale, keyRootPitchClass))
            {
                return noteNumber + distance;
            }
        }

        return noteNumber;
    }

    private static bool IsInScale(int noteNumber, IReadOnlyList<int> scale, int keyRootPitchClass)
    {
        int pitchClass = (((noteNumber - keyRootPitchClass) % 12) + 12) % 12;
        for (int index = 0; index < scale.Count; index++)
        {
            if (scale[index] == pitchClass)
            {
                return true;
            }
        }

        return false;
    }

    // Terzen der Skala ab der Stufe der (eingerasteten) Note; liegt sie außerhalb der Skala, zählt die nächste Stufe.
    private static int DiatonicIntervals(int root, int[] scale, int keyRoot, int noteCount, Span<int> intervals)
    {
        int snapped = SnapToScale(root, scale, keyRoot);
        int pitchClass = (((snapped - keyRoot) % 12) + 12) % 12;
        int degree = Array.IndexOf(scale, pitchClass);
        int offset = snapped - root;
        for (int index = 0; index < noteCount; index++)
        {
            int step = degree + (index * 2);
            intervals[index] = offset + scale[step % 7] - scale[degree] + (12 * (step / 7));
        }

        return noteCount;
    }

    private static int Fill(Span<int> intervals, params ReadOnlySpan<int> values)
    {
        values.CopyTo(intervals);
        return values.Length;
    }

    private int ReleaseKey(int key, int sampleOffset, int channel, Span<MidiEvent> output, float velocity = 0f)
    {
        if (!_isKeyMapped[key])
        {
            return 0;
        }

        int written = 0;
        for (int index = 0; index < MaximumNotesPerKey; index++)
        {
            int slot = (key * MaximumNotesPerKey) + index;
            int note = _mappedNotes[slot];
            if (note < 0)
            {
                continue;
            }

            _mappedNotes[slot] = -1;
            int outputKey = (channel * 128) + note;
            if (_outputCounts[outputKey] > 0)
            {
                _outputCounts[outputKey]--;
            }

            if (_outputCounts[outputKey] == 0 && written < output.Length)
            {
                output[written++] = new MidiEvent(sampleOffset, MidiEventType.NoteOff, note, velocity, channel);
            }
        }

        _isKeyMapped[key] = false;
        _heldKeyCount = Math.Max(0, _heldKeyCount - 1);
        return written;
    }

    private float ShapeVelocity(float velocity, MidiEffectSettings settings)
    {
        double value = Math.Clamp(velocity, 0f, 1f);
        if (Math.Abs(settings.VelocityCurve) > 1e-6)
        {
            // Potenzkurve: +1 → v³ (härter), −1 → v^(1/3) (weicher).
            value = Math.Pow(value, Math.Pow(3.0, settings.VelocityCurve));
        }

        double minimum = Math.Clamp(settings.VelocityMinimum, 0.0, 1.0);
        double maximum = Math.Clamp(settings.VelocityMaximum, minimum, 1.0);
        value = minimum + (value * (maximum - minimum));
        if (settings.VelocityRandom > 0.0)
        {
            _randomState ^= _randomState << 13;
            _randomState ^= _randomState >> 17;
            _randomState ^= _randomState << 5;
            double random = (_randomState / (double)uint.MaxValue * 2.0) - 1.0;
            value += random * settings.VelocityRandom * 0.25;
        }

        return (float)Math.Clamp(value, Math.Max(minimum, 1.0 / 127.0), Math.Max(maximum, 1.0 / 127.0));
    }
}

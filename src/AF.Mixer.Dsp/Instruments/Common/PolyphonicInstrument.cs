namespace AF.Mixer.Dsp.Instruments;

/// <summary>Spielweise eines polyphonen Instruments.</summary>
public enum PolyphonicPlayMode
{
    /// <summary>Jede Note eine eigene Stimme.</summary>
    Poly,

    /// <summary>Eine Note zur Zeit; jede neue Taste schlägt neu an.</summary>
    Mono,

    /// <summary>Eine Note zur Zeit; gebunden gespielte Tasten gleiten ohne Neuanschlag.</summary>
    Legato,
}

/// <summary>Wie neue Noten auf die Stimmen verteilt werden.</summary>
public enum VoiceAllocation
{
    /// <summary>Dieselbe Note bekommt ihre Stimme zurück, sonst die erste freie.</summary>
    Reuse,

    /// <summary>Reihum: jede neue Note geht an die nächste freie Stimme (wie beim Prophet im Zyklus-Modus).</summary>
    Rotate,

    /// <summary>Die Stimme, die am längsten nichts gespielt hat.</summary>
    LeastRecentlyUsed,
}

/// <summary>Eine Stimme eines polyphonen Instruments.</summary>
public abstract class PolyphonicVoice
{
    /// <summary>Gespielte Note.</summary>
    public int NoteNumber { get; internal set; } = -1;

    /// <summary>Taste ist noch gedrückt.</summary>
    public bool IsKeyHeld { get; internal set; }

    /// <summary>Taste ist losgelassen, aber das Haltepedal hält den Ton.</summary>
    public bool IsSustainedByPedal { get; internal set; }

    /// <summary>MIDI-Kanal der Note (0–15); bei MPE der Kanal mit ihrem eigenen Tonhöhenrad und Druck.</summary>
    public int Channel { get; internal set; }

    /// <summary>Position im Unisono-Verbund 0 … <see cref="UnisonCount"/> − 1.</summary>
    public int UnisonIndex { get; internal set; }

    /// <summary>Anzahl Stimmen, die diese Note gemeinsam spielen (1 = kein Unisono).</summary>
    public int UnisonCount { get; internal set; } = 1;

    /// <summary>Reihenfolge des Anschlags (für das Stehlen der ältesten Stimme).</summary>
    public long StartOrder { get; internal set; }

    /// <summary>True, solange die Stimme klingt (auch in der Ausklingphase).</summary>
    public abstract bool IsActive { get; }

    /// <summary>True, wenn die Stimme losgelassen ist und ausklingt.</summary>
    public abstract bool IsReleasing { get; }

    /// <summary>Bereitet die Stimme auf eine Abtastrate vor.</summary>
    public abstract void Prepare(double sampleRate);

    /// <summary>Schlägt eine Note an.</summary>
    /// <param name="noteNumber">MIDI-Note.</param>
    /// <param name="velocity">Anschlagstärke 0 bis 1.</param>
    /// <param name="isStolen">True, wenn die Stimme noch klang und übernommen wird (dann weich überblenden).</param>
    public abstract void Start(int noteNumber, float velocity, bool isStolen);

    /// <summary>
    /// Legato (Mono-Spielweise): Die klingende Stimme wechselt auf eine neue Note, ohne Hüllkurven neu zu starten.
    /// Standard: neu anschlagen.
    /// </summary>
    public virtual void ChangeNote(int noteNumber, float velocity) => Start(noteNumber, velocity, isStolen: true);

    /// <summary>Lässt die Note los (Ausklingphase beginnt).</summary>
    public abstract void Release();

    /// <summary>Beendet die Stimme sofort.</summary>
    public abstract void Silence();

    /// <summary>Rendert die Stimme und addiert sie auf die Kanäle.</summary>
    public abstract void RenderAdding(Span<float> leftChannel, Span<float> rightChannel);
}

/// <summary>
/// Grundgerüst polyphoner Instrumente: Stimmenzuteilung, Stimmenklau (zuerst ausklingende, dann älteste Stimme),
/// Haltepedal, Modulationsrad und Summierung der Stimmen. Abgeleitete Klassen liefern die Stimmen und
/// können die Summe nachbearbeiten (z. B. Leslie, Tremolo).
/// </summary>
/// <typeparam name="TVoice">Stimmentyp.</typeparam>
public abstract class PolyphonicInstrument<TVoice> : IInstrument, IMpeInstrument
    where TVoice : PolyphonicVoice
{
    private const int ChannelCount = 16;
    private const int MaximumSamplesPerFrame = 8;
    private readonly double[] _pitchBends = new double[ChannelCount];
    private readonly double[] _pressures = new double[ChannelCount];
    private readonly double[] _slides = new double[ChannelCount];
    private readonly double[] _polyPressures = new double[128];
    private readonly double[] _notePitches = new double[128];
    private readonly double[] _noteTimbres = new double[128];
    private readonly float[] _noteVolumes = new float[128];
    private readonly float[] _notePans = new float[128];
    private readonly (float Left, float Right)[] _voiceGains;
    private readonly int[] _heldNotes = new int[128];
    private readonly float[] _heldVelocities = new float[128];
    private int _heldNoteCount;
    private long _startCounter;
    private int _rotationIndex;
    private bool _isSustainPedalDown;
    private bool _hasNoteMixing;
    private float[] _voiceLeft = new float[512];
    private float[] _voiceRight = new float[512];
    private double[] _otherVoicesLeft = [];
    private double[] _otherVoicesRight = [];

    /// <summary>Legt die Stimmen an.</summary>
    protected PolyphonicInstrument(int voiceCount, Func<TVoice> createVoice)
    {
        Voices = new TVoice[Math.Max(1, voiceCount)];
        for (int voiceIndex = 0; voiceIndex < Voices.Length; voiceIndex++)
        {
            Voices[voiceIndex] = createVoice();
        }

        _voiceGains = new (float Left, float Right)[Voices.Length];
        ResetNoteExpression();
    }

    /// <summary>Die Stimmen.</summary>
    protected TVoice[] Voices { get; }

    /// <summary>Abtastrate nach <see cref="Prepare"/>.</summary>
    protected double SampleRate { get; private set; } = 48_000.0;

    /// <summary>Stellung des Modulationsrads 0 bis 1.</summary>
    protected double ModulationWheelPosition { get; private set; }

    /// <summary>Stellung des Blaswandlers (CC 2) 0 bis 1.</summary>
    protected double BreathPosition { get; private set; }

    /// <summary>
    /// MPE (MIDI Polyphonic Expression, untere Zone): Kanal 1 gilt für alle Noten, Kanäle 2–16 gehören je einer Note
    /// mit eigenem Tonhöhenrad, Druck und Slide. Aus: alle Kanäle wirken auf alle Noten.
    /// </summary>
    protected virtual bool IsMpeEnabled => false;

    /// <inheritdoc />
    public bool UsesMpe => IsMpeEnabled;

    /// <inheritdoc />
    public virtual double MpePitchBendSemitones => 48.0;

    /// <summary>Spielweise: polyfon, mono (jede Note schlägt neu an) oder legato (gebundene Noten gleiten ohne Neuanschlag).</summary>
    protected virtual PolyphonicPlayMode PlayMode => PolyphonicPlayMode.Poly;

    /// <summary>Stimmen je Note (Unisono), 1 … 16.</summary>
    protected virtual int VoicesPerNote => 1;

    /// <summary>
    /// Stimmen für eine bestimmte Note (z. B. bei Ebenen mit Trennpunkt), 1 … 32. Standard: <see cref="VoicesPerNote"/>.
    /// </summary>
    protected virtual int VoicesForNote(int noteNumber) => VoicesPerNote;

    /// <summary>
    /// Wie viele der angelegten Stimmen neue Noten bekommen (Stimmenzahl des Klangs). Standard: alle. Stimmen darüber
    /// klingen nach einer Verringerung nur noch aus.
    /// </summary>
    protected virtual int VoiceLimit => Voices.Length;

    /// <summary>Zuteilung neuer Noten auf die Stimmen. Standard: dieselbe Note auf ihre Stimme, sonst die erste freie.</summary>
    protected virtual VoiceAllocation Allocation => VoiceAllocation.Reuse;

    /// <summary>Formt die Anschlagstärke (Anschlagkurve). Standard: unverändert.</summary>
    protected virtual float ShapeVelocity(float velocity) => velocity;

    /// <summary>Tonhöhenrad für alle Noten −1 … +1 (ohne MPE: von jedem Kanal; mit MPE: Kanal 1).</summary>
    protected double GlobalPitchBend => _pitchBends[0];

    /// <summary>Eigenes Tonhöhenrad einer Note bei MPE −1 … +1 (ohne MPE 0).</summary>
    protected double NotePitchBend(PolyphonicVoice voice)
    {
        ArgumentNullException.ThrowIfNull(voice);
        return IsMpeEnabled && voice.Channel != 0 ? _pitchBends[voice.Channel] : 0.0;
    }

    /// <summary>Druck auf eine Note 0 … 1: der größte Wert aus Kanal-Aftertouch, polyfonem Aftertouch und MPE-Druck.</summary>
    protected double NotePressure(PolyphonicVoice voice)
    {
        ArgumentNullException.ThrowIfNull(voice);
        double pressure = Math.Max(_pressures[0], (uint)voice.NoteNumber < 128u ? _polyPressures[voice.NoteNumber] : 0.0);
        return IsMpeEnabled && voice.Channel != 0 ? Math.Max(pressure, _pressures[voice.Channel]) : pressure;
    }

    /// <summary>Slide (CC 74) einer Note 0 … 1 (bei MPE vom Kanal der Note).</summary>
    protected double NoteSlide(PolyphonicVoice voice)
    {
        ArgumentNullException.ThrowIfNull(voice);
        double timbre = (uint)voice.NoteNumber < 128u ? _noteTimbres[voice.NoteNumber] : -1.0;
        return timbre >= 0.0 ? timbre : IsMpeEnabled && voice.Channel != 0 ? _slides[voice.Channel] : _slides[0];
    }

    /// <summary>Verstimmung einer Note in Halbtönen (MIDI 2.0: Tonhöhenrad und Tonhöhe einzelner Noten). Wirkt auch ohne MPE.</summary>
    protected double NotePitch(PolyphonicVoice voice)
    {
        ArgumentNullException.ThrowIfNull(voice);
        return (uint)voice.NoteNumber < 128u ? _notePitches[voice.NoteNumber] : 0.0;
    }

    /// <summary>Anzahl gerade klingender Stimmen (für Anzeige und Tests, nicht für den Echtzeit-Thread).</summary>
    public int ActiveVoiceCount => Voices.Count(voice => voice.IsActive);

    /// <inheritdoc />
    public virtual void Prepare(double sampleRate, int maximumBlockSize)
    {
        SampleRate = sampleRate;
        if (_voiceLeft.Length < maximumBlockSize)
        {
            _voiceLeft = new float[maximumBlockSize];
            _voiceRight = new float[maximumBlockSize];
        }

        if (VoiceBus is not null && _otherVoicesLeft.Length < maximumBlockSize * MaximumSamplesPerFrame)
        {
            _otherVoicesLeft = new double[maximumBlockSize * MaximumSamplesPerFrame];
            _otherVoicesRight = new double[maximumBlockSize * MaximumSamplesPerFrame];
        }

        foreach (TVoice voice in Voices)
        {
            voice.Prepare(sampleRate);
        }
    }

    /// <inheritdoc />
    public void HandleEvent(in MidiEvent midiEvent)
    {
        OnEventReceived(in midiEvent);
        switch (midiEvent.EventType)
        {
            case MidiEventType.NoteOn when midiEvent.Velocity > 0f:
                if (PlayMode == PolyphonicPlayMode.Poly)
                {
                    StartNote(midiEvent.NoteNumber, ShapeVelocity(midiEvent.Velocity), midiEvent.Channel & 15);
                }
                else
                {
                    StartMonoNote(midiEvent.NoteNumber, ShapeVelocity(midiEvent.Velocity), midiEvent.Channel & 15);
                }

                break;
            case MidiEventType.NoteOn:
            case MidiEventType.NoteOff:
                OnNoteReleasing(midiEvent.NoteNumber, midiEvent.EventType == MidiEventType.NoteOff ? midiEvent.Velocity : 0.5f);
                if (PlayMode == PolyphonicPlayMode.Poly)
                {
                    ReleaseNote(midiEvent.NoteNumber, midiEvent.Channel & 15);
                }
                else
                {
                    ReleaseMonoNote(midiEvent.NoteNumber);
                }

                break;
            case MidiEventType.AllNotesOff:
                _isSustainPedalDown = false;
                _heldNoteCount = 0;
                Array.Clear(_pressures);
                Array.Clear(_polyPressures);
                ResetNoteExpression();
                foreach (TVoice voice in Voices)
                {
                    voice.IsKeyHeld = false;
                    voice.IsSustainedByPedal = false;
                    if (voice.IsActive)
                    {
                        voice.Release();
                    }
                }

                break;
            case MidiEventType.SustainPedal:
                SetSustainPedal(midiEvent.Velocity >= 0.5f);
                break;
            case MidiEventType.ModulationWheel:
                ModulationWheelPosition = Math.Clamp(midiEvent.Velocity, 0f, 1f);
                OnModulationWheelChanged(ModulationWheelPosition);
                break;
            case MidiEventType.PitchBend:
                _pitchBends[ExpressionChannel(midiEvent.Channel)] = Math.Clamp(midiEvent.Velocity, -1f, 1f);
                break;
            case MidiEventType.ChannelPressure:
                _pressures[ExpressionChannel(midiEvent.Channel)] = Math.Clamp(midiEvent.Velocity, 0f, 1f);
                break;
            case MidiEventType.PolyPressure when (uint)midiEvent.NoteNumber < 128u:
                _polyPressures[midiEvent.NoteNumber] = Math.Clamp(midiEvent.Velocity, 0f, 1f);
                break;
            case MidiEventType.Breath:
                BreathPosition = Math.Clamp(midiEvent.Velocity, 0f, 1f);
                break;
            case MidiEventType.Slide:
                _slides[ExpressionChannel(midiEvent.Channel)] = Math.Clamp(midiEvent.Velocity, 0f, 1f);
                break;
            case MidiEventType.NotePitch when (uint)midiEvent.NoteNumber < 128u:
                _notePitches[midiEvent.NoteNumber] = Math.Clamp(midiEvent.Velocity, -MidiEvent.MaximumNotePitch, MidiEvent.MaximumNotePitch);
                break;
            case MidiEventType.NoteTimbre when (uint)midiEvent.NoteNumber < 128u:
                _noteTimbres[midiEvent.NoteNumber] = Math.Clamp(midiEvent.Velocity, -1f, 1f);
                break;
            case MidiEventType.NoteVolume when (uint)midiEvent.NoteNumber < 128u:
                _noteVolumes[midiEvent.NoteNumber] = Math.Clamp(midiEvent.Velocity, 0f, 1f);
                _hasNoteMixing = true;
                break;
            case MidiEventType.NotePan when (uint)midiEvent.NoteNumber < 128u:
                _notePans[midiEvent.NoteNumber] = Math.Clamp(midiEvent.Velocity, -1f, 1f);
                _hasNoteMixing = true;
                break;
        }
    }

    /// <inheritdoc />
    public void Render(Span<float> leftChannel, Span<float> rightChannel)
    {
        int frameCount = Math.Min(leftChannel.Length, rightChannel.Length);
        Span<float> leftOutput = leftChannel[..frameCount];
        Span<float> rightOutput = rightChannel[..frameCount];
        leftOutput.Clear();
        rightOutput.Clear();
        OnRenderStarting(frameCount);
        if (_hasNoteMixing)
        {
            RenderMixedVoices(leftOutput, rightOutput);
        }
        else
        {
            foreach (TVoice voice in Voices)
            {
                if (voice.IsActive)
                {
                    voice.RenderAdding(leftOutput, rightOutput);
                }
            }
        }

        ProcessOutput(leftOutput, rightOutput);
    }

    /// <inheritdoc />
    public virtual void Reset()
    {
        _isSustainPedalDown = false;
        _heldNoteCount = 0;
        _rotationIndex = 0;
        Array.Clear(_pitchBends);
        Array.Clear(_pressures);
        Array.Clear(_slides);
        Array.Clear(_polyPressures);
        ResetNoteExpression();
        BreathPosition = 0.0;
        foreach (TVoice voice in Voices)
        {
            voice.Silence();
            voice.IsKeyHeld = false;
            voice.IsSustainedByPedal = false;
            voice.NoteNumber = -1;
        }
    }

    /// <summary>
    /// Eigene Summe der Stimmen (links, rechts, Samples je Ausgangsframe), wenn die Stimmen nicht in die übergebenen Puffer
    /// schreiben, sondern mit höherer Abtastrate in eine gemeinsame; null = Stimmen schreiben direkt.
    /// </summary>
    protected virtual (double[] Left, double[] Right, int SamplesPerFrame)? VoiceBus => null;

    /// <summary>Nachbearbeitung der Stimmensumme (Effekte des Instruments). Standard: nichts.</summary>
    protected virtual void ProcessOutput(Span<float> leftChannel, Span<float> rightChannel)
    {
    }

    /// <summary>Wird zu Beginn jedes Blocks aufgerufen, bevor die Stimmen rendern (z. B. für gemeinsame LFOs). Standard: nichts.</summary>
    protected virtual void OnRenderStarting(int frameCount)
    {
    }

    /// <summary>Wird bei jedem Ereignis zuerst aufgerufen (z. B. damit die Aufnahme des Vocoders mit der Taste beginnt). Standard: nichts.</summary>
    protected virtual void OnEventReceived(in MidiEvent midiEvent)
    {
    }

    /// <summary>Wird beim Loslassen einer Taste aufgerufen, bevor die Stimme ausklingt (Loslass-Anschlag). Standard: nichts.</summary>
    protected virtual void OnNoteReleasing(int noteNumber, float releaseVelocity)
    {
    }

    /// <summary>Reaktion auf das Modulationsrad. Standard: nichts.</summary>
    protected virtual void OnModulationWheelChanged(double wheelPosition)
    {
    }

    /// <summary>Wird bei jedem Anschlag aufgerufen, bevor die Stimme startet (z. B. für Perkussion der Orgel).</summary>
    protected virtual void OnNoteStarting(int noteNumber, float velocity, bool isAnyKeyHeld)
    {
    }

    private void ResetNoteExpression()
    {
        Array.Clear(_notePitches);
        Array.Fill(_noteTimbres, -1.0);
        Array.Fill(_noteVolumes, 1f);
        Array.Clear(_notePans);
        Array.Fill(_voiceGains, (1f, 1f));
        _hasNoteMixing = false;
    }

    // Einzelne Noten mit eigener Lautstärke oder eigenem Panorama: Stimme für Stimme rechnen und knackfrei einblenden.
    private void RenderMixedVoices(Span<float> leftOutput, Span<float> rightOutput)
    {
        for (int voiceIndex = 0; voiceIndex < Voices.Length; voiceIndex++)
        {
            TVoice voice = Voices[voiceIndex];
            (float previousLeft, float previousRight) = _voiceGains[voiceIndex];
            float volume = 1f;
            float pan = 0f;
            if ((uint)voice.NoteNumber < 128u)
            {
                volume = _noteVolumes[voice.NoteNumber];
                pan = _notePans[voice.NoteNumber];
            }

            float targetLeft = volume * Math.Min(1f, 1f - pan);
            float targetRight = volume * Math.Min(1f, 1f + pan);
            _voiceGains[voiceIndex] = (targetLeft, targetRight);
            if (!voice.IsActive)
            {
                continue;
            }

            if (previousLeft == 1f && previousRight == 1f && targetLeft == 1f && targetRight == 1f)
            {
                voice.RenderAdding(leftOutput, rightOutput);
                continue;
            }

            if (VoiceBus is var (busLeft, busRight, samplesPerFrame))
            {
                int sampleCount = Math.Min(busLeft.Length, leftOutput.Length * samplesPerFrame);
                Span<double> left = busLeft.AsSpan(0, sampleCount);
                Span<double> right = busRight.AsSpan(0, sampleCount);
                left.CopyTo(_otherVoicesLeft);
                right.CopyTo(_otherVoicesRight);
                left.Clear();
                right.Clear();
                voice.RenderAdding(leftOutput, rightOutput);
                AddOthersWithRamp(left, _otherVoicesLeft, previousLeft, targetLeft);
                AddOthersWithRamp(right, _otherVoicesRight, previousRight, targetRight);
                continue;
            }

            for (int offset = 0; offset < leftOutput.Length; offset += _voiceLeft.Length)
            {
                int length = Math.Min(_voiceLeft.Length, leftOutput.Length - offset);
                Span<float> left = _voiceLeft.AsSpan(0, length);
                Span<float> right = _voiceRight.AsSpan(0, length);
                left.Clear();
                right.Clear();
                voice.RenderAdding(left, right);
                AddWithRamp(left, leftOutput.Slice(offset, length), previousLeft, targetLeft);
                AddWithRamp(right, rightOutput.Slice(offset, length), previousRight, targetRight);
                previousLeft = targetLeft;
                previousRight = targetRight;
            }
        }
    }

    private static void AddOthersWithRamp(Span<double> voice, ReadOnlySpan<double> others, float startGain, float endGain)
    {
        double step = (double)(endGain - startGain) / Math.Max(1, voice.Length);
        double gain = startGain;
        for (int index = 0; index < voice.Length; index++)
        {
            gain += step;
            voice[index] = others[index] + (voice[index] * gain);
        }
    }

    private static void AddWithRamp(ReadOnlySpan<float> source, Span<float> destination, float startGain, float endGain)
    {
        float step = (endGain - startGain) / source.Length;
        float gain = startGain;
        for (int frame = 0; frame < source.Length; frame++)
        {
            gain += step;
            destination[frame] += source[frame] * gain;
        }
    }

    private void StartNote(int noteNumber, float velocity, int channel, bool notifyStart = true)
    {
        if (notifyStart)
        {
            bool isAnyKeyHeld = false;
            foreach (TVoice voice in Voices)
            {
                isAnyKeyHeld |= voice.IsKeyHeld;
            }

            OnNoteStarting(noteNumber, velocity, isAnyKeyHeld);
        }

        if ((uint)noteNumber < 128u)
        {
            _polyPressures[noteNumber] = 0.0;
        }

        int unisonCount = Math.Clamp(VoicesForNote(noteNumber), 1, Math.Min(32, Math.Clamp(VoiceLimit, 1, Voices.Length)));
        long batchStart = _startCounter + 1;
        for (int unisonIndex = 0; unisonIndex < unisonCount; unisonIndex++)
        {
            TVoice targetVoice = ChooseVoice(noteNumber, channel, batchStart);
            bool isStolen = targetVoice.IsActive;
            targetVoice.NoteNumber = noteNumber;
            targetVoice.Channel = channel;
            targetVoice.IsKeyHeld = true;
            targetVoice.IsSustainedByPedal = false;
            targetVoice.StartOrder = ++_startCounter;
            targetVoice.UnisonIndex = unisonIndex;
            targetVoice.UnisonCount = unisonCount;
            targetVoice.Start(noteNumber, velocity, isStolen);
        }
    }

    // Mono und Legato: ein Notenstapel; die zuletzt gedrückte Taste klingt, beim Loslassen kehrt die vorige zurück.
    private void StartMonoNote(int noteNumber, float velocity, int channel)
    {
        if ((uint)noteNumber >= 128u)
        {
            return;
        }

        RemoveHeldNote(noteNumber);
        if (_heldNoteCount < _heldNotes.Length)
        {
            _heldNotes[_heldNoteCount] = noteNumber;
            _heldVelocities[_heldNoteCount] = velocity;
            _heldNoteCount++;
        }

        _polyPressures[noteNumber] = 0.0;
        bool hasHeldVoices = false;
        foreach (TVoice voice in Voices)
        {
            hasHeldVoices |= voice.IsActive && (voice.IsKeyHeld || voice.IsSustainedByPedal);
        }

        OnNoteStarting(noteNumber, velocity, hasHeldVoices);
        if (!hasHeldVoices)
        {
            // Nichts klingt gebunden: alte Stimmen ausklingen lassen, neu anschlagen.
            foreach (TVoice voice in Voices)
            {
                if (voice.IsActive && !voice.IsReleasing)
                {
                    voice.Release();
                }
            }

            StartNote(noteNumber, velocity, channel, notifyStart: false);
            return;
        }

        MoveMonoVoices(noteNumber, velocity, channel, isLegato: PlayMode == PolyphonicPlayMode.Legato);
    }

    private void ReleaseMonoNote(int noteNumber)
    {
        bool wasPlaying = _heldNoteCount > 0 && _heldNotes[_heldNoteCount - 1] == noteNumber;
        RemoveHeldNote(noteNumber);
        if (!wasPlaying)
        {
            return;
        }

        if (_heldNoteCount > 0)
        {
            // Zurück zur vorigen, noch gedrückten Taste.
            int previousNote = _heldNotes[_heldNoteCount - 1];
            MoveMonoVoices(previousNote, _heldVelocities[_heldNoteCount - 1], 0, isLegato: PlayMode == PolyphonicPlayMode.Legato);
            return;
        }

        foreach (TVoice voice in Voices)
        {
            if (!voice.IsKeyHeld)
            {
                continue;
            }

            voice.IsKeyHeld = false;
            if (_isSustainPedalDown)
            {
                voice.IsSustainedByPedal = true;
            }
            else
            {
                voice.Release();
            }
        }
    }

    // Alle gebunden klingenden Stimmen (auch der Unisono-Verbund) auf eine neue Note.
    private void MoveMonoVoices(int noteNumber, float velocity, int channel, bool isLegato)
    {
        foreach (TVoice voice in Voices)
        {
            if (!voice.IsActive || !(voice.IsKeyHeld || voice.IsSustainedByPedal))
            {
                continue;
            }

            voice.NoteNumber = noteNumber;
            voice.Channel = channel;
            voice.IsKeyHeld = true;
            voice.IsSustainedByPedal = false;
            if (isLegato)
            {
                voice.ChangeNote(noteNumber, velocity);
            }
            else
            {
                voice.Start(noteNumber, velocity, isStolen: true);
            }
        }
    }

    private void RemoveHeldNote(int noteNumber)
    {
        int writeIndex = 0;
        for (int readIndex = 0; readIndex < _heldNoteCount; readIndex++)
        {
            if (_heldNotes[readIndex] != noteNumber)
            {
                _heldNotes[writeIndex] = _heldNotes[readIndex];
                _heldVelocities[writeIndex] = _heldVelocities[readIndex];
                writeIndex++;
            }
        }

        _heldNoteCount = writeIndex;
    }

    /// <summary>
    /// Wählt die Stimme ohne Allokation (Echtzeit-Thread): dieselbe Note (wie bei einem echten Instrument),
    /// sonst eine freie, sonst die älteste ausklingende, sonst die älteste überhaupt.
    /// </summary>
    private TVoice ChooseVoice(int noteNumber, int channel, long batchStart)
    {
        VoiceAllocation allocation = Allocation;
        if (allocation != VoiceAllocation.Reuse)
        {
            return ChooseFreshVoice(allocation, batchStart);
        }

        bool isMpe = IsMpeEnabled;
        TVoice? freeVoice = null;
        TVoice? oldestReleasingVoice = null;
        TVoice? oldestVoice = null;
        int limit = Math.Clamp(VoiceLimit, 1, Voices.Length);
        for (int voiceIndex = 0; voiceIndex < limit; voiceIndex++)
        {
            TVoice voice = Voices[voiceIndex];
            if (voice.StartOrder >= batchStart)
            {
                // Gerade für dieselbe Note (Unisono) gestartet.
                continue;
            }

            if (voice.IsActive && voice.NoteNumber == noteNumber && (!isMpe || voice.Channel == channel))
            {
                return voice;
            }

            if (!voice.IsActive)
            {
                freeVoice ??= voice;
                continue;
            }

            if (voice.IsReleasing && (oldestReleasingVoice is null || voice.StartOrder < oldestReleasingVoice.StartOrder))
            {
                oldestReleasingVoice = voice;
            }

            if (oldestVoice is null || voice.StartOrder < oldestVoice.StartOrder)
            {
                oldestVoice = voice;
            }
        }

        return freeVoice ?? oldestReleasingVoice ?? oldestVoice ?? Voices[0];
    }

    // Reihum oder die am längsten unbenutzte Stimme; ohne freie Stimme die älteste ausklingende, sonst die älteste.
    private TVoice ChooseFreshVoice(VoiceAllocation allocation, long batchStart)
    {
        int limit = Math.Clamp(VoiceLimit, 1, Voices.Length);
        int start = allocation == VoiceAllocation.Rotate ? _rotationIndex % limit : 0;
        int chosenIndex = -1;
        int oldestReleasingIndex = -1;
        int oldestIndex = -1;
        for (int offset = 0; offset < limit; offset++)
        {
            int voiceIndex = (start + offset) % limit;
            TVoice voice = Voices[voiceIndex];
            if (voice.StartOrder >= batchStart)
            {
                continue;
            }

            if (!voice.IsActive)
            {
                if (allocation == VoiceAllocation.Rotate)
                {
                    chosenIndex = voiceIndex;
                    break;
                }

                if (chosenIndex < 0 || voice.StartOrder < Voices[chosenIndex].StartOrder)
                {
                    chosenIndex = voiceIndex;
                }

                continue;
            }

            if (voice.IsReleasing && (oldestReleasingIndex < 0 || voice.StartOrder < Voices[oldestReleasingIndex].StartOrder))
            {
                oldestReleasingIndex = voiceIndex;
            }

            if (oldestIndex < 0 || voice.StartOrder < Voices[oldestIndex].StartOrder)
            {
                oldestIndex = voiceIndex;
            }
        }

        int index = chosenIndex >= 0 ? chosenIndex : oldestReleasingIndex >= 0 ? oldestReleasingIndex : Math.Max(0, oldestIndex);
        _rotationIndex = index + 1;
        return Voices[index];
    }

    private void ReleaseNote(int noteNumber, int channel)
    {
        bool isMpe = IsMpeEnabled;
        foreach (TVoice voice in Voices)
        {
            if (!voice.IsKeyHeld || voice.NoteNumber != noteNumber || (isMpe && voice.Channel != channel))
            {
                continue;
            }

            voice.IsKeyHeld = false;
            if (_isSustainPedalDown)
            {
                voice.IsSustainedByPedal = true;
            }
            else
            {
                voice.Release();
            }
        }
    }

    // Ohne MPE wirken Tonhöhenrad, Druck und Slide jedes Kanals auf alle Noten (Ablage in Kanal 0).
    private int ExpressionChannel(int channel) => IsMpeEnabled ? channel & 15 : 0;

    private void SetSustainPedal(bool isDown)
    {
        _isSustainPedalDown = isDown;
        if (isDown)
        {
            return;
        }

        foreach (TVoice voice in Voices)
        {
            if (voice.IsSustainedByPedal)
            {
                voice.IsSustainedByPedal = false;
                voice.Release();
            }
        }
    }
}

using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using AF.Mixer.Dsp.Effects;

namespace AF.Mixer.Dsp.Instruments.Organ;

/// <summary>
/// Klangerzeugung der Transistor-Combo-Orgeln (Vox Continental, Farfisa Compact) nach dem Prinzip der Teiler-Orgel:
/// Für jede Tonhöhe läuft eine Rechteckquelle (bandbegrenzt, PolyBLEP); Oktaven sind exakt gestimmt. Jede Taste
/// schaltet ihre Fußlagen auf Sammelschienen (16′, 8′, 4′, Pedal), und erst dort formen Filter die Register –
/// Flöte, Streicher, Oboe, Trompete bei der Farfisa, die beiden Klangfarben-Zugriegel ∿ und ∧ bei der Vox.
/// Gerechnet werden nur die Tonhöhen, die gerade auf einer Schiene liegen.
/// </summary>
public sealed class ComboOrgan
{
    private const int PitchCount = 128;

    // Nach den 128 festen Tonhöhen folgen Quellen für verstimmte Tasten (MIDI 2.0), je Taste eine Gruppe.
    private const int BentKeyCount = 16;
    private const int SourcesPerBentKey = 8;
    private const int SourceCount = PitchCount + (BentKeyCount * SourcesPerBentKey);
    private const int BusCount = 4;
    private const int Bus16 = 0;
    private const int Bus8 = 1;
    private const int Bus4 = 2;
    private const int BusPedal = 3;
    private const int ManualCount = 3;
    private const double KeyRampSeconds = 0.0012;
    private const double OutputGain = 0.42;
    private const double VoxGain = 1.6;
    private const double FarfisaGain = 1.6;

    private readonly double[] _phases = new double[SourceCount];
    private readonly double[] _increments = new double[SourceCount];
    private readonly double[] _gains = new double[BusCount * SourceCount];
    private readonly double[] _targets = new double[BusCount * SourceCount];
    private readonly bool[] _isActive = new bool[SourceCount];
    private readonly int[] _activePitches = new int[SourceCount];
    private readonly int[] _bentKeys = new int[BentKeyCount];
    private readonly double[] _bentRatios = new double[BentKeyCount];
    private readonly int[] _bentSourcePitches = new int[BentKeyCount * SourcesPerBentKey];
    private readonly bool[] _isHeld = new bool[ManualCount * PitchCount];
    private readonly int[] _heldKeys = new int[ManualCount * PitchCount];
    private readonly FractionalDelayLine _vibratoDelay = new();
    private readonly BiquadFilter _oboe = new();
    private readonly BiquadFilter _trumpet = new();
    private readonly double[] _filterStates = new double[24];
    private int _activeCount;
    private int _heldCount;
    private bool _areTargetsDirty = true;
    private bool _isRamping;
    private double _sampleRate = 48_000.0;
    private double _rampStep;
    private double _vibratoPhase;

    private OrganModel _model = OrganModel.Vox;
    private readonly double[] _voxDrawbars = [6, 8, 6, 0, 8, 4];
    private readonly bool[] _farfisaVoices = new bool[TonewheelOrganParameters.FarfisaVoiceCount];
    private double _brilliance = 0.5;
    private double _booster;
    private ComboVibrato _vibrato;
    private bool _isVibratoFast;
    private double _vibratoDepth = 1.0;

    private double _coefficient450;
    private double _coefficient900;
    private double _coefficient1800;
    private double _coefficient300;
    private double _coefficient500;
    private double _coefficient6000;
    private double _coefficient200;
    private double _coefficient700;
    private double _coefficient1400;
    private double _coefficient2600;
    private double _coefficient2000;

    /// <summary>Ob gerade etwas klingt (Tasten gehalten oder Töne im Ausklingen).</summary>
    public bool IsSounding => _activeCount > 0 || _heldCount > 0;

    /// <summary>Bereitet Quellen und Filter vor.</summary>
    public void Prepare(double sampleRate)
    {
        _sampleRate = sampleRate;
        for (int pitch = 0; pitch < PitchCount; pitch++)
        {
            _increments[pitch] = Math.Min(0.45, AudioMath.NoteNumberToFrequency(pitch) / sampleRate);
        }

        _rampStep = 1.0 / (KeyRampSeconds * sampleRate);
        _vibratoDelay.Prepare((int)(0.004 * sampleRate));
        _oboe.Configure(BiquadFilterType.BandPass, 1_400.0, 2.2, sampleRate);
        _trumpet.Configure(BiquadFilterType.BandPass, 950.0, 0.9, sampleRate);
        _coefficient200 = OnePole(200.0);
        _coefficient300 = OnePole(300.0);
        _coefficient450 = OnePole(450.0);
        _coefficient700 = OnePole(700.0);
        _coefficient500 = OnePole(500.0);
        _coefficient900 = OnePole(900.0);
        _coefficient1400 = OnePole(1_400.0);
        _coefficient1800 = OnePole(1_800.0);
        _coefficient2000 = OnePole(2_000.0);
        _coefficient2600 = OnePole(2_600.0);
        _coefficient6000 = OnePole(6_000.0);
    }

    /// <summary>Übernimmt Modell, Zugriegel, Register und Vibrato (blockweise aufrufen).</summary>
    public void Configure(TonewheelOrganParameters parameters)
    {
        if (parameters.Model != _model || !parameters.VoxDrawbars.AsSpan().SequenceEqual(_voxDrawbars)
            || !parameters.FarfisaVoices.AsSpan().SequenceEqual(_farfisaVoices))
        {
            _model = parameters.Model;
            parameters.VoxDrawbars.AsSpan(0, Math.Min(parameters.VoxDrawbars.Length, _voxDrawbars.Length)).CopyTo(_voxDrawbars);
            parameters.FarfisaVoices.AsSpan(0, Math.Min(parameters.FarfisaVoices.Length, _farfisaVoices.Length)).CopyTo(_farfisaVoices);
            _areTargetsDirty = true;
        }

        _brilliance = parameters.FarfisaBrilliance;
        _booster = parameters.FarfisaBooster;
        _vibrato = parameters.ComboVibrato;
        _isVibratoFast = parameters.IsComboVibratoFast;
        _vibratoDepth = parameters.VibratoDepth;
    }

    /// <summary>Taste gedrückt.</summary>
    /// <param name="manual">Manual.</param>
    /// <param name="noteNumber">Note.</param>
    /// <param name="pitchRatio">Verstimmung der Note als Frequenzverhältnis (1 = keine).</param>
    public void Press(OrganManual manual, int noteNumber, double pitchRatio = 1.0)
    {
        int key = ((int)manual * PitchCount) + noteNumber;
        if ((uint)noteNumber >= PitchCount || _isHeld[key])
        {
            return;
        }

        _isHeld[key] = true;
        _heldKeys[_heldCount++] = key;
        _areTargetsDirty = true;
        if (pitchRatio != 1.0)
        {
            bend(key, pitchRatio);
        }
    }

    /// <summary>Verstimmt eine Note auf allen Manualen, auf denen ihre Taste liegt.</summary>
    public void SetPitch(int noteNumber, double pitchRatio)
    {
        for (int manualIndex = 0; manualIndex < ManualCount; manualIndex++)
        {
            int key = (manualIndex * PitchCount) + noteNumber;
            if ((uint)noteNumber < PitchCount && _isHeld[key])
            {
                bend(key, pitchRatio);
            }
        }
    }

    // Eine Teiler-Orgel hat je Tonhöhe nur eine Quelle. Eine verstimmte Taste bekommt deshalb eigene Quellen, die in der
    // Phase der gemeinsamen beginnen; die Rampen der Tastenkontakte blenden über.
    private void bend(int key, double pitchRatio)
    {
        int free = -1;
        for (int bentIndex = 0; bentIndex < BentKeyCount; bentIndex++)
        {
            if (_bentKeys[bentIndex] == key + 1)
            {
                _bentRatios[bentIndex] = pitchRatio;
                int firstSource = bentIndex * SourcesPerBentKey;
                for (int source = firstSource; source < firstSource + SourcesPerBentKey; source++)
                {
                    tuneBentSource(source, pitchRatio);
                }

                return;
            }

            if (free < 0 && _bentKeys[bentIndex] == 0 && isBentGroupSilent(bentIndex))
            {
                free = bentIndex;
            }
        }

        if (free >= 0 && pitchRatio != 1.0)
        {
            _bentKeys[free] = key + 1;
            _bentRatios[free] = pitchRatio;
            _bentSourcePitches.AsSpan(free * SourcesPerBentKey, SourcesPerBentKey).Fill(-1);
            _areTargetsDirty = true;
        }
    }

    private bool isBentGroupSilent(int bentIndex)
        => !_isActive.AsSpan(PitchCount + (bentIndex * SourcesPerBentKey), SourcesPerBentKey).Contains(true);

    private void tuneBentSource(int source, double pitchRatio)
    {
        if (_bentSourcePitches[source] >= 0)
        {
            _increments[PitchCount + source] = Math.Min(0.45, _increments[_bentSourcePitches[source]] * pitchRatio);
        }
    }

    private int bentIndexOf(int key) => Array.IndexOf(_bentKeys, key + 1);

    /// <summary>Taste losgelassen.</summary>
    public void Release(OrganManual manual, int noteNumber)
    {
        int key = ((int)manual * PitchCount) + noteNumber;
        if ((uint)noteNumber >= PitchCount || !_isHeld[key])
        {
            return;
        }

        _isHeld[key] = false;
        for (int index = 0; index < _heldCount; index++)
        {
            if (_heldKeys[index] == key)
            {
                _heldKeys[index] = _heldKeys[--_heldCount];
                break;
            }
        }

        if (bentIndexOf(key) is var bentIndex and >= 0)
        {
            _bentKeys[bentIndex] = 0;
        }

        _areTargetsDirty = true;
    }

    /// <summary>Alle Tasten los.</summary>
    public void ReleaseAll()
    {
        Array.Clear(_isHeld);
        Array.Clear(_bentKeys);
        _heldCount = 0;
        _areTargetsDirty = true;
    }

    /// <summary>Löscht den Zustand vollständig.</summary>
    public void Reset()
    {
        ReleaseAll();
        Array.Clear(_gains);
        Array.Clear(_targets);
        Array.Clear(_isActive);
        Array.Clear(_filterStates);
        _activeCount = 0;
        _vibratoDelay.Clear();
        _oboe.Reset();
        _trumpet.Reset();
    }

    /// <summary>Ein Sample der Combo-Orgel (mono, vor Schwellpedal und Röhrenstufe).</summary>
    public double Process()
    {
        if (_areTargetsDirty)
        {
            RebuildTargets();
        }

        if (_activeCount == 0)
        {
            return ApplyVibrato(0.0);
        }

        double bus16 = 0.0;
        double bus8 = 0.0;
        double bus4 = 0.0;
        double busPedal = 0.0;
        if (!_isRamping)
        {
            // Eingeschwungen: keine Rampen, keine Abmeldungen – nur Quellen auf die Schienen summieren.
            ref int pitches = ref MemoryMarshal.GetArrayDataReference(_activePitches);
            ref double phases = ref MemoryMarshal.GetArrayDataReference(_phases);
            ref double increments = ref MemoryMarshal.GetArrayDataReference(_increments);
            ref double gains16 = ref MemoryMarshal.GetArrayDataReference(_gains);
            ref double gains8 = ref Unsafe.Add(ref gains16, SourceCount);
            ref double gains4 = ref Unsafe.Add(ref gains16, 2 * SourceCount);
            ref double gainsPedal = ref Unsafe.Add(ref gains16, 3 * SourceCount);
            for (int index = 0; index < _activeCount; index++)
            {
                int pitch = Unsafe.Add(ref pitches, index);
                ref double phase = ref Unsafe.Add(ref phases, pitch);
                double increment = Unsafe.Add(ref increments, pitch);
                double current = phase;
                double square = (current < 0.5 ? 1.0 : -1.0) + PolyBlep(current, increment) - PolyBlep(Wrap(current + 0.5), increment);
                phase = Wrap(current + increment);
                bus16 += Unsafe.Add(ref gains16, pitch) * square;
                bus8 += Unsafe.Add(ref gains8, pitch) * square;
                bus4 += Unsafe.Add(ref gains4, pitch) * square;
                busPedal += Unsafe.Add(ref gainsPedal, pitch) * square;
            }

            return Voice(bus16, bus8, bus4, busPedal);
        }

        bool isStillRamping = false;
        for (int index = 0; index < _activeCount; index++)
        {
            int pitch = _activePitches[index];
            double phase = _phases[pitch];
            double increment = _increments[pitch];
            double square = (phase < 0.5 ? 1.0 : -1.0) + PolyBlep(phase, increment) - PolyBlep(Wrap(phase + 0.5), increment);
            _phases[pitch] = Wrap(phase + increment);

            bus16 += Ramp(Bus16, pitch) * square;
            bus8 += Ramp(Bus8, pitch) * square;
            bus4 += Ramp(Bus4, pitch) * square;
            busPedal += Ramp(BusPedal, pitch) * square;
            isStillRamping |= IsRamping(pitch);

            if (IsSilent(pitch))
            {
                _isActive[pitch] = false;
                _activePitches[index] = _activePitches[--_activeCount];
                index--;
            }
        }

        _isRamping = isStillRamping;
        return Voice(bus16, bus8, bus4, busPedal);
    }

    private double Voice(double bus16, double bus8, double bus4, double busPedal)
    {
        double voice = _model == OrganModel.Farfisa ? FarfisaVoices(bus16, bus8, bus4) * FarfisaGain : VoxVoices(bus8);
        double pedal = LowPass2(busPedal, _coefficient300, 20) * 1.8;
        return ApplyVibrato((voice + pedal) * OutputGain);
    }

    private bool IsRamping(int pitch)
    {
        for (int bus = 0; bus < BusCount; bus++)
        {
            int index = (bus * SourceCount) + pitch;
            if (_gains[index] != _targets[index])
            {
                return true;
            }
        }

        return false;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static double PolyBlep(double phase, double increment)
    {
        if (phase < increment)
        {
            double position = phase / increment;
            return position + position - (position * position) - 1.0;
        }

        if (phase > 1.0 - increment)
        {
            double position = (phase - 1.0) / increment;
            return (position * position) + position + position + 1.0;
        }

        return 0.0;
    }

    private static double Wrap(double phase) => phase >= 1.0 ? phase - 1.0 : phase;

    private static double DrawbarLevel(double position)
        => position <= 0.0 ? 0.0 : AudioMath.DecibelsToGain(-3.0 * (8.0 - Math.Clamp(position, 0.0, 8.0)));

    private double Ramp(int bus, int pitch)
    {
        int index = (bus * SourceCount) + pitch;
        double gain = _gains[index];
        double target = _targets[index];
        if (gain != target)
        {
            gain = target > gain ? Math.Min(target, gain + _rampStep) : Math.Max(target, gain - _rampStep);
            _gains[index] = gain;
        }

        return gain;
    }

    private bool IsSilent(int pitch)
    {
        for (int bus = 0; bus < BusCount; bus++)
        {
            int index = (bus * SourceCount) + pitch;
            if (_gains[index] != 0.0 || _targets[index] != 0.0)
            {
                return false;
            }
        }

        return true;
    }

    // Fußlagen der gehaltenen Tasten auf die Schienen legen (bei Tastendruck oder Registerwechsel).
    private void RebuildTargets()
    {
        Array.Clear(_targets);
        bool isFarfisa = _model == OrganModel.Farfisa;
        bool uses16 = isFarfisa && (_farfisaVoices[(int)FarfisaVoice.Flute16] || _farfisaVoices[(int)FarfisaVoice.Strings16]);
        bool uses8 = !isFarfisa || _farfisaVoices[(int)FarfisaVoice.Flute8] || _farfisaVoices[(int)FarfisaVoice.Oboe8]
            || _farfisaVoices[(int)FarfisaVoice.Trumpet8] || _farfisaVoices[(int)FarfisaVoice.Strings8];
        bool uses4 = isFarfisa && (_farfisaVoices[(int)FarfisaVoice.Flute4] || _farfisaVoices[(int)FarfisaVoice.Strings4]);

        for (int index = 0; index < _heldCount; index++)
        {
            int key = _heldKeys[index];
            OrganManual manual = (OrganManual)(key / PitchCount);
            int note = key % PitchCount;
            _currentBentIndex = bentIndexOf(key);
            if (manual == OrganManual.Pedal)
            {
                AddTarget(BusPedal, note - 12, 1.0);
                AddTarget(BusPedal, note, 0.35);
                continue;
            }

            double manualLevel = manual == OrganManual.Lower ? 0.8 : 1.0;
            if (isFarfisa)
            {
                if (uses16)
                {
                    AddTarget(Bus16, note - 12, manualLevel);
                }

                if (uses8)
                {
                    AddTarget(Bus8, note, manualLevel);
                }

                if (uses4)
                {
                    AddTarget(Bus4, note + 12, manualLevel);
                }

                continue;
            }

            // Vox: alle Fußlagen auf eine Schiene, gewichtet mit den vier Fußlagen-Zugriegeln; IV ist eine Mixtur.
            double mixture = DrawbarLevel(_voxDrawbars[3]) * manualLevel;
            AddTarget(Bus8, note - 12, DrawbarLevel(_voxDrawbars[0]) * manualLevel);
            AddTarget(Bus8, note, DrawbarLevel(_voxDrawbars[1]) * manualLevel);
            AddTarget(Bus8, note + 12, DrawbarLevel(_voxDrawbars[2]) * manualLevel);
            AddTarget(Bus8, note + 19, mixture * 0.7);
            AddTarget(Bus8, note + 24, mixture * 0.8);
            AddTarget(Bus8, note + 28, mixture * 0.55);
            AddTarget(Bus8, note + 36, mixture * 0.5);
        }

        _areTargetsDirty = false;
        _isRamping = true;
    }

    // Gruppe der Taste, deren Fußlagen gerade gelegt werden (−1 = nicht verstimmt).
    private int _currentBentIndex = -1;

    private void AddTarget(int bus, int pitch, double level)
    {
        if ((uint)pitch >= PitchCount || level <= 0.0)
        {
            return;
        }

        if (_currentBentIndex >= 0)
        {
            pitch = bentSourceFor(pitch);
        }

        _targets[(bus * SourceCount) + pitch] += level;
        if (!_isActive[pitch])
        {
            _isActive[pitch] = true;
            _activePitches[_activeCount++] = pitch;
        }
    }

    // Quelle einer verstimmten Taste für eine ihrer Tonhöhen; neu belegte beginnen in der Phase der gemeinsamen Quelle.
    private int bentSourceFor(int pitch)
    {
        Span<int> pitches = _bentSourcePitches.AsSpan(_currentBentIndex * SourcesPerBentKey, SourcesPerBentKey);
        int position = pitches.IndexOf(pitch);
        if (position < 0)
        {
            position = pitches.IndexOf(-1);
            if (position < 0)
            {
                // Registerwechsel mit mehr Tonhöhen als Plätzen: die gemeinsame Quelle nehmen.
                return pitch;
            }

            pitches[position] = pitch;
            int source = (_currentBentIndex * SourcesPerBentKey) + position;
            _phases[PitchCount + source] = _phases[pitch];
            tuneBentSource(source, _bentRatios[_currentBentIndex]);
        }

        return PitchCount + (_currentBentIndex * SourcesPerBentKey) + position;
    }

    // Vox: ∿ = stark gefiltertes Rechteck (flötig, hohl), ∧ = offenes, helles Rechteck mit etwas weniger Bass.
    private double VoxVoices(double bus)
    {
        double smooth = LowPass2(bus, _coefficient500, 0) * 1.9;
        double bright = LowPass1(bus, _coefficient6000, 2);
        bright -= LowPass1(bright, _coefficient200, 3);
        return ((DrawbarLevel(_voxDrawbars[4]) * smooth) + (DrawbarLevel(_voxDrawbars[5]) * bright * 0.6)) * VoxGain;
    }

    private double FarfisaVoices(double bus16, double bus8, double bus4)
    {
        bool[] voices = _farfisaVoices;
        double sum = 0.0;
        if (voices[(int)FarfisaVoice.Flute16])
        {
            sum += LowPass2(bus16, _coefficient450, 4) * 1.6;
        }

        if (voices[(int)FarfisaVoice.Strings16])
        {
            sum += HighPass1(bus16, _coefficient700, 6) * 0.9;
        }

        if (voices[(int)FarfisaVoice.Flute8])
        {
            sum += LowPass2(bus8, _coefficient900, 7) * 1.5;
        }

        if (voices[(int)FarfisaVoice.Oboe8])
        {
            sum += _oboe.Process(bus8) * 1.4;
        }

        if (voices[(int)FarfisaVoice.Trumpet8])
        {
            sum += (_trumpet.Process(bus8) * 1.2) + (bus8 * 0.25);
        }

        if (voices[(int)FarfisaVoice.Strings8])
        {
            sum += HighPass1(bus8, _coefficient1400, 9);
        }

        if (voices[(int)FarfisaVoice.Flute4])
        {
            sum += LowPass2(bus4, _coefficient1800, 10) * 1.4;
        }

        if (voices[(int)FarfisaVoice.Strings4])
        {
            sum += HighPass1(bus4, _coefficient2600, 12);
        }

        // Helligkeit und Kniehebel-Booster: Höhen kippen, Booster macht zusätzlich lauter.
        double low = LowPass1(sum, _coefficient2000, 13);
        double brightness = 0.2 + (1.6 * Math.Min(1.3, _brilliance + (0.35 * _booster)));
        return (low + ((sum - low) * brightness)) * (1.0 + _booster);
    }

    private double ApplyVibrato(double input)
    {
        _vibratoDelay.Write(input);
        if (_vibrato == ComboVibrato.Off)
        {
            return input;
        }

        double rateHz = _isVibratoFast ? 7.2 : 5.6;
        double depthSeconds = (_vibrato == ComboVibrato.Heavy ? 0.0003 : 0.00012) * _vibratoDepth;
        _vibratoPhase = Wrap(_vibratoPhase + (rateHz / _sampleRate));
        double delaySeconds = 0.0015 + (depthSeconds * SineTable.Lookup(_vibratoPhase));
        return _vibratoDelay.Read(delaySeconds * _sampleRate);
    }

    private double LowPass1(double input, double coefficient, int slot)
    {
        double state = AudioMath.FlushTiny(_filterStates[slot] + ((input - _filterStates[slot]) * coefficient));
        _filterStates[slot] = state;
        return state;
    }

    private double LowPass2(double input, double coefficient, int slot) => LowPass1(LowPass1(input, coefficient, slot), coefficient, slot + 1);

    private double HighPass1(double input, double coefficient, int slot) => input - LowPass1(input, coefficient, slot);

    private double OnePole(double cutoffHz) => 1.0 - Math.Exp(-2.0 * Math.PI * Math.Min(cutoffHz, 0.45 * _sampleRate) / _sampleRate);
}

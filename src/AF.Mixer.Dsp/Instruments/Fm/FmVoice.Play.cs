namespace AF.Mixer.Dsp.Instruments.Fm;

/// <summary>
/// Spielweise einer FM-Stimme (Etappe 5): Unisono (Verstimmung und Stereobreite), Portamento, Legato-Notenwechsel und
/// die leichte Tonhöhendrift des Vintage-Modus.
/// </summary>
public sealed partial class FmVoice
{
    private const double GoldenRatioFraction = 0.6180339887498949;
    private const double MaximumDriftCents = 7.0;

    private double _pitchNote;
    private double _glideStepNotes;
    private bool _isGliding;
    private double _unisonPitchOctaves;
    private double _unisonLeftGain = 1.0;
    private double _unisonRightGain = 1.0;
    private bool _hasUnisonShaping;
    private double _driftOctaves;
    private double _driftTarget;
    private int _driftCountdown;

    /// <summary>Aktuelle (gleitende) Tonhöhe als Notennummer (für Tests und Anzeige).</summary>
    internal double PitchNote => _pitchNote;

    /// <inheritdoc />
    public override void ChangeNote(int noteNumber, float velocity)
    {
        FmSynthesizer? synthesizer = _synthesizer;
        if (synthesizer is null || !_isActive)
        {
            Start(noteNumber, velocity, isStolen: true);
            return;
        }

        FmPatch patch = synthesizer.CurrentPatch;
        _baseNoteNumber = Math.Clamp(noteNumber + patch.TransposeSemitones, 0, 127);
        for (int operatorNumber = 1; operatorNumber <= OperatorCount; operatorNumber++)
        {
            if (_isEnabled[operatorNumber])
            {
                ConfigureOperatorFrequency(patch.Operators[operatorNumber - 1], operatorNumber);
            }
        }

        // Legato: Hüllkurven laufen weiter, nur die Tonhöhe wechselt (mit Portamento gleitend).
        BeginGlide(patch, _pitchNote, patch.PortamentoSeconds > 0.0);
        _framesUntilControlUpdate = 0;
    }

    // Anschlag: Unisono-Lage, Portamento-Start, Drift.
    private void StartPlay(FmPatch patch)
    {
        int unisonCount = Math.Max(1, UnisonCount);
        if (unisonCount > 1)
        {
            // Gleichmäßig verteilt von −1 bis +1: Verstimmung und Panorama wachsen nach außen.
            double position = (UnisonIndex / (double)(unisonCount - 1) * 2.0) - 1.0;
            _unisonPitchOctaves = position * patch.UnisonDetuneCents * 0.5 / 1_200.0;
            double pan = position * patch.UnisonSpread;
            double normalization = 1.0 / Math.Sqrt(unisonCount);
            _unisonLeftGain = (pan <= 0.0 ? 1.0 : 1.0 - pan) * normalization;
            _unisonRightGain = (pan >= 0.0 ? 1.0 : 1.0 + pan) * normalization;
            _hasUnisonShaping = true;
        }
        else
        {
            _unisonPitchOctaves = 0.0;
            _unisonLeftGain = 1.0;
            _unisonRightGain = 1.0;
            _hasUnisonShaping = false;
        }

        double fromPitch = 0.0;
        bool shouldGlide = _synthesizer?.TryGetGlideStart(out fromPitch) == true;
        BeginGlide(patch, fromPitch, shouldGlide);
        _driftOctaves = 0.0;
        _driftTarget = 0.0;
        _driftCountdown = 0;
    }

    // Unisono-Stimmen starten mit versetzten Phasen, sonst klängen sie anfangs wie eine.
    private void OffsetUnisonPhases()
    {
        if (UnisonIndex == 0 || UnisonCount <= 1)
        {
            return;
        }

        for (int operatorNumber = 1; operatorNumber <= OperatorCount; operatorNumber++)
        {
            double offset = (UnisonIndex * GoldenRatioFraction * operatorNumber) % 1.0;
            _phases[operatorNumber] = (_phases[operatorNumber] + offset) % 1.0;
        }
    }

    private void BeginGlide(FmPatch patch, double fromPitchNote, bool shouldGlide)
    {
        if (!shouldGlide || Math.Abs(fromPitchNote - _baseNoteNumber) < 1e-9)
        {
            _pitchNote = _baseNoteNumber;
            _isGliding = false;
            return;
        }

        // Konstante Gleitzeit, egal wie weit der Sprung ist.
        double controlSteps = Math.Max(1.0, patch.PortamentoSeconds * _sampleRate / ControlIntervalFrames);
        _pitchNote = fromPitchNote;
        _glideStepNotes = (_baseNoteNumber - fromPitchNote) / controlSteps;
        _isGliding = true;
    }

    // Im Steuertakt: Portamento weiter, Drift weiter.
    private void AdvancePlay(FmPatch patch)
    {
        if (_isGliding)
        {
            _pitchNote += _glideStepNotes;
            if ((_glideStepNotes > 0.0 && _pitchNote >= _baseNoteNumber) || (_glideStepNotes < 0.0 && _pitchNote <= _baseNoteNumber))
            {
                _pitchNote = _baseNoteNumber;
                _isGliding = false;
            }
        }

        double vintage = patch.VintageAmount;
        if (vintage <= 0.0)
        {
            _driftOctaves = 0.0;
            return;
        }

        // Langsame Zufallsdrift: etwa alle 0,4 s ein neues Ziel, sanft angesteuert.
        if (--_driftCountdown <= 0)
        {
            _driftTarget = NextRandom(ref _randomState);
            _driftCountdown = (int)(0.4 * _sampleRate / ControlIntervalFrames);
        }

        double targetOctaves = _driftTarget * vintage * MaximumDriftCents / 1_200.0;
        _driftOctaves += (targetOctaves - _driftOctaves) * 0.002;
    }
}

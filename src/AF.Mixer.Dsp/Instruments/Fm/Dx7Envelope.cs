namespace AF.Mixer.Dsp.Instruments.Fm;

/// <summary>
/// Hüllkurve eines DX7-Operators: vier Raten und vier Pegel, logarithmischer Verlauf, schnellerer Anstieg
/// aus der Stille (wie beim Original), Raten-Skalierung nach Tonhöhe. Pegel in 1/256 Oktaven (Q24-Festkomma intern),
/// Raten auf 44,1 kHz kalibriert und auf die tatsächliche Abtastrate umgerechnet.
/// Nachgebildet nach dem dokumentierten Verhalten des Originals (vgl. das quelloffene „Music Synthesizer for Android“).
/// </summary>
public sealed class Dx7Envelope
{
    private const int StageCount = 4;
    private const long RisingJumpTarget = 1716L << 16;
    private const long RisingCeiling = 17L << 24;
    private static readonly int[] LowOutputLevelTable = [0, 5, 9, 13, 17, 20, 23, 25, 27, 29, 31, 33, 35, 37, 39, 41, 42, 43, 45, 46];

    private readonly int[] _rates = new int[StageCount];
    private readonly int[] _levels = new int[StageCount];
    private int _outputLevel;
    private int _rateScaling;
    private long _currentLevel;
    private long _targetLevel;
    private long _increment;
    private int _stageIndex;
    private bool _isRising;
    private bool _isKeyDown;
    private double _sampleRateFactor = 1.0;

    /// <summary>Aktueller Pegel in 1/256 Oktaven · 2^16.</summary>
    public long CurrentLevel => _currentLevel;

    /// <summary>True, solange die Taste gedrückt ist.</summary>
    public bool IsKeyDown => _isKeyDown;

    /// <summary>True, wenn die letzte Phase erreicht und abgeschlossen ist.</summary>
    public bool IsFinished => _stageIndex >= StageCount;

    /// <summary>Wandelt einen Ausgangspegel 0–99 in die interne logarithmische Skala.</summary>
    public static int ScaleOutputLevel(int outputLevel)
        => outputLevel >= 20 ? 28 + outputLevel : LowOutputLevelTable[Math.Clamp(outputLevel, 0, 19)];

    /// <summary>Setzt die Abtastrate.</summary>
    public void Prepare(double sampleRate) => _sampleRateFactor = 44_100.0 / sampleRate;

    /// <summary>Startet die Hüllkurve für einen Anschlag.</summary>
    /// <param name="rates">Raten R1–R4 (0–99).</param>
    /// <param name="levels">Pegel L1–L4 (0–99).</param>
    /// <param name="outputLevel">Operator-Pegel inkl. Tastatur- und Anschlagskalierung (interne Skala · 32).</param>
    /// <param name="rateScaling">Ratenzuschlag durch die Tonhöhe.</param>
    public void Start(ReadOnlySpan<int> rates, ReadOnlySpan<int> levels, int outputLevel, int rateScaling)
    {
        rates[..StageCount].CopyTo(_rates);
        levels[..StageCount].CopyTo(_levels);
        _outputLevel = outputLevel;
        _rateScaling = rateScaling;
        _currentLevel = 0;
        _isKeyDown = true;
        AdvanceTo(0);
    }

    /// <summary>Taste losgelassen: springt in die vierte Phase.</summary>
    public void Release()
    {
        if (!_isKeyDown)
        {
            return;
        }

        _isKeyDown = false;
        AdvanceTo(3);
    }

    /// <summary>Beendet sofort.</summary>
    public void Stop()
    {
        _isKeyDown = false;
        _stageIndex = StageCount;
        _currentLevel = 0;
    }

    /// <summary>Nächster Pegelwert (ein Sample).</summary>
    public long NextLevel()
    {
        bool isRunningStage = _stageIndex < 3 || (_stageIndex < StageCount && !_isKeyDown);
        if (!isRunningStage)
        {
            return _currentLevel;
        }

        if (_isRising)
        {
            if (_currentLevel < RisingJumpTarget)
            {
                _currentLevel = RisingJumpTarget;
            }

            _currentLevel += ((RisingCeiling - _currentLevel) >> 24) * _increment;
            if (_currentLevel >= _targetLevel)
            {
                _currentLevel = _targetLevel;
                AdvanceTo(_stageIndex + 1);
            }
        }
        else
        {
            _currentLevel -= _increment;
            if (_currentLevel <= _targetLevel)
            {
                _currentLevel = _targetLevel;
                AdvanceTo(_stageIndex + 1);
            }
        }

        return _currentLevel;
    }

    private void AdvanceTo(int newStageIndex)
    {
        _stageIndex = newStageIndex;
        if (_stageIndex >= StageCount)
        {
            return;
        }

        int stageLevel = _levels[_stageIndex];
        int actualLevel = (ScaleOutputLevel(stageLevel) >> 1 << 6) + _outputLevel - 4256;
        actualLevel = Math.Max(16, actualLevel);
        _targetLevel = (long)actualLevel << 16;
        _isRising = _targetLevel > _currentLevel;

        int quantizedRate = (_rates[_stageIndex] * 41) >> 6;
        quantizedRate = Math.Min(63, quantizedRate + _rateScaling);
        long incrementPerSample = (4L + (quantizedRate & 3)) << (2 + (quantizedRate >> 2));
        _increment = Math.Max(1L, (long)(incrementPerSample * _sampleRateFactor));
    }
}

namespace AF.Mixer.Engine.Playback;

/// <summary>
/// Abhörschutz am Ausgang zur Soundkarte – nicht im Export und nicht in den Pegelanzeigen. Unterhalb von 0 dBFS bleibt
/// das Signal unverändert. Darüber greift er in drei Stufen ein:
/// ungültige Werte (NaN, unendlich – etwa aus einem fehlerhaften Plugin) werden zu Stille; Spitzen über 0 dBFS werden
/// zurückgeregelt statt hart abgeschnitten; und bei extremem Pegel (über +12 dBFS, typisch für eine Rückkopplung)
/// wird der Ausgang auf −12 dBFS gedämpft, bis sich das Signal eine Sekunde lang beruhigt hat.
/// </summary>
public sealed class MonitorProtector
{
    /// <summary>Pegel, ab dem der Ausgang gedämpft wird (+12 dBFS).</summary>
    public const float ExtremeLevel = 4f;

    /// <summary>Obergrenze des Ausgangs, solange gedämpft wird (−12 dBFS).</summary>
    public const float DuckedCeiling = 0.25f;

    private const double ReleaseSeconds = 0.15;
    private const double DuckHoldSeconds = 1.0;

    private double _gain = 1.0;
    private double _releaseCoefficient = 0.001;
    private int _duckHoldSamples = 48_000;
    private int _remainingDuckSamples;
    private bool _isLimiting;
    private int _limitCount;
    private int _duckCount;
    private int _invalidCount;

    /// <summary>Wie oft Spitzen über 0 dBFS zurückgeregelt wurden (jeder zusammenhängende Eingriff zählt einmal).</summary>
    public int LimitCount => Volatile.Read(ref _limitCount);

    /// <summary>Wie oft der Ausgang wegen extremem Pegel gedämpft wurde.</summary>
    public int DuckCount => Volatile.Read(ref _duckCount);

    /// <summary>Wie oft ungültige Werte (NaN, unendlich) durch Stille ersetzt wurden (Blöcke).</summary>
    public int InvalidCount => Volatile.Read(ref _invalidCount);

    /// <summary>True, solange der Ausgang wegen extremem Pegel gedämpft ist.</summary>
    public bool IsDucked => Volatile.Read(ref _remainingDuckSamples) > 0;

    /// <summary>Stellt die Zeitkonstanten auf die Abtastrate ein.</summary>
    public void Prepare(double sampleRate)
    {
        _releaseCoefficient = 1.0 - Math.Exp(-1.0 / (ReleaseSeconds * sampleRate));
        _duckHoldSamples = (int)(DuckHoldSeconds * sampleRate);
    }

    /// <summary>Setzt die Zähler zurück.</summary>
    public void ResetCounts()
    {
        Interlocked.Exchange(ref _limitCount, 0);
        Interlocked.Exchange(ref _duckCount, 0);
        Interlocked.Exchange(ref _invalidCount, 0);
    }

    /// <summary>Schützt einen verschachtelten Stereo-Block (L, R, L, R …) an Ort und Stelle. Audio-Thread, ohne Speicheranforderung.</summary>
    public void Process(Span<float> interleaved)
    {
        double gain = _gain;
        int remainingDuckSamples = _remainingDuckSamples;
        bool hadInvalidSamples = false;
        for (int index = 0; index + 1 < interleaved.Length; index += 2)
        {
            float left = interleaved[index];
            float right = interleaved[index + 1];
            if (!float.IsFinite(left) || !float.IsFinite(right))
            {
                left = 0f;
                right = 0f;
                hadInvalidSamples = true;
            }

            float peak = Math.Max(Math.Abs(left), Math.Abs(right));
            if (peak > ExtremeLevel)
            {
                if (remainingDuckSamples == 0)
                {
                    Interlocked.Increment(ref _duckCount);
                }

                remainingDuckSamples = _duckHoldSamples;
            }
            else if (remainingDuckSamples > 0 && peak <= 1f)
            {
                remainingDuckSamples--;
            }
            else if (remainingDuckSamples > 0)
            {
                // Noch zu laut: Die Sekunde Ruhe beginnt von vorn.
                remainingDuckSamples = _duckHoldSamples;
            }

            float ceiling = remainingDuckSamples > 0 ? DuckedCeiling : 1f;
            double targetGain = peak > ceiling ? ceiling / peak : 1.0;
            if (targetGain < gain)
            {
                // Sofort zurückregeln (kein Vorgriff: der Schutz darf keine Latenz kosten).
                gain = targetGain;
                if (!_isLimiting)
                {
                    _isLimiting = true;
                    Interlocked.Increment(ref _limitCount);
                }
            }
            else
            {
                gain += (targetGain - gain) * _releaseCoefficient;
                if (gain > 0.9999)
                {
                    gain = 1.0;
                    _isLimiting = false;
                }
            }

            interleaved[index] = (float)(left * gain);
            interleaved[index + 1] = (float)(right * gain);
        }

        if (hadInvalidSamples)
        {
            Interlocked.Increment(ref _invalidCount);
        }

        _gain = gain;
        Volatile.Write(ref _remainingDuckSamples, remainingDuckSamples);
    }
}

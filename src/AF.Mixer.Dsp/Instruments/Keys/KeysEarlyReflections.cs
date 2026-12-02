namespace AF.Mixer.Dsp.Instruments.Keys;

/// <summary>
/// Frühe Reflexionen des Raums der AF Keys: Deckel, Bühnenboden und nahe Wände werfen den Klang wenige Millisekunden
/// nach dem Direktschall zurück. Erst sie lassen einen Anschlag im Saal weich „aufblühen“, bevor der diffuse Nachhall
/// einsetzt. Sieben Rückwürfe je Seite, links und rechts verschieden, mit leichter Höhendämpfung. Der Puffer wird in
/// <see cref="Prepare"/> angelegt.
/// </summary>
internal sealed class KeysEarlyReflections
{
    private const double MaximumSeconds = 0.075;

    // (Verzögerung in ms, Pegel) je Raum; Platte: keine Reflexionen.
    private static readonly (double Milliseconds, double Gain)[] StudioLeft = [(2.1, 0.5), (3.9, 0.4), (5.7, 0.33), (7.4, 0.27), (9.8, 0.22), (12.3, 0.17), (15.1, 0.13)];
    private static readonly (double Milliseconds, double Gain)[] StudioRight = [(2.6, 0.48), (4.4, 0.38), (6.3, 0.31), (8.1, 0.26), (10.6, 0.2), (13.4, 0.16), (16.2, 0.12)];
    private static readonly (double Milliseconds, double Gain)[] HallLeft = [(5.3, 0.55), (9.7, 0.42), (13.1, 0.38), (17.9, 0.3), (23.6, 0.26), (29.4, 0.2), (34.8, 0.16)];
    private static readonly (double Milliseconds, double Gain)[] HallRight = [(6.1, 0.52), (8.8, 0.45), (14.6, 0.36), (19.3, 0.29), (22.4, 0.25), (31.1, 0.19), (36.2, 0.15)];
    private static readonly (double Milliseconds, double Gain)[] ChurchLeft = [(11.2, 0.5), (19.7, 0.42), (27.3, 0.36), (36.1, 0.31), (44.8, 0.27), (55.2, 0.22), (66.9, 0.18)];
    private static readonly (double Milliseconds, double Gain)[] ChurchRight = [(12.9, 0.48), (21.4, 0.41), (29.8, 0.35), (38.6, 0.3), (47.1, 0.26), (58.3, 0.21), (69.7, 0.17)];

    private readonly int[] _leftTaps = new int[7];
    private readonly int[] _rightTaps = new int[7];
    private readonly float[] _leftGains = new float[7];
    private readonly float[] _rightGains = new float[7];
    private float[] _left = [];
    private float[] _right = [];
    private int _write;
    private int _tapCount;
    private double _sampleRate = 48_000.0;
    private double _toneCoefficient;
    private double _leftTone;
    private double _rightTone;

    /// <summary>Legt den Puffer an.</summary>
    public void Prepare(double sampleRate)
    {
        _sampleRate = sampleRate;
        int length = 1;
        while (length < (int)(MaximumSeconds * sampleRate) + 4)
        {
            length <<= 1;
        }

        _left = new float[length];
        _right = new float[length];
        _toneCoefficient = 1.0 - Math.Exp(-2.0 * Math.PI * 6_500.0 / sampleRate);
        Reset();
    }

    /// <summary>Löscht den Puffer.</summary>
    public void Reset()
    {
        Array.Clear(_left);
        Array.Clear(_right);
        _write = 0;
        _leftTone = 0.0;
        _rightTone = 0.0;
    }

    /// <summary>Wählt die Reflexionen des Raums und ihren Gesamtpegel.</summary>
    public void Configure(KeysRoomType room, double level)
    {
        (double Milliseconds, double Gain)[]? left = room switch
        {
            KeysRoomType.Studio => StudioLeft,
            KeysRoomType.Hall => HallLeft,
            KeysRoomType.Church => ChurchLeft,
            _ => null,
        };
        (double Milliseconds, double Gain)[]? right = room switch
        {
            KeysRoomType.Studio => StudioRight,
            KeysRoomType.Hall => HallRight,
            KeysRoomType.Church => ChurchRight,
            _ => null,
        };
        if (left is null || right is null || level <= 0.0 || _left.Length == 0)
        {
            _tapCount = 0;
            return;
        }

        _tapCount = 7;
        for (int tap = 0; tap < 7; tap++)
        {
            _leftTaps[tap] = Math.Min(_left.Length - 1, (int)(left[tap].Milliseconds * 0.001 * _sampleRate));
            _rightTaps[tap] = Math.Min(_right.Length - 1, (int)(right[tap].Milliseconds * 0.001 * _sampleRate));
            _leftGains[tap] = (float)(left[tap].Gain * level);
            _rightGains[tap] = (float)(right[tap].Gain * level);
        }
    }

    /// <summary>Fügt die Reflexionen hinzu (in place). Über Kreuz: links hört auch Rückwürfe der rechten Seite.</summary>
    public void Process(Span<float> left, Span<float> right)
    {
        if (_tapCount == 0)
        {
            return;
        }

        int mask = _left.Length - 1;
        for (int frame = 0; frame < left.Length; frame++)
        {
            _left[_write] = left[frame];
            _right[_write] = right[frame];
            double reflectedLeft = 0.0;
            double reflectedRight = 0.0;
            for (int tap = 0; tap < _tapCount; tap++)
            {
                // Abwechselnd von der eigenen und der anderen Seite: wirkt breit, ohne zu verschmieren.
                float[] sourceLeft = (tap & 1) == 0 ? _left : _right;
                float[] sourceRight = (tap & 1) == 0 ? _right : _left;
                reflectedLeft += sourceLeft[(_write - _leftTaps[tap]) & mask] * _leftGains[tap];
                reflectedRight += sourceRight[(_write - _rightTaps[tap]) & mask] * _rightGains[tap];
            }

            _leftTone += (reflectedLeft - _leftTone) * _toneCoefficient;
            _rightTone += (reflectedRight - _rightTone) * _toneCoefficient;
            left[frame] += (float)_leftTone;
            right[frame] += (float)_rightTone;
            _write = (_write + 1) & mask;
        }

        _leftTone = AudioMath.FlushTiny(_leftTone);
        _rightTone = AudioMath.FlushTiny(_rightTone);
    }
}

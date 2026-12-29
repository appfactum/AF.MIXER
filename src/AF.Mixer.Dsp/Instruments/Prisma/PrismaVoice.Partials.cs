using System.Runtime.Intrinsics;

namespace AF.Mixer.Dsp.Instruments.Prisma;

/// <summary>Momentaufnahme einer Stimme für die Anzeige.</summary>
/// <param name="Identity">Eindeutig je Anschlag.</param>
/// <param name="Note">Gespielte Taste.</param>
/// <param name="PartialCount">Zahl der gültigen Teiltöne.</param>
/// <param name="Level">Lautstärke der Stimme 0 … 1.</param>
/// <param name="Morph">Anteil von B an der Farbe, wie er gerade klingt.</param>
/// <param name="ReliefOctaves">Verschiebung der Frequenz des Reliefs durch die Modulation in Oktaven.</param>
public readonly record struct PrismaVoiceView(long Identity, int Note, int PartialCount, float Level, float Morph, float ReliefOctaves);

// Die Teiltöne einer Stimme: Morph, Brechung, Relief, Ausklang, Fächer und die Summe der Sinusschwingungen.
public sealed partial class PrismaVoice
{
    private const int Capacity = PrismaParameters.MaximumPartials;
    private const int Lanes = 8;
    private const int ControlSize = 128;
    private const float SilentLevel = 2e-6f;
    private const double MagnetSeconds = 0.025;
    private const double ShortestBlurSeconds = 0.006;
    private static readonly Vector256<float> s_ln2 = Vector256.Create(0.693_147_2f);
    private static readonly Vector256<float> s_noisePitches = Vector256.Log2(Vector256.Create(120f, 240f, 480f, 960f, 1_920f, 3_840f, 7_680f, 15_360f));
    private static readonly float[] s_numbers = [.. Enumerable.Range(0, Capacity).Select(index => (float)index)];
    private static readonly float[] s_harmonics = [.. Enumerable.Range(1, Capacity).Select(harmonic => MathF.Log2(harmonic))];
    private static readonly float[] s_beatRates = [.. Enumerable.Range(0, Capacity).Select(index => (float)(Math.Tau * (0.12 + (0.75 * (index * 0.618_034 % 1.0)))))];
    private static readonly float[] s_wanderPhases = [.. Enumerable.Range(0, Capacity).Select(index => (float)(index * 1.7 % Math.Tau))];
    private static readonly float[] s_jitterRates = [.. Enumerable.Range(0, Capacity).Select(index => (float)(3.0 + (9.0 * (index * 0.754_877 % 1.0))))];
    private static readonly float[][] s_fans =
    [
        [.. Enumerable.Range(0, Capacity).Select(index => (float)((((index * 0.618_034) + 0.5) % 1.0 * 2.0) - 1.0))],
        [.. Enumerable.Range(0, Capacity).Select(index => (float)Math.Min(1.0, (Math.Log2(index + 1) / 2.8) - 1.0))],
        [.. Enumerable.Range(0, Capacity).Select(index => (float)((index % 2 == 0 ? -1.0 : 1.0) * Math.Min(1.0, index / 5.0)))],
    ];

    // Resonanzen der Vokale u, o, a, e, i: Frequenz in Hertz und Stärke.
    private static readonly (float Frequency, float Strength)[][] s_vowels =
    [
        [(320f, 1f), (800f, 0.36f), (2_240f, 0.1f), (3_300f, 0.08f)],
        [(500f, 1f), (900f, 0.56f), (2_410f, 0.17f), (3_350f, 0.14f)],
        [(760f, 1f), (1_150f, 0.62f), (2_550f, 0.34f), (3_450f, 0.24f)],
        [(480f, 1f), (1_900f, 0.52f), (2_550f, 0.38f), (3_450f, 0.24f)],
        [(300f, 1f), (2_350f, 0.42f), (2_950f, 0.42f), (3_550f, 0.26f)],
    ];

    private readonly float[] _pitches = new float[Capacity];
    private readonly float[] _magnet = new float[Capacity];
    private readonly float[] _levels = new float[Capacity];
    private readonly float[] _real = new float[Capacity];
    private readonly float[] _imaginary = new float[Capacity];
    private readonly float[] _stepReal = new float[Capacity];
    private readonly float[] _stepImaginary = new float[Capacity];
    private readonly float[] _gainLeft = new float[Capacity];
    private readonly float[] _gainRight = new float[Capacity];
    private readonly float[] _rampLeft = new float[Capacity];
    private readonly float[] _rampRight = new float[Capacity];
    private readonly float[][] _ratios = [new float[Capacity], new float[Capacity]];
    private readonly float[][] _colors = [new float[Capacity], new float[Capacity]];
    private readonly float[][] _motions = [new float[Capacity], new float[Capacity]];
    private readonly float[] _frame = new float[Capacity];
    private readonly double[] _travels = new double[PrismaParameters.SourceCount];
    private readonly double[] _places = new double[PrismaParameters.SourceCount];
    private readonly double[] _strikePlaces = new double[PrismaParameters.SourceCount];
    private readonly PrismaNoise _noise = new();
    private Vector256<float> _noiseLevels;
    private int _partialCount;
    private int _controlLeft;
    private double _seconds;
    private long _identity;
    private float _strikeGain;
    private float _shownMorph;
    private float _shownRelief;

    /// <summary>Zahl der gerechneten Teiltöne.</summary>
    internal int PartialCount => _partialCount;

    /// <summary>Gespielte Taste.</summary>
    internal int PlayingNote => _playingNote;

    /// <summary>Kopiert Tonhöhe und Stärke der Teiltöne für die Anzeige.</summary>
    internal PrismaVoiceView CopyPartials(Span<float> pitches, Span<float> levels)
    {
        int count = Math.Min(_partialCount, pitches.Length);
        for (int partial = 0; partial < count; partial++)
        {
            pitches[partial] = _pitches[partial];
            levels[partial] = MathF.Sqrt((_gainLeft[partial] * _gainLeft[partial]) + (_gainRight[partial] * _gainRight[partial]));
        }

        return new PrismaVoiceView(_identity, _playingNote, count, _previousGain * (float)_amplitudeEnvelope.CurrentLevel, _shownMorph, _shownRelief);
    }

    private void preparePartials(double sampleRate) => _noise.Prepare(sampleRate);

    // Beginnt eine Note: Zeiger in eine feste, unauffällige Lage, Verläufe an den Anfang.
    private void startPartials(PrismaParameters parameters, bool keepsRinging)
    {
        _identity = StartOrder;
        _controlLeft = 0;
        if (keepsRinging)
        {
            return;
        }

        _seconds = 0.0;
        _partialCount = 0;
        uint spread = UnisonIndex == 0 ? 0u : _seed;
        for (int partial = 0; partial < Capacity; partial++)
        {
            // Verteilte Phasen halten die Spitzen niedrig; Unisono-Stimmen beginnen verschieden.
            double phase = (partial * (double)partial * 0.37 % 1.0) + (spread == 0u ? 0.0 : RandomOf(spread, (uint)partial + 16u) * 0.5);
            (double sine, double cosine) = Math.SinCos(Math.Tau * phase);
            (_real[partial], _imaginary[partial]) = ((float)cosine, (float)sine);
        }

        Array.Clear(_gainLeft);
        Array.Clear(_gainRight);
        Array.Clear(_rampLeft);
        Array.Clear(_rampRight);
        _noise.Reset(_seed);
        _strikeGain = (float)(0.35 + (0.65 * _velocity));
        for (int source = 0; source < PrismaParameters.SourceCount; source++)
        {
            _travels[source] = _unisonPlace * parameters.Scatter * 0.25;
            _strikePlaces[source] = 0.0;
        }
    }

    private void renderPartials(PrismaParameters parameters, PrismaRuntime runtime, Span<float> left, Span<float> right)
    {
        int done = 0;
        while (done < left.Length)
        {
            if (_controlLeft == 0)
            {
                updatePartials(parameters, runtime);
                _controlLeft = ControlSize;
            }

            int count = Math.Min(left.Length - done, _controlLeft);
            sum(left.Slice(done, count), right.Slice(done, count));
            _noise.Render(_noiseLevels, left.Slice(done, count), right.Slice(done, count));
            _controlLeft -= count;
            done += count;
        }

        renderStrike(parameters, runtime, left, right);
    }

    private double shareOf(PrismaParameters parameters, double split, PrismaModDestination destination)
        => Math.Clamp((parameters.IsMorphSplit ? split : parameters.Morph) + parameters.MorphOffset + modulated(PrismaModDestination.Morph) + modulated(destination)
            + (parameters.KeyToMorph * (_note - 60.0) / 24.0) + (parameters.VelocityToMorph * (_velocity - 0.5)), 0.0, 1.0);

    // Alle 128 Samples: neue Tonhöhe, Stärke und Lage jedes Teiltons.
    private void updatePartials(PrismaParameters parameters, PrismaRuntime runtime)
    {
        double interval = ControlSize / _sampleRate;
        bool isFirst = _partialCount == 0;
        double pitchShare = shareOf(parameters, parameters.MorphPitch, PrismaModDestination.MorphPitch);
        float colorShare = (float)shareOf(parameters, parameters.MorphColor, PrismaModDestination.MorphColor);
        float motionShare = (float)shareOf(parameters, parameters.MorphMotion, PrismaModDestination.MorphMotion);
        float noiseShare = (float)shareOf(parameters, parameters.MorphNoise, PrismaModDestination.MorphNoise);
        _shownMorph = colorShare;
        double keyOctave = Math.Log2(440.0) + ((_note - 69.0) / 12.0);
        int count = countPartials(parameters, runtime, keyOctave);
        double bend = 0.0;
        Vector256<float> noise = Vector256<float>.Zero;
        for (int source = 0; source < PrismaParameters.SourceCount; source++)
        {
            float share = source == 0 ? 1f - noiseShare : noiseShare;
            float motion = source == 0 ? 1f - motionShare : motionShare;
            advance(parameters, runtime, source, interval, out double frame);
            readRatios(parameters, runtime, source, count);
            noise += readNoise(runtime, source, frame) * (share * (float)Math.Clamp(parameters.Sources[source].Noise + modulated(PrismaModDestination.Noise), 0.0, 1.0) * 1.6f);
            bend += motion * bendOf(runtime, source, frame);
        }

        refract(parameters, count, (float)pitchShare, (float)keyOctave, interval, isFirst);
        for (int source = 0; source < PrismaParameters.SourceCount; source++)
        {
            readLevels(parameters, runtime, source, count);
        }

        shape(parameters, runtime, count, colorShare, motionShare, (float)(bend + ((_playedPitch - _note) / 12.0)), interval, isFirst);
        _noiseLevels = noise * exp2(relief(parameters, runtime, s_noisePitches));
        for (int partial = count; partial < _partialCount; partial++)
        {
            (_rampLeft[partial], _rampRight[partial]) = (-_gainLeft[partial] / ControlSize, -_gainRight[partial] / ControlSize);
        }

        _partialCount = Math.Max(count, isFirst ? 0 : _partialCount);
        _seconds += interval;
    }

    // Harmonische Quellen füllen bis zur Hörgrenze auf, schräge haben ihre feste Zahl.
    private static int countPartials(PrismaParameters parameters, PrismaRuntime runtime, double keyOctave)
    {
        int needed = 0;
        for (int source = 0; source < PrismaParameters.SourceCount; source++)
        {
            PrismaSpectrum? spectrum = runtime.Spectra[source];
            bool isHarmonic = spectrum?.IsHarmonic ?? true;
            needed = Math.Max(needed, isHarmonic ? (int)(18_500.0 / Math.Pow(2.0, keyOctave + (parameters.Sources[source].PitchSemitones / 12.0))) + 1 : spectrum!.PartialCount);
        }

        return Math.Clamp((Math.Min(needed, parameters.PartialCount) + (2 * Lanes) - 1) / (2 * Lanes) * (2 * Lanes), 2 * Lanes, Capacity);
    }

    // Verlauf einer Quelle: Stelle weiterschieben und in den benutzten Teil falten.
    private void advance(PrismaParameters parameters, PrismaRuntime runtime, int source, double interval, out double frame)
    {
        PrismaSourceSettings settings = parameters.Sources[source];
        double position = Math.Clamp(settings.Position + modulated(PrismaModDestination.Position) + modulated(PrismaModDestination.PositionA + source), 0.0, 1.0);
        double scan = settings.Scan + (modulated(PrismaModDestination.Scan) * 2.0);
        if (runtime.Spectra[source] is not { } spectrum)
        {
            // Live: Die Position ist der Abstand zu jetzt; eingefroren läuft die Stelle durch den Speicher.
            double reach = PrismaLiveSpectrum.FrameCapacity * 0.96;
            _travels[source] += _owner.IsLiveFrozen && !parameters.IsFrozen ? scan * interval * PrismaLiveSpectrum.FramesPerSecond / reach : 0.0;
            double delay = fold(position - (_owner.IsLiveFrozen ? _travels[source] : 0.0), PrismaTravel.PingPong);
            _places[source] = delay;
            frame = Math.Max(0.0, _owner.Live.Written - 2.001 - (delay * reach));
            return;
        }

        double span = Math.Max(0.02, settings.End - settings.Begin);
        double length = Math.Max(1.0, span * (spectrum.FrameCount - 1));
        double place = fold(position + _travels[source], settings.Travel);
        _travels[source] += parameters.IsFrozen ? 0.0 : scan * interval * spectrum.FramesPerSecond / length;
        _places[source] = settings.Begin + (place * span);
        frame = Math.Clamp(_places[source] * (spectrum.FrameCount - 1), 0.0, spectrum.FrameCount - 1.001);
    }

    private static double fold(double place, PrismaTravel travel) => travel switch
    {
        PrismaTravel.Loop => place - Math.Floor(place),
        PrismaTravel.PingPong => 1.0 - Math.Abs(1.0 - (place - (2.0 * Math.Floor(place * 0.5)))),
        _ => Math.Clamp(place, 0.0, 1.0),
    };

    private static void readRatios(PrismaParameters parameters, PrismaRuntime runtime, PrismaSpectrum? spectrum, float[] target, int source, int count)
    {
        float offset = (float)((parameters.Sources[source].PitchSemitones / 12.0) + (parameters.Sources[source].FineCents / 1_200.0)
            + (spectrum is null ? 0.0 : Math.Log2(spectrum.RootFrequency) - runtime.RootOctaves[source]));
        int known = spectrum is null ? 0 : Math.Min(count, spectrum.PartialCount);
        for (int partial = 0; partial < known; partial++)
        {
            target[partial] = spectrum!.Ratios[partial] + offset;
        }

        // Was die Quelle nicht hat, setzt ihre Reihe fort: So findet beim Morph jeder Teilton ein Gegenstück.
        bool isHarmonic = spectrum?.IsHarmonic ?? true;
        float last = known > 0 ? spectrum!.Ratios[known - 1] - s_harmonics[known - 1] : 0f;
        for (int partial = known; partial < count; partial++)
        {
            target[partial] = s_harmonics[partial] + (isHarmonic ? 0f : last) + offset;
        }
    }

    private void readRatios(PrismaParameters parameters, PrismaRuntime runtime, int source, int count)
        => readRatios(parameters, runtime, runtime.Spectra[source], _ratios[source], source, count);

    private static double bendOf(PrismaRuntime runtime, int source, double frame)
    {
        if (runtime.Spectra[source] is not { } spectrum)
        {
            return 0.0;
        }

        int index = (int)frame;
        return spectrum.Bend[index] + ((spectrum.Bend[Math.Min(index + 1, spectrum.FrameCount - 1)] - spectrum.Bend[index]) * (frame - index));
    }

    private Vector256<float> readNoise(PrismaRuntime runtime, int source, double frame)
    {
        if (runtime.Spectra[source] is not { } spectrum)
        {
            return Vector256.Create(_owner.Live.NoiseAt((long)frame));
        }

        return Vector256.Create<float>(spectrum.Noise.AsSpan((int)frame * PrismaSpectrum.NoiseBandCount, PrismaSpectrum.NoiseBandCount));
    }

    // Brechung: Tonhöhen beider Quellen mischen, dehnen, versetzen und vom Magneten einrasten lassen.
    private void refract(PrismaParameters parameters, int count, float share, float keyOctave, double interval, bool isFirst)
    {
        float stretch = 1f + (float)(Math.Clamp(parameters.Stretch + parameters.StretchOffset + modulated(PrismaModDestination.Stretch), -1.0, 1.0) * 0.5);
        float shift = (float)(Math.Clamp(parameters.Shift + modulated(PrismaModDestination.Shift), -1.0, 1.0) * 0.6);
        Vector256<float> share8 = Vector256.Create(share);
        Vector256<float> stretch8 = Vector256.Create(stretch);
        Vector256<float> key8 = Vector256.Create(keyOctave);
        for (int partial = 0; partial < count; partial += Lanes)
        {
            Vector256<float> first = Vector256.LoadUnsafe(ref _ratios[0][partial]);
            Vector256<float> ratio = first + ((Vector256.LoadUnsafe(ref _ratios[1][partial]) - first) * share8);
            ratio *= stretch8;
            if (shift != 0f)
            {
                Vector256<float> moved = exp2(ratio) + (Vector256.Create(shift) * Vector256.Min(Vector256<float>.One, Vector256.LoadUnsafe(ref s_numbers[partial])));
                ratio = Vector256.Log2(Vector256.Max(moved, Vector256.Create(0.05f)));
            }

            (ratio + key8).StoreUnsafe(ref _pitches[partial]);
        }

        if (parameters.MagnetTarget == PrismaMagnetTarget.Free)
        {
            if (isFirst)
            {
                Array.Clear(_magnet, 0, count);
            }
            else
            {
                pull(count, 0, (float)(1.0 - Math.Exp(-interval / MagnetSeconds)));
            }

            return;
        }

        int held = (int)Math.Round(Math.Clamp(parameters.Magnet + parameters.MagnetOffset + modulated(PrismaModDestination.Magnet), 0.0, 1.0) * count);
        pull(count, held, isFirst ? 1f : (float)(1.0 - Math.Exp(-interval / MagnetSeconds)));
    }

    // Die ersten Teiltöne rasten ganz ein, die übrigen bleiben frei: Halb zu ziehen macht einen Akkord nicht ruhiger.
    private void pull(int count, int held, float follow)
    {
        double semitoneBase = 69.0 - (12.0 * Math.Log2(440.0));
        for (int partial = 0; partial < count; partial++)
        {
            float target = 0f;
            if (partial < held)
            {
                double note = (_pitches[partial] * 12.0) + semitoneBase;
                target = (float)((_owner.MagnetTargetOf(note) - note) / 12.0);
            }

            _magnet[partial] += (target - _magnet[partial]) * follow;
            _pitches[partial] += _magnet[partial];
        }
    }

    // Farbe und Bewegung einer Quelle. Mit Formant liest ein Teilton dort, wo seine Tonhöhe im Original liegt.
    private void readLevels(PrismaParameters parameters, PrismaRuntime runtime, int source, int count)
    {
        PrismaSpectrum? spectrum = runtime.Spectra[source];
        PrismaLiveSpectrum live = _owner.Live;
        float[] colors = _colors[source];
        float[] motions = _motions[source];
        int known = spectrum?.PartialCount ?? PrismaLiveSpectrum.PartialCount;
        double place = spectrum is null
            ? Math.Max(0.0, live.Written - 2.001 - (_places[source] * PrismaLiveSpectrum.FrameCapacity * 0.96))
            : Math.Clamp(_places[source] * (spectrum.FrameCount - 1), 0.0, spectrum.FrameCount - 1.001);
        long frame = (long)place;
        float part = (float)(place - frame);
        ReadOnlySpan<float> color = spectrum is null ? live.Color : spectrum.Color;
        ReadOnlySpan<float> now = spectrum is null ? live.LevelsAt(frame) : spectrum.Motion.AsSpan((int)frame * known, known);
        ReadOnlySpan<float> next = spectrum is null ? live.LevelsAt(frame + 1) : spectrum.Motion.AsSpan(Math.Min((int)frame + 1, spectrum.FrameCount - 1) * known, known);
        Span<float> motion = _frame.AsSpan(0, known);
        for (int partial = 0; partial < known; partial++)
        {
            motion[partial] = now[partial] + ((next[partial] - now[partial]) * part) - (spectrum is null ? color[partial] : 0f);
        }

        float formant = (float)Math.Clamp(parameters.Sources[source].Formant + modulated(PrismaModDestination.Formant), 0.0, 1.0);
        if (spectrum is { HasFormants: false } || formant <= 0f)
        {
            int direct = Math.Min(known, count);
            color[..direct].CopyTo(colors);
            motion[..direct].CopyTo(motions);
            colors.AsSpan(direct, count - direct).Fill(PrismaSpectrum.Floor);
            motions.AsSpan(direct, count - direct).Clear();
            return;
        }

        float root = spectrum is null ? MathF.Log2(live.Input.Frequency > 0f ? live.Input.Frequency : 220f) : (float)Math.Log2(spectrum.RootFrequency);
        Span<float> places = stackalloc float[count];
        for (int partial = 0; partial < count; partial += Lanes)
        {
            Vector256<float> own = Vector256.LoadUnsafe(ref s_harmonics[partial]);
            Vector256<float> absolute = Vector256.LoadUnsafe(ref _pitches[partial]) - Vector256.Create(root);
            (exp2(own + ((absolute - own) * formant)) - Vector256<float>.One).CopyTo(places[partial..]);
        }

        for (int partial = 0; partial < count; partial++)
        {
            float wanted = Math.Max(0f, places[partial]);
            int low = (int)wanted;
            if (low >= known - 1)
            {
                (colors[partial], motions[partial]) = (PrismaSpectrum.Floor, 0f);
                continue;
            }

            float between = wanted - low;
            colors[partial] = color[low] + ((color[low + 1] - color[low]) * between);
            motions[partial] = motion[low] + ((motion[low + 1] - motion[low]) * between);
        }
    }

    // Stärke und Lage jedes Teiltons; die Lautstärke bleibt auf dem ganzen Weg von A nach B gleich.
    private void shape(PrismaParameters parameters, PrismaRuntime runtime, int count, float colorShare, float motionShare, float bend, double interval, bool isFirst)
    {
        float toneFirst = MathF.Log2(MathF.Max(1e-4f, (float)(parameters.Sources[0].Tone + modulated(PrismaModDestination.ToneA))));
        float toneSecond = MathF.Log2(MathF.Max(1e-4f, (float)(parameters.Sources[1].Tone + modulated(PrismaModDestination.ToneB))));
        double blurSeconds = Math.Max(ShortestBlurSeconds, (parameters.BlurMilliseconds * 0.001) + (Math.Max(0.0, modulated(PrismaModDestination.Blur)) * 2.0));
        float follow = isFirst ? 1f : (float)(1.0 - Math.Exp(-interval / blurSeconds));
        Vector256<float> wanted = Vector256<float>.Zero;
        Vector256<float> present = Vector256<float>.Zero;
        for (int partial = 0; partial < count; partial += Lanes)
        {
            Vector256<float> firstColor = Vector256.LoadUnsafe(ref _colors[0][partial]) + Vector256.Create(toneFirst);
            Vector256<float> secondColor = Vector256.LoadUnsafe(ref _colors[1][partial]) + Vector256.Create(toneSecond);
            Vector256<float> firstMotion = Vector256.LoadUnsafe(ref _motions[0][partial]);
            Vector256<float> secondMotion = Vector256.LoadUnsafe(ref _motions[1][partial]);
            Vector256<float> level = firstColor + ((secondColor - firstColor) * colorShare) + firstMotion + ((secondMotion - firstMotion) * motionShare);
            Vector256<float> powerFirst = exp2((firstColor + firstMotion) * 2f);
            Vector256<float> powerSecond = exp2((secondColor + secondMotion) * 2f);
            wanted += powerFirst + ((powerSecond - powerFirst) * colorShare);
            present += exp2(level * 2f);
            Vector256<float> smooth = Vector256.LoadUnsafe(ref _levels[partial]);
            (smooth + ((level - smooth) * follow)).StoreUnsafe(ref _levels[partial]);
        }

        float even = Math.Clamp(0.5f * MathF.Log2((Vector256.Sum(wanted) + 1e-12f) / (Vector256.Sum(present) + 1e-12f)), -4f, 2.5f);
        float odd = (float)Math.Clamp(parameters.OddEven + modulated(PrismaModDestination.OddEven), -1.0, 1.0);
        float oddGain = odd > 0f ? MathF.Max(1e-4f, 1f - odd) : 1f;
        float evenGain = odd < 0f ? MathF.Max(1e-4f, 1f + odd) : 1f;
        Vector256<float> parity = Vector256.Create(oddGain, evenGain, oddGain, evenGain, oddGain, evenGain, oddGain, evenGain);
        parity = Vector256.Log2(parity) + Vector256.Create(even);
        double damping = Math.Clamp(parameters.Damping + parameters.DampingOffset + modulated(PrismaModDestination.Damping), 0.0, 1.0);
        Vector256<float> fall = Vector256.Create((float)(-_seconds * damping * damping * 1.6));
        float rise = (float)Math.Clamp(parameters.Rise + modulated(PrismaModDestination.Rise), 0.0, 1.0);
        Vector256<float> risen = Vector256.Create((float)-(_seconds + interval));
        Vector256<float> tilt = Vector256.Create((float)(Math.Clamp(parameters.Tilt + modulated(PrismaModDestination.Tilt), -1.0, 1.0) * 1.2));

        // Aufgehellt wird gegen die dritte Oktave: heller, aber nicht lauter.
        Vector256<float> tiltCenter = Vector256.Create(tilt[0] > 0f ? 3f : 0f);
        float beating = (float)Math.Clamp(parameters.Beating + modulated(PrismaModDestination.Beating), 0.0, 1.0) * 0.46f;
        float jitter = (float)Math.Clamp(parameters.Jitter + modulated(PrismaModDestination.Jitter), 0.0, 1.0) * 0.022f;
        float spread = (float)(Math.Clamp(parameters.Spread + parameters.SpreadOffset + modulated(PrismaModDestination.Spread), 0.0, 1.0) * parameters.Width);
        float wander = (float)Math.Clamp(parameters.Wander + modulated(PrismaModDestination.Wander), 0.0, 1.0);
        Vector256<float> wanderTurn = Vector256.Create((float)(_seconds * parameters.WanderHertz * Math.Tau % Math.Tau));
        Vector256<float> center = Vector256.Create((float)Math.Log2(parameters.BassCenterHz));
        Vector256<float> ceiling = Vector256.Create((float)Math.Log2(Math.Min(_sampleRate * 0.46, 20_000.0)));
        Vector256<float> key = Vector256.Create((float)(Math.Log2(440.0) + ((_note - 69.0) / 12.0)));
        Vector256<float> seconds = Vector256.Create((float)_seconds);
        Vector256<float> guard = Vector256.Create((float)Math.Log2(Math.Max(1e-5, parameters.BassGuard)), -99f, -99f, -99f, -99f, -99f, -99f, -99f);
        float[] fan = s_fans[(int)parameters.Fan];
        int solo = _owner.SoloPartial;
        float turn = (float)(Math.Tau / _sampleRate);
        for (int partial = 0; partial < count; partial += Lanes)
        {
            Vector256<float> pitch = Vector256.LoadUnsafe(ref _pitches[partial]);
            Vector256<float> number = Vector256.LoadUnsafe(ref s_numbers[partial]);
            Vector256<float> octaves = Vector256.Max(pitch - key, Vector256<float>.Zero);
            Vector256<float> ratio = exp2(octaves);
            Vector256<float> cut = relief(parameters, runtime, pitch);
            Vector256<float> level = Vector256.LoadUnsafe(ref _levels[partial]) + parity + (partial == 0 ? Vector256.Max(cut, guard) : cut);
            level += (fall * ratio) + (tilt * (octaves - tiltCenter));
            Vector256<float> gain = exp2(level);
            gain *= Vector256<float>.One - Vector256.Exp(risen / (Vector256.Create(0.0008f) + (octaves * (rise * rise * 0.45f))));
            if (beating > 0f)
            {
                Vector256<float> beat = Vector256.Cos((seconds * Vector256.LoadUnsafe(ref s_beatRates[partial])) + (number * 2.4f));
                gain *= Vector256<float>.One - (Vector256.Create(beating) * (Vector256<float>.One - beat));
            }

            gain = Vector256.ConditionalSelect(Vector256.LessThan(pitch + Vector256.Create(bend), ceiling), gain, Vector256<float>.Zero);
            if (solo >= 0)
            {
                gain = Vector256.ConditionalSelect(Vector256.Equals(number, Vector256.Create((float)solo)), Vector256.Max(gain, Vector256.Create(0.12f)), Vector256<float>.Zero);
            }

            Vector256<float> wide = Vector256.ConditionalSelect(Vector256.LessThan(pitch, center), Vector256<float>.Zero, Vector256.Create(spread));
            Vector256<float> place = (Vector256.LoadUnsafe(ref fan[partial]) + (Vector256.Sin(wanderTurn + Vector256.LoadUnsafe(ref s_wanderPhases[partial])) * wander)) * wide;
            place = Vector256.Clamp(place, Vector256.Create(-1f), Vector256<float>.One);
            (Vector256<float> sine, Vector256<float> cosine) = Vector256.SinCos((place + Vector256<float>.One) * (MathF.PI / 4f));
            Vector256<float> targetLeft = gain * cosine * 1.414_213_6f;
            Vector256<float> targetRight = gain * sine * 1.414_213_6f;
            if (isFirst)
            {
                targetLeft.StoreUnsafe(ref _gainLeft[partial]);
                targetRight.StoreUnsafe(ref _gainRight[partial]);
            }

            ((targetLeft - Vector256.LoadUnsafe(ref _gainLeft[partial])) * (1f / ControlSize)).StoreUnsafe(ref _rampLeft[partial]);
            ((targetRight - Vector256.LoadUnsafe(ref _gainRight[partial])) * (1f / ControlSize)).StoreUnsafe(ref _rampRight[partial]);
            pitch += Vector256.Create(bend);
            if (jitter > 0f)
            {
                pitch += Vector256.Sin((seconds * Vector256.LoadUnsafe(ref s_jitterRates[partial])) + (number * 5f)) * jitter;
            }

            pitch.StoreUnsafe(ref _pitches[partial]);
            (sine, cosine) = Vector256.SinCos(exp2(Vector256.Min(pitch, ceiling)) * turn);
            cosine.StoreUnsafe(ref _stepReal[partial]);
            sine.StoreUnsafe(ref _stepImaginary[partial]);
        }
    }

    // Relief: Verstärkung als Zweierlogarithmus an einer Tonhöhe.
    private Vector256<float> relief(PrismaParameters parameters, PrismaRuntime runtime, Vector256<float> pitch)
    {
        float cutoff = (float)Math.Clamp(Math.Log2(parameters.CutoffHz) + (parameters.BrightnessOffset * 4.0) + (modulated(PrismaModDestination.Cutoff) * 6.0)
            + (parameters.KeyTracking * (_note - 60.0) / 12.0) + (parameters.EnvelopeOctaves * _modulationEnvelopes[0].CurrentLevel) + (parameters.VelocityOctaves * (_velocity - 0.5) * 2.0), 4.3, 14.6);
        _shownRelief = cutoff - (float)Math.Log2(parameters.CutoffHz);
        float slope = (float)Math.Clamp(parameters.SlopeDecibels * Math.Pow(8.0, modulated(PrismaModDestination.Slope)), PrismaParameters.MinimumSlope, PrismaParameters.MaximumSlope);
        float resonance = (float)Math.Clamp(parameters.Resonance + modulated(PrismaModDestination.Resonance), 0.0, 1.0);
        return reliefAt(parameters.Relief, runtime.Relief, pitch, cutoff, slope, resonance, (float)Math.Log2(parameters.CutoffHz));
    }

    /// <summary>Verstärkung des Reliefs in dB bei einer Frequenz, für die Taste C4 ohne Modulation.</summary>
    internal static double ReliefDecibels(PrismaParameters parameters, double hertz, double octaves)
    {
        float[] heights = parameters.Relief == PrismaReliefType.Drawn ? PrismaRuntime.ReliefOf(parameters.DrawnRelief) : [];
        float center = (float)Math.Log2(parameters.CutoffHz);
        float cutoff = Math.Clamp(center + (float)octaves, 4.3f, 14.6f);
        float slope = (float)Math.Clamp(parameters.SlopeDecibels, PrismaParameters.MinimumSlope, PrismaParameters.MaximumSlope);
        return reliefAt(parameters.Relief, heights, Vector256.Create((float)Math.Log2(hertz)), cutoff, slope, (float)parameters.Resonance, center)[0] * 6.0206;
    }

    private static Vector256<float> reliefAt(PrismaReliefType type, float[] heights, Vector256<float> pitch, float cutoff, float slope, float resonance, float center)
    {
        float sharpness = MathF.Log2(slope / 3f) / 6f;
        Vector256<float> distance = pitch - Vector256.Create(cutoff);
        switch (type)
        {
            case PrismaReliefType.Band:
                Vector256<float> narrow = distance * (0.5f + (4f * sharpness));
                return Vector256.Max(-(narrow * narrow) + Vector256.Create(resonance * 1.5f), Vector256.Create(-20f));
            case PrismaReliefType.Comb:
                Vector256<float> wave = Vector256.Create(0.5f) + (Vector256.Cos(exp2(distance) * MathF.Tau) * 0.5f);
                Vector256<float> teeth = exp2(Vector256.Log2(Vector256.Max(wave, Vector256.Create(1e-4f))) * (1f + (10f * sharpness)));
                float depth = 0.4f + (0.6f * resonance);
                return Vector256.Log2(Vector256.Create(1.0001f - depth) + (teeth * depth));
            case PrismaReliefType.Vowel:
                return vowel(pitch, cutoff, sharpness, resonance);
            case PrismaReliefType.Drawn:
                return drawn(heights, pitch + Vector256.Create(center - cutoff));
            default:
                float order = slope / 6.02f;
                Vector256<float> bent = Vector256.Min(distance * (2f * order), Vector256.Create(60f));
                Vector256<float> peak = distance * 5f;
                return (Vector256.Log2(Vector256<float>.One + exp2(bent)) * -0.5f) + (Vector256.Exp(-(peak * peak)) * (resonance * 2.6f));
        }
    }

    private static Vector256<float> vowel(Vector256<float> pitch, float cutoff, float sharpness, float resonance)
    {
        float place = Math.Clamp((cutoff - 5.3f) / 8.7f, 0f, 1f) * (s_vowels.Length - 1.001f);
        int index = (int)place;
        float between = place - index;
        Vector256<float> frequency = exp2(pitch);
        Vector256<float> sum = Vector256.Create(0.012f);
        for (int formant = 0; formant < s_vowels[0].Length; formant++)
        {
            (float fromFrequency, float fromStrength) = s_vowels[index][formant];
            (float toFrequency, float toStrength) = s_vowels[index + 1][formant];
            float middle = fromFrequency + ((toFrequency - fromFrequency) * between);
            float strength = fromStrength + ((toStrength - fromStrength) * between);
            float width = (150f + (middle * 0.05f)) * (1.5f - (1.1f * sharpness)) * (1f - (0.4f * resonance));
            Vector256<float> away = (frequency - Vector256.Create(middle)) * (1f / width);
            sum += Vector256.Create(strength * (1.1f + (0.7f * resonance))) / (Vector256<float>.One + (away * away));
        }

        return Vector256.Log2(sum);
    }

    // Gezeichnetes Relief: 32 Stützstellen von 40 Hz bis 16 kHz.
    private static Vector256<float> drawn(float[] heights, Vector256<float> pitch)
    {
        const float Lowest = 5.321_928f;
        const float Highest = 13.965_784f;
        Span<float> values = stackalloc float[Lanes];
        pitch.CopyTo(values);
        for (int lane = 0; lane < Lanes; lane++)
        {
            float place = Math.Clamp((values[lane] - Lowest) / (Highest - Lowest), 0f, 1f) * (PrismaParameters.ReliefPoints - 1.001f);
            int index = (int)place;
            values[lane] = heights[index] + ((heights[index + 1] - heights[index]) * (place - index));
        }

        return Vector256.Create<float>(values);
    }

    // Summe aller Sinusschwingungen, sechzehn auf einmal. Stille Gruppen kosten nichts.
    private void sum(Span<float> left, Span<float> right)
    {
        int frames = left.Length;
        Span<Vector256<float>> sumsLeft = stackalloc Vector256<float>[ChunkSize];
        Span<Vector256<float>> sumsRight = stackalloc Vector256<float>[ChunkSize];
        sumsLeft.Clear();
        sumsRight.Clear();
        Vector256<float> silent = Vector256.Create(SilentLevel);
        for (int partial = 0; partial < _partialCount; partial += 2 * Lanes)
        {
            Vector256<float> leftGain = Vector256.LoadUnsafe(ref _gainLeft[partial]);
            Vector256<float> rightGain = Vector256.LoadUnsafe(ref _gainRight[partial]);
            Vector256<float> leftStep = Vector256.LoadUnsafe(ref _rampLeft[partial]);
            Vector256<float> rightStep = Vector256.LoadUnsafe(ref _rampRight[partial]);
            Vector256<float> leftGainTwo = Vector256.LoadUnsafe(ref _gainLeft[partial + Lanes]);
            Vector256<float> rightGainTwo = Vector256.LoadUnsafe(ref _gainRight[partial + Lanes]);
            Vector256<float> leftStepTwo = Vector256.LoadUnsafe(ref _rampLeft[partial + Lanes]);
            Vector256<float> rightStepTwo = Vector256.LoadUnsafe(ref _rampRight[partial + Lanes]);
            Vector256<float> strongest = Vector256.Max(Vector256.Max(leftGain + rightGain, leftGainTwo + rightGainTwo), Vector256.Max(leftStep + rightStep, leftStepTwo + rightStepTwo) * ControlSize);
            float run = frames;
            if (Vector256.LessThanAll(strongest, silent))
            {
                (leftGain + (leftStep * run)).StoreUnsafe(ref _gainLeft[partial]);
                (rightGain + (rightStep * run)).StoreUnsafe(ref _gainRight[partial]);
                (leftGainTwo + (leftStepTwo * run)).StoreUnsafe(ref _gainLeft[partial + Lanes]);
                (rightGainTwo + (rightStepTwo * run)).StoreUnsafe(ref _gainRight[partial + Lanes]);
                continue;
            }

            Vector256<float> real = Vector256.LoadUnsafe(ref _real[partial]);
            Vector256<float> imaginary = Vector256.LoadUnsafe(ref _imaginary[partial]);
            Vector256<float> cosine = Vector256.LoadUnsafe(ref _stepReal[partial]);
            Vector256<float> sine = Vector256.LoadUnsafe(ref _stepImaginary[partial]);
            Vector256<float> realTwo = Vector256.LoadUnsafe(ref _real[partial + Lanes]);
            Vector256<float> imaginaryTwo = Vector256.LoadUnsafe(ref _imaginary[partial + Lanes]);
            Vector256<float> cosineTwo = Vector256.LoadUnsafe(ref _stepReal[partial + Lanes]);
            Vector256<float> sineTwo = Vector256.LoadUnsafe(ref _stepImaginary[partial + Lanes]);
            for (int frame = 0; frame < frames; frame++)
            {
                sumsLeft[frame] = Vector256.MultiplyAddEstimate(imaginaryTwo, leftGainTwo, Vector256.MultiplyAddEstimate(imaginary, leftGain, sumsLeft[frame]));
                sumsRight[frame] = Vector256.MultiplyAddEstimate(imaginaryTwo, rightGainTwo, Vector256.MultiplyAddEstimate(imaginary, rightGain, sumsRight[frame]));
                leftGain += leftStep;
                rightGain += rightStep;
                leftGainTwo += leftStepTwo;
                rightGainTwo += rightStepTwo;
                Vector256<float> turned = Vector256.MultiplyAddEstimate(-imaginary, sine, real * cosine);
                imaginary = Vector256.MultiplyAddEstimate(real, sine, imaginary * cosine);
                real = turned;
                turned = Vector256.MultiplyAddEstimate(-imaginaryTwo, sineTwo, realTwo * cosineTwo);
                imaginaryTwo = Vector256.MultiplyAddEstimate(realTwo, sineTwo, imaginaryTwo * cosineTwo);
                realTwo = turned;
            }

            // Rundungsfehler ausgleichen: Der Zeiger bleibt genau eins lang.
            Vector256<float> fix = Vector256.Create(1.5f) - (((real * real) + (imaginary * imaginary)) * 0.5f);
            (real * fix).StoreUnsafe(ref _real[partial]);
            (imaginary * fix).StoreUnsafe(ref _imaginary[partial]);
            fix = Vector256.Create(1.5f) - (((realTwo * realTwo) + (imaginaryTwo * imaginaryTwo)) * 0.5f);
            (realTwo * fix).StoreUnsafe(ref _real[partial + Lanes]);
            (imaginaryTwo * fix).StoreUnsafe(ref _imaginary[partial + Lanes]);
            leftGain.StoreUnsafe(ref _gainLeft[partial]);
            rightGain.StoreUnsafe(ref _gainRight[partial]);
            leftGainTwo.StoreUnsafe(ref _gainLeft[partial + Lanes]);
            rightGainTwo.StoreUnsafe(ref _gainRight[partial + Lanes]);
        }

        for (int frame = 0; frame < frames; frame++)
        {
            left[frame] += Vector256.Sum(sumsLeft[frame]);
            right[frame] += Vector256.Sum(sumsRight[frame]);
        }
    }

    // Der Anschlag: ein kurzes Stück Original je Quelle, unabhängig von der Taste.
    private void renderStrike(PrismaParameters parameters, PrismaRuntime runtime, Span<float> left, Span<float> right)
    {
        if (_owner.SoloPartial >= 0)
        {
            return;
        }

        for (int source = 0; source < PrismaParameters.SourceCount; source++)
        {
            if (runtime.Spectra[source] is not { Strike.Length: > 1 } spectrum || _strikePlaces[source] >= spectrum.Strike.Length - 1)
            {
                continue;
            }

            double share = shareOf(parameters, parameters.MorphNoise, PrismaModDestination.MorphNoise);
            float gain = (float)((source == 0 ? 1.0 - share : share) * parameters.Sources[source].Strike * 2.0) * _strikeGain;
            float[] strike = spectrum.Strike;
            double step = spectrum.StrikeRate / _sampleRate;
            double place = _strikePlaces[source];
            for (int frame = 0; frame < left.Length && place < strike.Length - 1; frame++)
            {
                int index = (int)place;
                float value = (strike[index] + ((strike[index + 1] - strike[index]) * (float)(place - index))) * gain;
                left[frame] += value;
                right[frame] += value;
                place += step;
            }

            _strikePlaces[source] = place;
        }
    }

    private static Vector256<float> exp2(Vector256<float> value) => Vector256.Exp(value * s_ln2);
}

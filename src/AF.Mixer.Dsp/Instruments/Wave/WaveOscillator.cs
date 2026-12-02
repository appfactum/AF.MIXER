namespace AF.Mixer.Dsp.Instruments.Wave;

/// <summary>Alles, was ein Oszillator für einen Abschnitt braucht (Echtzeit-Thread, ohne Allokation).</summary>
internal ref struct WaveRenderRequest
{
    /// <summary>Bandbegrenzte Tabelle.</summary>
    public Wavetable Table;

    /// <summary>Linker Kanal (addierend; leer = nicht hörbar, nur Modulator).</summary>
    public Span<float> Left;

    /// <summary>Rechter Kanal (addierend).</summary>
    public Span<float> Right;

    /// <summary>Einkanaliges Rohsignal für FM, Ring und AM anderer Oszillatoren (überschreibend; leer = nicht gebraucht).</summary>
    public Span<float> Mono;

    /// <summary>Zahl der Samples.</summary>
    public int Count;

    /// <summary>Frequenz der Mittelstimme in Hz.</summary>
    public double Frequency;

    /// <summary>Abtastrate (bei Überabtastung die höhere).</summary>
    public double SampleRate;

    /// <summary>Position am Abschnittsanfang 0 … 1.</summary>
    public double PositionStart;

    /// <summary>Position am Abschnittsende 0 … 1.</summary>
    public double PositionEnd;

    /// <summary>Spreizung der Position über die Unison-Stimmen.</summary>
    public double PositionSpread;

    /// <summary>Von Welle zu Welle springen.</summary>
    public bool IsStepped;

    /// <summary>Pegel.</summary>
    public float Level;

    /// <summary>Charakter.</summary>
    public WaveCharacter Character;

    /// <summary>Warp-Platz 1.</summary>
    public WaveWarpType Warp1;

    /// <summary>Stärke Warp-Platz 1.</summary>
    public double Amount1;

    /// <summary>Quellsignal für Warp-Platz 1 (FM, Ring, AM).</summary>
    public ReadOnlySpan<float> Modulator1;

    /// <summary>Frequenz der Quelle von Warp-Platz 1 (für die Stufenwahl bei FM).</summary>
    public double ModulatorFrequency1;

    /// <summary>Warp-Platz 2.</summary>
    public WaveWarpType Warp2;

    /// <summary>Stärke Warp-Platz 2.</summary>
    public double Amount2;

    /// <summary>Quellsignal für Warp-Platz 2.</summary>
    public ReadOnlySpan<float> Modulator2;

    /// <summary>Frequenz der Quelle von Warp-Platz 2.</summary>
    public double ModulatorFrequency2;

    /// <summary>Spreizung der Warp-Stärke über die Unison-Stimmen.</summary>
    public double WarpSpread;

    /// <summary>Samples je Takt der Grundabtastrate (1 oder 2), für das Raster der Spektral-Neuberechnung.</summary>
    public int Oversampling;
}

/// <summary>
/// Ein Wavetable-Oszillator einer Stimme mit bis zu 16 Unison-Stimmen. Liest die bandbegrenzten Stufen der Tabelle:
/// zwischen zwei Wellen (Position) und zwischen zwei Stufen (Tonhöhe) wird linear überblendet, innerhalb der Welle
/// linear interpoliert. Warps biegen die Phase, formen den Wert oder koppeln Oszillatoren (FM, Ring, AM);
/// Spektral-Warps bauen die Welle alle 128 Samples aus ihren Obertönen neu und blenden weich über. Läuft im
/// Echtzeit-Thread ohne Allokation.
/// </summary>
internal sealed class WaveOscillator
{
    /// <summary>Höchste Zahl der Unison-Stimmen.</summary>
    public const int MaximumUnison = 16;

    /// <summary>Abstand der Spektral-Neuberechnung in Samples der Grundabtastrate.</summary>
    public const int SpectralInterval = 128;

    private const double FmIndexScale = 8.0 / (2.0 * Math.PI);
    private static readonly double[] s_smearPhases = CreateSmearPhases();

    private readonly double[] _phases = new double[MaximumUnison];
    private readonly double[] _detuneRatios = new double[MaximumUnison];
    private readonly double[] _spreads = new double[MaximumUnison];
    private readonly float[] _gainsLeft = new float[MaximumUnison];
    private readonly float[] _gainsRight = new float[MaximumUnison];
    private readonly double[] _scratchGains = new double[MaximumUnison];
    private int _voiceCount = 1;
    private int _configuredVoices = -1;
    private double _configuredDetune = double.NaN;
    private double _configuredCurve = double.NaN;
    private double _configuredBlend = double.NaN;
    private double _configuredWidth = double.NaN;
    private double _configuredPan = double.NaN;
    private double _maximumDetune = 1.0;

    // Spektral-Modus: zwei neu aufgebaute Wellen, zwischen denen weich übergeblendet wird.
    private SpectralBuffers? _spectral;
    private int _spectralCountdown;
    private bool _hasSpectralWave;

    /// <summary>Zahl der Unison-Stimmen.</summary>
    public int VoiceCount => _voiceCount;

    /// <summary>Phase einer Unison-Stimme (für Tests und Sync).</summary>
    public double PhaseOf(int unisonIndex) => _phases[Math.Clamp(unisonIndex, 0, MaximumUnison - 1)];

    /// <summary>Spreizung −1 … +1 einer Unison-Stimme (Mitte 0).</summary>
    public double SpreadOf(int unisonIndex) => _spreads[Math.Clamp(unisonIndex, 0, MaximumUnison - 1)];

    /// <summary>Legt die Puffer für Spektral-Warps an (außerhalb des Echtzeit-Threads).</summary>
    public void PrepareSpectral() => _spectral ??= new SpectralBuffers();

    /// <summary>Übernimmt Unison-Einstellungen (rechnet nur bei Änderungen neu).</summary>
    public void Configure(WaveOscillatorSettings settings, double widthScale, double panOffset = 0.0, double detuneOffsetCents = 0.0)
    {
        int voices = Math.Clamp(settings.UnisonVoices, 1, MaximumUnison);
        double width = Math.Clamp(settings.UnisonWidth * widthScale, 0.0, 1.0);
        double detune = Math.Clamp(settings.UnisonDetuneCents + detuneOffsetCents, 0.0, 100.0);
        double basePan = Math.Clamp(settings.Pan + panOffset, -1.0, 1.0);
        if (voices == _configuredVoices && detune == _configuredDetune && settings.UnisonCurve == _configuredCurve
            && settings.UnisonBlend == _configuredBlend && width == _configuredWidth && basePan == _configuredPan)
        {
            return;
        }

        _configuredVoices = voices;
        _configuredDetune = detune;
        _configuredCurve = settings.UnisonCurve;
        _configuredBlend = settings.UnisonBlend;
        _configuredWidth = width;
        _configuredPan = basePan;
        _voiceCount = voices;

        double exponent = 1.0 + (Math.Clamp(settings.UnisonCurve, 0.0, 1.0) * 1.5);
        double powerSum = 0.0;
        double[] gains = _scratchGains;
        _maximumDetune = 1.0;
        for (int index = 0; index < voices; index++)
        {
            double spread = voices == 1 ? 0.0 : -1.0 + (2.0 * index / (voices - 1));
            double shaped = Math.Sign(spread) * Math.Pow(Math.Abs(spread), exponent);
            _spreads[index] = spread;
            _detuneRatios[index] = Math.Pow(2.0, shaped * detune / 1_200.0);
            _maximumDetune = Math.Max(_maximumDetune, _detuneRatios[index]);

            // Mitte: eine (ungerade Zahl) bzw. die beiden innersten Stimmen; die übrigen folgen der Mischung.
            bool isCenter = voices <= 2 || Math.Abs(spread) <= (1.0 / (voices - 1)) + 1e-9;
            gains[index] = isCenter ? 1.0 : Math.Clamp(settings.UnisonBlend, 0.0, 1.0);
            powerSum += gains[index] * gains[index];
        }

        // Verstimmte Stimmen addieren sich in der Leistung: so bleibt der Pegel bei mehr Stimmen etwa gleich.
        double normalization = powerSum > 0.0 ? 1.0 / Math.Sqrt(powerSum) : 1.0;
        for (int index = 0; index < voices; index++)
        {
            double pan = Math.Clamp(basePan + (_spreads[index] * width), -1.0, 1.0);
            double angle = (pan + 1.0) * Math.PI / 4.0;
            double gain = gains[index] * normalization * Math.Sqrt(2.0);
            _gainsLeft[index] = (float)(gain * Math.Cos(angle));
            _gainsRight[index] = (float)(gain * Math.Sin(angle));
        }
    }

    /// <summary>Setzt die Startphasen beim Anschlag (Echtzeit-Thread).</summary>
    public void Start(WaveOscillatorSettings settings, ref uint randomState)
    {
        _hasSpectralWave = false;
        _spectralCountdown = 0;
        if (settings.PhaseMode == WavePhaseMode.Free)
        {
            return;
        }

        for (int index = 0; index < MaximumUnison; index++)
        {
            double random = NextUnit(ref randomState);
            bool isCenter = _voiceCount == 1 || (_voiceCount % 2 == 1 && index == _voiceCount / 2);
            double phase = settings.PhaseMode == WavePhaseMode.Random
                ? random
                : settings.Phase + (isCenter ? 0.0 : (random - 0.5) * settings.PhaseRandomness);
            _phases[index] = phase - Math.Floor(phase);
        }
    }

    /// <summary>Rendert ohne Warps (schneller Weg; für Tests und einfache Klänge).</summary>
    public void Render(Wavetable table, Span<float> left, Span<float> right, double frequency, double sampleRate,
        double positionStart, double positionEnd, double positionSpread, bool isStepped, float level)
    {
        WaveRenderRequest request = new()
        {
            Table = table,
            Left = left,
            Right = right,
            Count = Math.Min(left.Length, right.Length),
            Frequency = frequency,
            SampleRate = sampleRate,
            PositionStart = positionStart,
            PositionEnd = positionEnd,
            PositionSpread = positionSpread,
            IsStepped = isStepped,
            Level = level,
            Oversampling = 1,
        };
        Render(ref request);
    }

    /// <summary>Rendert einen Abschnitt (addiert auf die Kanäle, schreibt das Rohsignal).</summary>
    public void Render(ref WaveRenderRequest request)
    {
        int count = request.Count;
        if (count <= 0)
        {
            return;
        }

        bool hasMono = !request.Mono.IsEmpty;
        if (hasMono)
        {
            request.Mono[..count].Clear();
        }

        bool isAudible = !request.Left.IsEmpty && request.Level != 0f;
        if (!isAudible && !hasMono)
        {
            AdvancePhases(request.Frequency, request.SampleRate, count);
            return;
        }

        bool usesSpectral = IsSpectral(request.Warp1, request.Amount1) || IsSpectral(request.Warp2, request.Amount2);
        bool usesWarps = usesSpectral || IsActive(request.Warp1, request.Amount1) || IsActive(request.Warp2, request.Amount2)
            || request.Character != WaveCharacter.Clean;
        if (usesSpectral && _spectral is not null && request.Table.SpectrumOf(0) is not null)
        {
            UpdateSpectralWave(ref request);
        }
        else
        {
            usesSpectral = false;
        }

        int lastFrame = request.Table.FrameCount - 1;
        float monoScale = 1f / _voiceCount;
        for (int voice = 0; voice < _voiceCount; voice++)
        {
            double voiceFrequency = request.Frequency * _detuneRatios[voice];
            double increment = voiceFrequency / request.SampleRate;
            double phase = _phases[voice];
            if (!(increment > 0.0) || increment >= 0.5)
            {
                // Über der halben Abtastrate: nicht hörbar (und nicht ohne Spiegeltöne darstellbar).
                _phases[voice] = Wrap(phase + (increment * count));
                continue;
            }

            double amount1 = SpreadAmount(request.Amount1, voice, request.WarpSpread);
            double amount2 = SpreadAmount(request.Amount2, voice, request.WarpSpread);

            // Stufe: alle Obertöne (auch die durch Warps beschleunigten) unter der halben Abtastrate.
            double slope = Slope(request.Warp1, amount1, request.ModulatorFrequency1, voiceFrequency)
                * Slope(request.Warp2, amount2, request.ModulatorFrequency2, voiceFrequency);
            int richLevel;
            int poorLevel;
            float richWeight;
            if (request.Character != WaveCharacter.Clean)
            {
                // 12/8 Bit: volle Obertöne, Spiegeltöne gewollt (PPG).
                richLevel = 0;
                poorLevel = 0;
                richWeight = 1f;
            }
            else
            {
                double levelPosition = Wavetable.LevelForFrequency(voiceFrequency * slope, request.SampleRate);
                richLevel = Math.Clamp((int)Math.Ceiling(levelPosition), 0, Wavetable.LevelCount - 1);
                poorLevel = Math.Min(richLevel + 1, Wavetable.LevelCount - 1);
                richWeight = (float)Math.Clamp(richLevel - levelPosition, 0.0, 1.0);
            }

            // Position der Unison-Stimme, Welle und Überblendung (linear über den Abschnitt).
            double offset = _spreads[voice] * request.PositionSpread * 0.5;
            double startIndex = Math.Clamp(request.PositionStart + offset, 0.0, 1.0) * lastFrame;
            double endIndex = Math.Clamp(request.PositionEnd + offset, 0.0, 1.0) * lastFrame;
            int firstFrame;
            double blendStart;
            double blendEnd;
            if (request.IsStepped)
            {
                firstFrame = (int)Math.Round((startIndex + endIndex) * 0.5);
                blendStart = 0.0;
                blendEnd = 0.0;
            }
            else
            {
                firstFrame = Math.Min((int)Math.Floor(startIndex), Math.Max(0, lastFrame - 1));
                blendStart = Math.Clamp(startIndex - firstFrame, 0.0, 1.0);
                blendEnd = Math.Clamp(endIndex - firstFrame, 0.0, 1.0);
            }

            int secondFrame = Math.Min(firstFrame + 1, lastFrame);
            WaveReader reader = usesSpectral
                ? WaveReader.ForSpectral(_spectral!, count)
                : WaveReader.ForLevels(request.Table.LevelsOf(firstFrame)!, request.Table.LevelsOf(secondFrame)!, secondFrame != firstFrame && (blendStart > 1e-6 || blendEnd > 1e-6),
                    richLevel, poorLevel, richWeight, blendStart, count > 1 ? (blendEnd - blendStart) / count : 0.0);
            float gainLeft = isAudible ? _gainsLeft[voice] * request.Level : 0f;
            float gainRight = isAudible ? _gainsRight[voice] * request.Level : 0f;
            phase = usesWarps
                ? RenderWarped(ref request, ref reader, phase, increment, amount1, amount2, gainLeft, gainRight, isAudible, hasMono, monoScale)
                : RenderPlain(ref request, ref reader, phase, increment, gainLeft, gainRight, isAudible, hasMono, monoScale);
            _phases[voice] = phase;
        }

        if (usesSpectral)
        {
            _spectral!.Advance(count);
        }
    }

    /// <summary>Lässt die Phasen ohne Ausgabe weiterlaufen (stumm geschalteter Oszillator, freie Phase).</summary>
    public void AdvancePhases(double frequency, double sampleRate, int count)
    {
        for (int voice = 0; voice < _voiceCount; voice++)
        {
            double increment = frequency * _detuneRatios[voice] / sampleRate;
            _phases[voice] = Wrap(_phases[voice] + (increment * count));
        }
    }

    internal static double NextUnit(ref uint state)
    {
        // xorshift32: schnell, deterministisch, ohne Allokation.
        uint value = state == 0 ? 0x9E37_79B9u : state;
        value ^= value << 13;
        value ^= value >> 17;
        value ^= value << 5;
        state = value;
        return (value >> 8) / 16_777_216.0;
    }

    internal static bool IsSpectral(WaveWarpType type, double amount) => amount > 0.0 && WaveWarpSettings.GroupOf(type) == WaveWarpGroup.Spectral;

    internal static bool IsActive(WaveWarpType type, double amount) => amount > 0.0 && type != WaveWarpType.None;

    private static double Wrap(double phase)
    {
        double wrapped = phase - Math.Floor(phase);
        return double.IsFinite(wrapped) ? wrapped : 0.0;
    }

    private double SpreadAmount(double amount, int voice, double spread)
        => spread <= 0.0 || amount <= 0.0 ? amount : Math.Clamp(amount + (_spreads[voice] * spread * 0.5), 0.0, 1.0);

    private static double Slope(WaveWarpType type, double amount, double modulatorFrequency, double frequency)
    {
        if (amount <= 0.0)
        {
            return 1.0;
        }

        return type == WaveWarpType.Fm
            ? 1.0 + (amount * 8.0 * Math.Max(modulatorFrequency, 0.0) / Math.Max(frequency, 1e-6))
            : WaveWarpMath.PhaseSlope(type, amount);
    }

    private static double RenderPlain(ref WaveRenderRequest request, ref WaveReader reader, double phase, double increment,
        float gainLeft, float gainRight, bool isAudible, bool hasMono, float monoScale)
    {
        int count = request.Count;
        Span<float> left = request.Left;
        Span<float> right = request.Right;
        Span<float> mono = request.Mono;
        if (!reader.IsSpectral)
        {
            return RenderPlainLevels(ref reader, left, right, mono, count, phase, increment, gainLeft, gainRight, isAudible, hasMono, monoScale);
        }

        for (int index = 0; index < count; index++)
        {
            float value = reader.Read(phase, index);
            if (isAudible)
            {
                left[index] += value * gainLeft;
                right[index] += value * gainRight;
            }

            if (hasMono)
            {
                mono[index] += value * monoScale;
            }

            phase += increment;
            if (phase >= 1.0)
            {
                phase -= 1.0;
            }
        }

        return phase;
    }

    // Schneller Weg ohne Warps: dieselbe Rechnung wie WaveReader.Read (Ergebnis bitgleich), aber mit lokalen Werten, damit
    // der JIT sie in Registern hält.
    private static double RenderPlainLevels(ref WaveReader reader, Span<float> left, Span<float> right, Span<float> mono, int count, double phase, double increment,
        float gainLeft, float gainRight, bool isAudible, bool hasMono, float monoScale)
    {
        float[] first = reader.First;
        float[] second = reader.Second;
        bool usesSecond = reader.UsesSecond;
        bool usesRich = reader.UsesRich;
        bool usesPoor = reader.UsesPoor;
        int richOffset = reader.RichOffset;
        int poorOffset = reader.PoorOffset;
        float richWeight = reader.RichWeight;
        double blend = reader.Blend;
        double blendStep = reader.BlendStep;
        for (int index = 0; index < count; index++)
        {
            if (index > 0)
            {
                blend += blendStep;
            }

            double position = phase * Wavetable.FrameSize;
            int sample = Math.Clamp((int)position, 0, Wavetable.FrameSize - 1);
            float fraction = (float)(position - sample);
            float value = 0f;
            if (usesRich)
            {
                value += Pair(first, second, usesSecond, richOffset + sample, fraction, blend) * richWeight;
            }

            if (usesPoor)
            {
                value += Pair(first, second, usesSecond, poorOffset + sample, fraction, blend) * (1f - richWeight);
            }

            if (isAudible)
            {
                left[index] += value * gainLeft;
                right[index] += value * gainRight;
            }

            if (hasMono)
            {
                mono[index] += value * monoScale;
            }

            phase += increment;
            if (phase >= 1.0)
            {
                phase -= 1.0;
            }
        }

        return phase;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static float Pair(float[] first, float[] second, bool usesSecond, int index, float fraction, double blend)
    {
        float a = first[index] + ((first[index + 1] - first[index]) * fraction);
        if (!usesSecond)
        {
            return a;
        }

        float b = second[index] + ((second[index + 1] - second[index]) * fraction);
        return a + ((b - a) * (float)blend);
    }

    private static double RenderWarped(ref WaveRenderRequest request, ref WaveReader reader, double phase, double increment,
        double amount1, double amount2, float gainLeft, float gainRight, bool isAudible, bool hasMono, float monoScale)
    {
        int count = request.Count;
        Span<float> left = request.Left;
        Span<float> right = request.Right;
        Span<float> mono = request.Mono;
        WaveWarpType warp1 = amount1 > 0.0 ? request.Warp1 : WaveWarpType.None;
        WaveWarpType warp2 = amount2 > 0.0 ? request.Warp2 : WaveWarpType.None;
        ReadOnlySpan<float> modulator1 = request.Modulator1;
        ReadOnlySpan<float> modulator2 = request.Modulator2;
        bool hasModulator1 = modulator1.Length >= count;
        bool hasModulator2 = modulator2.Length >= count;
        float quantizeLevels = request.Character switch
        {
            WaveCharacter.Bits12 => 2_048f,
            WaveCharacter.Bits8 => 128f,
            _ => 0f,
        };

        for (int index = 0; index < count; index++)
        {
            double warped = phase;
            bool isGated = false;
            float source1 = hasModulator1 ? modulator1[index] : 0f;
            float source2 = hasModulator2 ? modulator2[index] : 0f;
            warped = WarpPhase(warp1, amount1, warped, source1, ref isGated);
            warped = WarpPhase(warp2, amount2, warped, source2, ref isGated);
            float value = reader.Read(warped, index);
            value = WaveWarpMath.WarpValue(warp1, amount1, value, source1);
            value = WaveWarpMath.WarpValue(warp2, amount2, value, source2);
            if (isGated)
            {
                value = 0f;
            }

            if (quantizeLevels > 0f)
            {
                value = MathF.Round(value * quantizeLevels) / quantizeLevels;
            }

            if (isAudible)
            {
                left[index] += value * gainLeft;
                right[index] += value * gainRight;
            }

            if (hasMono)
            {
                mono[index] += value * monoScale;
            }

            phase += increment;
            if (phase >= 1.0)
            {
                phase -= 1.0;
            }
        }

        return phase;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static double WarpPhase(WaveWarpType type, double amount, double phase, float source, ref bool isGated)
    {
        switch (WaveWarpSettings.GroupOf(type))
        {
            case WaveWarpGroup.Phase:
                isGated |= WaveWarpMath.IsGated(type, amount, phase);
                return WaveWarpMath.WarpPhase(type, amount, phase);
            case WaveWarpGroup.Form when type == WaveWarpType.Quantize:
                return WaveWarpMath.WarpPhase(type, amount, phase);
            case WaveWarpGroup.Between when type == WaveWarpType.Fm:
            {
                double modulated = phase + (amount * FmIndexScale * source);
                return modulated - Math.Floor(modulated);
            }

            default:
                return phase;
        }
    }

    // ---- Spektral-Warps ----

    private void UpdateSpectralWave(ref WaveRenderRequest request)
    {
        SpectralBuffers buffers = _spectral!;
        if (_hasSpectralWave && _spectralCountdown > 0)
        {
            _spectralCountdown -= request.Count / Math.Max(1, request.Oversampling);
            return;
        }

        _spectralCountdown = SpectralInterval - (request.Count / Math.Max(1, request.Oversampling));
        Wavetable table = request.Table;
        int lastFrame = table.FrameCount - 1;
        double position = Math.Clamp((request.PositionStart + request.PositionEnd) * 0.5, 0.0, 1.0) * lastFrame;
        int firstFrame = request.IsStepped ? (int)Math.Round(position) : Math.Min((int)Math.Floor(position), Math.Max(0, lastFrame - 1));
        int secondFrame = Math.Min(firstFrame + 1, lastFrame);
        float blend = request.IsStepped ? 0f : (float)Math.Clamp(position - firstFrame, 0.0, 1.0);
        float[] first = table.SpectrumOf(firstFrame)!;
        float[] second = table.SpectrumOf(secondFrame)!;

        // Obertöne bis zur halben Abtastrate der höchsten Unison-Stimme (inklusive Beschleunigung durch Phasen-Warps).
        double slope = Slope(request.Warp1, request.Amount1, request.ModulatorFrequency1, request.Frequency)
            * Slope(request.Warp2, request.Amount2, request.ModulatorFrequency2, request.Frequency);
        double highest = request.Frequency * _maximumDetune * slope;
        int limit = Math.Clamp((int)Math.Floor(request.SampleRate * 0.5 / Math.Max(highest, 1e-6)), 1, (Wavetable.FrameSize / 2) - 1);
        buffers.Build(first, second, blend, limit, request.Warp1, request.Amount1, request.Warp2, request.Amount2, !_hasSpectralWave, request.Oversampling);
        _hasSpectralWave = true;
    }

    private static double[] CreateSmearPhases()
    {
        double[] phases = new double[Wavetable.FrameSize / 2];
        uint state = 0x5EA1_ED01u;
        for (int index = 0; index < phases.Length; index++)
        {
            phases[index] = (NextUnit(ref state) * 2.0) - 1.0;
        }

        return phases;
    }

    /// <summary>Liest einen Wert der Welle an einer Phase: aus den Stufen zweier Wellen oder aus der Spektral-Welle.</summary>
    private ref struct WaveReader
    {
        private float[] _first;
        private float[] _second;
        private bool _usesSecond;
        private int _richOffset;
        private int _poorOffset;
        private float _richWeight;
        private bool _usesRich;
        private bool _usesPoor;
        private double _blend;
        private double _blendStep;
        private int _lastIndex;
        private bool _isSpectral;

        public readonly bool IsSpectral => _isSpectral;

        public readonly float[] First => _first;

        public readonly float[] Second => _second;

        public readonly bool UsesSecond => _usesSecond;

        public readonly int RichOffset => _richOffset;

        public readonly int PoorOffset => _poorOffset;

        public readonly float RichWeight => _richWeight;

        public readonly bool UsesRich => _usesRich;

        public readonly bool UsesPoor => _usesPoor;

        public readonly double Blend => _blend;

        public readonly double BlendStep => _blendStep;
        private float _fade;
        private float _fadeStep;

        public static WaveReader ForLevels(float[] first, float[] second, bool usesSecond, int richLevel, int poorLevel, float richWeight, double blend, double blendStep)
            => new()
            {
                _first = first,
                _second = second,
                _usesSecond = usesSecond,
                _richOffset = richLevel * Wavetable.LevelStride,
                _poorOffset = poorLevel * Wavetable.LevelStride,
                _richWeight = richWeight,
                _usesRich = richWeight > 0.0001f,
                _usesPoor = richWeight < 0.9999f && poorLevel != richLevel,
                _blend = blend,
                _blendStep = blendStep,
                _lastIndex = -1,
            };

        public static WaveReader ForSpectral(SpectralBuffers buffers, int count)
            => new()
            {
                _first = buffers.Previous,
                _second = buffers.Current,
                _usesSecond = true,
                _isSpectral = true,
                _fade = buffers.Fade,
                _fadeStep = buffers.FadeStep(count),
                _lastIndex = -1,
            };

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public float Read(double phase, int sampleIndex)
        {
            if (sampleIndex != _lastIndex)
            {
                _lastIndex = sampleIndex;
                if (sampleIndex > 0)
                {
                    _blend += _blendStep;
                    _fade = Math.Min(1f, _fade + _fadeStep);
                }
            }

            double position = phase * Wavetable.FrameSize;
            int sample = Math.Clamp((int)position, 0, Wavetable.FrameSize - 1);
            float fraction = (float)(position - sample);
            if (_isSpectral)
            {
                float previous = _first[sample] + ((_first[sample + 1] - _first[sample]) * fraction);
                float current = _second[sample] + ((_second[sample + 1] - _second[sample]) * fraction);
                return previous + ((current - previous) * _fade);
            }

            float value = 0f;
            if (_usesRich)
            {
                value += Pair(_richOffset + sample, fraction) * _richWeight;
            }

            if (_usesPoor)
            {
                value += Pair(_poorOffset + sample, fraction) * (1f - _richWeight);
            }

            return value;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private readonly float Pair(int index, float fraction)
        {
            float a = _first[index] + ((_first[index + 1] - _first[index]) * fraction);
            if (!_usesSecond)
            {
                return a;
            }

            float b = _second[index] + ((_second[index + 1] - _second[index]) * fraction);
            return a + ((b - a) * (float)_blend);
        }
    }

    /// <summary>Zwei Wellen aus Obertönen (vorige und aktuelle) samt Überblendung und Arbeitsspeicher der FFT.</summary>
    internal sealed class SpectralBuffers
    {
        private readonly float[] _real = new float[Wavetable.FrameSize];
        private readonly float[] _imaginary = new float[Wavetable.FrameSize];
        private readonly float[] _workReal = new float[Wavetable.FrameSize / 2];
        private readonly float[] _workImaginary = new float[Wavetable.FrameSize / 2];
        private float[] _previous = new float[Wavetable.LevelStride];
        private float[] _current = new float[Wavetable.LevelStride];
        private int _fadeRemaining;

        public float[] Previous => _previous;

        public float[] Current => _current;

        public float Fade { get; private set; } = 1f;

        /// <summary>Zuwachs der Überblendung je Sample (linear bis zum Ende der Überblendzeit).</summary>
        public float FadeStep(int count) => _fadeRemaining <= 0 || count <= 0 ? 0f : (1f - Fade) / _fadeRemaining;

        public void Advance(int count)
        {
            float step = FadeStep(count);
            _fadeRemaining = Math.Max(0, _fadeRemaining - count);
            Fade = _fadeRemaining == 0 ? 1f : Math.Min(1f, Fade + (step * count));
        }

        public void Build(float[] first, float[] second, float blend, int limit, WaveWarpType warp1, double amount1, WaveWarpType warp2, double amount2, bool isFirst, int oversampling)
        {
            int half = Wavetable.FrameSize / 2;
            for (int harmonic = 0; harmonic < half; harmonic++)
            {
                _workReal[harmonic] = first[harmonic] + ((second[harmonic] - first[harmonic]) * blend);
                _workImaginary[harmonic] = first[half + harmonic] + ((second[half + harmonic] - first[half + harmonic]) * blend);
            }

            Apply(warp1, amount1);
            Apply(warp2, amount2);

            Array.Clear(_real);
            Array.Clear(_imaginary);
            for (int harmonic = 1; harmonic <= limit; harmonic++)
            {
                _real[harmonic] = _workReal[harmonic];
                _imaginary[harmonic] = _workImaginary[harmonic];
                _real[Wavetable.FrameSize - harmonic] = _workReal[harmonic];
                _imaginary[Wavetable.FrameSize - harmonic] = -_workImaginary[harmonic];
            }

            Wavetable.SharedFft().Transform(_real, _imaginary, inverse: true);
            (_previous, _current) = (_current, _previous);
            const float scale = 1f / Wavetable.FrameSize;
            for (int index = 0; index < Wavetable.FrameSize; index++)
            {
                _current[index] = _real[index] * scale;
            }

            _current[Wavetable.FrameSize] = _current[0];
            if (isFirst)
            {
                _current.AsSpan().CopyTo(_previous);
                Fade = 1f;
                _fadeRemaining = 0;
            }
            else
            {
                Fade = 0f;
                _fadeRemaining = SpectralInterval * Math.Max(1, oversampling);
            }
        }

        private void Apply(WaveWarpType type, double amount)
        {
            if (amount <= 0.0)
            {
                return;
            }

            int half = Wavetable.FrameSize / 2;
            switch (type)
            {
                case WaveWarpType.SpectralStretch:
                    Remap(harmonic => 1.0 + ((harmonic - 1) * (1.0 + (3.0 * amount))));
                    break;
                case WaveWarpType.SpectralShift:
                {
                    int shift = (int)Math.Round(amount * 48.0);
                    Remap(harmonic => harmonic + shift);
                    break;
                }

                case WaveWarpType.SpectralSmear:
                    for (int harmonic = 1; harmonic < half; harmonic++)
                    {
                        double angle = amount * Math.PI * s_smearPhases[harmonic];
                        double cos = Math.Cos(angle);
                        double sin = Math.Sin(angle);
                        float re = _workReal[harmonic];
                        float im = _workImaginary[harmonic];
                        _workReal[harmonic] = (float)((re * cos) - (im * sin));
                        _workImaginary[harmonic] = (float)((re * sin) + (im * cos));
                    }

                    break;
                case WaveWarpType.FormantShift:
                    ShiftFormant(Math.Pow(2.0, 2.0 * amount));
                    break;
                case WaveWarpType.OddEven:
                    for (int harmonic = 2; harmonic < half; harmonic += 2)
                    {
                        _workReal[harmonic] *= (float)(1.0 - amount);
                        _workImaginary[harmonic] *= (float)(1.0 - amount);
                    }

                    break;
                case WaveWarpType.HarmonicFilter:
                {
                    double cutoff = 1.0 + (1_022.0 * Math.Pow(1.0 - amount, 3.0));
                    for (int harmonic = 1; harmonic < half; harmonic++)
                    {
                        double ratio = harmonic / cutoff;
                        float gain = (float)(1.0 / (1.0 + (ratio * ratio * ratio * ratio)));
                        _workReal[harmonic] *= gain;
                        _workImaginary[harmonic] *= gain;
                    }

                    break;
                }
            }
        }

        // Verschiebt jeden Oberton auf eine neue Position (gerundet); was über das Ende fällt, entfällt.
        private void Remap(Func<int, double> target)
        {
            int half = Wavetable.FrameSize / 2;
            Span<float> real = _real.AsSpan(0, half);
            Span<float> imaginary = _imaginary.AsSpan(0, half);
            real.Clear();
            imaginary.Clear();
            for (int harmonic = 1; harmonic < half; harmonic++)
            {
                int destination = (int)Math.Round(target(harmonic));
                if (destination >= 1 && destination < half)
                {
                    real[destination] += _workReal[harmonic];
                    imaginary[destination] += _workImaginary[harmonic];
                }
            }

            real.CopyTo(_workReal);
            imaginary.CopyTo(_workImaginary);
        }

        // Hüllkurve des Spektrums um den Faktor nach oben schieben, Phasen behalten.
        private void ShiftFormant(double factor)
        {
            int half = Wavetable.FrameSize / 2;
            Span<float> magnitudes = _real.AsSpan(0, half);
            for (int harmonic = 0; harmonic < half; harmonic++)
            {
                magnitudes[harmonic] = MathF.Sqrt((_workReal[harmonic] * _workReal[harmonic]) + (_workImaginary[harmonic] * _workImaginary[harmonic]));
            }

            for (int harmonic = 1; harmonic < half; harmonic++)
            {
                double source = harmonic / factor;
                int lower = (int)Math.Floor(source);
                double fraction = source - lower;
                float envelope = lower + 1 < half
                    ? (float)(magnitudes[Math.Max(lower, 0)] + ((magnitudes[lower + 1] - magnitudes[Math.Max(lower, 0)]) * fraction))
                    : 0f;
                float own = magnitudes[harmonic];
                if (own > 1e-9f)
                {
                    float scale = envelope / own;
                    _workReal[harmonic] *= scale;
                    _workImaginary[harmonic] *= scale;
                }
            }
        }
    }
}

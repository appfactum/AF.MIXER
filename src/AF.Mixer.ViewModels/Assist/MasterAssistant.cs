using AF.Mixer.Dsp.Analysis;
using AF.Mixer.Dsp.Effects;
using AF.Mixer.Engine.Effects;
using AF.Mixer.Engine.Export;
using AF.Mixer.Model;

namespace AF.Mixer.ViewModels.Assist;

/// <summary>Klangcharakter des Masters (wie die Character-Presets in Logic).</summary>
public enum MasterCharacter
{
    /// <summary>Moderner Bus-Kompressor, für fast alles (Standard).</summary>
    Transparent,

    /// <summary>Klar und druckvoll mit wenig Färbung (EDM, akustisch).</summary>
    Clean,

    /// <summary>Leichte Bandsättigung, weichere Höhen, voller Bass (akustisch, Hip-Hop).</summary>
    Warm,

    /// <summary>Mitten und Transienten betont, mehr Kompression (Rock).</summary>
    Punch,
}

/// <summary>
/// Klangbalance: Leistung je Oktave in 32 Bändern (30 Hz – 16 kHz) und in fünf Bereichen, jeweils in dB relativ zu den
/// Mitten (500 Hz – 2,5 kHz). Rosa Rauschen ist überall 0.
/// </summary>
public sealed class TonalBalance
{
    /// <summary>Anzahl der Bänder der Anzeige.</summary>
    public const int BandCount = 32;

    /// <summary>Index des Bezugsbereichs (Mitten).</summary>
    public const int MidRegion = 2;

    private const int FrameSize = 8_192;
    private const double LowestHertz = 30.0;
    private const double HighestHertz = 16_000.0;

    /// <summary>Bereiche: Tiefen, untere Mitten, Mitten, Präsenz, Höhen.</summary>
    public static IReadOnlyList<(double Low, double High)> Regions { get; } = [(30, 150), (150, 500), (500, 2_500), (2_500, 6_000), (6_000, 16_000)];

    /// <summary>Mitten der Bänder in Hz.</summary>
    public static IReadOnlyList<double> BandCenters { get; } = [.. Enumerable.Range(0, BandCount).Select(band => LowestHertz * Math.Pow(HighestHertz / LowestHertz, (band + 0.5) / BandCount))];

    /// <summary>
    /// Neutrales Ziel ohne Referenz: etwas mehr Bass als rosa Rauschen, zu den Höhen hin leiser – wie der Durchschnitt
    /// aktueller Produktionen (Tiefen +3, untere Mitten +1,5, Präsenz −2, Höhen −5 dB je Oktave).
    /// </summary>
    public static TonalBalance Neutral { get; } = FromRegions([3.0, 1.5, 0.0, -2.0, -5.0]);

    private TonalBalance(double[] bandDecibels, double[] regionDecibels)
    {
        BandDecibels = bandDecibels;
        RegionDecibels = regionDecibels;
    }

    /// <summary>Pegel je Oktave in den 32 Bändern (dB relativ zu den Mitten).</summary>
    public IReadOnlyList<double> BandDecibels { get; }

    /// <summary>Pegel je Oktave in den fünf Bereichen (dB relativ zu den Mitten).</summary>
    public IReadOnlyList<double> RegionDecibels { get; }

    /// <summary>Misst die Klangbalance eines Stereo-Signals (Mitte aus L + R).</summary>
    public static TonalBalance Measure(ReadOnlySpan<float> left, ReadOnlySpan<float> right, double sampleRate)
    {
        double[] power = new double[(FrameSize / 2) + 1];
        double[] real = new double[FrameSize];
        double[] imaginary = new double[FrameSize];
        double[] window = new double[FrameSize];
        for (int index = 0; index < FrameSize; index++)
        {
            window[index] = 0.5 - (0.5 * Math.Cos(2.0 * Math.PI * index / (FrameSize - 1)));
        }

        int frameCount = Math.Min(left.Length, right.Length);
        int hop = FrameSize / 2;
        for (int start = 0; start + FrameSize <= Math.Max(frameCount, FrameSize); start += hop)
        {
            for (int index = 0; index < FrameSize; index++)
            {
                int position = start + index;
                double mid = position < frameCount ? 0.5 * (left[position] + right[position]) : 0.0;
                real[index] = mid * window[index];
                imaginary[index] = 0.0;
            }

            SpectrumAnalyzer.TransformInPlace(real, imaginary);
            for (int bin = 0; bin < power.Length; bin++)
            {
                power[bin] += (real[bin] * real[bin]) + (imaginary[bin] * imaginary[bin]);
            }

            if (frameCount < FrameSize)
            {
                break;
            }
        }

        double binWidth = sampleRate / FrameSize;
        double PowerPerOctave(double lowHertz, double highHertz)
        {
            int firstBin = Math.Max(1, (int)Math.Ceiling(lowHertz / binWidth));
            int lastBin = Math.Min(power.Length - 1, (int)Math.Floor(highHertz / binWidth));
            double sum = 0.0;
            for (int bin = firstBin; bin <= lastBin; bin++)
            {
                sum += power[bin];
            }

            // Zu schmale Bänder (weniger als ein Fach): das nächste Fach nehmen.
            if (lastBin < firstBin)
            {
                sum = power[Math.Clamp((int)Math.Round(Math.Sqrt(lowHertz * highHertz) / binWidth), 1, power.Length - 1)] * Math.Max(1e-3, (highHertz - lowHertz) / binWidth);
            }

            return sum / Math.Log2(highHertz / lowHertz);
        }

        double[] regions = [.. Regions.Select(region => PowerPerOctave(region.Low, region.High))];
        double[] bands = new double[BandCount];
        for (int band = 0; band < BandCount; band++)
        {
            double low = LowestHertz * Math.Pow(HighestHertz / LowestHertz, band / (double)BandCount);
            double high = LowestHertz * Math.Pow(HighestHertz / LowestHertz, (band + 1) / (double)BandCount);
            bands[band] = PowerPerOctave(low, high);
        }

        double reference = Math.Max(1e-20, regions[MidRegion]);
        return new TonalBalance(
            [.. bands.Select(value => ToDecibels(value / reference))],
            [.. regions.Select(value => ToDecibels(value / reference))]);
    }

    /// <summary>Balance aus fünf Bereichswerten (Bänder dazwischen über die Bandmitten verbunden).</summary>
    public static TonalBalance FromRegions(IReadOnlyList<double> regionDecibels)
    {
        ArgumentNullException.ThrowIfNull(regionDecibels);
        double[] centers = [.. Regions.Select(region => Math.Log2(Math.Sqrt(region.Low * region.High)))];
        double[] bands = new double[BandCount];
        for (int band = 0; band < BandCount; band++)
        {
            double position = Math.Log2(BandCenters[band]);
            int upper = Array.FindIndex(centers, center => center >= position);
            if (upper == 0)
            {
                bands[band] = regionDecibels[0];
            }
            else if (upper < 0)
            {
                bands[band] = regionDecibels[^1];
            }
            else
            {
                double fraction = (position - centers[upper - 1]) / (centers[upper] - centers[upper - 1]);
                bands[band] = regionDecibels[upper - 1] + ((regionDecibels[upper] - regionDecibels[upper - 1]) * fraction);
            }
        }

        return new TonalBalance(bands, [.. regionDecibels]);
    }

    private static double ToDecibels(double ratio) => 10.0 * Math.Log10(Math.Max(1e-12, ratio));
}

/// <summary>Messwerte eines Ausschnitts: Lautheit, Spitze, Dynamik, Breite und Klangbalance.</summary>
/// <param name="IntegratedLufs">Integrierte Lautheit (LUFS).</param>
/// <param name="TruePeakDecibels">True Peak (dBTP).</param>
/// <param name="StereoWidth">Stereobreite 0 (mono) … 1.</param>
/// <param name="Correlation">Phasenkorrelation −1 … +1.</param>
/// <param name="CompressionReferenceDecibels">Spitzenpegel, den die lauteren 30 % der Stellen überschreiten (dBFS).</param>
/// <param name="Balance">Klangbalance.</param>
/// <param name="DurationSeconds">Länge des Ausschnitts.</param>
public sealed record MasterAnalysis(double IntegratedLufs, double TruePeakDecibels, double StereoWidth, double Correlation, double CompressionReferenceDecibels, TonalBalance Balance, double DurationSeconds)
{
    /// <summary>Abstand Spitze zu Lautheit (PLR) in dB – klein heißt „schon stark verdichtet“.</summary>
    public double PeakToLoudnessRatio => TruePeakDecibels - IntegratedLufs;

    /// <summary>Misst einen Stereo-Ausschnitt.</summary>
    public static MasterAnalysis Measure(float[] left, float[] right, double sampleRate)
    {
        ArgumentNullException.ThrowIfNull(left);
        ArgumentNullException.ThrowIfNull(right);
        (double lufs, double truePeak, double width, double correlation) = MasterMeasurement.Loudness(left, right, sampleRate);
        return new MasterAnalysis(lufs, truePeak, width, correlation, PeakPercentile(left, right, sampleRate, 0.7), TonalBalance.Measure(left, right, sampleRate), left.Length / sampleRate);
    }

    // Spitzen je 10 ms; der Wert, unter dem 70 % der Blöcke liegen (Stille zählt nicht).
    private static double PeakPercentile(float[] left, float[] right, double sampleRate, double fraction)
    {
        int blockLength = Math.Max(1, (int)(sampleRate * 0.01));
        List<double> peaks = [];
        for (int start = 0; start < left.Length; start += blockLength)
        {
            float peak = 0f;
            for (int index = start; index < Math.Min(left.Length, start + blockLength); index++)
            {
                peak = MathF.Max(peak, MathF.Max(MathF.Abs(left[index]), MathF.Abs(right[index])));
            }

            if (peak > 1e-4f)
            {
                peaks.Add(20.0 * Math.Log10(peak));
            }
        }

        if (peaks.Count == 0)
        {
            return -60.0;
        }

        peaks.Sort();
        return peaks[Math.Clamp((int)(fraction * (peaks.Count - 1)), 0, peaks.Count - 1)];
    }
}

/// <summary>Messen und Verarbeiten von Ausschnitten (ohne Engine).</summary>
public static class MasterMeasurement
{
    private const int BlockSize = 256;

    /// <summary>Lautheit (LUFS), True Peak (dBTP), Stereobreite und Korrelation eines Stereo-Signals.</summary>
    public static (double Lufs, double TruePeak, double Width, double Correlation) Loudness(float[] left, float[] right, double sampleRate)
    {
        ArgumentNullException.ThrowIfNull(left);
        ArgumentNullException.ThrowIfNull(right);
        LoudnessMeter meter = new();
        meter.Prepare(sampleRate);
        int length = Math.Min(left.Length, right.Length);
        for (int start = 0; start < length; start += BlockSize)
        {
            int count = Math.Min(BlockSize, length - start);
            meter.Process(left.AsSpan(start, count), right.AsSpan(start, count));
        }

        return (meter.IntegratedLufs, meter.MaximumTruePeakDecibels, meter.StereoWidth, meter.Correlation);
    }

    /// <summary>
    /// Schickt einen Ausschnitt durch eine Gerätekette (Kopien der Definitionen, ohne Plugins) und gleicht deren
    /// Verzögerung aus. Die ersten <paramref name="settleSeconds"/> dienen nur dem Einschwingen und fehlen im Ergebnis.
    /// </summary>
    public static (float[] Left, float[] Right) Process(IReadOnlyList<EffectDefinition> chain, float[] left, float[] right, double sampleRate, double settleSeconds = 0.0)
    {
        ArgumentNullException.ThrowIfNull(chain);
        ArgumentNullException.ThrowIfNull(left);
        ArgumentNullException.ThrowIfNull(right);
        List<AudioEffect> effects = [];
        foreach (EffectDefinition definition in chain.Where(definition => !definition.IsBypassed))
        {
            if (EffectCatalog.Create(definition.Kind, definition.Parameters) is AudioEffect effect)
            {
                effect.Prepare(sampleRate, BlockSize);
                effects.Add(effect);
            }
        }

        int latency = effects.Sum(effect => effect.LatencySamples);
        int length = Math.Min(left.Length, right.Length);
        float[] outLeft = new float[length + latency];
        float[] outRight = new float[length + latency];
        left.AsSpan(0, length).CopyTo(outLeft);
        right.AsSpan(0, length).CopyTo(outRight);
        for (int start = 0; start < outLeft.Length; start += BlockSize)
        {
            int count = Math.Min(BlockSize, outLeft.Length - start);
            EffectTiming timing = new(sampleRate, sampleRate * 0.5, start, true);
            foreach (AudioEffect effect in effects)
            {
                effect.Process(outLeft.AsSpan(start, count), outRight.AsSpan(start, count), timing);
            }
        }

        foreach (AudioEffect effect in effects)
        {
            (effect as IDisposable)?.Dispose();
        }

        int skip = latency + Math.Clamp((int)(settleSeconds * sampleRate), 0, length);
        return (outLeft[skip..], outRight[skip..]);
    }
}

/// <summary>Findet beim Durchrechnen des Songs die lautesten Sekunden (Kurzzeit-Lautheit über ein Fenster).</summary>
public sealed class LoudestWindowFinder
{
    private const double StepSeconds = 0.1;

    private readonly LoudnessMeter _meter = new();
    private readonly List<double> _energies = [];
    private readonly double _sampleRate;
    private readonly int _stepFrames;
    private readonly float[] _left = new float[1_024];
    private readonly float[] _right = new float[1_024];
    private int _framesInStep;

    /// <summary>Erzeugt den Sucher.</summary>
    public LoudestWindowFinder(double sampleRate)
    {
        _sampleRate = sampleRate;
        _stepFrames = Math.Max(1, (int)(sampleRate * StepSeconds));
        _meter.Prepare(sampleRate);
    }

    /// <summary>Gemessene Länge in Sekunden.</summary>
    public double MeasuredSeconds => _energies.Count * StepSeconds;

    /// <summary>Lautheit des ganzen Songs (LUFS).</summary>
    public double IntegratedLufs => _meter.IntegratedLufs;

    /// <summary>Nimmt einen Block (L, R, L, R …) auf.</summary>
    public void Add(ReadOnlySpan<float> interleaved)
    {
        int frames = interleaved.Length / 2;
        int position = 0;
        while (position < frames)
        {
            int count = Math.Min(Math.Min(_left.Length, frames - position), _stepFrames - _framesInStep);
            for (int index = 0; index < count; index++)
            {
                _left[index] = interleaved[(position + index) * 2];
                _right[index] = interleaved[((position + index) * 2) + 1];
            }

            _meter.Process(_left.AsSpan(0, count), _right.AsSpan(0, count));
            position += count;
            _framesInStep += count;
            if (_framesInStep >= _stepFrames)
            {
                _framesInStep = 0;
                double momentary = _meter.MomentaryLufs;
                _energies.Add(momentary <= LoudnessMeter.SilenceLufs + 0.1 ? 0.0 : Math.Pow(10.0, momentary / 10.0));
            }
        }
    }

    /// <summary>Anfang und Länge (Sekunden) des lautesten Fensters; kürzere Songs ganz.</summary>
    public (double StartSeconds, double LengthSeconds) Loudest(double windowSeconds)
    {
        int windowSteps = Math.Max(1, (int)Math.Round(windowSeconds / StepSeconds));
        if (_energies.Count <= windowSteps)
        {
            return (0.0, Math.Max(MeasuredSeconds, StepSeconds));
        }

        double sum = _energies.Take(windowSteps).Sum();
        double best = sum;
        int bestStart = 0;
        for (int start = 1; start + windowSteps <= _energies.Count; start++)
        {
            sum += _energies[start + windowSteps - 1] - _energies[start - 1];
            if (sum > best)
            {
                best = sum;
                bestStart = start;
            }
        }

        // Die Momentan-Lautheit hinkt 400 ms hinterher.
        return (Math.Max(0.0, (bestStart * StepSeconds) - 0.3), windowSteps * StepSeconds);
    }
}

/// <summary>Ein Satz zur Begründung eines Geräts („Tiefen +2,0 dB: …“).</summary>
/// <param name="EffectKind">Art des Geräts.</param>
/// <param name="TextKey">Ressourcenschlüssel des Satzes.</param>
/// <param name="Arguments">Werte für den Satz.</param>
public sealed record MasterReason(string EffectKind, string TextKey, IReadOnlyList<object> Arguments);

/// <summary>Vorschlag des Assistenten: Gerätekette, Begründungen, Warnungen und die erwartete Lautheit.</summary>
public sealed class MasterSuggestion
{
    internal MasterSuggestion(List<EffectDefinition> effects, List<MasterReason> reasons, List<string> warnings)
    {
        Effects = effects;
        Reasons = reasons;
        Warnings = warnings;
    }

    /// <summary>Geräte in Reihenfolge (EQ, Kompressor bzw. Mehrband, Sättigung, Limiter).</summary>
    public List<EffectDefinition> Effects { get; }

    /// <summary>Begründungen.</summary>
    public List<MasterReason> Reasons { get; }

    /// <summary>Warnungen (Ressourcenschlüssel).</summary>
    public List<string> Warnings { get; }

    /// <summary>Erreichte Lautheit nach dem Einmessen.</summary>
    public double ResultLufs { get; internal set; } = double.NaN;

    /// <summary>Erreichter True Peak nach dem Einmessen.</summary>
    public double ResultTruePeak { get; internal set; } = double.NaN;

    /// <summary>Klangbalance nach der Kette.</summary>
    public TonalBalance? ResultBalance { get; internal set; }

    /// <summary>Der Limiter der Kette.</summary>
    public EffectDefinition Limiter => Effects.Last(effect => effect.Kind == LimiterEffect.Kind);

    /// <summary>Kompressor bzw. Mehrband der Kette (null ohne).</summary>
    public EffectDefinition? Dynamics => Effects.FirstOrDefault(effect => effect.Kind is CompressorEffect.Kind or MultibandCompressorEffect.Kind);
}

/// <summary>Ziel des Masters: Lautheit, True Peak und Klangbalance (Plattform oder Referenztrack).</summary>
/// <param name="Lufs">Lautheitsziel.</param>
/// <param name="TruePeakDecibels">Höchster True Peak.</param>
/// <param name="Balance">Klangbalance.</param>
/// <param name="ReferenceWidth">Stereobreite der Referenz (NaN ohne).</param>
public sealed record MasterTarget(double Lufs, double TruePeakDecibels, TonalBalance Balance, double ReferenceWidth)
{
    /// <summary>Ziel einer Plattform.</summary>
    public static MasterTarget ForPlatform(LoudnessTarget target)
    {
        ArgumentNullException.ThrowIfNull(target);
        return new MasterTarget(target.IntegratedLufs, target.TruePeakDecibels, TonalBalance.Neutral, double.NaN);
    }

    /// <summary>Ziel aus einem Referenztrack: seine Lautheit (höchstens −6 LUFS), sein Klang, seine Breite.</summary>
    public static MasterTarget FromReference(MasterAnalysis reference)
    {
        ArgumentNullException.ThrowIfNull(reference);
        return new MasterTarget(Math.Clamp(reference.IntegratedLufs, -24.0, -6.0), Math.Clamp(Math.Min(reference.TruePeakDecibels, -0.3), -3.0, -0.3), reference.Balance, reference.StereoWidth);
    }
}

/// <summary>
/// Master-Assistent: macht aus Analyse, Ziel, Charakter und Stärke eine Kette normaler Geräte (EQ, Bus-Kompressor
/// oder Mehrband, Sättigung, Limiter) und misst den Limiter so ein, dass das Lautheitsziel erreicht wird.
/// </summary>
public static class MasterAssistant
{
    /// <summary>Zusätzliches Ziel für laute Clubmixe und CD.</summary>
    public static LoudnessTarget Club { get; } = new("club", -9.0, -0.5);

    /// <summary>Ziele zur Wahl: die Exportziele und „Club / CD“.</summary>
    public static IReadOnlyList<LoudnessTarget> Targets { get; } = [.. LoudnessTarget.Presets, Club];

    /// <summary>Höchste EQ-Korrektur je Band in dB (bei voller Stärke).</summary>
    public const double MaximumEqDecibels = 4.0;

    /// <summary>Kennung des Charakters (gespeichert).</summary>
    public static string KeyOf(MasterCharacter character) => character.ToString().ToLowerInvariant();

    /// <summary>Charakter zu einer Kennung (unbekannt: Transparent).</summary>
    public static MasterCharacter CharacterOf(string? key)
        => Enum.TryParse(key, ignoreCase: true, out MasterCharacter character) ? character : MasterCharacter.Transparent;

    /// <summary>Ziel zu einer Kennung (unbekannt: Spotify).</summary>
    public static LoudnessTarget TargetOf(string? key) => Targets.FirstOrDefault(target => string.Equals(target.Key, key, StringComparison.OrdinalIgnoreCase)) ?? Targets[0];

    /// <summary>Baut den Vorschlag (Limiter noch nicht eingemessen: Verstärkung = Abstand zum Ziel).</summary>
    public static MasterSuggestion Suggest(MasterAnalysis mix, MasterTarget target, MasterCharacter character, double intensity)
    {
        ArgumentNullException.ThrowIfNull(mix);
        ArgumentNullException.ThrowIfNull(target);
        double strength = Math.Clamp(intensity, 0.0, 1.0);
        List<EffectDefinition> effects = [];
        List<MasterReason> reasons = [];
        List<string> warnings = [];

        // Klangbalance: Abstand zum Ziel je Bereich; Charakter verschiebt leicht.
        double[] difference = [.. Enumerable.Range(0, TonalBalance.Regions.Count).Select(region => target.Balance.RegionDecibels[region] - mix.Balance.RegionDecibels[region])];
        switch (character)
        {
            case MasterCharacter.Warm:
                difference[0] += 0.5;
                difference[4] -= 1.0;
                break;
            case MasterCharacter.Clean:
                difference[1] -= 0.5;
                break;
        }

        double Scaled(double value) => Math.Round(Math.Clamp(value, -MaximumEqDecibels, MaximumEqDecibels) * strength, 1);
        double lowGain = Math.Abs(difference[0]) >= 0.75 ? Scaled(difference[0]) : 0.0;
        double highGain = Math.Abs(difference[4]) >= 0.75 ? Scaled(difference[4]) : 0.0;
        (double Frequency, double Gain)[] midCandidates =
        [
            (300.0, Math.Abs(difference[1]) >= 0.75 ? Scaled(difference[1]) : 0.0),
            (3_500.0, Math.Abs(difference[3]) >= 0.75 ? Scaled(difference[3]) : 0.0),
            (1_200.0, character == MasterCharacter.Punch ? Math.Round(1.5 * strength, 1) : 0.0),
        ];
        (double midFrequency, double midGain) = midCandidates.MaxBy(candidate => Math.Abs(candidate.Gain));
        effects.Add(new EffectDefinition
        {
            Kind = EqualizerEffect.Kind,
            Parameters = new Dictionary<string, double>
            {
                ["lowCut"] = 25.0,
                ["lowFrequency"] = 120.0,
                ["lowGain"] = lowGain,
                ["midFrequency"] = midFrequency,
                ["midGain"] = midGain,
                ["midQuality"] = 0.9,
                ["highFrequency"] = 7_000.0,
                ["highGain"] = highGain,
                ["highCut"] = 20_000.0,
            },
        });
        reasons.Add(new MasterReason(EqualizerEffect.Kind, "Master_Reason_Eq", [lowGain, midGain, midFrequency, highGain]));

        // Dynamik: Mehrband, wenn der Bass deutlich überhängt; sonst ein Bus-Kompressor nach Charakter.
        double reference = mix.CompressionReferenceDecibels;
        if (difference[0] <= -3.0)
        {
            effects.Add(new EffectDefinition
            {
                Kind = MultibandCompressorEffect.Kind,
                Parameters = new Dictionary<string, double>
                {
                    ["lowCrossover"] = 150.0,
                    ["highCrossover"] = 3_000.0,
                    ["lowThreshold"] = Math.Round(reference - (6.0 * strength), 1),
                    ["midThreshold"] = Math.Round(reference + 2.0, 1),
                    ["highThreshold"] = Math.Round(reference + 2.0, 1),
                    ["ratio"] = Math.Round(1.5 + (1.5 * strength), 1),
                    ["attack"] = 15.0,
                    ["release"] = 150.0,
                },
            });
            reasons.Add(new MasterReason(MultibandCompressorEffect.Kind, "Master_Reason_Multiband", [-difference[0]]));
        }
        else
        {
            (double ratio, double attack, double release) = character switch
            {
                MasterCharacter.Clean => (1.5, 20.0, 150.0),
                MasterCharacter.Warm => (2.0, 30.0, 220.0),
                MasterCharacter.Punch => (3.0, 35.0, 90.0),
                _ => (2.0, 10.0, 120.0),
            };
            double effectiveRatio = Math.Round(1.0 + ((ratio - 1.0) * strength), 2);
            effects.Add(new EffectDefinition
            {
                Kind = CompressorEffect.Kind,
                Parameters = new Dictionary<string, double>
                {
                    ["threshold"] = Math.Round(reference - 1.0 + ((1.0 - strength) * 4.0), 1),
                    ["ratio"] = effectiveRatio,
                    ["attack"] = attack,
                    ["release"] = release,
                    ["knee"] = 6.0,
                    ["makeup"] = 0.0,
                    ["mix"] = 100.0,
                },
            });
            reasons.Add(new MasterReason(CompressorEffect.Kind, "Master_Reason_Compressor", [effectiveRatio, attack]));
        }

        if (character is MasterCharacter.Warm or MasterCharacter.Punch && strength > 0.05)
        {
            bool isWarm = character == MasterCharacter.Warm;
            double drive = Math.Round((isWarm ? 4.0 : 6.0) * (0.5 + (0.5 * strength)), 1);
            effects.Add(new EffectDefinition
            {
                Kind = SaturationEffect.Kind,
                Parameters = new Dictionary<string, double>
                {
                    ["drive"] = drive,
                    ["character"] = isWarm ? 0 : 1,
                    ["tone"] = isWarm ? -1.0 : 0.0,
                    ["output"] = Math.Round(-drive * 0.35, 1),
                    ["mix"] = isWarm ? 30.0 : 20.0,
                },
            });
            reasons.Add(new MasterReason(SaturationEffect.Kind, isWarm ? "Master_Reason_SaturationWarm" : "Master_Reason_SaturationPunch", [drive]));
        }

        double ceiling = Math.Clamp(Math.Round(target.TruePeakDecibels - 0.3, 1), -6.0, -0.1);
        effects.Add(new EffectDefinition
        {
            Kind = LimiterEffect.Kind,
            Parameters = new Dictionary<string, double>
            {
                ["inputGain"] = Math.Clamp(Math.Round(target.Lufs - mix.IntegratedLufs, 1), -12.0, 18.0),
                ["ceiling"] = ceiling,
                ["release"] = character == MasterCharacter.Punch ? 60.0 : 120.0,
            },
        });
        reasons.Add(new MasterReason(LimiterEffect.Kind, "Master_Reason_Limiter", [target.Lufs, target.TruePeakDecibels]));

        if (mix.PeakToLoudnessRatio < 8.0)
        {
            warnings.Add("Master_Warn_AlreadyDense");
        }

        if (mix.IntegratedLufs > target.Lufs + 0.5)
        {
            warnings.Add("Master_Warn_LouderThanTarget");
        }

        if (target.Lufs - mix.IntegratedLufs > 12.0)
        {
            warnings.Add("Master_Warn_HeavyLimiting");
        }

        if (!double.IsNaN(target.ReferenceWidth) && target.ReferenceWidth - mix.StereoWidth > 0.25)
        {
            warnings.Add("Master_Warn_ReferenceWider");
        }

        if (mix.Correlation < 0.2)
        {
            warnings.Add("Master_Warn_Mono");
        }

        return new MasterSuggestion(effects, reasons, warnings);
    }

    /// <summary>
    /// Misst den Limiter ein: Kette auf den Ausschnitt anwenden, Lautheit und True Peak messen, Verstärkung und
    /// Obergrenze nachstellen – bis das Ziel auf 0,3 LU genau und der True Peak darunter liegt (höchstens sechs Durchgänge).
    /// Reicht der Limiter nicht (über 18 dB), übernimmt der Kompressor den Rest als Aufholverstärkung.
    /// </summary>
    /// <param name="suggestion">Vorschlag (wird angepasst).</param>
    /// <param name="target">Ziel.</param>
    /// <param name="left">Ausschnitt links (ohne Summen-Kette).</param>
    /// <param name="right">Ausschnitt rechts.</param>
    /// <param name="sampleRate">Abtastrate.</param>
    /// <param name="followingChain">Geräte, die hinter dem Vorschlag in der Summe bleiben.</param>
    /// <param name="cancellationToken">Abbruch.</param>
    public static void Calibrate(MasterSuggestion suggestion, MasterTarget target, float[] left, float[] right, double sampleRate, IReadOnlyList<EffectDefinition>? followingChain = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(suggestion);
        ArgumentNullException.ThrowIfNull(target);
        EffectDefinition limiter = suggestion.Limiter;
        EffectDefinition? dynamics = suggestion.Dynamics;
        double settle = Math.Min(2.0, left.Length / sampleRate * 0.1);
        (float[] Left, float[] Right) processed = (left, right);
        for (int pass = 0; pass < 6; pass++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            List<EffectDefinition> chain = [.. suggestion.Effects, .. followingChain ?? []];
            processed = MasterMeasurement.Process(chain, left, right, sampleRate, settle);
            (double lufs, double truePeak, _, _) = MasterMeasurement.Loudness(processed.Left, processed.Right, sampleRate);
            suggestion.ResultLufs = lufs;
            suggestion.ResultTruePeak = truePeak;
            bool isLoudnessReached = Math.Abs(target.Lufs - lufs) <= 0.3;
            bool isPeakSafe = truePeak <= target.TruePeakDecibels + 0.05;
            if (isLoudnessReached && isPeakSafe)
            {
                break;
            }

            if (!isPeakSafe)
            {
                limiter.Parameters["ceiling"] = Math.Clamp(Math.Round(limiter.Parameters["ceiling"] - (truePeak - target.TruePeakDecibels) - 0.1, 2), -6.0, -0.1);
            }

            if (!isLoudnessReached && lufs > LoudnessMeter.SilenceLufs + 1)
            {
                double gain = limiter.Parameters["inputGain"] + (target.Lufs - lufs);
                double makeup = dynamics?.Kind == CompressorEffect.Kind ? dynamics.Parameters.GetValueOrDefault("makeup") : 0.0;
                if (gain > 18.0 && dynamics?.Kind == CompressorEffect.Kind)
                {
                    makeup = Math.Clamp(makeup + gain - 18.0, 0.0, 24.0);
                    dynamics.Parameters["makeup"] = Math.Round(makeup, 2);
                    gain = 18.0;
                }

                limiter.Parameters["inputGain"] = Math.Round(Math.Clamp(gain, -12.0, 18.0), 2);
            }
        }

        suggestion.ResultBalance = TonalBalance.Measure(processed.Left, processed.Right, sampleRate);
    }

    /// <summary>Stellt die Kette auf eine neue Stärke um (EQ, Kompression, Sättigung); der Limiter wird danach neu eingemessen.</summary>
    public static MasterSuggestion Rebuild(MasterAnalysis mix, MasterTarget target, MasterCharacter character, double intensity, MasterSuggestion? previous)
    {
        MasterSuggestion suggestion = Suggest(mix, target, character, intensity);
        if (previous is not null)
        {
            // Mit dem eingemessenen Limiter des vorigen Vorschlags beginnen: das spart Durchgänge.
            suggestion.Limiter.Parameters["inputGain"] = previous.Limiter.Parameters["inputGain"];
            suggestion.Limiter.Parameters["ceiling"] = previous.Limiter.Parameters["ceiling"];
        }

        return suggestion;
    }
}

/// <summary>Rechnet Ausschnitte des Projekts offline (ohne Summen-Kette) für Analyse und Einmessen.</summary>
public static class MasterRendering
{
    /// <summary>Länge des untersuchten Ausschnitts.</summary>
    public const double WindowSeconds = 30.0;

    /// <summary>Vorlauf vor dem Ausschnitt, damit Hall und Kompressoren eingeschwungen sind.</summary>
    public const double PreRollSeconds = 2.0;

    /// <summary>Kopie des Projekts mit anderer Summen-Kette (die Kette wird kopiert).</summary>
    public static ProjectDocument CopyWithMasterChain(ProjectDocument project, IEnumerable<EffectDefinition> masterChain)
    {
        ArgumentNullException.ThrowIfNull(project);
        ArgumentNullException.ThrowIfNull(masterChain);
        ProjectDocument copy = ProjectSerializer.FromJson(ProjectSerializer.ToJson(project));
        copy.MasterEffects = [.. masterChain.Select(effect => effect.Clone())];
        return copy;
    }

    /// <summary>Rechnet den ganzen Song und findet die lautesten <see cref="WindowSeconds"/>.</summary>
    public static (double StartSeconds, double LengthSeconds, double SongLufs) FindLoudestWindow(ProjectDocument copy, Func<string, string>? audioFileResolver, int sampleRate, IProgress<double>? progress, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(copy);
        LoudestWindowFinder finder = new(sampleRate);
        using NullSink sink = new();
        OfflineRenderer.Render(copy, sink, null, null, sampleRate, 256, 0.5, null, progress, audioFileResolver, block => finder.Add(block), cancellationToken);
        (double start, double length) = finder.Loudest(WindowSeconds);
        return (start, length, finder.IntegratedLufs);
    }

    /// <summary>Rechnet einen Ausschnitt (Sekunden) samt Vorlauf; liefert nur den Ausschnitt.</summary>
    public static (float[] Left, float[] Right) RenderWindow(ProjectDocument copy, double startSeconds, double lengthSeconds, Func<string, string>? audioFileResolver, int sampleRate, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(copy);
        TempoMap tempoMap = TempoMap.FromProject(copy);
        double preRollStart = Math.Max(0.0, startSeconds - PreRollSeconds);
        double startBeat = tempoMap.SecondsToBeat(preRollStart);
        double endBeat = tempoMap.SecondsToBeat(startSeconds + lengthSeconds);
        using CaptureSink sink = new();
        OfflineRenderer.Render(copy, sink, startBeat, endBeat, sampleRate, 256, 0.0, null, null, audioFileResolver, null, cancellationToken);
        int skip = Math.Clamp((int)Math.Round((startSeconds - preRollStart) * sampleRate), 0, sink.FrameCount);
        int frames = Math.Clamp((int)Math.Round(lengthSeconds * sampleRate), 0, sink.FrameCount - skip);
        return (sink.Left.GetRange(skip, frames).ToArray(), sink.Right.GetRange(skip, frames).ToArray());
    }

    /// <summary>True, wenn die Kette fremde Plugins enthält (die misst nur der volle Rechenweg).</summary>
    public static bool HasPlugins(IReadOnlyList<EffectDefinition> chain)
    {
        ArgumentNullException.ThrowIfNull(chain);
        return chain.Any(effect => effect.Kind.StartsWith(EffectChainRuntime.PluginKindPrefix, StringComparison.Ordinal));
    }

    /// <summary>
    /// Lautheit eines Ausschnitts hinter einer Summen-Kette. Eigene Geräte rechnen direkt auf dem fertigen Ausschnitt;
    /// nur mit fremden Plugins wird der Ausschnitt samt Kette neu gerechnet.
    /// </summary>
    /// <param name="copy">Projektkopie ohne Summen-Kette.</param>
    /// <param name="chain">Summen-Kette.</param>
    /// <param name="left">Ausschnitt links (ohne Summen-Kette).</param>
    /// <param name="right">Ausschnitt rechts.</param>
    /// <param name="startSeconds">Beginn des Ausschnitts im Song.</param>
    /// <param name="lengthSeconds">Länge des Ausschnitts.</param>
    /// <param name="audioFileResolver">Löst Audiopfade auf.</param>
    /// <param name="sampleRate">Abtastrate.</param>
    /// <param name="cancellationToken">Abbruch.</param>
    public static double MeasureWithChain(ProjectDocument copy, IReadOnlyList<EffectDefinition> chain, float[] left, float[] right, double startSeconds, double lengthSeconds, Func<string, string>? audioFileResolver, int sampleRate, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(copy);
        ArgumentNullException.ThrowIfNull(chain);
        ArgumentNullException.ThrowIfNull(left);
        ArgumentNullException.ThrowIfNull(right);
        (float[] heardLeft, float[] heardRight) = HasPlugins(chain)
            ? RenderWindow(CopyWithMasterChain(copy, chain), startSeconds, lengthSeconds, audioFileResolver, sampleRate, cancellationToken)
            : MasterMeasurement.Process(chain, left, right, sampleRate, Math.Min(2.0, left.Length / (double)sampleRate * 0.1));
        return MasterMeasurement.Loudness(heardLeft, heardRight, sampleRate).Lufs;
    }

    private sealed class NullSink : IAudioSampleSink
    {
        public void WriteInterleavedSamples(ReadOnlySpan<float> interleavedSamples)
        {
        }

        public void Dispose()
        {
        }
    }

    private sealed class CaptureSink : IAudioSampleSink
    {
        public List<float> Left { get; } = [];

        public List<float> Right { get; } = [];

        public int FrameCount => Left.Count;

        public void WriteInterleavedSamples(ReadOnlySpan<float> interleavedSamples)
        {
            for (int index = 0; index + 1 < interleavedSamples.Length; index += 2)
            {
                Left.Add(interleavedSamples[index]);
                Right.Add(interleavedSamples[index + 1]);
            }
        }

        public void Dispose()
        {
        }
    }
}

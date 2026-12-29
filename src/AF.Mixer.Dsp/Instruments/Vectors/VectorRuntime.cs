using System.Collections.Concurrent;
using AF.Mixer.Dsp.Effects;
using AF.Mixer.Dsp.Instruments.Wave;

namespace AF.Mixer.Dsp.Instruments.Vectors;

/// <summary>Spielfertige Daten eines Klangs: geladene Wellen und Aufnahmen, Punkte des Wegs, Tonhöhengruppen.</summary>
internal sealed class VectorRuntime
{
    private static readonly ConcurrentDictionary<string, string[]> s_families = new(StringComparer.Ordinal);

    private VectorRuntime(VectorParameters parameters)
    {
        VectorSourceSettings[] sources = parameters.Sources;
        HasFilterOffsets = parameters.BrightnessOffset != 0.0 || parameters.Matrix.Any(slot => slot.IsActive && slot.Destination == VectorModDestination.Cutoff);
        HasSpace = parameters.Matrix.Any(slot => slot.IsActive && slot.Destination == VectorModDestination.Space);
        List<double> pitches = [];
        for (int index = 0; index < sources.Length; index++)
        {
            VectorSourceSettings source = sources[index];
            GroupOf[index] = -1;
            StepWaves[index] = [];
            if (!source.IsEnabled)
            {
                continue;
            }

            HasFilterOffsets |= source.FilterOffset != 0.0;
            HasSpace |= source.Space > 0.0;
            switch (source.Kind)
            {
                case VectorSourceKind.Noise:
                    HasNoise = true;
                    break;
                case VectorSourceKind.Recording:
                    Recordings[index] = VectorRecording.Load(source.FilePath);
                    HasRecordings |= Recordings[index] is not null;
                    MissingFileCount += Recordings[index] is null && source.FilePath.Length > 0 ? 1 : 0;
                    break;
                default:
                    Waves[index] = VectorWave.Get(source.TableIdentifier, source.Kind == VectorSourceKind.Wave ? source.CustomTable : null);
                    if (source.Sequence.Mode != VectorSequenceMode.Off && source.Sequence.Content == VectorSequenceContent.Tables)
                    {
                        StepWaves[index] = [.. TablesOfSteps(source).Select(identifier => VectorWave.Get(identifier))];
                    }

                    double pitch = source.PitchSemitones + (source.FineCents / 100.0);
                    int group = pitches.IndexOf(pitch);
                    if (group < 0)
                    {
                        group = pitches.Count;
                        pitches.Add(pitch);
                    }

                    GroupOf[index] = group;
                    break;
            }
        }

        GroupPitches = [.. pitches];
        HasSpace |= parameters.Matrix.Any(slot => slot.IsActive && slot.Destination == VectorModDestination.Space);
        Points = VectorMap.PointsOf(parameters.Path);
        Segments = VectorMap.SegmentCount(Points.Length, parameters.Path.End);
        ActiveSlots = [.. Enumerable.Range(0, parameters.Matrix.Length).Where(index => parameters.Matrix[index].IsActive)];
    }

    /// <summary>Welle je Quelle.</summary>
    public VectorWave?[] Waves { get; } = new VectorWave?[VectorParameters.SourceCount];

    /// <summary>Wellen der Schritte je Quelle (leer, wenn die Folge nur die Position ändert).</summary>
    public VectorWave[][] StepWaves { get; } = new VectorWave[VectorParameters.SourceCount][];

    /// <summary>Aufnahme je Quelle.</summary>
    public VectorRecording?[] Recordings { get; } = new VectorRecording?[VectorParameters.SourceCount];

    /// <summary>Tonhöhengruppe je Quelle (−1 = keine Welle). Quellen gleicher Tonhöhe können verschmelzen.</summary>
    public int[] GroupOf { get; } = new int[VectorParameters.SourceCount];

    /// <summary>Tonhöhe je Gruppe in Halbtönen.</summary>
    public double[] GroupPitches { get; }

    /// <summary>Punkte des Wegs.</summary>
    public VectorPoint[] Points { get; }

    /// <summary>Abschnitte eines Durchgangs.</summary>
    public int Segments { get; }

    /// <summary>Aktive Plätze der Matrix.</summary>
    public int[] ActiveSlots { get; }

    /// <summary>Mindestens ein Ort verschiebt das Filter.</summary>
    public bool HasFilterOffsets { get; }

    /// <summary>Mindestens ein Ort hat einen Hallanteil.</summary>
    public bool HasSpace { get; }

    /// <summary>Mindestens eine Quelle ist Rauschen.</summary>
    public bool HasNoise { get; }

    /// <summary>Mindestens eine Aufnahme ist geladen.</summary>
    public bool HasRecordings { get; }

    /// <summary>Zahl der fehlenden Dateien.</summary>
    public int MissingFileCount { get; }

    /// <summary>Lädt und rechnet alles, was der Klang zum Spielen braucht (nicht im Echtzeit-Thread).</summary>
    public static VectorRuntime Create(VectorParameters parameters) => new(parameters);

    /// <summary>Kennungen der Tabellen, die eine Wellenfolge durchläuft: der Wert eines Schritts wählt aus der Familie.</summary>
    public static IEnumerable<string> TablesOfSteps(VectorSourceSettings source)
    {
        string family = WavetableFactoryTables.Find(source.TableIdentifier)?.Family ?? WavetableFamilies.Analog;
        string[] tables = s_families.GetOrAdd(family, key => [.. WavetableFactoryTables.All.Where(info => info.Family == key).Select(info => info.Identifier)]);
        return source.Sequence.Values.Take(source.Sequence.Length).Select(value => tables[(int)Math.Round(value * (tables.Length - 1))]);
    }
}

/// <summary>Ein Anteil am Spektrum einer Stimme: eine Welle an einer Position mit Gewicht.</summary>
internal struct VectorShare
{
    /// <summary>Welle.</summary>
    public VectorWave Wave;

    /// <summary>Position 0 … 1.</summary>
    public double Position;

    /// <summary>Gewicht.</summary>
    public float Weight;

    /// <summary>Phase in Umdrehungen.</summary>
    public double Phase;

    /// <summary>Tonhöhengruppe.</summary>
    public int Group;
}

/// <summary>
/// Rechnet aus den Anteilen einer Stimme eine Welle: überblendet, verschmolzen oder moduliert, immer gleich laut und ohne
/// Obertöne über der Hörgrenze. Ein Exemplar je Instrument, weil seine Stimmen nacheinander rechnen.
/// </summary>
internal sealed class VectorSpectrumEngine
{
    /// <summary>Größte Wellenlänge.</summary>
    public const int MaximumTable = 2_048;

    /// <summary>Schutzwerte einer Welle: einer davor, zwei dahinter.</summary>
    public const int GuardSamples = 3;

    private const int Harmonics = VectorWave.Harmonics;
    private const int MaximumShares = 16;
    private const int ModulatorHarmonics = 10;
    private static readonly ComplexFft[] s_transforms = [new(128), new(256), new(512), new(1_024), new(2_048)];
    private static readonly (float[] Sines, float[] Cosines) s_phases = createPhases();
    private static readonly (float[] Sines, float[] Cosines) s_turns = createTurns();

    private readonly float[] _real = new float[MaximumTable];
    private readonly float[] _imaginary = new float[MaximumTable];
    private readonly float[] _halfReal = new float[MaximumTable / 2];
    private readonly float[] _halfImaginary = new float[MaximumTable / 2];
    private readonly float[] _carrier = new float[MaximumTable + 1];
    private readonly float[] _modulator = new float[MaximumTable];
    private readonly float[] _powers = new float[MaximumShares * Harmonics];
    private readonly float[] _merged = new float[Harmonics + 2];
    private readonly float[] _strengths = new float[Harmonics];

    /// <summary>Beträge der Obertöne der zuletzt gerechneten Welle (Energie 1).</summary>
    public ReadOnlySpan<float> Strengths => _strengths;

    /// <summary>Kleinste Wellenlänge, die <paramref name="limit"/> Obertöne sauber wiedergibt.</summary>
    public static int TableLength(int limit) => limit <= 32 ? 256 : limit <= 64 ? 512 : limit <= 128 ? 1_024 : MaximumTable;

    /// <summary>
    /// Rechnet die Welle einer Tonhöhengruppe nach <paramref name="target"/> (mit Schutzwerten) und liefert ihre Länge.
    /// </summary>
    public int Build(ReadOnlySpan<VectorShare> shares, int group, VectorBlend blend, int limit, float gain, float[] target)
    {
        limit = Math.Clamp(limit, 1, Harmonics - 1);
        int length = TableLength(limit);
        float sum = 0f;
        int count = 0;
        int strongest = -1;
        for (int index = 0; index < shares.Length; index++)
        {
            if (shares[index].Group == group && shares[index].Weight > 0f)
            {
                sum += shares[index].Weight;
                count++;
                strongest = strongest < 0 || shares[index].Weight > shares[strongest].Weight ? index : strongest;
            }
        }

        if (count == 0 || gain <= 0f)
        {
            Array.Clear(target, 0, length + GuardSamples);
            return length;
        }

        Array.Clear(_real, 0, limit + 1);
        Array.Clear(_imaginary, 0, limit + 1);
        if (blend == VectorBlend.Merge && count > 1)
        {
            merge(shares, group, sum, limit);
        }
        else
        {
            foreach (VectorShare share in shares)
            {
                if (share.Group == group && share.Weight > 0f)
                {
                    share.Wave.AddTo(_real, _imaginary, limit, share.Position, share.Weight / sum, share.Phase);
                }
            }

            if (blend == VectorBlend.Merge)
            {
                // Auch allein mit denselben Phasen wie beim Verschmelzen, sonst knackt der Übergang.
                for (int harmonic = 1; harmonic <= limit; harmonic++)
                {
                    float strength = MathF.Sqrt((_real[harmonic] * _real[harmonic]) + (_imaginary[harmonic] * _imaginary[harmonic]));
                    _real[harmonic] = strength * s_phases.Cosines[harmonic];
                    _imaginary[harmonic] = strength * s_phases.Sines[harmonic];
                }
            }
        }

        normalize(limit);
        if (blend == VectorBlend.Modulate && count > 1)
        {
            modulate(shares, group, sum, strongest, limit, length);
        }

        measure(limit);

        // Einseitiges Spektrum mit Energie 1: Die Welle hat den Effektivwert 0,7.
        synthesize(length, limit, gain, target.AsSpan(1, length));

        target[0] = target[length];
        target[length + 1] = target[1];
        target[length + 2] = target[2];
        return length;
    }

    private static ComplexFft transform(int length) => s_transforms[length switch { 128 => 0, 256 => 1, 512 => 2, 1_024 => 3, _ => 4 }];

    // Welle aus dem einseitigen Spektrum. Weil sie reell ist, genügt eine halb so lange Rücktransformation: gerade Werte im
    // Realteil, ungerade im Imaginärteil. Voraussetzung: weniger Obertöne als ein Viertel der Länge.
    private void synthesize(int length, int limit, float gain, Span<float> target)
    {
        int half = length / 2;
        Span<float> real = _halfReal.AsSpan(0, half);
        Span<float> imaginary = _halfImaginary.AsSpan(0, half);
        real.Clear();
        imaginary.Clear();
        (float[] sines, float[] cosines) = s_turns;
        int turnStep = MaximumTable / length;
        float scale = gain * 0.5f;
        for (int harmonic = 1; harmonic <= limit; harmonic++)
        {
            float valueReal = _real[harmonic] * scale;
            float valueImaginary = _imaginary[harmonic] * scale;
            float sine = sines[harmonic * turnStep];
            float cosine = cosines[harmonic * turnStep];
            float turnedReal = (valueReal * cosine) - (valueImaginary * sine);
            float turnedImaginary = (valueReal * sine) + (valueImaginary * cosine);
            real[harmonic] += valueReal - turnedImaginary;
            imaginary[harmonic] += valueImaginary + turnedReal;
            real[half - harmonic] += valueReal + turnedImaginary;
            imaginary[half - harmonic] += turnedReal - valueImaginary;
        }

        transform(half).Transform(real, imaginary, inverse: true);
        for (int index = 0; index < half; index++)
        {
            target[2 * index] = real[index];
            target[(2 * index) + 1] = imaginary[index];
        }
    }

    // Drehfaktoren der größten Welle; kürzere nehmen jeden zweiten, vierten …
    private static (float[] Sines, float[] Cosines) createTurns()
    {
        float[] sines = new float[MaximumTable / 2];
        float[] cosines = new float[MaximumTable / 2];
        for (int index = 0; index < sines.Length; index++)
        {
            (double sine, double cosine) = Math.SinCos(Math.Tau * index / MaximumTable);
            (sines[index], cosines[index]) = ((float)sine, (float)cosine);
        }

        return (sines, cosines);
    }

    // Quadratisch wachsende Phasen: verteilen die Energie über die Periode, keine spitze Impulsform.
    private static (float[] Sines, float[] Cosines) createPhases()
    {
        float[] sines = new float[Harmonics];
        float[] cosines = new float[Harmonics];
        for (int harmonic = 0; harmonic < Harmonics; harmonic++)
        {
            (double sine, double cosine) = Math.SinCos((Math.PI * harmonic * harmonic / 60.0) - (Math.PI / 2.0));
            (sines[harmonic], cosines[harmonic]) = ((float)sine, (float)cosine);
        }

        return (sines, cosines);
    }

    /// <summary>
    /// Verschmelzen: Die Leistung jeder Quelle liegt als Verteilung über den Obertönen. Gemittelt werden nicht die Höhen,
    /// sondern die Lagen gleicher Anteile – so wandert ein Schwerpunkt vom einen Ort zum anderen, statt ein- und auszublenden.
    /// </summary>
    private void merge(ReadOnlySpan<VectorShare> shares, int group, float sum, int limit)
    {
        int reach = Math.Min(Harmonics - 1, Math.Max(limit * 2, 48));
        Span<int> harmonics = stackalloc int[MaximumShares];
        Span<float> rests = stackalloc float[MaximumShares];
        Span<float> weights = stackalloc float[MaximumShares];
        int count = 0;
        float place = 0f;
        foreach (VectorShare share in shares)
        {
            if (share.Group != group || share.Weight <= 0f || count == MaximumShares)
            {
                continue;
            }

            Span<float> power = _powers.AsSpan(count * Harmonics, Harmonics);
            float total = share.Wave.CopyPower(power, reach, share.Position);
            if (total < 1e-9f)
            {
                continue;
            }

            float scale = 1f / total;
            for (int harmonic = 1; harmonic <= reach; harmonic++)
            {
                power[harmonic] *= scale;
            }

            harmonics[count] = 1;
            rests[count] = power[1];
            weights[count] = share.Weight / sum;
            place += weights[count];
            count++;
        }

        Array.Clear(_merged);
        float left = 1f;
        while (left > 1e-6f && count > 0)
        {
            float part = left;
            for (int index = 0; index < count; index++)
            {
                while (rests[index] <= 1e-9f && harmonics[index] < reach)
                {
                    harmonics[index]++;
                    rests[index] = _powers[(index * Harmonics) + harmonics[index]];
                    place += weights[index];
                }

                part = MathF.Min(part, rests[index]);
            }

            if (part <= 1e-9f)
            {
                break;
            }

            int lower = (int)place;
            float upperPart = place - lower;
            _merged[lower] += part * (1f - upperPart);
            _merged[lower + 1] += part * upperPart;
            left -= part;
            for (int index = 0; index < count; index++)
            {
                rests[index] -= part;
            }
        }

        for (int harmonic = 1; harmonic <= limit; harmonic++)
        {
            float strength = MathF.Sqrt(_merged[harmonic]);
            _real[harmonic] = strength * s_phases.Cosines[harmonic];
            _imaginary[harmonic] = strength * s_phases.Sines[harmonic];
        }
    }

    // Gleiche Lautstärke: Energie der hörbaren Obertöne auf 1 (höchstens vierfach verstärkt).
    private void normalize(int limit)
    {
        float energy = 0f;
        for (int harmonic = 1; harmonic <= limit; harmonic++)
        {
            energy += (_real[harmonic] * _real[harmonic]) + (_imaginary[harmonic] * _imaginary[harmonic]);
        }

        float scale = energy < 1e-12f ? 0f : MathF.Min(6f, 1f / MathF.Sqrt(energy));
        for (int harmonic = 1; harmonic <= limit; harmonic++)
        {
            _real[harmonic] *= scale;
            _imaginary[harmonic] *= scale;
        }
    }

    private void measure(int limit)
    {
        Array.Clear(_strengths);
        for (int harmonic = 1; harmonic <= limit; harmonic++)
        {
            _strengths[harmonic] = MathF.Sqrt((_real[harmonic] * _real[harmonic]) + (_imaginary[harmonic] * _imaginary[harmonic]));
        }
    }

    // Modulieren: Die Mischung wird mit den tiefen Obertönen der übrigen Quellen phasenmoduliert – einmal je Welle statt
    // je Sample. Danach fallen Obertöne über der Hörgrenze weg, deshalb entsteht kein Aliasing.
    private void modulate(ReadOnlySpan<VectorShare> shares, int group, float sum, int strongest, int limit, int length)
    {
        float others = 1f - (shares[strongest].Weight / sum);
        float depth = 2.6f * MathF.Min(1f, 2f * others);
        if (depth < 0.01f)
        {
            return;
        }

        int bins = Math.Min(limit, length / 2);
        ComplexFft fft = transform(length);
        Span<float> real = _real.AsSpan(0, length);
        Span<float> imaginary = _imaginary.AsSpan(0, length);
        synthesize(length, bins, 1f, _carrier.AsSpan(0, length));
        _carrier[length] = _carrier[0];

        int modulatorLimit = Math.Min(ModulatorHarmonics, bins);
        real[..(modulatorLimit + 1)].Clear();
        imaginary[..(modulatorLimit + 1)].Clear();
        for (int index = 0; index < shares.Length; index++)
        {
            if (index != strongest && shares[index].Group == group && shares[index].Weight > 0f)
            {
                shares[index].Wave.AddTo(real, imaginary, modulatorLimit, shares[index].Position, shares[index].Weight, shares[index].Phase);
            }
        }

        normalize(modulatorLimit);
        synthesize(length, modulatorLimit, 1f, _modulator.AsSpan(0, length));
        float scale = depth * length / MathF.Tau;
        int mask = length - 1;
        for (int index = 0; index < length; index++)
        {
            float place = index + (_modulator[index] * scale) + (length * 4);
            int whole = (int)place;
            float part = place - whole;
            whole &= mask;
            real[index] = _carrier[whole] + ((_carrier[whole + 1] - _carrier[whole]) * part);
        }

        imaginary.Clear();
        fft.Transform(real, imaginary, inverse: false);
        real[0] = 0f;
        imaginary[0] = 0f;
        normalize(bins);
    }
}

/// <summary>Wellenfolge einer Quelle in einer Stimme: welche Welle gerade klingt und wie weit der Übergang ist.</summary>
internal struct VectorSequenceState
{
    private long _step;
    private double _value;
    private double _previousValue;
    private int _index;
    private int _previousIndex;

    /// <summary>Wert des laufenden Schritts.</summary>
    public readonly double Value => _value;

    /// <summary>Wert vor dem Wechsel.</summary>
    public readonly double PreviousValue => _previousValue;

    /// <summary>Platz des laufenden Schritts.</summary>
    public readonly int Index => _index;

    /// <summary>Platz vor dem Wechsel.</summary>
    public readonly int PreviousIndex => _previousIndex;

    /// <summary>Beginnt von vorn.</summary>
    public void Restart(VectorSequenceSettings settings, uint seed)
    {
        _step = 0;
        _index = place(settings, 0, seed);
        _previousIndex = _index;
        _value = settings.Values[_index];
        _previousValue = _value;
    }

    /// <summary>Rückt bis zur Zeit vor und liefert den Übergang 0 (noch die alte Welle) … 1 (ganz die neue).</summary>
    public float Advance(VectorSequenceSettings settings, double seconds, double stepSeconds, uint seed)
    {
        double pair = stepSeconds * 2.0;
        long pairIndex = (long)Math.Floor(seconds / pair);
        double local = seconds - (pairIndex * pair);
        double split = stepSeconds * (1.0 + (settings.Swing * 0.6));
        bool isSecond = local >= split;
        long step = (pairIndex * 2) + (isSecond ? 1 : 0);
        if (step - _step > 64)
        {
            _step = step - 64;
        }

        while (_step < step)
        {
            _step++;
            if (settings.Chance >= 1.0 || random(seed, (uint)_step) < settings.Chance)
            {
                _previousIndex = _index;
                _previousValue = _value;
                _index = place(settings, _step, seed);
                _value = settings.Values[_index];
            }
            else
            {
                _previousIndex = _index;
                _previousValue = _value;
            }
        }

        double since = isSecond ? local - split : local;
        double fade = Math.Max(0.004, settings.Crossfade * (isSecond ? pair - split : split));
        return _step == 0 ? 1f : (float)Math.Min(1.0, since / fade);
    }

    private static int place(VectorSequenceSettings settings, long step, uint seed)
    {
        int length = settings.Length;
        return settings.Mode switch
        {
            VectorSequenceMode.PingPong => step % ((2 * length) - 2) is var turn && turn < length ? (int)turn : (int)((2 * length) - 2 - turn),
            VectorSequenceMode.Random => (int)(random(seed ^ 0x5BD1_E995u, (uint)step) * 0.999999 * length),
            _ => (int)(step % length),
        };
    }

    private static double random(uint seed, uint index) => (VectorVoice.RandomOf(seed, index) + 1.0) * 0.5;
}

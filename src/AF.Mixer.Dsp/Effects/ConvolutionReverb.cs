using System.Numerics;

namespace AF.Mixer.Dsp.Effects;

/// <summary>
/// Faltungshall: Das Signal wird mit einer Raumantwort (Impulsantwort) gefaltet – blockweise im Frequenzbereich
/// (gleichmäßig partitioniert, Overlap-Save, 512er-Blöcke). Die Antworten werden synthetisch erzeugt (Raum, Saal,
/// Platte, Kammer) aus dichten frühen Reflexionen und einem nach Frequenz unterschiedlich schnell abklingenden Rauschen.
/// Typ, Nachhallzeit und Dämpfung berechnen die Antwort im Hintergrund neu; der Wechsel wird über einen Block
/// überblendet. Die Blocklänge (~11 ms bei 48 kHz) ist die kleinste Vorverzögerung.
/// </summary>
public sealed class ConvolutionReverbEffect : AudioEffect, IThreadPoolWorkItem
{
    /// <summary>Kennung.</summary>
    public const string Kind = "convolution";

    /// <summary>Blocklänge der Partitionen.</summary>
    public const int BlockSize = 512;

    private const int FftSize = BlockSize * 2;
    private const int TypeIndex = 0;
    private const int DecayIndex = 1;
    private const int DampingIndex = 2;
    private const int PreDelayIndex = 3;
    private const int WidthIndex = 4;
    private const int MixIndex = 5;
    private const double MaximumDecaySeconds = 6.0;
    private const double MaximumPreDelayMilliseconds = 200.0;

    private readonly ComplexFft _fft = new(FftSize);
    private readonly float[] _inputHistory = new float[FftSize];
    private readonly float[] _workReal = new float[FftSize];
    private readonly float[] _workImaginary = new float[FftSize];
    private readonly float[] _fadeReal = new float[FftSize];
    private readonly float[] _fadeImaginary = new float[FftSize];
    private readonly float[] _outputLeft = new float[BlockSize];
    private readonly float[] _outputRight = new float[BlockSize];
    private float[] _spectraReal = [];
    private float[] _spectraImaginary = [];
    private float[] _preDelayLeft = [];
    private float[] _preDelayRight = [];
    private int _preDelayWrite;
    private int _maximumPartitions;
    private int _spectrumSlot;
    private int _fifoPosition;
    private int _preDelaySamples;
    private double _width;
    private double _wetAmount;
    private Kernel? _kernel;
    private Kernel? _pendingKernel;
    private long _requestedKey;
    private int _isBuildQueued;

    /// <summary>Erzeugt den Faltungshall.</summary>
    public ConvolutionReverbEffect()
        : base(
        [
            new("type", new("Space", "Raum"), 0, 3, 1, ParameterUnit.Choice, Choices:
            [
                new("Room", "Zimmer"),
                new("Hall", "Saal"),
                new("Plate", "Platte"),
                new("Chamber", "Kammer"),
            ]),
            new("decay", new("Decay", "Nachhallzeit"), 0.2, MaximumDecaySeconds, 2.2, ParameterUnit.Seconds, IsLogarithmic: true),
            new("damping", new("Damping", "Dämpfung"), 0, 100, 45, ParameterUnit.Percent),
            new("preDelay", new("Pre-delay", "Vorverzögerung"), 11, MaximumPreDelayMilliseconds, 20, ParameterUnit.Milliseconds),
            new("width", new("Width", "Breite"), 0, 100, 100, ParameterUnit.Percent),
            new("mix", new("Mix", "Mischung"), 0, 100, 25, ParameterUnit.Percent),
        ])
    {
    }

    /// <inheritdoc />
    public override string KindIdentifier => Kind;

    /// <summary>True, solange eine neue Raumantwort berechnet wird.</summary>
    public bool IsKernelPending => Volatile.Read(ref _isBuildQueued) != 0 || Volatile.Read(ref _pendingKernel) is not null;

    /// <summary>Länge der aktuellen Raumantwort in Samples (0 = keine).</summary>
    public int ImpulseLength => Volatile.Read(ref _kernel)?.ImpulseLength ?? 0;

    /// <inheritdoc />
    protected override void OnPrepare(double sampleRate, int maximumBlockSize)
    {
        _maximumPartitions = (int)Math.Ceiling(MaximumDecaySeconds * 1.1 * sampleRate / BlockSize) + 1;
        _spectraReal = new float[_maximumPartitions * FftSize];
        _spectraImaginary = new float[_maximumPartitions * FftSize];
        int preDelayLength = (int)(MaximumPreDelayMilliseconds * 0.001 * sampleRate) + 1;
        _preDelayLeft = new float[preDelayLength];
        _preDelayRight = new float[preDelayLength];

        // Erste Antwort sofort (nicht im Audio-Thread): Export und Wiedergabe beginnen mit dem richtigen Raum.
        long key = CurrentKey();
        Volatile.Write(ref _requestedKey, key);
        Volatile.Write(ref _kernel, Kernel.Build(key, sampleRate, _fft, _maximumPartitions));
        Volatile.Write(ref _pendingKernel, null);
    }

    /// <inheritdoc />
    protected override void OnParametersChanged()
    {
        _preDelaySamples = Math.Clamp((int)(GetParameter(PreDelayIndex) * 0.001 * SampleRate) - BlockSize, 0, _preDelayLeft.Length - 1);
        _width = GetParameter(WidthIndex) / 100.0;
        _wetAmount = GetParameter(MixIndex) / 100.0;
        long key = CurrentKey();
        if (key != Volatile.Read(ref _requestedKey))
        {
            Interlocked.Exchange(ref _requestedKey, key);
            if (Interlocked.Exchange(ref _isBuildQueued, 1) == 0)
            {
                ThreadPool.UnsafeQueueUserWorkItem(this, preferLocal: false);
            }
        }
    }

    /// <inheritdoc />
    protected override void OnReset()
    {
        Array.Clear(_inputHistory);
        Array.Clear(_spectraReal);
        Array.Clear(_spectraImaginary);
        Array.Clear(_outputLeft);
        Array.Clear(_outputRight);
        Array.Clear(_preDelayLeft);
        Array.Clear(_preDelayRight);
        _fifoPosition = 0;
        _spectrumSlot = 0;
        _preDelayWrite = 0;
    }

    /// <summary>Wartet, bis eine neue Raumantwort fertig ist (für Tests und den Export).</summary>
    public bool WaitForKernel(TimeSpan timeout)
    {
        DateTime limit = DateTime.UtcNow + timeout;
        while (Volatile.Read(ref _isBuildQueued) != 0)
        {
            if (DateTime.UtcNow > limit)
            {
                return false;
            }

            Thread.Sleep(2);
        }

        return true;
    }

    /// <inheritdoc />
    void IThreadPoolWorkItem.Execute()
    {
        while (true)
        {
            long key = Volatile.Read(ref _requestedKey);
            Kernel kernel = Kernel.Build(key, SampleRate, new ComplexFft(FftSize), _maximumPartitions);
            Volatile.Write(ref _pendingKernel, kernel);
            Interlocked.Exchange(ref _isBuildQueued, 0);

            // Inzwischen neue Werte? Dann weiterrechnen – außer der Audio-Thread hat schon selbst neu angestoßen.
            if (Volatile.Read(ref _requestedKey) == key || Interlocked.Exchange(ref _isBuildQueued, 1) != 0)
            {
                return;
            }
        }
    }

    /// <inheritdoc />
    protected override void ProcessCore(Span<float> leftChannel, Span<float> rightChannel, in EffectTiming timing)
    {
        Kernel? kernel = _kernel;
        if (kernel is null)
        {
            return;
        }

        for (int frame = 0; frame < leftChannel.Length; frame++)
        {
            double dryLeft = leftChannel[frame];
            double dryRight = rightChannel[frame];
            _inputHistory[BlockSize + _fifoPosition] = (float)((dryLeft + dryRight) * 0.5);
            double wetLeft = _outputLeft[_fifoPosition];
            double wetRight = _outputRight[_fifoPosition];
            if (++_fifoPosition == BlockSize)
            {
                _fifoPosition = 0;
                ProcessBlock(ref kernel);
            }

            // Vorverzögerung (über die Blocklatenz hinaus) und Breite (Mitte/Seite).
            _preDelayLeft[_preDelayWrite] = (float)wetLeft;
            _preDelayRight[_preDelayWrite] = (float)wetRight;
            int readIndex = _preDelayWrite - _preDelaySamples;
            if (readIndex < 0)
            {
                readIndex += _preDelayLeft.Length;
            }

            if (++_preDelayWrite >= _preDelayLeft.Length)
            {
                _preDelayWrite = 0;
            }

            double delayedLeft = _preDelayLeft[readIndex];
            double delayedRight = _preDelayRight[readIndex];
            double mid = (delayedLeft + delayedRight) * 0.5;
            double side = (delayedLeft - delayedRight) * 0.5 * _width;
            leftChannel[frame] = (float)((dryLeft * (1.0 - _wetAmount)) + ((mid + side) * _wetAmount));
            rightChannel[frame] = (float)((dryRight * (1.0 - _wetAmount)) + ((mid - side) * _wetAmount));
        }
    }

    // Ein voller Block: Eingang transformieren, in die Spektren-Verzögerungskette schreiben, mit allen Partitionen
    // multiplizieren und zurücktransformieren. Links und rechts teilen sich eine komplexe Transformation
    // (Antwort L im Real-, R im Imaginärteil).
    private void ProcessBlock(ref Kernel kernel)
    {
        float[] real = _workReal;
        float[] imaginary = _workImaginary;
        Array.Copy(_inputHistory, real, FftSize);
        Array.Clear(imaginary);
        _fft.Transform(real, imaginary, inverse: false);
        int slotOffset = _spectrumSlot * FftSize;
        Array.Copy(real, 0, _spectraReal, slotOffset, FftSize);
        Array.Copy(imaginary, 0, _spectraImaginary, slotOffset, FftSize);
        Array.Copy(_inputHistory, BlockSize, _inputHistory, 0, BlockSize);

        Kernel? pending = Volatile.Read(ref _pendingKernel);
        if (pending is not null && Interlocked.CompareExchange(ref _pendingKernel, null, pending) == pending && pending.SampleRate == SampleRate)
        {
            Accumulate(kernel, _fadeReal, _fadeImaginary);
            _fft.Transform(_fadeReal, _fadeImaginary, inverse: true);
            kernel = pending;
            Volatile.Write(ref _kernel, pending);
            Accumulate(kernel, real, imaginary);
            _fft.Transform(real, imaginary, inverse: true);
            for (int index = 0; index < BlockSize; index++)
            {
                double fade = (index + 0.5) / BlockSize;
                _outputLeft[index] = (float)((_fadeReal[BlockSize + index] * (1.0 - fade)) + (real[BlockSize + index] * fade));
                _outputRight[index] = (float)((_fadeImaginary[BlockSize + index] * (1.0 - fade)) + (imaginary[BlockSize + index] * fade));
            }
        }
        else
        {
            Accumulate(kernel, real, imaginary);
            _fft.Transform(real, imaginary, inverse: true);
            Array.Copy(real, BlockSize, _outputLeft, 0, BlockSize);
            Array.Copy(imaginary, BlockSize, _outputRight, 0, BlockSize);
        }

        _spectrumSlot = (_spectrumSlot + 1) % _maximumPartitions;
    }

    private void Accumulate(Kernel kernel, float[] real, float[] imaginary)
    {
        Array.Clear(real);
        Array.Clear(imaginary);
        int slot = _spectrumSlot;
        for (int partition = 0; partition < kernel.PartitionCount; partition++)
        {
            ReadOnlySpan<float> inputReal = _spectraReal.AsSpan(slot * FftSize, FftSize);
            ReadOnlySpan<float> inputImaginary = _spectraImaginary.AsSpan(slot * FftSize, FftSize);
            ReadOnlySpan<float> kernelReal = kernel.Real.AsSpan(partition * FftSize, FftSize);
            ReadOnlySpan<float> kernelImaginary = kernel.Imaginary.AsSpan(partition * FftSize, FftSize);
            int bin = 0;
            if (Vector.IsHardwareAccelerated)
            {
                Span<float> realSpan = real;
                Span<float> imaginarySpan = imaginary;
                int width = Vector<float>.Count;
                for (; bin <= FftSize - width; bin += width)
                {
                    Vector<float> a = new(inputReal[bin..]);
                    Vector<float> b = new(inputImaginary[bin..]);
                    Vector<float> c = new(kernelReal[bin..]);
                    Vector<float> d = new(kernelImaginary[bin..]);
                    (new Vector<float>(realSpan[bin..]) + (a * c) - (b * d)).CopyTo(realSpan[bin..]);
                    (new Vector<float>(imaginarySpan[bin..]) + (a * d) + (b * c)).CopyTo(imaginarySpan[bin..]);
                }
            }

            for (; bin < FftSize; bin++)
            {
                float a = inputReal[bin];
                float b = inputImaginary[bin];
                float c = kernelReal[bin];
                float d = kernelImaginary[bin];
                real[bin] += (a * c) - (b * d);
                imaginary[bin] += (a * d) + (b * c);
            }

            slot = slot == 0 ? _maximumPartitions - 1 : slot - 1;
        }
    }

    // Typ, Nachhallzeit (ms) und Dämpfung (Promille) in einer Zahl: atomar zwischen Audio- und Rechen-Thread.
    private long CurrentKey()
        => (long)(uint)ChoiceParameter(TypeIndex)
            | ((long)Math.Round(GetParameter(DecayIndex) * 1_000.0) << 8)
            | ((long)Math.Round(GetParameter(DampingIndex) * 10.0) << 32);

    // Spektren aller Partitionen einer Raumantwort (L + i·R).
    private sealed class Kernel
    {
        private Kernel(float[] real, float[] imaginary, int partitionCount, int impulseLength, double sampleRate)
        {
            SampleRate = sampleRate;
            Real = real;
            Imaginary = imaginary;
            PartitionCount = partitionCount;
            ImpulseLength = impulseLength;
        }

        public float[] Real { get; }

        public float[] Imaginary { get; }

        public int PartitionCount { get; }

        public int ImpulseLength { get; }

        public double SampleRate { get; }

        public static Kernel Build(long key, double sampleRate, ComplexFft fft, int maximumPartitions)
        {
            int type = (int)(key & 0xFF);
            double decaySeconds = ((key >> 8) & 0xFFFFFF) / 1_000.0;
            double damping = ((key >> 32) & 0xFFFF) / 1_000.0;
            (float[] left, float[] right) = ImpulseResponseGenerator.Generate(type, decaySeconds, damping, sampleRate);
            int partitionCount = Math.Min(maximumPartitions, (left.Length + BlockSize - 1) / BlockSize);
            float[] real = new float[partitionCount * FftSize];
            float[] imaginary = new float[partitionCount * FftSize];
            float[] blockReal = new float[FftSize];
            float[] blockImaginary = new float[FftSize];
            float scale = 1f / FftSize;
            for (int partition = 0; partition < partitionCount; partition++)
            {
                Array.Clear(blockReal);
                Array.Clear(blockImaginary);
                int start = partition * BlockSize;
                int count = Math.Min(BlockSize, left.Length - start);
                for (int index = 0; index < count; index++)
                {
                    blockReal[index] = left[start + index] * scale;
                    blockImaginary[index] = right[start + index] * scale;
                }

                fft.Transform(blockReal, blockImaginary, inverse: false);
                Array.Copy(blockReal, 0, real, partition * FftSize, FftSize);
                Array.Copy(blockImaginary, 0, imaginary, partition * FftSize, FftSize);
            }

            return new Kernel(real, imaginary, partitionCount, left.Length, sampleRate);
        }
    }
}

/// <summary>Synthetische Raumantworten für den Faltungshall (deterministisch: gleiche Werte, gleiche Antwort).</summary>
public static class ImpulseResponseGenerator
{
    /// <summary>Erzeugt eine Stereo-Antwort.</summary>
    /// <param name="type">0 Zimmer, 1 Saal, 2 Platte, 3 Kammer.</param>
    /// <param name="decaySeconds">Nachhallzeit (Abfall um 60 dB).</param>
    /// <param name="damping">Dämpfung der Höhen 0…1 (Höhen klingen schneller ab).</param>
    /// <param name="sampleRate">Abtastrate.</param>
    public static (float[] Left, float[] Right) Generate(int type, double decaySeconds, double damping, double sampleRate)
    {
        int length = Math.Max(BlockLengthMinimum, (int)(decaySeconds * 1.05 * sampleRate));
        float[] left = new float[length];
        float[] right = new float[length];
        (double density, double earlyEnd, double buildUp, double brightness) = type switch
        {
            0 => (0.35, 0.025, 0.004, 0.9),
            2 => (1.0, 0.0, 0.001, 1.0),
            3 => (0.6, 0.04, 0.012, 0.75),
            _ => (0.8, 0.08, 0.03, 0.8),
        };

        WriteTail(left, new Random(1_000 + type), decaySeconds, damping, density, buildUp, brightness, sampleRate);
        WriteTail(right, new Random(2_000 + type), decaySeconds, damping, density, buildUp, brightness, sampleRate);
        if (earlyEnd > 0.0)
        {
            WriteEarlyReflections(left, new Random(3_000 + type), earlyEnd, sampleRate);
            WriteEarlyReflections(right, new Random(4_000 + type), earlyEnd, sampleRate);
        }

        Normalize(left, right);
        return (left, right);
    }

    private const int BlockLengthMinimum = 2_048;

    // Rauschen mit exponentiellem Abfall; ein mitlaufender Tiefpass, dessen Grenzfrequenz mit der Zeit sinkt,
    // lässt die Höhen schneller abklingen (Luft und Wände schlucken Höhen).
    private static void WriteTail(float[] target, Random random, double decaySeconds, double damping, double density, double buildUpSeconds, double brightness, double sampleRate)
    {
        double decayPerSample = Math.Log(1000.0) / (decaySeconds * sampleRate);
        double lowPassState = 0.0;
        double highPassState = 0.0;
        double highPassCoefficient = 1.0 - Math.Exp(-2.0 * Math.PI * 80.0 / sampleRate);
        for (int index = 0; index < target.Length; index++)
        {
            double time = index / sampleRate;
            double envelope = Math.Exp(-decayPerSample * index) * (1.0 - Math.Exp(-time / Math.Max(1e-4, buildUpSeconds)));
            double noise = random.NextDouble() < density ? (random.NextDouble() * 2.0) - 1.0 : 0.0;
            double progress = time / decaySeconds;
            double cutoff = 18_000.0 * brightness * Math.Pow(1.0 - (0.92 * damping), 1.0 + (progress * 6.0));
            double coefficient = 1.0 - Math.Exp(-2.0 * Math.PI * Math.Clamp(cutoff, 200.0, sampleRate * 0.45) / sampleRate);
            lowPassState += coefficient * (noise - lowPassState);
            highPassState += highPassCoefficient * (lowPassState - highPassState);
            target[index] = (float)((lowPassState - highPassState) * envelope);
        }
    }

    private static void WriteEarlyReflections(float[] target, Random random, double endSeconds, double sampleRate)
    {
        int count = 14;
        for (int reflection = 0; reflection < count; reflection++)
        {
            double time = 0.002 + (Math.Pow(random.NextDouble(), 0.7) * endSeconds);
            int position = (int)(time * sampleRate);
            if (position < target.Length)
            {
                double gain = (0.9 - (0.5 * time / endSeconds)) * (random.NextDouble() < 0.5 ? -1.0 : 1.0);
                target[position] += (float)(gain * 0.6);
            }
        }
    }

    // Gleiche Energie für alle Räume, damit „Mischung“ überall ähnlich laut wirkt.
    private static void Normalize(float[] left, float[] right)
    {
        double energy = 0.0;
        for (int index = 0; index < left.Length; index++)
        {
            energy += (left[index] * left[index]) + (right[index] * right[index]);
        }

        double scale = energy > 0.0 ? Math.Sqrt(2.0 / energy) * 0.7 : 0.0;
        for (int index = 0; index < left.Length; index++)
        {
            left[index] = (float)(left[index] * scale);
            right[index] = (float)(right[index] * scale);
        }
    }
}

/// <summary>Komplexe Radix-2-FFT mit vorberechneten Drehfaktoren (ohne Allokation pro Aufruf).</summary>
public sealed class ComplexFft
{
    private readonly float[] _cosines;
    private readonly float[] _sines;
    private readonly int[] _bitReversed;

    /// <summary>Legt die Tabellen für eine Größe (Zweierpotenz) an.</summary>
    public ComplexFft(int size)
    {
        if (size < 2 || (size & (size - 1)) != 0)
        {
            throw new ArgumentOutOfRangeException(nameof(size), "FFT size must be a power of two.");
        }

        Size = size;
        _cosines = new float[size / 2];
        _sines = new float[size / 2];
        for (int index = 0; index < size / 2; index++)
        {
            double angle = -2.0 * Math.PI * index / size;
            _cosines[index] = (float)Math.Cos(angle);
            _sines[index] = (float)Math.Sin(angle);
        }

        _bitReversed = new int[size];
        int bits = (int)Math.Log2(size);
        for (int index = 0; index < size; index++)
        {
            int reversed = 0;
            for (int bit = 0; bit < bits; bit++)
            {
                reversed |= ((index >> bit) & 1) << (bits - 1 - bit);
            }

            _bitReversed[index] = reversed;
        }
    }

    /// <summary>Größe der Transformation.</summary>
    public int Size { get; }

    /// <summary>Transformiert in place; die Rücktransformation ist nicht skaliert.</summary>
    public void Transform(Span<float> real, Span<float> imaginary, bool inverse)
    {
        int size = Size;
        for (int index = 0; index < size; index++)
        {
            int reversed = _bitReversed[index];
            if (index < reversed)
            {
                (real[index], real[reversed]) = (real[reversed], real[index]);
                (imaginary[index], imaginary[reversed]) = (imaginary[reversed], imaginary[index]);
            }
        }

        float direction = inverse ? -1f : 1f;
        for (int length = 2; length <= size; length <<= 1)
        {
            int half = length / 2;
            int tableStep = size / length;
            for (int start = 0; start < size; start += length)
            {
                for (int offset = 0; offset < half; offset++)
                {
                    float twiddleReal = _cosines[offset * tableStep];
                    float twiddleImaginary = _sines[offset * tableStep] * direction;
                    int even = start + offset;
                    int odd = even + half;
                    float oddReal = (real[odd] * twiddleReal) - (imaginary[odd] * twiddleImaginary);
                    float oddImaginary = (real[odd] * twiddleImaginary) + (imaginary[odd] * twiddleReal);
                    real[odd] = real[even] - oddReal;
                    imaginary[odd] = imaginary[even] - oddImaginary;
                    real[even] += oddReal;
                    imaginary[even] += oddImaginary;
                }
            }
        }
    }
}

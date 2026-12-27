using AF.Mixer.Dsp.Vocoder;

namespace AF.Mixer.Dsp.Instruments.Rack;

/// <summary>Spannungsnormen von AF.Rack.</summary>
public static class RackVolts
{
    /// <summary>Frequenz bei 0 V (C4).</summary>
    public const double ReferenceFrequencyHz = 261.625_565_300_598_6;

    /// <summary>Spannung eines offenen Gates und eines Triggers.</summary>
    public const double GateHigh = 10.0;

    /// <summary>Ab dieser Spannung gilt ein Gate-Eingang als offen.</summary>
    public const double GateOnThreshold = 1.0;

    /// <summary>Unter dieser Spannung gilt ein offener Gate-Eingang wieder als geschlossen.</summary>
    public const double GateOffThreshold = 0.1;

    /// <summary>Spitzenpegel der Audioausgänge der Quellen.</summary>
    public const double AudioPeak = 5.0;

    /// <summary>Spannung, die am Ausgangsmodul 0 dBFS ergibt.</summary>
    public const double FullScale = 10.0;

    /// <summary>Beginn der weichen Sättigung der Module.</summary>
    public const double SaturationKnee = 10.0;

    /// <summary>Grenze der weichen Sättigung der Module.</summary>
    public const double SaturationCeiling = 12.0;

    /// <summary>Dauer eines Triggers in Sekunden.</summary>
    public const double TriggerSeconds = 0.001;

    /// <summary>1 V/Okt → Frequenz (genau auf etwa 10⁻⁶ Cent).</summary>
    public static double ToFrequency(double volts) => ReferenceFrequencyHz * AudioMath.FastExp2(volts);

    /// <summary>MIDI-Notennummer → 1 V/Okt (60 = 0 V).</summary>
    public static double FromNoteNumber(double noteNumber) => (noteNumber - 60.0) / 12.0;

    /// <summary>Weiche Sättigung der Modulausgänge (bis 10 V unverändert, höchstens 12 V).</summary>
    public static double Saturate(double volts) => AudioMath.SoftKnee(volts, SaturationKnee, SaturationCeiling);
}

/// <summary>Schmitt-Trigger für Gate- und Trigger-Eingänge (an ab 1 V, aus unter 0,1 V).</summary>
public struct RackGateDetector
{
    /// <summary>True, solange das Gate offen ist.</summary>
    public bool IsHigh { get; private set; }

    /// <summary>Verarbeitet eine Spannung; true bei steigender Flanke.</summary>
    public bool Rising(double volts)
    {
        if (IsHigh)
        {
            if (volts < RackVolts.GateOffThreshold)
            {
                IsHigh = false;
            }

            return false;
        }

        if (volts >= RackVolts.GateOnThreshold)
        {
            IsHigh = true;
            return true;
        }

        return false;
    }

    /// <summary>Setzt den Zustand zurück.</summary>
    public void Reset() => IsHigh = false;
}

/// <summary>
/// Gemeinsamer Zustand aller Module eines Racks: Abtastrate (intern zweifach), Tempo und Transport. Gehört dem
/// Instrument und wird im Audio-Thread je Block fortgeschrieben.
/// </summary>
public sealed class RackContext
{
    /// <summary>Interne Abtastrate (zweifache Überabtastung).</summary>
    public double SampleRate { get; internal set; } = 96_000.0;

    /// <summary>Überabtastung gegenüber der Ausgabe.</summary>
    public int OversamplingFactor { get; internal set; } = 2;

    /// <summary>Tempo in Schlägen pro Minute.</summary>
    public double Tempo { get; internal set; } = 120.0;

    /// <summary>Schläge je internem Sample.</summary>
    public double BeatsPerSample => Tempo / 60.0 / SampleRate;

    /// <summary>Schlag am Anfang des aktuellen Blocks (Lied bei laufender Wiedergabe, sonst eine freie Uhr).</summary>
    public double BlockStartBeat { get; internal set; }

    /// <summary>Wiedergabe läuft.</summary>
    public bool IsPlaying { get; internal set; }

    /// <summary>In diesem Block hat die Wiedergabe begonnen oder die Stelle ist gesprungen (Clocks, LFOs zurücksetzen).</summary>
    public bool IsRestart { get; internal set; }

    /// <summary>Stimme der Spur für das Modul „Stimme“; null = der mitgelieferte Satz.</summary>
    public VoiceInput? Voice { get; internal set; }

    /// <summary>Zahl der Anschläge (läuft über): eine Aufnahme beginnt mit jeder neuen Taste.</summary>
    public int NoteOnCount { get; internal set; }

    /// <summary>Laufendes Signal der Stimme im aktuellen Render-Abschnitt (einfache Abtastrate).</summary>
    internal float[] VoiceSignal { get; set; } = [];

    /// <summary>Erster Frame des aktuellen Blocks in <see cref="VoiceSignal"/>.</summary>
    internal int VoiceFrameOffset { get; set; }

    /// <summary>Sample der Stimme an einem Frame des aktuellen Blocks.</summary>
    internal float VoiceSampleAt(int frame) => (uint)(VoiceFrameOffset + frame) < (uint)VoiceSignal.Length ? VoiceSignal[VoiceFrameOffset + frame] : 0f;

    /// <summary>Schlag am internen Sample des aktuellen Blocks.</summary>
    public double BeatAt(int sampleIndex) => BlockStartBeat + (sampleIndex * BeatsPerSample);
}

/// <summary>Eingänge eines Moduls im aktuellen Plan: je Eingang ein Puffer (Kabel, Normalverbindung oder feste Spannung).</summary>
/// <param name="Buffers">Puffer je Eingang (nur lesen).</param>
/// <param name="PatchedMask">Bit je Eingang: ein Kabel steckt.</param>
public readonly record struct RackInputs(double[][] Buffers, ulong PatchedMask)
{
    /// <summary>True, wenn im Eingang ein Kabel steckt.</summary>
    public bool IsPatched(int inputIndex) => (PatchedMask & (1UL << inputIndex)) != 0;
}

/// <summary>
/// Klangerzeugung eines Moduls. Ausgänge sind Blockpuffer in Volt; Eingänge kommen je Plan von außen (<see cref="RackInputs"/>).
/// Reglerwerte setzt die Oberfläche ohne Sperren (<see cref="SetParameterTarget"/>); stetige Regler werden in 5 ms
/// geglättet. <see cref="Process"/> rechnet einen Abschnitt [firstSample, endSample) – im Block oder in Rückkopplungen Sample für Sample.
/// </summary>
public abstract class RackModuleProcessor
{
    /// <summary>Samples je Block der Engine.</summary>
    public const int BlockSize = 32;

    private const double SmoothingMilliseconds = 5.0;

    private readonly double[] _targets;
    private readonly double[] _values;
    private readonly bool[] _isSmoothed;
    private double _smoothingCoefficient = 1.0;

    /// <summary>Legt Ausgänge und Regler nach der Beschreibung an.</summary>
    protected RackModuleProcessor(RackModuleDescriptor descriptor)
    {
        ArgumentNullException.ThrowIfNull(descriptor);
        Descriptor = descriptor;
        Outputs = new double[descriptor.Outputs.Count][];
        for (int outputIndex = 0; outputIndex < Outputs.Length; outputIndex++)
        {
            Outputs[outputIndex] = new double[BlockSize];
        }

        int parameterCount = descriptor.Parameters.Count;
        _targets = new double[parameterCount];
        _values = new double[parameterCount];
        _isSmoothed = new bool[parameterCount];
        for (int parameterIndex = 0; parameterIndex < parameterCount; parameterIndex++)
        {
            RackParameterDescriptor parameter = descriptor.Parameters[parameterIndex];
            _targets[parameterIndex] = parameter.Default;
            _values[parameterIndex] = parameter.Default;
            _isSmoothed[parameterIndex] = parameter.IsSmoothed;
        }

        OutputPeaks = new float[Outputs.Length];
    }

    /// <summary>Beschreibung des Modultyps.</summary>
    public RackModuleDescriptor Descriptor { get; }

    /// <summary>Kennung des Moduls im Patch.</summary>
    public int ModuleId { get; internal set; }

    /// <summary>Ausgangspuffer je Ausgang (Volt).</summary>
    public double[][] Outputs { get; }

    /// <summary>Betrag der Spitze je Ausgang im letzten Block (für die LEDs, von der Oberfläche gelesen).</summary>
    public float[] OutputPeaks { get; }

    /// <summary>Rechenzeit der letzten Blöcke in Stopwatch-Ticks (gleitend, für die CPU-Anzeige je Modul).</summary>
    public double AverageTicksPerBlock { get; internal set; }

    /// <summary>Gemeinsamer Zustand des Racks.</summary>
    protected RackContext Context { get; private set; } = new();

    /// <summary>Setzt einen Reglerwert (beliebiger Thread, ohne Sperre).</summary>
    public void SetParameterTarget(int parameterIndex, double value)
    {
        if ((uint)parameterIndex < (uint)_targets.Length)
        {
            Volatile.Write(ref _targets[parameterIndex], Descriptor.Parameters[parameterIndex].Clamp(value));
        }
    }

    /// <summary>Übernimmt alle Werte eines gespeicherten Moduls sofort (ohne Glättung, außerhalb des Audio-Threads).</summary>
    public void LoadState(RackModuleState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        for (int parameterIndex = 0; parameterIndex < _targets.Length; parameterIndex++)
        {
            RackParameterDescriptor parameter = Descriptor.Parameters[parameterIndex];
            double value = parameter.Clamp(state.GetParameter(parameter.Name, parameter.Default));
            _targets[parameterIndex] = value;
            _values[parameterIndex] = value;
        }

        OnParametersLoaded();
    }

    /// <summary>Bereitet auf den gemeinsamen Zustand vor (außerhalb des Audio-Threads).</summary>
    public void Prepare(RackContext context)
    {
        Context = context ?? throw new ArgumentNullException(nameof(context));
        _smoothingCoefficient = 1.0 - Math.Exp(-BlockSize / (SmoothingMilliseconds * 0.001 * context.SampleRate));
        OnPrepare();
        Reset();
    }

    /// <summary>Löscht innere Zustände (Echtzeit-Thread, ohne Speicher anzulegen).</summary>
    public abstract void Reset();

    /// <summary>Rechnet die Samples [firstSample, endSample) aller Ausgänge.</summary>
    public abstract void Process(in RackInputs inputs, int firstSample, int endSample);

    /// <summary>Wird am Anfang jedes Blocks aufgerufen: glättet die Regler.</summary>
    internal void BeginBlock()
    {
        for (int parameterIndex = 0; parameterIndex < _values.Length; parameterIndex++)
        {
            double target = Volatile.Read(ref _targets[parameterIndex]);
            _values[parameterIndex] = _isSmoothed[parameterIndex]
                ? _values[parameterIndex] + ((target - _values[parameterIndex]) * _smoothingCoefficient)
                : target;
        }

        OnBlockStart();
    }

    /// <summary>
    /// Prüft die Ausgänge nach einem Block: nicht endliche Werte werden null und setzen das Modul zurück (z. B. nach einer
    /// aufgeschaukelten Rückkopplung); die Spitzen für die LEDs werden gemerkt.
    /// </summary>
    internal void FinishBlock(int count)
    {
        bool hasInvalid = false;
        for (int outputIndex = 0; outputIndex < Outputs.Length; outputIndex++)
        {
            double[] buffer = Outputs[outputIndex];
            double peak = 0.0;
            for (int sampleIndex = 0; sampleIndex < count; sampleIndex++)
            {
                double sample = buffer[sampleIndex];
                if (!double.IsFinite(sample))
                {
                    buffer[sampleIndex] = 0.0;
                    hasInvalid = true;
                    continue;
                }

                double magnitude = Math.Abs(sample);
                if (magnitude > peak)
                {
                    peak = magnitude;
                }
            }

            OutputPeaks[outputIndex] = (float)peak;
        }

        if (hasInvalid)
        {
            Reset();
        }
    }

    /// <summary>Geglätteter Wert eines Reglers.</summary>
    protected double Parameter(int parameterIndex) => _values[parameterIndex];

    /// <summary>Zielwert eines Reglers (ungeglättet).</summary>
    protected double ParameterTarget(int parameterIndex) => Volatile.Read(ref _targets[parameterIndex]);

    /// <summary>Index eines Reglers (wirft, wenn die Beschreibung ihn nicht kennt).</summary>
    protected int ParameterIndex(string name) => checkedIndex(Descriptor.FindParameter(name), name);

    /// <summary>Index eines Eingangs (wirft, wenn unbekannt).</summary>
    protected int InputIndex(string name) => checkedIndex(Descriptor.FindInput(name), name);

    /// <summary>Index eines Ausgangs (wirft, wenn unbekannt).</summary>
    protected int OutputIndex(string name) => checkedIndex(Descriptor.FindOutput(name), name);

    /// <summary>Nach <see cref="Prepare"/> (Koeffizienten zur Abtastrate).</summary>
    protected virtual void OnPrepare()
    {
    }

    /// <summary>Am Blockanfang nach der Glättung (z. B. Koeffizienten aus Reglern).</summary>
    protected virtual void OnBlockStart()
    {
    }

    /// <summary>Nach dem Laden gespeicherter Werte.</summary>
    protected virtual void OnParametersLoaded()
    {
    }

    // Unbekannte Namen sind ein Programmierfehler der Modulbeschreibung.
    private static int checkedIndex(int index, string name)
        => index >= 0 ? index : throw new InvalidOperationException("Unknown rack port or parameter: " + name);
}

/// <summary>Modul mit Reihen (Matrix-Sequenzer): meldet die Reihe, die gerade spielt.</summary>
public interface IRackRowSource
{
    /// <summary>Spielende Reihe (0 = A).</summary>
    int CurrentRow { get; }
}

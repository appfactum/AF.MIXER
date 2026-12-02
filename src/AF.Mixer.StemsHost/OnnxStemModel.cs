using AF.Mixer.Engine.Stems;
using Microsoft.ML.OnnxRuntime;

namespace AF.Mixer.StemsHost;

/// <summary>
/// HTDemucs als ONNX: Eingang „mix“ (1, 2, 343980), Ausgang „stems“ (1, 4, 2, 343980) in der Reihenfolge drums, bass,
/// other, vocals. Ein Bündel aus vier Spezialmodellen (HTDemucs FT) liefert je Modell nur seinen Stem.
/// </summary>
internal sealed class OnnxStemModel : IStemModel, IDisposable
{
    private static readonly long[] InputShape = [1, 2, StemModelInfo.SegmentLength];

    private readonly InferenceSession[] _sessions;
    private readonly string[] _inputNames;
    private readonly string[][] _outputNames;
    private readonly float[] _inputBuffer = new float[2 * StemModelInfo.SegmentLength];
    private readonly RunOptions _runOptions = new();

    public OnnxStemModel(IReadOnlyList<string> modelFiles, string device)
    {
        (SessionOptions options, string name) = CreateOptions(device);
        DeviceName = name;
        using (options)
        {
            _sessions = [.. modelFiles.Select(file => new InferenceSession(file, options))];
        }

        _inputNames = [.. _sessions.Select(session => session.InputNames[0])];
        _outputNames = [.. _sessions.Select(session => new[] { session.OutputNames[0] })];
    }

    /// <summary>„DirectML“ oder „CPU“.</summary>
    public string DeviceName { get; }

    public void Separate(ReadOnlySpan<float> input, Span<float> output)
    {
        int length = StemModelInfo.SegmentLength;
        input.CopyTo(_inputBuffer);
        bool isBag = _sessions.Length > 1;
        // OrtValue über dem verwalteten Puffer (ohne Kopie); das Ergebnis liegt im Speicher der Laufzeit.
        using OrtValue inputValue = OrtValue.CreateTensorValueFromMemory(_inputBuffer, InputShape);
        for (int sessionIndex = 0; sessionIndex < _sessions.Length; sessionIndex++)
        {
            Dictionary<string, OrtValue> inputs = new() { [_inputNames[sessionIndex]] = inputValue };
            using IDisposableReadOnlyCollection<OrtValue> results = _sessions[sessionIndex].Run(_runOptions, inputs, _outputNames[sessionIndex]);
            ReadOnlySpan<float> stems = results[0].GetTensorDataAsSpan<float>();
            if (stems.Length < 8 * length)
            {
                throw new InvalidDataException($"The model returned {stems.Length} values instead of {8 * length}.");
            }

            for (int stem = 0; stem < 4; stem++)
            {
                if (isBag && stem != sessionIndex)
                {
                    continue;
                }

                stems.Slice(stem * 2 * length, 2 * length).CopyTo(output.Slice(stem * 2 * length, 2 * length));
            }
        }
    }

    public void Dispose()
    {
        foreach (InferenceSession session in _sessions)
        {
            session.Dispose();
        }

        _runOptions.Dispose();
    }

    // Grafikkarte über DirectML (verlangt sequentielle Ausführung ohne Speichermuster), sonst Prozessor.
    private static (SessionOptions Options, string Name) CreateOptions(string device)
    {
        if (device != "cpu" && OperatingSystem.IsWindows())
        {
            SessionOptions gpu = new()
            {
                GraphOptimizationLevel = GraphOptimizationLevel.ORT_ENABLE_ALL,
                EnableMemoryPattern = false,
                ExecutionMode = ExecutionMode.ORT_SEQUENTIAL,
            };
            try
            {
                gpu.AppendExecutionProvider_DML(0);
                return (gpu, "DirectML");
            }
            catch (Exception exception) when (exception is OnnxRuntimeException or EntryPointNotFoundException or DllNotFoundException)
            {
                gpu.Dispose();
                if (device == "gpu")
                {
                    throw;
                }
            }
        }

        SessionOptions cpu = new()
        {
            GraphOptimizationLevel = GraphOptimizationLevel.ORT_ENABLE_ALL,
            IntraOpNumThreads = Math.Max(1, Environment.ProcessorCount - 1),
        };
        return (cpu, "CPU");
    }
}

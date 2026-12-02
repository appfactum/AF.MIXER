using AF.Mixer.Engine.Buffers;

namespace AF.Mixer.Engine.Graph;

/// <summary>
/// Knoten im Verarbeitungsgraphen (Instrument, Kanalzug, Bus, Master …).
/// Der Scheduler summiert die Ausgänge aller Vorgänger in <see cref="InputBuffer"/> und ruft danach
/// <see cref="Process"/> auf; der Knoten schreibt sein Ergebnis in <see cref="OutputBuffer"/>.
/// </summary>
public abstract class AudioNode : IDisposable
{
    private AudioBuffer? _inputBuffer;
    private AudioBuffer? _outputBuffer;
    private long _peakProcessingTicks;

    /// <summary>Erzeugt einen Knoten mit sprechendem Namen (für Diagnose und Leistungsanzeige).</summary>
    protected AudioNode(string name)
    {
        Name = name;
    }

    /// <summary>Name für Diagnose und Leistungsanzeige.</summary>
    public string Name { get; }

    /// <summary>Summe der Eingänge.</summary>
    public AudioBuffer InputBuffer => _inputBuffer ?? throw new InvalidOperationException($"Node '{Name}' is not prepared.");

    /// <summary>Ergebnis dieses Knotens.</summary>
    public AudioBuffer OutputBuffer => _outputBuffer ?? throw new InvalidOperationException($"Node '{Name}' is not prepared.");

    /// <summary>Gemessene Rechenzeit des letzten Blocks in Ticks (für die Leistungsanzeige).</summary>
    public long LastProcessingTicks { get; internal set; }

    /// <summary>Liefert die längste Rechenzeit eines Blocks seit dem letzten Abruf (Stopwatch-Ticks) und setzt sie zurück.</summary>
    public long TakePeakProcessingTicks() => Interlocked.Exchange(ref _peakProcessingTicks, 0);

    /// <summary>Merkt die Rechenzeit eines Blocks für <see cref="TakePeakProcessingTicks"/> (Audio-Thread).</summary>
    internal void NoteProcessingTicks(long elapsedTicks)
    {
        LastProcessingTicks = elapsedTicks;
        if (elapsedTicks > Volatile.Read(ref _peakProcessingTicks))
        {
            Volatile.Write(ref _peakProcessingTicks, elapsedTicks);
        }
    }

    /// <summary>Legt Puffer an und bereitet die Verarbeitung vor. Nicht im Echtzeit-Thread aufrufen.</summary>
    public virtual void Prepare(double sampleRate, int maximumBlockSize)
    {
        _inputBuffer?.Dispose();
        _outputBuffer?.Dispose();
        _inputBuffer = new AudioBuffer(2, maximumBlockSize);
        _outputBuffer = new AudioBuffer(2, maximumBlockSize);
    }

    /// <summary>Verarbeitet einen Block. Läuft im Echtzeit-Thread oder in einem Worker; keine Allokationen.</summary>
    public abstract void Process(in ProcessContext context);

    /// <inheritdoc />
    public void Dispose()
    {
        Dispose(disposing: true);
        GC.SuppressFinalize(this);
    }

    /// <summary>Gibt Puffer frei.</summary>
    protected virtual void Dispose(bool disposing)
    {
        if (disposing)
        {
            _inputBuffer?.Dispose();
            _outputBuffer?.Dispose();
            _inputBuffer = null;
            _outputBuffer = null;
        }
    }
}

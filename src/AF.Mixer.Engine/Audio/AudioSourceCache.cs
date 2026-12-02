using AF.Mixer.Dsp;
using AF.Mixer.Dsp.Instruments;

namespace AF.Mixer.Engine.Audio;

/// <summary>
/// Lädt Audiodateien einmal und hält sie samt umgerechneten Fassungen (Abtastrate, Tempo, Tonhöhe) bereit.
/// Thread-sicher; Laden und Rechnen geschieht im aufrufenden (Hintergrund-)Thread.
/// </summary>
public sealed class AudioSourceCache
{
    private readonly Lock _lock = new();
    private readonly Dictionary<string, AudioSource> _files = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<(string Path, int SampleRate, long LengthFactorKey, int Semitones), AudioSource> _processed = [];
    private readonly Dictionary<(string Path, string Key), AudioSource> _rendered = [];
    private readonly Queue<(string Path, string Key)> _renderedOrder = new();
    private const int MaximumRenderedEntries = 64;

    /// <summary>Gemeinsamer Zwischenspeicher der Anwendung.</summary>
    public static AudioSourceCache Shared { get; } = new();

    /// <summary>
    /// Lesen anderer Formate (MP3, FLAC, AIFF …) – von der Audio-Schicht gesetzt (NAudio). Ohne Leser nur WAV.
    /// </summary>
    public static Func<string, AudioSource>? ExternalDecoder { get; set; }

    /// <summary>
    /// Liest eine Datei, ohne sie zu behalten (für Vorschaubilder: viele Dateien, jede nur einmal kurz gebraucht).
    /// </summary>
    /// <exception cref="InvalidDataException">Datei nicht lesbar.</exception>
    public static AudioSource Decode(string filePath)
    {
        ArgumentException.ThrowIfNullOrEmpty(filePath);
        return string.Equals(Path.GetExtension(filePath), ".wav", StringComparison.OrdinalIgnoreCase) || ExternalDecoder is null
            ? WaveFileReader.Read(filePath)
            : ExternalDecoder(filePath);
    }

    /// <summary>Lädt eine Datei (WAV selbst, andere Formate über <see cref="ExternalDecoder"/>).</summary>
    /// <exception cref="InvalidDataException">Datei nicht lesbar.</exception>
    public AudioSource Load(string filePath)
    {
        ArgumentException.ThrowIfNullOrEmpty(filePath);
        lock (_lock)
        {
            if (_files.TryGetValue(filePath, out AudioSource? cached))
            {
                return cached;
            }
        }

        AudioSource loaded = Decode(filePath);
        lock (_lock)
        {
            _files[filePath] = loaded;
        }

        return loaded;
    }

    /// <summary>
    /// Fassung für die Wiedergabe: in <paramref name="sampleRate"/>, Länge mal <paramref name="lengthFactor"/> (Tempo),
    /// transponiert um <paramref name="semitones"/>.
    /// </summary>
    public AudioSource GetProcessed(string filePath, int sampleRate, double lengthFactor, int semitones)
    {
        long lengthFactorKey = (long)Math.Round(lengthFactor * 100_000);
        var key = (filePath, sampleRate, lengthFactorKey, semitones);
        lock (_lock)
        {
            if (_processed.TryGetValue(key, out AudioSource? cached))
            {
                return cached;
            }
        }

        AudioSource source = Load(filePath);
        AudioSource processed = AudioProcessing.Resample(source, sampleRate);
        if (Math.Abs(lengthFactor - 1.0) > 1e-5 || semitones != 0)
        {
            processed = AudioProcessing.StretchAndTranspose(processed, lengthFactor, semitones);
        }

        lock (_lock)
        {
            _processed[key] = processed;
        }

        return processed;
    }

    /// <summary>
    /// Für einen Clip gerechnete Fassung (Warp mit Tempokarte und Markern, rückwärts …), unter einem Schlüssel aus allen
    /// Einstellungen zwischengespeichert; höchstens 64 solcher Fassungen bleiben im Speicher.
    /// </summary>
    public AudioSource GetRendered(string filePath, string key, Func<AudioSource> render)
    {
        ArgumentNullException.ThrowIfNull(render);
        (string, string) entry = (filePath, key);
        lock (_lock)
        {
            if (_rendered.TryGetValue(entry, out AudioSource? cached))
            {
                return cached;
            }
        }

        AudioSource rendered = render();
        lock (_lock)
        {
            if (_rendered.TryAdd(entry, rendered))
            {
                _renderedOrder.Enqueue(entry);
                while (_renderedOrder.Count > MaximumRenderedEntries)
                {
                    _rendered.Remove(_renderedOrder.Dequeue());
                }
            }
        }

        return rendered;
    }

    /// <summary>Vergisst eine Datei (z. B. nach neuer Aufnahme unter gleichem Namen).</summary>
    public void Forget(string filePath)
    {
        lock (_lock)
        {
            _files.Remove(filePath);
            foreach (var key in _rendered.Keys.Where(key => string.Equals(key.Path, filePath, StringComparison.OrdinalIgnoreCase)).ToList())
            {
                _rendered.Remove(key);
            }

            foreach (var key in _processed.Keys.Where(key => string.Equals(key.Path, filePath, StringComparison.OrdinalIgnoreCase)).ToList())
            {
                _processed.Remove(key);
            }
        }
    }
}

/// <summary>Stilles „Instrument“ der Audiospuren (der Klang kommt aus dem <see cref="AudioTrackNode"/>).</summary>
public sealed class SilentInstrument : IInstrument
{
    /// <inheritdoc />
    public void Prepare(double sampleRate, int maximumBlockSize)
    {
    }

    /// <inheritdoc />
    public void HandleEvent(in MidiEvent midiEvent)
    {
    }

    /// <inheritdoc />
    public void Render(Span<float> leftChannel, Span<float> rightChannel)
    {
        leftChannel.Clear();
        rightChannel.Clear();
    }

    /// <inheritdoc />
    public void Reset()
    {
    }
}

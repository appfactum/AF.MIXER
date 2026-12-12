using AF.Mixer.Engine.Audio;
using AF.Mixer.Engine.Playback;
using AF.Mixer.Model;
using AF.Mixer.ViewModels.Services;

namespace AF.Mixer.ViewModels.Recording;

/// <summary>
/// Hält die weiteren Aufnahmequellen offen, die gerade gebraucht werden (scharf geschaltete Spuren, „Immer mithören“,
/// Vorschau im Aufnahme-Fenster), und meldet ihre Puffer bei der Engine an. Gleiche Quelle = ein Strom, auch für
/// mehrere Spuren. Das Interface läuft über die Audio-Einstellungen und wird hier nicht verwaltet.
/// </summary>
public sealed class RecordingSourceManager : IDisposable
{
    private readonly IRecordingSourceService _service;
    private readonly Func<PlaybackEngine?> _engine;
    private readonly Dictionary<string, Entry> _entries = new(StringComparer.Ordinal);
    private PlaybackEngine? _registeredEngine;
    private double _registeredSampleRate;

    /// <summary>Erzeugt die Verwaltung.</summary>
    public RecordingSourceManager(IRecordingSourceService service, Func<PlaybackEngine?> engine)
    {
        _service = service;
        _engine = engine;
    }

    /// <summary>Der Dienst für weitere Quellen.</summary>
    public IRecordingSourceService Service => _service;

    /// <summary>Schlüssel der offenen Quellen.</summary>
    public IReadOnlyCollection<string> OpenKeys => [.. _entries.Where(entry => entry.Value.Stream is not null).Select(entry => entry.Key)];

    /// <summary>
    /// Gleicht die offenen Quellen mit den gebrauchten ab: öffnet fehlende, schließt nicht mehr gebrauchte und versucht
    /// fehlgeschlagene erneut, wenn <paramref name="retryFailed"/> gesetzt ist (z. B. nach dem Anstecken eines Geräts).
    /// Liefert true, wenn sich etwas geändert hat.
    /// </summary>
    public bool Sync(IEnumerable<RecordingSourceDefinition> wanted, bool retryFailed = false)
    {
        bool hasChanged = false;
        ArgumentNullException.ThrowIfNull(wanted);
        PlaybackEngine? engine = _engine();
        if (!ReferenceEquals(engine, _registeredEngine) || (engine is not null && Math.Abs(engine.SampleRate - _registeredSampleRate) > 0.5))
        {
            // Neue Engine oder neue Abtastrate: alles neu öffnen (eine ersetzte Engine braucht keine Abmeldung mehr).
            hasChanged = _entries.Count > 0;
            if (!ReferenceEquals(engine, _registeredEngine))
            {
                _registeredEngine = null;
            }

            CloseAll();
            _registeredEngine = engine;
            _registeredSampleRate = engine?.SampleRate ?? 0;
        }

        Dictionary<string, RecordingSourceDefinition> wantedByKey = new(StringComparer.Ordinal);
        foreach (RecordingSourceDefinition source in wanted)
        {
            // Interface und Spielplatz meldet die Engine selbst an; nur Geräte, Programme und CDs öffnet die Verwaltung.
            if (source.Kind is not (RecordingSourceKind.Interface or RecordingSourceKind.Playground))
            {
                wantedByKey.TryAdd(source.SourceKey(), source);
            }
        }

        foreach (string key in _entries.Keys.Where(key => !wantedByKey.ContainsKey(key)).ToList())
        {
            Close(key);
            hasChanged = true;
        }

        foreach ((string key, RecordingSourceDefinition source) in wantedByKey)
        {
            if (_entries.TryGetValue(key, out Entry? existing) && (!retryFailed || !NeedsReopen(existing)))
            {
                continue;
            }

            Open(key, source, engine);
            hasChanged = true;
        }

        return hasChanged;
    }

    /// <summary>Problem einer Quelle (offen oder fehlgeschlagen); <see cref="RecordingSourceProblem.None"/>, wenn unbekannt.</summary>
    public RecordingSourceProblem ProblemOf(RecordingSourceDefinition source)
    {
        ArgumentNullException.ThrowIfNull(source);
        if (source.Kind == RecordingSourceKind.Interface || !_entries.TryGetValue(source.SourceKey(), out Entry? entry))
        {
            return RecordingSourceProblem.None;
        }

        return entry.Stream?.Problem ?? entry.OpenProblem;
    }

    /// <summary>Fehlertext einer Quelle (bei <see cref="RecordingSourceProblem.Failed"/>).</summary>
    public string ProblemDetailOf(RecordingSourceDefinition source)
        => source is not null && _entries.TryGetValue(source.SourceKey(), out Entry? entry) ? entry.Stream?.ProblemDetail ?? string.Empty : string.Empty;

    /// <summary>Offener Strom einer Quelle oder null.</summary>
    public IRecordingSourceFeed? StreamOf(RecordingSourceDefinition source)
        => source is not null && source.Kind != RecordingSourceKind.Interface && _entries.TryGetValue(source.SourceKey(), out Entry? entry) ? entry.Stream : null;

    /// <summary>Puffer einer Quelle (Interface: der Eingang der Engine); null, wenn sie nicht läuft.</summary>
    public LiveInputBuffer? BufferOf(RecordingSourceDefinition source)
    {
        ArgumentNullException.ThrowIfNull(source);
        return source.Kind switch
        {
            RecordingSourceKind.Interface => _engine()?.LiveInput,
            RecordingSourceKind.Playground => _engine()?.FindInputSource(source.SourceKey()),
            _ => StreamOf(source)?.Buffer,
        };
    }

    /// <summary>Beginnt die Wiedergabe von Quellen, die erst mit der Aufnahme starten (Audio-CD in Echtzeit).</summary>
    public void StartRealtime(IEnumerable<RecordingSourceDefinition> sources)
    {
        ArgumentNullException.ThrowIfNull(sources);
        foreach (RecordingSourceDefinition source in sources)
        {
            StreamOf(source)?.BeginPlayback();
        }
    }

    /// <summary>Beendet die Wiedergabe der Echtzeit-Quellen.</summary>
    public void StopRealtime()
    {
        foreach (Entry entry in _entries.Values)
        {
            entry.Stream?.EndPlayback();
        }
    }

    /// <summary>Schließt alle Quellen.</summary>
    public void CloseAll()
    {
        foreach (string key in _entries.Keys.ToList())
        {
            Close(key);
        }
    }

    /// <inheritdoc />
    public void Dispose() => CloseAll();

    private void Open(string key, RecordingSourceDefinition source, PlaybackEngine? engine)
    {
        if (_entries.Remove(key, out Entry? previous))
        {
            previous.Stream?.Dispose();
        }

        if (engine is null)
        {
            _entries[key] = new Entry(null, RecordingSourceProblem.Missing);
            return;
        }

        IRecordingSourceFeed? stream;
        RecordingSourceProblem problem;
        try
        {
            stream = _service.Open(source, engine.SampleRate, out problem);
        }
        catch (Exception exception) when (exception is InvalidOperationException or IOException or UnauthorizedAccessException or NotSupportedException or System.Runtime.InteropServices.COMException)
        {
            stream = null;
            problem = RecordingSourceProblem.Failed;
        }

        _entries[key] = new Entry(stream, stream is null ? problem : RecordingSourceProblem.None);
        if (stream is not null)
        {
            engine.RegisterInputSource(key, stream.Buffer);
        }
    }

    private void Close(string key)
    {
        if (!_entries.Remove(key, out Entry? entry))
        {
            return;
        }

        _registeredEngine?.UnregisterInputSource(key);
        entry.Stream?.Dispose();
    }

    // Neu öffnen, wenn das Öffnen scheiterte oder der Strom endete (Gerät abgezogen, Fehler). „Spielt nichts“,
    // „im Mixer stumm“ und „geschützt“ sind Zustände eines laufenden Stroms und brauchen kein neues Öffnen.
    private static bool NeedsReopen(Entry entry)
        => entry.Stream is null || entry.Stream.Problem is RecordingSourceProblem.Missing or RecordingSourceProblem.Failed
            or RecordingSourceProblem.Disabled or RecordingSourceProblem.AccessBlocked or RecordingSourceProblem.InUse;

    private sealed record Entry(IRecordingSourceFeed? Stream, RecordingSourceProblem OpenProblem);
}

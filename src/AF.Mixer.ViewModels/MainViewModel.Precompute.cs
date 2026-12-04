using System.Security.Cryptography;
using AF.Mixer.Engine.Nodes;
using AF.Mixer.Engine.Playback;
using AF.Mixer.Model;

namespace AF.Mixer.ViewModels;

/// <summary>
/// Etappe 9: Vorausberechnung (Auto-Einfrieren). Spuren, die gerade nicht bearbeitet werden, nicht aufnahmebereit sind und
/// nicht vom Clip-Launcher gespielt werden, rechnet AF.MIXER im Hintergrund vor (Instrument und Inserts, vor dem Fader)
/// und spielt sie aus dem Speicher. Jede Änderung macht die Spur sofort wieder live; Fader, Panorama, Mute, Solo und
/// Sends bleiben immer live.
/// </summary>
public sealed partial class MainViewModel
{
    private const double PrecomputeStableSeconds = 3.0;
    private const long PrecomputeMemoryBudgetBytes = 1L << 30;

    private readonly Dictionary<Guid, PrecomputeState> _precompute = [];
    private long _lastPrecomputeTimestamp;
    private string _precomputeText = string.Empty;

    /// <summary>„Vorausberechnet: 4 von 9 Spuren“ (Fußzeile, Experte).</summary>
    public string PrecomputeText
    {
        get => _precomputeText;
        private set => SetProperty(ref _precomputeText, value);
    }

    /// <summary>Anzahl der vorausberechneten Spuren.</summary>
    public int PrecomputedTrackCount => _precompute.Values.Count(state => state.Frozen is not null);

    /// <summary>Vorausberechnung ein/aus.</summary>
    public bool IsPrecomputeEnabled
    {
        get => _settings.IsPrecomputeEnabled;
        set
        {
            if (_settings.IsPrecomputeEnabled != value)
            {
                _settings.IsPrecomputeEnabled = value;
                SaveSettings();
                if (!value)
                {
                    ResetPrecompute();
                }

                OnPropertyChanged();
                RefreshPrecomputeText();
            }
        }
    }

    /// <summary>Ausführliches Diagnoseprotokoll ein/aus (Einstellungen → Erweitert; Voreinstellung aus).</summary>
    public bool IsDiagnosticsLogEnabled
    {
        get => _settings.IsDiagnosticsLogEnabled;
        set
        {
            if (_settings.IsDiagnosticsLogEnabled != value)
            {
                _settings.IsDiagnosticsLogEnabled = value;
                Model.DiagnosticsLog.IsEnabled = value;
                SaveSettings();
                OnPropertyChanged();
            }
        }
    }

    /// <summary>Wartet, bis laufende Berechnungen fertig sind (Tests).</summary>
    public Task WaitForPrecomputeAsync() => Task.WhenAll([.. _precompute.Values.Select(state => state.Rendering ?? Task.CompletedTask)]);

    /// <summary>Etwa zweimal pro Sekunde: Spuren prüfen, live schalten oder vorausberechnen.</summary>
    internal void RefreshPrecompute(bool force = false)
    {
        if (_playbackEngine is not PlaybackEngine engine || engine.SampleRate <= 0)
        {
            return;
        }

        // Ausgeschaltet (Voreinstellung) und nichts mehr vorausberechnet: gar keine Arbeit im Bild-Takt.
        if (!_settings.IsPrecomputeEnabled && _precompute.Count == 0)
        {
            return;
        }

        long now = Stopwatch.GetTimestamp();
        if (!force && Stopwatch.GetElapsedTime(_lastPrecomputeTimestamp, now).TotalSeconds < 0.5)
        {
            return;
        }

        _lastPrecomputeTimestamp = now;
        long usedBytes = _precompute.Values.Sum(state => state.Frozen?.ByteCount ?? 0);
        foreach (TrackViewModel track in Tracks)
        {
            TrackDefinition definition = track.Runtime.Definition;
            if (!_precompute.TryGetValue(definition.Identifier, out PrecomputeState? state))
            {
                state = new PrecomputeState();
                _precompute[definition.Identifier] = state;
            }

            if (!IsPrecomputeEligible(track, engine))
            {
                MakeLive(track, state);
                continue;
            }

            string key = PrecomputeKey(definition, engine);
            if (state.Frozen is not null && state.Frozen.ContentKey != key)
            {
                MakeLive(track, state);
            }

            if (key != state.LastKey)
            {
                state.LastKey = key;
                state.StableSince = now;
                continue;
            }

            bool isStable = force || Stopwatch.GetElapsedTime(state.StableSince, now).TotalSeconds >= PrecomputeStableSeconds;
            if (state.Frozen is null && state.Rendering is null && isStable && usedBytes < PrecomputeMemoryBudgetBytes && state.FailedKey != key)
            {
                state.Rendering = RenderPrecomputeAsync(track, state, key, engine);
            }
        }

        RefreshPrecomputeText();
    }

    private void ResetPrecompute()
    {
        foreach (PrecomputeState state in _precompute.Values)
        {
            state.Cancellation?.Cancel();
        }

        foreach (TrackViewModel track in Tracks)
        {
            _playbackEngine?.SetFrozenAudio(track.Runtime, null);
        }

        _precompute.Clear();
        RefreshPrecomputeText();
    }

    /// <summary>Macht eine Spur sofort wieder live (bei Auswahl, Aufnahmebereitschaft, Bearbeitung).</summary>
    private void MakeLiveNow(TrackViewModel track)
    {
        if (_precompute.TryGetValue(track.Runtime.Definition.Identifier, out PrecomputeState? state))
        {
            MakeLive(track, state);
            state.LastKey = string.Empty;
            RefreshPrecomputeText();
        }
    }

    private void MakeLive(TrackViewModel track, PrecomputeState state)
    {
        state.Cancellation?.Cancel();
        if (state.Frozen is not null)
        {
            _playbackEngine?.SetFrozenAudio(track.Runtime, null);
            state.Frozen = null;
        }
    }

    private bool IsPrecomputeEligible(TrackViewModel track, PlaybackEngine engine)
    {
        TrackDefinition definition = track.Runtime.Definition;
        return _settings.IsPrecomputeEnabled
               && !track.IsAudioTrack
               && !definition.IsRecordArmed
               && !ReferenceEquals(track, _selectedTrack)
               && !_isRecording
               && definition.Clips.Count > 0
               && !definition.Modulators.Any(modulator => modulator.IsEnabled)
               && definition.Effects.All(effect => effect.SidechainSourceIdentifier == Guid.Empty)
               && definition.InstrumentKind != InstrumentKind.Plugin
               && !definition.Effects.Any(effect => effect.Kind.StartsWith(Engine.Effects.EffectChainRuntime.PluginKindPrefix, StringComparison.Ordinal))
               && track.Runtime.Launcher.ActiveClip is null && track.Runtime.Launcher.PendingClip is null
               && track.Runtime.InstrumentLoadProblem is null
               && !engine.IsAnyLauncherActive;
    }

    // Alles, was den Klang vor dem Fader bestimmt – ohne Lautstärke, Panorama, Mute, Solo, Sends und deren Automation.
    private static string PrecomputeKey(TrackDefinition definition, PlaybackEngine engine)
    {
        object[] parts =
        [
            definition.InstrumentKind,
            definition.PresetIdentifier,
            definition.SoundFilePath,
            definition.SoundFilePresetIndex,
            definition.InstrumentData,
            definition.Clips,
            definition.Effects,
            definition.InstrumentMacros,
            definition.Arpeggiator,
            definition.MidiEffects,
            definition.Humanizer,
            definition.Groove,
            engine.Project.KeyRootPitchClass,
            engine.Project.KeyIsMinor,
            definition.AutomationLanes.Where(lane => lane.TargetKey.StartsWith("fx:", StringComparison.Ordinal) || lane.TargetKey.StartsWith("inst:", StringComparison.Ordinal)),
            engine.Project.TempoBeatsPerMinute,
            engine.Project.TempoChanges,
            engine.Project.TimeSignatureNumerator,
            engine.SampleRate,
        ];
        byte[] json = System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(parts);
        return Convert.ToHexString(SHA256.HashData(json));
    }

    private async Task RenderPrecomputeAsync(TrackViewModel track, PrecomputeState state, string key, PlaybackEngine engine)
    {
        using CancellationTokenSource cancellation = new();
        state.Cancellation = cancellation;
        ProjectDocument snapshot = ProjectSerializer.FromJson(ProjectSerializer.ToJson(_project));
        Guid identifier = track.Runtime.Definition.Identifier;
        double sampleRate = engine.SampleRate;
        try
        {
            FrozenTrackAudio? audio = await Task.Run(() => FreezeRenderer.Render(snapshot, identifier, sampleRate, key, cancellation.Token), cancellation.Token).ConfigureAwait(true);
            if (audio is null)
            {
                state.FailedKey = key;
            }
            else if (ReferenceEquals(engine, _playbackEngine) && state.LastKey == key && IsPrecomputeEligible(track, engine) && PrecomputeKey(track.Runtime.Definition, engine) == key)
            {
                engine.SetFrozenAudio(track.Runtime, audio);
                state.Frozen = audio;
            }
        }
        catch (OperationCanceledException)
        {
            // Spur wurde inzwischen geändert oder gewählt.
        }
        catch (Exception exception) when (exception is InvalidOperationException or IOException or InvalidDataException or ArgumentException)
        {
            state.FailedKey = key;
        }
        finally
        {
            state.Cancellation = null;
            state.Rendering = null;
            RefreshPrecomputeText();
        }
    }

    private void RefreshPrecomputeText()
    {
        int eligibleCount = Tracks.Count(track => !track.IsAudioTrack);
        PrecomputeText = !_settings.IsPrecomputeEnabled
            ? _localizationService["Precompute_Off"]
            : string.Format(_localizationService.CurrentCulture, _localizationService["Precompute_Status"], PrecomputedTrackCount, eligibleCount);
        OnPropertyChanged(nameof(PrecomputedTrackCount));
    }

    private sealed class PrecomputeState
    {
        public string LastKey { get; set; } = string.Empty;

        public long StableSince { get; set; }

        public FrozenTrackAudio? Frozen { get; set; }

        public Task? Rendering { get; set; }

        public CancellationTokenSource? Cancellation { get; set; }

        public string FailedKey { get; set; } = string.Empty;
    }
}

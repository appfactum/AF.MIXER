using AF.Mixer.Engine.Audio;
using AF.Mixer.Engine.Graph;
using AF.Mixer.Engine.Nodes;
using AF.Mixer.Model;
using AF.Mixer.PluginInterop;
using AF.Mixer.Plugins;

namespace AF.Mixer.ViewModels;

/// <summary>
/// ARA: Audio-Clips mit einem ARA-Plugin (z. B. Melodyne) bearbeiten. Das Plugin sieht die ganze Aufnahme des Takes,
/// zeigt seinen Editor in einem eigenen Fenster und rechnet nach jeder Änderung das Ergebnis in eine Datei, die
/// AF.MIXER an Stelle der Aufnahme abspielt. Der Stand des Plugins wird im Projekt gespeichert; die Aufnahme selbst
/// bleibt unverändert. Alles Weitere (Reparaturen, Tonhöhe, Timing, Pegelkurve, Blenden) wirkt auf dieses Ergebnis.
/// </summary>
public sealed partial class MainViewModel
{
    private readonly Dictionary<string, AraClipSession> _araSessions = new(StringComparer.Ordinal);
    private readonly Dictionary<string, (string Key, double Progress)> _araStatus = new(StringComparer.Ordinal);

    private string _araMonitorKey = string.Empty;
    private int _araMonitorCountdown;

    /// <summary>
    /// Editor eines ARA-Plugins im Dock zeigen (im Audio-Editor an Stelle der Wellenform) statt in einem eigenen
    /// Fenster. Gilt ab dem nächsten Öffnen eines Editors.
    /// </summary>
    public bool IsAraEditorInDock
    {
        get => _settings.ShowAraEditorInDock;
        set
        {
            if (_settings.ShowAraEditorInDock != value)
            {
                _settings.ShowAraEditorInDock = value;
                SaveSettings();
                OnPropertyChanged();
                AraStateChanged?.Invoke();
            }
        }
    }

    /// <summary>
    /// Das ARA-Plugin läuft in Echtzeit mit: Die Abspielposition bewegt sich in seinem Editor, und was der Editor
    /// hören lässt (Anspielen von Noten), ist zu hören. Ausgeschaltet rechnet das Plugin nur nach einer Änderung.
    /// Gilt ab dem nächsten Start des Plugins.
    /// </summary>
    public bool IsAraRealtime
    {
        get => _settings.AraRealtime;
        set
        {
            if (_settings.AraRealtime != value)
            {
                _settings.AraRealtime = value;
                SaveSettings();
                OnPropertyChanged();
                AraStateChanged?.Invoke();
            }
        }
    }

    /// <summary>Fenster-Handle des offenen Plugin-Editors zum aktiven Take des Clips (0 = zu).</summary>
    /// <param name="clip">Audio-Clip.</param>
    public IntPtr AraEditorWindowHandle(ClipViewModel clip)
    {
        ArgumentNullException.ThrowIfNull(clip);
        return clip.Definition.Audio?.ActiveTake?.Ara is { } ara && _araSessions.TryGetValue(ara.SourceKey, out AraClipSession? entry) && entry.Session.IsRunning
            ? entry.Session.EditorWindowHandle
            : IntPtr.Zero;
    }

    /// <summary>Bettet den offenen Plugin-Editor des Clips in ein Fenster von AF.MIXER ein (Dock).</summary>
    /// <param name="clip">Audio-Clip.</param>
    /// <param name="parentWindow">Elternfenster.</param>
    /// <param name="width">Breite in Pixeln.</param>
    /// <param name="height">Höhe in Pixeln.</param>
    public bool EmbedAraEditor(ClipViewModel clip, IntPtr parentWindow, int width, int height)
    {
        ArgumentNullException.ThrowIfNull(clip);
        return clip.Definition.Audio?.ActiveTake?.Ara is { } ara && _araSessions.TryGetValue(ara.SourceKey, out AraClipSession? entry)
               && entry.Session.EmbedEditor(parentWindow, width, height);
    }

    /// <summary>Schließt den Plugin-Editor des Clips; die Sitzung läuft weiter.</summary>
    /// <param name="clip">Audio-Clip.</param>
    public void CloseAraEditor(ClipViewModel clip)
    {
        ArgumentNullException.ThrowIfNull(clip);
        if (clip.Definition.Audio?.ActiveTake?.Ara is { } ara && _araSessions.TryGetValue(ara.SourceKey, out AraClipSession? entry))
        {
            entry.Session.CloseEditor();
            StopAraMonitor(ara.SourceKey);
            AraRenderTask = RenderAraAsync(ara.SourceKey, onlyIfChanged: true);
            AraStateChanged?.Invoke();
        }
    }

    // Das Plugin mit dem zuletzt geöffneten Editor läuft in Echtzeit mit: Es bekommt die Abspielposition, und was
    // sein Editor hören lässt (Anspielen von Noten), geht auf den Ausgang.
    private void StartAraMonitor(string key)
    {
        if (_playbackEngine is null || !_araSessions.TryGetValue(key, out AraClipSession? entry) || !entry.Session.IsLive)
        {
            return;
        }

        _araMonitorKey = key;
        UpdateAraMonitor();
        _playbackEngine.Preview.ExternalSource = entry.Monitor;
    }

    private void StopAraMonitor(string key)
    {
        if (_araMonitorKey == key)
        {
            _araMonitorKey = string.Empty;
            if (_playbackEngine is not null)
            {
                _playbackEngine.Preview.ExternalSource = null;
            }
        }
    }

    // Wo liegt die Aufnahme im Stück? Stützstellen Schlag → Sekunden in der Aufnahme, für den gewählten Clip (sonst
    // den ersten gebundenen). Wird regelmäßig nachgeführt, damit Verschieben, Kürzen und Timing-Änderungen ankommen.
    private void UpdateAraMonitor()
    {
        string key = _araMonitorKey;
        if (key.Length == 0 || !_araSessions.TryGetValue(key, out AraClipSession? entry))
        {
            return;
        }

        ClipViewModel? clip = Arrangement.SelectedClip is { } selected && selected.Definition.Audio?.ActiveTake?.Ara?.SourceKey == key
            ? selected
            : AraTakes(key).Select(item => item.Clip).FirstOrDefault();
        if (clip?.Definition.Audio is not { ActiveTake: { } take } audio || audio.IsReversed)
        {
            entry.Monitor.SetMapping(0.0, 0.0, []);
            return;
        }

        const int Points = 65;
        double length = Math.Max(1e-6, clip.LengthBeats);
        double offsetSeconds = take.FileOffsetSeconds + audio.SourceOffsetSeconds;
        double secondsPerBeat = 60.0 / Math.Max(1.0, _project.TempoBeatsPerMinute);
        double[] fileSeconds = new double[Points];
        for (int index = 0; index < Points; index++)
        {
            double beat = length * index / (Points - 1);
            fileSeconds[index] = offsetSeconds + (audio.IsWarped ? ClipAudioRenderer.BeatToSourceSeconds(audio, beat) : beat * secondsPerBeat);
        }

        entry.Monitor.SetMapping(clip.StartBeat, length, fileSeconds);
    }

    /// <summary>Öffnet ARA-Sitzungen (in Tests ersetzbar).</summary>
    public Func<AraOpenParameters, IAraSession> AraSessionFactory { get; set; } = AraSession.Open;

    /// <summary>Ersetzt die Liste der ARA-Plugins (für Tests); null = die gefundenen Plugins.</summary>
    public IReadOnlyList<PluginDescription>? AraPluginsOverride { get; set; }

    /// <summary>Installierte Plugins, die ARA 2 anbieten.</summary>
    public IReadOnlyList<PluginDescription> AraPlugins
        => AraPluginsOverride ?? [.. PluginRuntime.Registry.Plugins.Where(plugin => plugin.SupportsAra && plugin.Format == PluginFormat.Vst3).OrderBy(plugin => plugin.Name, StringComparer.CurrentCultureIgnoreCase)];

    /// <summary>Der Zustand einer ARA-Bearbeitung hat sich geändert (Status, Ergebnis, gebunden/gelöst).</summary>
    public event Action? AraStateChanged;

    /// <summary>Läuft, bis die letzte angestoßene ARA-Berechnung fertig ist (für Tests).</summary>
    public Task AraRenderTask { get; private set; } = Task.CompletedTask;

    /// <summary>Statuszeile zur ARA-Bearbeitung eines Clips („Melodyne · Ergebnis wird gerechnet …“); leer ohne ARA.</summary>
    /// <param name="clip">Audio-Clip.</param>
    public string AraStatusText(ClipViewModel clip)
    {
        ArgumentNullException.ThrowIfNull(clip);
        if (clip.Definition.Audio?.ActiveTake?.Ara is not { } ara)
        {
            return string.Empty;
        }

        if (_araStatus.TryGetValue(ara.SourceKey, out (string Key, double Progress) status))
        {
            return string.Format(_localizationService.CurrentCulture, _localizationService[status.Key], ara.PluginName, Math.Round(status.Progress * 100.0));
        }

        return string.Format(
            _localizationService.CurrentCulture,
            _localizationService[ara.RenderedFilePath.Length > 0 ? "AudioEditor_AraEdited" : "AudioEditor_AraBound"],
            ara.PluginName,
            0.0);
    }

    /// <summary>
    /// Öffnet den Editor des ARA-Plugins für den aktiven Take des Clips. Ist der Take noch nicht gebunden, wird er an
    /// <paramref name="plugin"/> gebunden (ein Rückgängig-Schritt). Startet die Sitzung, falls sie noch nicht läuft.
    /// </summary>
    /// <param name="clip">Audio-Clip.</param>
    /// <param name="plugin">Plugin für einen noch nicht gebundenen Take.</param>
    /// <returns>True, wenn der Editor offen ist.</returns>
    public async Task<bool> OpenAraEditorAsync(ClipViewModel clip, PluginDescription? plugin = null)
    {
        ArgumentNullException.ThrowIfNull(clip);
        if (clip.Definition.Audio is not { ActiveTake: { FilePath.Length: > 0 } take } audio)
        {
            return false;
        }

        if (take.Ara is null)
        {
            if (plugin is null || !plugin.SupportsAra)
            {
                return false;
            }

            int takeIndex = audio.ActiveTakeIndex;
            AraTakeEdit bound = new() { PluginKey = plugin.Key, PluginName = plugin.Name, SourceKey = Guid.NewGuid().ToString("N") };
            clip.Track.EditClip(clip, definition => definition.Audio!.Takes[takeIndex].Ara = bound, "Edit_AraAttach");
            take = clip.Definition.Audio!.ActiveTake!;
            AraStateChanged?.Invoke();
        }

        AraTakeEdit ara = take.Ara!;
        string key = ara.SourceKey;
        if (!_araSessions.TryGetValue(key, out AraClipSession? entry) || !entry.Session.IsRunning)
        {
            PluginDescription? description = plugin is not null && plugin.Key == ara.PluginKey ? plugin
                : AraPlugins.FirstOrDefault(candidate => candidate.Key == ara.PluginKey) ?? PluginRuntime.Registry.Find(ara.PluginKey);
            if (description is null || !description.SupportsAra)
            {
                SetAraStatus(key, "AudioEditor_AraMissing", 0.0);
                ShowStatus(AraStatusText(clip));
                return false;
            }

            SetAraStatus(key, "AudioEditor_AraStarting", 0.0);
            string path = ResolveAudioPath(take.FilePath);
            byte[] archive = ara.Archive.Length > 0 ? Convert.FromBase64String(ara.Archive) : [];
            string name = string.IsNullOrWhiteSpace(clip.Name) ? Path.GetFileNameWithoutExtension(path) : clip.Name;
            double tempo = _project.TempoBeatsPerMinute;
            int numerator = _project.TimeSignatureNumerator;
            int denominator = _project.TimeSignatureDenominator;
            Func<AraOpenParameters, IAraSession> factory = AraSessionFactory;
            bool isRealtime = _settings.AraRealtime && _playbackEngine is not null;
            double liveSampleRate = isRealtime ? _playbackEngine!.SampleRate : 0.0;
            int liveFrames = isRealtime ? _playbackEngine!.MaximumBlockSize : 0;
            IAraSession session;
            int sampleRate;
            try
            {
                (session, sampleRate) = await Task.Run(() =>
                {
                    AudioSource source = AudioSourceCache.Shared.Load(path);
                    int rate = (int)Math.Round(source.SampleRate);
                    return (factory(new AraOpenParameters(description, source.Left, source.Right, rate, name, key, tempo, numerator, denominator, archive)
                    {
                        LiveSampleRate = liveSampleRate,
                        LiveMaximumFrames = liveFrames,
                    }), rate);
                }).ConfigureAwait(true);
            }
            catch (Exception exception) when (exception is PluginLoadException or IOException or InvalidDataException or UnauthorizedAccessException or NotSupportedException or FormatException)
            {
                DiagnosticsLog.Write("ARA open failed: " + exception.Message);
                SetAraStatus(key, "AudioEditor_AraFailed", 0.0);
                ShowStatus(string.Format(_localizationService.CurrentCulture, _localizationService["AudioEditor_AraOpenFailed"], description.Name, exception.Message));
                return false;
            }

            entry = new AraClipSession(session, sampleRate);
            _araSessions[key] = entry;
            session.Changed += () => _dialogService.RunOnUiThread(() => AraRenderTask = RenderAraAsync(key));
            session.AnalysisProgress += (state, value) => _dialogService.RunOnUiThread(() =>
            {
                if (_araSessions.TryGetValue(key, out AraClipSession? analysed) && !analysed.IsRendering)
                {
                    if (state == 2)
                    {
                        ClearAraStatus(key);
                    }
                    else
                    {
                        SetAraStatus(key, "AudioEditor_AraAnalyzing", Math.Clamp(value, 0.0, 1.0));
                    }
                }
            });
            session.EditorClosed += () => _dialogService.RunOnUiThread(() =>
            {
                StopAraMonitor(key);
                AraRenderTask = RenderAraAsync(key, onlyIfChanged: true);
                AraStateChanged?.Invoke();
            });
            session.TransportRequested += (kind, seconds) => _dialogService.RunOnUiThread(() => OnAraTransport(key, kind, seconds));
            session.ResponsivenessChanged += isAnswering => _dialogService.RunOnUiThread(() =>
            {
                // Nur anzeigen; neu starten entscheidet der Nutzer („Plugin neu starten“).
                if (!_araSessions.TryGetValue(key, out AraClipSession? watched) || !ReferenceEquals(watched.Session, session))
                {
                    return;
                }

                if (!isAnswering)
                {
                    SetAraStatus(key, AraNotRespondingKey, 0.0);
                }
                else if (_araStatus.TryGetValue(key, out (string Key, double Progress) status) && status.Key == AraNotRespondingKey)
                {
                    ClearAraStatus(key);
                }
            });
            session.Closed += () => _dialogService.RunOnUiThread(() =>
            {
                if (_araSessions.TryGetValue(key, out AraClipSession? closed) && ReferenceEquals(closed.Session, session))
                {
                    StopAraMonitor(key);
                    _araSessions.Remove(key);
                    SetAraStatus(key, "AudioEditor_AraCrashed", 0.0);
                }
            });
            ClearAraStatus(key);
            if (!session.IsArchiveRestored)
            {
                ShowStatus(string.Format(_localizationService.CurrentCulture, _localizationService["AudioEditor_AraNotRestored"], description.Name));
            }
        }

        AraClipSession opened = entry;
        string title = ara.PluginName + " – " + clip.Name;
        bool isOpen = await Task.Run(() => opened.Session.OpenEditor(title)).ConfigureAwait(true);
        if (!isOpen)
        {
            ShowStatus(string.Format(_localizationService.CurrentCulture, _localizationService["AudioEditor_AraOpenFailed"], ara.PluginName, opened.Session.LastError));
        }
        else
        {
            StartAraMonitor(key);
        }

        AraStateChanged?.Invoke();
        return isOpen;
    }

    /// <summary>
    /// Löst den aktiven Take des Clips vom ARA-Plugin (ein Rückgängig-Schritt): Es spielt wieder die Aufnahme selbst.
    /// </summary>
    /// <param name="clip">Audio-Clip.</param>
    public void RemoveAra(ClipViewModel clip)
    {
        ArgumentNullException.ThrowIfNull(clip);
        if (clip.Definition.Audio is not { ActiveTake.Ara: { } ara } audio)
        {
            return;
        }

        string key = ara.SourceKey;
        int takeIndex = audio.ActiveTakeIndex;
        clip.Track.EditClip(clip, definition => definition.Audio!.Takes[takeIndex].Ara = null, "Edit_AraRemove");
        if (!AraTakes(key).Any() && _araSessions.Remove(key, out AraClipSession? entry))
        {
            StopAraMonitor(key);
            entry.Session.Dispose();
        }

        _araStatus.Remove(key);
        _ = _playbackEngine?.RefreshAudioClipsAsync(clip.Track.Runtime);
        ReloadWaveform(clip);
        RefreshSelectedAudioClip();
        AraStateChanged?.Invoke();
    }

    /// <summary>
    /// Lässt das Ergebnis der ARA-Bearbeitung des Clips jetzt neu rechnen (falls das Plugin eine Änderung nicht von
    /// selbst gemeldet hat). Die Sitzung muss laufen.
    /// </summary>
    /// <param name="clip">Audio-Clip.</param>
    /// <returns>True, wenn gerechnet wird.</returns>
    public bool RefreshAraResult(ClipViewModel clip)
    {
        ArgumentNullException.ThrowIfNull(clip);
        if (clip.Definition.Audio?.ActiveTake?.Ara is not { } ara || !IsAraSessionRunning(clip))
        {
            return false;
        }

        AraRenderTask = RenderAraAsync(ara.SourceKey);
        return true;
    }

    /// <summary>True, wenn das ARA-Plugin für den aktiven Take des Clips gerade läuft.</summary>
    /// <param name="clip">Audio-Clip.</param>
    public bool IsAraSessionRunning(ClipViewModel clip)
    {
        ArgumentNullException.ThrowIfNull(clip);
        return clip.Definition.Audio?.ActiveTake?.Ara is { } ara && _araSessions.TryGetValue(ara.SourceKey, out AraClipSession? entry) && entry.Session.IsRunning;
    }

    /// <summary>
    /// Beendet das laufende ARA-Plugin zum aktiven Take des Clips; die Bindung, der gespeicherte Stand und das
    /// Ergebnis bleiben. „Editor öffnen“ startet es wieder.
    /// </summary>
    /// <param name="clip">Audio-Clip.</param>
    public void RestartAraSession(ClipViewModel clip)
    {
        ArgumentNullException.ThrowIfNull(clip);
        if (clip.Definition.Audio?.ActiveTake?.Ara is { } ara && _araSessions.Remove(ara.SourceKey, out AraClipSession? entry))
        {
            StopAraMonitor(ara.SourceKey);
            entry.Session.Dispose();
            _araStatus.Remove(ara.SourceKey);
            AraStateChanged?.Invoke();
        }
    }

    /// <summary>Beendet alle ARA-Sitzungen (Projektwechsel, Programmende).</summary>
    private void CloseAraSessions()
    {
        if (_playbackEngine is not null)
        {
            _playbackEngine.Preview.ExternalSource = null;
        }

        _araMonitorKey = string.Empty;
        foreach (AraClipSession entry in _araSessions.Values)
        {
            entry.Session.Dispose();
        }

        _araSessions.Clear();
        _araStatus.Clear();
    }

    // Beendet Sitzungen, zu denen es keinen gebundenen Take mehr gibt (z. B. nach „Schreibe“).
    private void CloseUnusedAraSessions()
    {
        foreach (string key in _araSessions.Keys.Where(key => !AraTakes(key).Any()).ToList())
        {
            StopAraMonitor(key);
            if (_araSessions.Remove(key, out AraClipSession? entry))
            {
                entry.Session.Dispose();
            }

            _araStatus.Remove(key);
        }

        AraStateChanged?.Invoke();
    }

    // Alle Takes im Arrangement, die an dieselbe ARA-Bearbeitung gebunden sind (Kopien und Teile eines Clips teilen sie).
    private IEnumerable<(ClipViewModel Clip, AudioTakeDefinition Take)> AraTakes(string key)
        => Tracks.SelectMany(track => track.Clips)
            .Where(clip => clip.Definition.Audio is not null)
            .SelectMany(clip => clip.Definition.Audio!.Takes.Where(take => take.Ara?.SourceKey == key).Select(take => (clip, take)));

    private const string AraNotRespondingKey = "AudioEditor_AraNotResponding";

    private void SetAraStatus(string key, string textKey, double progress)
    {
        _araStatus[key] = (textKey, progress);
        AraStateChanged?.Invoke();
    }

    private void ClearAraStatus(string key)
    {
        if (_araStatus.Remove(key))
        {
            AraStateChanged?.Invoke();
        }
    }

    // Nach einer Änderung im Plugin: Stand holen, Ergebnis rechnen lassen, als Datei ablegen und abspielen.
    // Kommt währenddessen die nächste Änderung, wird danach noch einmal gerechnet.
    // onlyIfChanged: nur rechnen, wenn sich der Stand des Plugins gegenüber dem gespeicherten geändert hat
    // (beim Schließen des Editors – falls das Plugin eine Änderung nicht gemeldet hat).
    private async Task RenderAraAsync(string key, bool onlyIfChanged = false)
    {
        if (!_araSessions.TryGetValue(key, out AraClipSession? entry))
        {
            return;
        }

        if (entry.IsRendering)
        {
            entry.IsRenderPending = true;
            return;
        }

        entry.IsRendering = true;
        try
        {
            do
            {
                entry.IsRenderPending = false;
                SetAraStatus(key, "AudioEditor_AraRendering", 0.0);
                IAraSession session = entry.Session;
                DiagnosticsLog.Write("ARA: change reported, fetching state and result" + (IsPlaying ? " (while playing)" : string.Empty));
                (byte[] Archive, string ArchiveId)? stored = await Task.Run(session.Store).ConfigureAwait(true);
                if (onlyIfChanged && !entry.IsRenderPending && stored is not null
                    && AraTakes(key).Select(item => item.Take.Ara!.Archive).FirstOrDefault() is string known
                    && known.Length > 0 && known == Convert.ToBase64String(stored.Value.Archive))
                {
                    break;
                }

                (float[] Left, float[] Right)? rendered = stored is null ? null : await Task.Run(session.Render).ConfigureAwait(true);
                if (stored is null || rendered is null)
                {
                    DiagnosticsLog.Write("ARA render failed: " + session.LastError);
                    SetAraStatus(key, "AudioEditor_AraFailed", 0.0);
                    return;
                }

                string folder = Projects.ProjectFolders.AudioFolder(_project, _projectFilePath) ?? UnsavedRecordingsFolder;
                string path = Path.Combine(folder, "ARA " + key[..Math.Min(8, key.Length)] + " " + (++entry.RenderCount).ToString(System.Globalization.CultureInfo.InvariantCulture) + ".wav");
                try
                {
                    AudioSource result = new(rendered.Value.Left, rendered.Value.Right, entry.SampleRate);
                    await Task.Run(() =>
                    {
                        Directory.CreateDirectory(folder);
                        for (int number = 2; File.Exists(path); number++)
                        {
                            path = Path.Combine(folder, "ARA " + key[..Math.Min(8, key.Length)] + " " + entry.RenderCount.ToString(System.Globalization.CultureInfo.InvariantCulture) + "-" + number.ToString(System.Globalization.CultureInfo.InvariantCulture) + ".wav");
                        }

                        Loops.LoopLibrary.WriteWave(result, path);
                    }).ConfigureAwait(true);
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
                {
                    DiagnosticsLog.Write("ARA result could not be written: " + exception.Message);
                    SetAraStatus(key, "AudioEditor_AraFailed", 0.0);
                    return;
                }

                ApplyAraResult(key, stored.Value.Archive, stored.Value.ArchiveId, path);
                DiagnosticsLog.Write("ARA: result in place, " + Path.GetFileName(path));
            }
            while (entry.IsRenderPending && entry.Session.IsRunning);

            ClearAraStatus(key);
        }
        finally
        {
            entry.IsRendering = false;
        }
    }

    // Löscht ein nicht mehr gebrauchtes ARA-Ergebnis. Unter Windows ist die Datei oft noch einen Moment geöffnet (die
    // Wiedergabe wechselt gerade auf das neue Ergebnis, die Wellenform wird geladen) und lässt sich dann nicht löschen.
    // Bisher blieb sie in dem Fall für immer liegen; jetzt wird es im Hintergrund noch einige Sekunden lang versucht.
    private static void deleteWhenReleased(string path)
    {
        if (tryDelete(path))
        {
            return;
        }

        _ = Task.Run(async () =>
        {
            for (int attempt = 0; attempt < 20; attempt++)
            {
                await Task.Delay(500).ConfigureAwait(false);
                if (tryDelete(path))
                {
                    return;
                }
            }

            DiagnosticsLog.Write("ARA: previous result still in use, kept: " + Path.GetFileName(path));
        });
    }

    // Ein Löschversuch; false, wenn die Datei noch belegt ist.
    private static bool tryDelete(string path)
    {
        try
        {
            File.Delete(path);
            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    // Setzt das neue Ergebnis bei allen gebundenen Takes ein. Kein eigener Rückgängig-Schritt: Rückgängig für die
    // Bearbeitung selbst bietet das Plugin in seinem Editor.
    private void ApplyAraResult(string key, byte[] archive, string archiveId, string renderedPath)
    {
        HashSet<string> previousFiles = new(StringComparer.OrdinalIgnoreCase);
        HashSet<TrackViewModel> tracks = [];
        string archiveText = Convert.ToBase64String(archive);
        foreach ((ClipViewModel clip, AudioTakeDefinition take) in AraTakes(key).ToList())
        {
            AraTakeEdit ara = take.Ara!;
            if (ara.RenderedFilePath.Length > 0)
            {
                previousFiles.Add(ResolveAudioPath(ara.RenderedFilePath));
            }

            ara.Archive = archiveText;
            ara.ArchiveId = archiveId;
            ara.RenderedFilePath = renderedPath;
            tracks.Add(clip.Track);
            clip.RefreshAudio();
        }

        foreach (TrackViewModel track in tracks)
        {
            _ = _playbackEngine?.RefreshAudioClipsAsync(track.Runtime);
        }

        if (!_waveformCache.ContainsKey(renderedPath) && _waveformsLoading.Add(renderedPath))
        {
            _ = LoadWaveformAsync(renderedPath);
        }

        // Das vorige Ergebnis wird nicht mehr gebraucht. (Zeigt ein Rückgängig-Schritt noch darauf, spielt dort die Aufnahme.)
        foreach (string previous in previousFiles.Where(previous => !string.Equals(previous, renderedPath, StringComparison.OrdinalIgnoreCase)))
        {
            deleteWhenReleased(previous);
        }

        if (Arrangement.SelectedClip?.Definition.Audio?.Takes.Any(take => take.Ara?.SourceKey == key) == true)
        {
            RefreshSelectedAudioClip();
        }

        AraStateChanged?.Invoke();
    }

    private void ReloadWaveform(ClipViewModel clip)
    {
        if (clip.Definition.Audio?.ActiveTake is not { FilePath.Length: > 0 } take)
        {
            return;
        }

        string path = take.PlaybackPath(ResolveAudioPath);
        if (_waveformCache.TryGetValue(path, out (float[] Peaks, double SampleRate, float[] Rms) cached))
        {
            clip.SetWaveform(cached.Peaks, cached.SampleRate, cached.Rms);
        }
        else if (_waveformsLoading.Add(path))
        {
            _ = LoadWaveformAsync(path);
        }
    }

    // Start, Stopp und Sprung aus dem Editor des Plugins steuern den Transport von AF.MIXER.
    private void OnAraTransport(string key, string kind, double seconds)
    {
        switch (kind)
        {
            case "start" when !IsPlaying:
                PlayCommand.Execute(null);
                break;
            case "stop" when IsPlaying:
                StopCommand.Execute(null);
                break;
            case "position":
                // Sekunden in der Aufnahme → Stelle im gewählten Clip (nur wenn er zu dieser Bearbeitung gehört).
                if (AudioEditor.Clip is { } editorClip && editorClip.Clip.Definition.Audio is { ActiveTake: { Ara: { } ara } take } audio && ara.SourceKey == key)
                {
                    AudioEditor.Seek(editorClip.BeatOfSourceSeconds(seconds - take.FileOffsetSeconds - audio.SourceOffsetSeconds));
                }

                break;
        }
    }

    private sealed class AraClipSession(IAraSession session, int sampleRate)
    {
        public IAraSession Session { get; } = session;

        public AraMonitorSource Monitor { get; } = new(session);

        public int SampleRate { get; } = sampleRate;

        public bool IsRendering { get; set; }

        public bool IsRenderPending { get; set; }

        public int RenderCount { get; set; }
    }
}

/// <summary>
/// Lässt ein ARA-Plugin in Echtzeit mitlaufen: Aus der Abspielposition im Stück wird die Stelle in der Aufnahme
/// (über Stützstellen, damit auch gedehnte Clips stimmen); das Plugin bekommt sie mit jedem Block und zeigt so die
/// Abspielposition in seinem Editor. Was der Editor hören lässt, wird auf den Ausgang addiert.
/// </summary>
public sealed class AraMonitorSource(IAraSession session) : IPreviewSource
{
    /// <summary>So oft erfährt das Plugin während der Wiedergabe eine neue Stelle (Sekunden).</summary>
    public const double PositionUpdateSeconds = 0.04;

    private Mapping? _mapping;
    private long _lastSample;
    private long _reportedSample = -1;
    private long _framesSinceReport;

    /// <summary>Setzt die Lage der Aufnahme im Stück (UI-Thread); leere Stützstellen = unbekannt.</summary>
    public void SetMapping(double clipStartBeat, double lengthBeats, double[] fileSeconds)
        => Volatile.Write(ref _mapping, fileSeconds.Length >= 2 && lengthBeats > 0 ? new Mapping(clipStartBeat, lengthBeats, fileSeconds) : null);

    /// <summary>Stelle in der Aufnahme (Sekunden) zu einem Schlag im Stück; null außerhalb des Clips.</summary>
    public double? FileSecondsAt(double beat)
    {
        Mapping? mapping = Volatile.Read(ref _mapping);
        if (mapping is null)
        {
            return null;
        }

        double relative = beat - mapping.ClipStartBeat;
        if (relative < 0.0 || relative >= mapping.LengthBeats)
        {
            return null;
        }

        double at = relative / mapping.LengthBeats * (mapping.FileSeconds.Length - 1);
        int index = Math.Min((int)at, mapping.FileSeconds.Length - 2);
        double fraction = at - index;
        return mapping.FileSeconds[index] + ((mapping.FileSeconds[index + 1] - mapping.FileSeconds[index]) * fraction);
    }

    /// <inheritdoc />
    public void Render(Span<float> left, Span<float> right, in ProcessContext context)
    {
        long sample = _lastSample;
        if (FileSecondsAt(context.StartBeat) is double seconds)
        {
            sample = (long)(seconds * context.SampleRate);
        }

        _lastSample = sample;
        double tempo = context.TempoBeatsPerMinute;

        // Während der Wiedergabe nur etwa 25-mal je Sekunde eine neue Stelle melden statt in jedem Block: Jede neue
        // Stelle lässt das Plugin seine Anzeige neu zeichnen, und bei über 100 Blöcken je Sekunde kam seine Oberfläche
        // sonst kaum noch zum Bedienen. Sprünge (Schleife, Klick in die Zeitleiste) und Stillstand gehen sofort durch.
        long expected = _reportedSample + _framesSinceReport;
        bool isJump = _reportedSample < 0 || Math.Abs(sample - expected) > left.Length * 2L;
        if (!context.IsPlaying || isJump || _framesSinceReport >= PositionUpdateSeconds * context.SampleRate)
        {
            _reportedSample = sample;
            _framesSinceReport = 0;
        }

        _framesSinceReport += left.Length;
        sample = _reportedSample;

        // Das Plugin bekommt die Stelle, aber nie „läuft“: Den Klang des Clips spielt AF.MIXER selbst (das gerechnete
        // Ergebnis); die Editor-Instanz lässt nur das Anspielen beim Bearbeiten hören. Mit „läuft“ blieb Melodyne
        // nach wenigen Sekunden in seinem Rechenaufruf stehen (Abnahme 123/124).
        session.ProcessLive(left, right, new PluginTransport(tempo, sample / context.SampleRate * tempo / 60.0, sample, false, 4, 4));
    }

    private sealed record Mapping(double ClipStartBeat, double LengthBeats, double[] FileSeconds);
}

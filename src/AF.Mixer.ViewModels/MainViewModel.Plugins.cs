using System.Collections.Concurrent;
using AF.Mixer.Engine.Playback;
using AF.Mixer.Model;
using AF.Mixer.PluginInterop;
using AF.Mixer.Plugins;
using AF.Mixer.ViewModels.Assist;
using AF.Mixer.ViewModels.Devices;
using AF.Mixer.ViewModels.Editing;
using AF.Mixer.ViewModels.PluginBrowser;
using AF.Mixer.ViewModels.Settings;
using CommunityToolkit.Mvvm.Input;

namespace AF.Mixer.ViewModels;

/// <summary>
/// Etappe 9b: VST3- und CLAP-Plugins. Jede Instanz läuft in einem eigenen Prozess (Sandbox); stürzt ein Plugin ab,
/// wird nur seine Spur kurz stumm und das Plugin mit seinem Zustand neu gestartet.
/// </summary>
public sealed partial class MainViewModel
{
    private readonly ConcurrentQueue<PluginInstanceEvent> _pluginEvents = new();
    private CancellationTokenSource? _pluginScanCancellation;
    private string _pluginScanText = string.Empty;
    private bool _isPluginScanRunning;
    private string _vst2NoticeText = string.Empty;
    private bool _isPluginRuntimeInstalled;

    // Die Meldungen der Plugins kommen über ein statisches Ereignis: beim Beenden abmelden, sonst bliebe dieses Objekt
    // (mit Engine und allen Instrumenten) für immer im Speicher.
    private EventHandler<PluginInstanceEvent>? _pluginInstanceEventHandler;

    /// <summary>Reiter „Plugins“ im Browser.</summary>
    public PluginBrowserViewModel Plugins { get; private set; } = null!;

    /// <summary>„142 VST3 · 12 CLAP geprüft …“ bzw. Ergebnis der letzten Prüfung.</summary>
    public string PluginScanText
    {
        get => _pluginScanText;
        private set
        {
            if (SetProperty(ref _pluginScanText, value))
            {
                Plugins?.RaiseScanChanged();
            }
        }
    }

    /// <summary>Prüfung läuft.</summary>
    public bool IsPluginScanRunning
    {
        get => _isPluginScanRunning;
        private set
        {
            if (SetProperty(ref _isPluginScanRunning, value))
            {
                Plugins?.RaiseScanChanged();
                ScanPluginsCommand.NotifyCanExecuteChanged();
                RescanAllPluginsCommand.NotifyCanExecuteChanged();
                CancelPluginScanCommand.NotifyCanExecuteChanged();
            }
        }
    }

    /// <summary>Neue und geänderte Plugins prüfen.</summary>
    public IAsyncRelayCommand ScanPluginsCommand { get; private set; } = null!;

    /// <summary>Alle Plugins neu prüfen.</summary>
    public IAsyncRelayCommand RescanAllPluginsCommand { get; private set; } = null!;

    /// <summary>Prüfung abbrechen.</summary>
    public IRelayCommand CancelPluginScanCommand { get; private set; } = null!;

    /// <summary>Durchsuchte Ordner (Standard und eigene).</summary>
    public IReadOnlyList<string> PluginSearchFolders => [.. (_settings.UseStandardPluginFolders
            ? PluginScanner.DefaultFolders(PluginFormat.Vst3).Concat(PluginScanner.DefaultFolders(PluginFormat.Clap))
            : []).Concat(_settings.PluginFolders).Distinct(StringComparer.OrdinalIgnoreCase)];

    /// <summary>Dateien, die beim Prüfen Probleme hatten (abgestürzt, Zeitüberschreitung, kein Plugin).</summary>
    public IReadOnlyList<PluginProblemViewModel> PluginProblems => [.. PluginRuntime.Registry.Files
        .Where(file => file.ProblemKind.Length > 0)
        .Select(file => new PluginProblemViewModel(Path.GetFileName(file.Path), file.Path, ProblemText(file)))];

    // Art des Problems in Worten und dahinter der genaue Grund (Fehlermeldung, Absturzcode).
    private string ProblemText(PluginFileRecord file)
    {
        string kindText = _localizationService["PluginProblem_" + file.ProblemKind];
        bool hasKindText = kindText.Length > 0 && !kindText.Contains("PluginProblem_", StringComparison.Ordinal);
        bool hasDetail = file.Problem.Length > 0 && !string.Equals(file.Problem, file.ProblemKind, StringComparison.OrdinalIgnoreCase);
        return (hasKindText, hasDetail) switch
        {
            (true, true) => kindText + " " + file.Problem,
            (true, false) => kindText,
            _ => file.Problem,
        };
    }

    /// <summary>Es gibt Probleme beim Prüfen.</summary>
    public bool HasPluginProblems => _isPluginRuntimeInstalled && PluginRuntime.Registry.Files.Any(file => file.ProblemKind.Length > 0);

    /// <summary>Sucht VST2-Plugins (im Hintergrund) und setzt den Hinweis.</summary>
    public async Task RefreshVst2NoticeAsync()
    {
        IReadOnlyList<string> vst2Files = await Task.Run(PluginScanner.FindVst2Files).ConfigureAwait(true);
        Vst2NoticeText = vst2Files.Count == 0 ? string.Empty : string.Format(
            _localizationService.CurrentCulture, _localizationService["Plugins_Vst2Found"], vst2Files.Count,
            string.Join(", ", vst2Files.Take(3).Select(Path.GetFileNameWithoutExtension)) + (vst2Files.Count > 3 ? " …" : string.Empty));
    }

    /// <summary>Hinweis auf gefundene VST2-Plugins (werden nicht geladen); leer = keine.</summary>
    public string Vst2NoticeText
    {
        get => _vst2NoticeText;
        private set
        {
            if (SetProperty(ref _vst2NoticeText, value))
            {
                OnPropertyChanged(nameof(HasVst2Notice));
                Plugins.RaiseScanChanged();
            }
        }
    }

    /// <summary>True, wenn VST2-Plugins gefunden wurden.</summary>
    public bool HasVst2Notice => _vst2NoticeText.Length > 0;

    /// <summary>Instrument-Plugins nach Hersteller (für „Spur hinzufügen“ und „Instrument wechseln“).</summary>
    public static IReadOnlyList<Menus.MenuEntryViewModel> PluginInstrumentEntries(Action<PluginDescription> choose)
        => [.. PluginRuntime.Registry.Plugins.Where(plugin => plugin.Kind == PluginKind.Instrument)
            .GroupBy(plugin => plugin.Vendor.Length > 0 ? plugin.Vendor : "—")
            .OrderBy(group => group.Key, StringComparer.CurrentCultureIgnoreCase)
            .Select(group => Menus.MenuEntryViewModel.Submenu(group.Key, [.. group
                .OrderBy(plugin => plugin.Name, StringComparer.CurrentCultureIgnoreCase)
                .Select(plugin => Menus.MenuEntryViewModel.Item(plugin.Name + " (" + (plugin.Format == PluginFormat.Clap ? "CLAP" : "VST3") + ")", new RelayCommand(() => choose(plugin))))]))];

    /// <summary>Plugin-Host liegt neben AF.MIXER.</summary>
    public bool IsPluginHostAvailable => _isPluginRuntimeInstalled && PluginHostLocator.IsAvailable;

    private string PluginCachePath => _settingsStore is JsonFileSettingsStore
        ? Path.Combine(Path.GetDirectoryName(JsonFileSettingsStore.DefaultFilePath)!, "plugins.json")
        : string.Empty;

    /// <summary>Fügt ein Plugin einer Spur hinzu: Effekt in die Kette, Instrument ersetzt das Instrument der Spur.</summary>
    public void AddPluginToTrack(PluginDescription plugin, TrackViewModel? track)
    {
        ArgumentNullException.ThrowIfNull(plugin);
        if (plugin.Kind == PluginKind.Instrument)
        {
            if (track is null || track.IsAudioTrack)
            {
                AddPluginTrack(plugin);
                return;
            }

            _ = track.ApplySoundAsync(new TrackSoundState(InstrumentKind.Plugin, plugin.Key, string.Empty, string.Empty, 0), "Edit_ChangeInstrument");
            StatusText = string.Format(_localizationService.CurrentCulture, _localizationService["Plugins_StatusInstrument"], plugin.Name, track.Name);
            return;
        }

        if (track is null || _devices?.TargetFor(track) is not DeviceTargetViewModel target)
        {
            return;
        }

        AddPluginEffect(target, plugin);
        StatusText = string.Format(_localizationService.CurrentCulture, _localizationService["Plugins_StatusEffect"], plugin.Name, track.Name);
    }

    private EffectChainLibrary? _effectChains;

    /// <summary>Eigene Effekte und Effektketten (Dateien im Arbeitsordner unter Presets\Effekte).</summary>
    public EffectChainLibrary EffectChains => _effectChains ??= new EffectChainLibrary(() => Path.Combine(ProjectsFolder, "Presets", "Effekte"));

    /// <summary>Hängt eine gespeicherte Kette an die Kette einer Spur.</summary>
    /// <returns>True, wenn Effekte eingefügt wurden.</returns>
    public bool AddEffectChainToTrack(EffectChainPreset chain, TrackViewModel? track)
    {
        ArgumentNullException.ThrowIfNull(chain);
        return track is not null && _devices?.TargetFor(track) is { } target && AddEffectChain(chain, target);
    }

    /// <summary>Hängt eine gespeicherte Kette an eine Kette (Spur, Bus, Master).</summary>
    /// <returns>True, wenn Effekte eingefügt wurden.</returns>
    public bool AddEffectChain(EffectChainPreset chain, DeviceTargetViewModel target)
    {
        ArgumentNullException.ThrowIfNull(chain);
        ArgumentNullException.ThrowIfNull(target);
        if (_devices is null || _devices.AddEffects(target, chain.Effects) == 0)
        {
            return false;
        }

        _devices.SelectedTarget = target;
        StatusText = string.Format(_localizationService.CurrentCulture, _localizationService["Chains_StatusAdded"], chain.Name, target.Name);
        return true;
    }

    /// <summary>Effekt-Plugin in eine Kette (Spur, Bus, Master).</summary>
    public void AddPluginEffect(DeviceTargetViewModel target, PluginDescription plugin)
    {
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(plugin);
        _devices?.AddEffect(target, PluginParameters.KindFor(plugin));
        if (_devices is not null)
        {
            _devices.SelectedTarget = target;
        }
    }

    /// <summary>Instrument-Plugin als neue Spur.</summary>
    public void AddPluginTrack(PluginDescription plugin)
    {
        ArgumentNullException.ThrowIfNull(plugin);
        if (plugin.Kind != PluginKind.Instrument)
        {
            return;
        }

        using Model.SlowStepScope slow = Model.DiagnosticsLog.IsEnabled ? new("AddPluginTrack " + plugin.Name, System.Diagnostics.Stopwatch.GetTimestamp()) : default;
        TrackDefinition newTrack = PluginRuntime.CreateTrackDefinition(plugin);
        int sameCount = _project.Tracks.Count(track => track.InstrumentKind == InstrumentKind.Plugin && track.PresetIdentifier == plugin.Key);
        if (sameCount > 0)
        {
            newTrack.Name = $"{plugin.Name} {sameCount + 1}";
        }

        TrackViewModel? added = AddNewTrackDefinition(newTrack);
        StatusText = _localizationService["Status_TrackAdded"] + " " + newTrack.Name;
        if (added is not null)
        {
            OpenWindowOfNewTrack(added);
        }
    }

    /// <summary>Legt eine Plugin-Datei aus dem Explorer ab: prüfen, in die Liste aufnehmen, der Spur hinzufügen.</summary>
    public async Task AddPluginFileAsync(string path, TrackViewModel? track)
    {
        PluginFormat format = path.EndsWith(".clap", StringComparison.OrdinalIgnoreCase) ? PluginFormat.Clap : PluginFormat.Vst3;
        StatusText = string.Format(_localizationService.CurrentCulture, _localizationService["Plugins_CheckingFile"], Path.GetFileName(path));
        PluginFileRecord record = await PluginScanner.ScanFileAsync(format, path, CancellationToken.None).ConfigureAwait(true);
        if (record.Plugins.Count == 0)
        {
            StatusText = string.Format(_localizationService.CurrentCulture, _localizationService["Plugins_FileFailed"], Path.GetFileName(path));
            return;
        }

        PluginRuntime.Registry.Add(record);
        SavePluginCache();
        Plugins.Refresh();
        RaisePluginMenusChanged();
        AddPluginToTrack(record.Plugins[0], track ?? SelectedTrack);
    }

    /// <summary>True, wenn eine Datei ein Plugin ist (Ablegen aus dem Explorer).</summary>
    public static bool IsPluginFile(string path)
        => path.EndsWith(".vst3", StringComparison.OrdinalIgnoreCase) || path.EndsWith(".clap", StringComparison.OrdinalIgnoreCase);

    /// <summary>Menü „Plugin hinzufügen“ für eine Kette (Effekte nach Hersteller).</summary>
    public IReadOnlyList<Menus.MenuEntryViewModel> PluginEffectMenu(DeviceTargetViewModel target)
        => [.. PluginRuntime.Registry.Plugins.Where(plugin => plugin.Kind == PluginKind.Effect)
            .GroupBy(plugin => plugin.Vendor.Length > 0 ? plugin.Vendor : "—")
            .OrderBy(group => group.Key, StringComparer.CurrentCultureIgnoreCase)
            .Select(group => Menus.MenuEntryViewModel.Submenu(group.Key, [.. group.Select(plugin => Menus.MenuEntryViewModel.Item(plugin.Name, new RelayCommand(() => AddPluginEffect(target, plugin))))]))];

    /// <summary>Menü „Instrument-Plugin“ (neue Spur).</summary>
    public IReadOnlyList<Menus.MenuEntryViewModel> PluginInstrumentMenu => PluginInstrumentEntries(AddPluginTrack);

    /// <summary>Prüft die Plugin-Ordner.</summary>
    public async Task ScanPluginsAsync(bool force)
    {
        if (_isPluginScanRunning || !PluginHostLocator.IsAvailable)
        {
            PluginScanText = PluginHostLocator.IsAvailable ? PluginScanText : _localizationService["Plugins_HostMissing"];
            return;
        }

        _pluginScanCancellation = new CancellationTokenSource();
        IsPluginScanRunning = true;
        Plugins.Refresh();
        PluginScanText = _localizationService["Plugins_Scanning"];
        Progress<PluginScanProgress> progress = new(report => PluginScanText = string.Format(
            _localizationService.CurrentCulture, _localizationService["Plugins_ScanProgress"], report.Vst3Count, report.ClapCount, report.Total, report.CurrentName));

        // Fertige Dateien gleich anbieten: Eine Datei mit Hunderten Plugins (WaveShell) prüft minutenlang.
        Progress<PluginFileRecord> fileScanned = new(record =>
        {
            if (_isPluginScanRunning)
            {
                PluginRuntime.Registry.Add(record);
                Plugins.Refresh();
            }
        });
        try
        {
            IReadOnlyList<PluginFileRecord> files = await PluginScanner.ScanAsync(PluginSearchFolders, PluginRuntime.Registry.Files, force, progress, _pluginScanCancellation.Token, fileScanned).ConfigureAwait(true);
            await RefreshVst2NoticeAsync().ConfigureAwait(true);
            HashSet<string> missingBefore = MissingPluginKeys();
            PluginRuntime.Registry.Replace(files);
            SavePluginCache();
            int problemCount = files.Count(file => file.ProblemKind.Length > 0);
            PluginScanText = string.Format(_localizationService.CurrentCulture, _localizationService["Plugins_ScanDone"],
                files.Count(file => file.Format == PluginFormat.Vst3), files.Count(file => file.Format == PluginFormat.Clap), PluginRuntime.Registry.Plugins.Count, problemCount);

            // Bisher fehlende Plugins des Projekts sind jetzt da: Projekt neu aufbauen, damit sie klingen.
            if (missingBefore.Count > 0 && missingBefore.Any(key => PluginRuntime.Registry.Find(key) is not null))
            {
                RebuildProjectKeepingView(Math.Max(0, Tracks.IndexOf(SelectedTrack!)));
            }
        }
        catch (OperationCanceledException)
        {
            PluginScanText = _localizationService["Plugins_ScanCancelled"];

            // Schon Geprüftes behalten: Die nächste Suche macht dort weiter.
            SavePluginCache();
        }
        finally
        {
            IsPluginScanRunning = false;
            Plugins.Refresh();
            RaisePluginMenusChanged();
            OnPropertyChanged(nameof(PluginProblems));
            OnPropertyChanged(nameof(HasPluginProblems));
            _pluginScanCancellation?.Dispose();
            _pluginScanCancellation = null;
        }
    }

    /// <summary>Plugin-Schlüssel des Projekts, die nicht in der Liste stehen.</summary>
    public HashSet<string> MissingPluginKeys()
    {
        HashSet<string> keys = new(StringComparer.OrdinalIgnoreCase);
        if (_project is null)
        {
            // Beim Start kann die Suche fertig sein, bevor das erste Projekt geladen ist.
            return keys;
        }

        foreach (EffectDefinition effect in AllEffectDefinitions())
        {
            if (PluginRuntime.KeyFromKind(effect.Kind) is string key && PluginRuntime.Registry.Find(key) is null)
            {
                keys.Add(key);
            }
        }

        foreach (TrackDefinition track in _project.Tracks.Where(track => track.InstrumentKind == InstrumentKind.Plugin))
        {
            if (PluginRuntime.Registry.Find(track.PresetIdentifier) is null)
            {
                keys.Add(track.PresetIdentifier);
            }
        }

        return keys;
    }

    /// <summary>Öffnet die eigene Oberfläche eines Plugins (Effekt- oder Spurkennung).</summary>
    public bool OpenPluginEditor(Guid ownerKey, string title)
    {
        if (PluginRuntime.SandboxFor(ownerKey) is not PluginSandbox sandbox)
        {
            return false;
        }

        bool isOpen = sandbox.OpenEditor(title);
        StatusText = AF.Mixer.ViewModels.Devices.InstrumentCardViewModel.PluginEditorResultText(_localizationService, sandbox.Plugin.Name, isOpen, sandbox.LastEditorError);

        return isOpen;
    }

    /// <summary>Stellt eine Meldung ein (sonst tut das die Plugin-Anbindung; für Tests öffentlich).</summary>
    public void QueuePluginEvent(PluginInstanceEvent pluginEvent) => _pluginEvents.Enqueue(pluginEvent);

    /// <summary>
    /// Ab so vielen verschiedenen Parametern eines Plugins in einem Bild gilt die Änderung als Ganzes (Preset-Wechsel in
    /// der Plugin-Oberfläche): Die Werte werden übernommen, aber nicht einzeln als Rückgängig-Schritt und „zuletzt bewegt“ geführt.
    /// </summary>
    public const int PluginBulkEditThreshold = 24;

    /// <summary>
    /// Holt Meldungen der Plugins in den UI-Thread (einmal pro Bild und in Tests direkt). Reglerbewegungen aus der
    /// Plugin-Oberfläche kommen dicht an dicht (hunderte je Sekunde): Je Bild zählt nur der letzte Wert jedes Parameters,
    /// und je Plugin wird einmal aktualisiert – sonst käme die Oberfläche mit dem Nachzeichnen nicht hinterher.
    /// </summary>
    public void ProcessPluginEvents()
    {
        if (_pluginEvents.IsEmpty)
        {
            return;
        }

        Dictionary<Guid, Dictionary<uint, double>>? edits = null;
        HashSet<Guid>? valueTexts = null;
        while (_pluginEvents.TryDequeue(out PluginInstanceEvent? pluginEvent))
        {
            switch (pluginEvent.Kind)
            {
                case PluginInstanceEventKind.ParameterEdited:
                    if (pluginEvent.Gesture.Length == 0)
                    {
                        edits ??= [];
                        if (!edits.TryGetValue(pluginEvent.OwnerKey, out Dictionary<uint, double>? values))
                        {
                            edits[pluginEvent.OwnerKey] = values = [];
                        }

                        values[pluginEvent.ParameterId] = pluginEvent.Value;
                    }

                    break;
                case PluginInstanceEventKind.Crashed:
                    StatusText = string.Format(_localizationService.CurrentCulture, _localizationService["Plugins_Crashed"], pluginEvent.PluginName);
                    RefreshDoctor();
                    break;
                case PluginInstanceEventKind.Restarted:
                    StatusText = string.Format(_localizationService.CurrentCulture, _localizationService["Plugins_Restarted"], pluginEvent.PluginName);
                    _playbackEngine?.RefreshLatencyCompensation();
                    RefreshDoctor();
                    break;
                case PluginInstanceEventKind.EditorClosed:
                    _devices?.RefreshPluginState(pluginEvent.OwnerKey);
                    break;
                case PluginInstanceEventKind.DescriptionChanged:
                    _playbackEngine?.RefreshLatencyCompensation();
                    _devices?.RefreshPluginState(pluginEvent.OwnerKey);
                    break;
                case PluginInstanceEventKind.ValueTextsArrived:
                    (valueTexts ??= []).Add(pluginEvent.OwnerKey);
                    break;
            }
        }

        if (edits is not null)
        {
            foreach ((Guid ownerKey, Dictionary<uint, double> values) in edits)
            {
                ApplyPluginEdits(ownerKey, values);
            }
        }

        if (valueTexts is not null)
        {
            foreach (Guid ownerKey in valueTexts)
            {
                _devices?.RefreshPluginValueTexts(ownerKey);
            }
        }
    }

    private void InitializePlugins()
    {
        Plugins = new PluginBrowserViewModel(this, _localizationService);
        ScanPluginsCommand = new AsyncRelayCommand(() => ScanPluginsAsync(force: false), () => !_isPluginScanRunning);
        RescanAllPluginsCommand = new AsyncRelayCommand(() => ScanPluginsAsync(force: true), () => !_isPluginScanRunning);
        CancelPluginScanCommand = new RelayCommand(() => _pluginScanCancellation?.Cancel(), () => _isPluginScanRunning);
        if (!_isPluginRuntimeInstalled)
        {
            _isPluginRuntimeInstalled = true;
            PluginRuntime.Install();
            _pluginInstanceEventHandler = (_, pluginEvent) =>
            {
                _pluginEvents.Enqueue(pluginEvent);

                // Reglerbewegungen und Wert-Texte holt der Bild-Takt ab (ProcessPluginEvents in RefreshFromEngine) – ein
                // eigener Aufruf im UI-Thread je Meldung würde ihn beim Ziehen eines Reglers fluten. Seltenes sofort.
                if (pluginEvent.Kind is not (PluginInstanceEventKind.ParameterEdited or PluginInstanceEventKind.ValueTextsArrived))
                {
                    _dialogService.RunOnUiThread(ProcessPluginEvents);
                }
            };
            PluginRuntime.InstanceEvent += _pluginInstanceEventHandler;
        }

        if (PluginCachePath.Length > 0)
        {
            PluginRuntime.Registry.Load(PluginCachePath);
            Plugins.Refresh();

            // Einen Sandbox-Prozess vorab starten: das erste Plugin lädt dann ohne Wartezeit für den Prozessstart.
            PluginRuntime.PrewarmHost();
            if (_settings.ScanPluginsOnStart && PluginHostLocator.IsAvailable)
            {
                _ = ScanPluginsAsync(force: false);
            }
            else
            {
                _ = RefreshVst2NoticeAsync();
            }
        }

        PluginScanText = PluginRuntime.Registry.Plugins.Count > 0
            ? string.Format(_localizationService.CurrentCulture, _localizationService["Plugins_Ready"], PluginRuntime.Registry.Plugins.Count)
            : _localizationService[PluginHostLocator.IsAvailable ? "Plugins_NotScanned" : "Plugins_HostMissing"];
    }

    private void SavePluginCache()
    {
        if (PluginCachePath.Length > 0)
        {
            PluginRuntime.Registry.Save(PluginCachePath);
        }
    }

    private void RaisePluginMenusChanged()
    {
        OnPropertyChanged(nameof(AddInstrumentMenu));
        OnPropertyChanged(nameof(PluginInstrumentMenu));
        OnPropertyChanged(nameof(AddTrackMenu));
        foreach (TrackViewModel track in Tracks)
        {
            track.SoundMenu = BuildSoundMenu(track);
            track.HeaderMenu = BuildTrackHeaderMenu(track);
        }

        RebuildMainMenu();
        _devices?.RefreshAddEffectMenus();
    }

    private IEnumerable<EffectDefinition> AllEffectDefinitions()
        => _project.Tracks.SelectMany(track => track.Effects)
            .Concat(_project.ReturnBuses.SelectMany(bus => bus.Effects))
            .Concat(_project.GroupBuses.SelectMany(bus => bus.Effects))
            .Concat(_project.MasterEffects);

    // Änderungen in der Plugin-Oberfläche (je Parameter der letzte Wert dieses Bilds): wie ein Dreh am AF.MIXER-Regler
    // (Rückgängig, „zuletzt bewegt“). Sehr viele Parameter auf einmal = Preset-Wechsel im Plugin: nur übernehmen.
    private void ApplyPluginEdits(Guid ownerKey, Dictionary<uint, double> values)
    {
        bool isBulk = values.Count > PluginBulkEditThreshold;
        List<KeyValuePair<string, double>> changes = [.. values.Select(pair => KeyValuePair.Create(pair.Key.ToString(CultureInfo.InvariantCulture), pair.Value))];
        if (AllEffectDefinitions().FirstOrDefault(effect => effect.Identifier == ownerKey) is EffectDefinition effectDefinition)
        {
            if (isBulk)
            {
                _devices?.AdoptPluginValues(effectDefinition, changes);
            }
            else
            {
                foreach ((string parameterKey, double value) in changes)
                {
                    _devices?.ChangeParameter(effectDefinition, parameterKey, value);
                }

                _devices?.NotePluginParametersTouched(effectDefinition.Identifier, [.. changes.Select(change => change.Key)]);
            }

            markEdited();
            return;
        }

        if (Tracks.FirstOrDefault(track => track.Runtime.Definition.Identifier == ownerKey) is TrackViewModel track
            && _devices?.TargetFor(track)?.InstrumentCard is InstrumentCardViewModel card)
        {
            card.ChangeMacrosFromPlugin(changes, isBulk);
            markEdited();
        }
    }

    // Smart Doctor: abgestürzte, aufgegebene und fehlende Plugins.
    private void AddPluginIssues(List<DoctorIssue> issues, CultureInfo culture)
    {
        foreach ((Guid owner, PluginSandbox sandbox) in PluginInstancePool.Snapshot())
        {
            if (!sandbox.IsCrashed)
            {
                continue;
            }

            if (sandbox.HasGivenUp)
            {
                issues.Add(new DoctorIssue("pluginCrash", "pluginGivenUp:" + owner, string.Format(culture, _localizationService["Doctor_PluginGivenUp"], sandbox.Plugin.Name),
                    _localizationService["Doctor_PluginRetry"], () => RebuildProjectKeepingView(Math.Max(0, SelectedTrack is null ? 0 : Tracks.IndexOf(SelectedTrack))), 65));
            }
            else
            {
                issues.Add(new DoctorIssue("pluginCrash", "pluginCrash:" + owner, string.Format(culture, _localizationService["Doctor_PluginCrashed"], sandbox.Plugin.Name), string.Empty, null, 60));
            }
        }

        HashSet<string> missing = MissingPluginKeys();
        if (missing.Count > 0)
        {
            issues.Add(new DoctorIssue("missingPlugin", "missingPlugin:" + missing.Count.ToString(CultureInfo.InvariantCulture), string.Format(culture, _localizationService["Doctor_MissingPlugins"], missing.Count),
                _localizationService["Doctor_ScanPlugins"], () => ScanPluginsCommand.Execute(null), 24));
        }
    }
}

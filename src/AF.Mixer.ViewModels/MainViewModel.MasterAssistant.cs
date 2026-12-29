using AF.Mixer.Engine.Audio;
using AF.Mixer.Model;
using AF.Mixer.ViewModels.Assist;
using AF.Mixer.ViewModels.Projects;
using CommunityToolkit.Mvvm.Input;

namespace AF.Mixer.ViewModels;

/// <summary>
/// Etappe 17: Master-Assistent. Während der Vorschlag angehört wird, stehen seine Geräte vorläufig vorne in der
/// Summen-Kette (ohne Rückgängig-Schritt); „Übernehmen“ macht daraus einen Strukturschritt, „Abbrechen“ stellt den
/// vorigen Zustand wieder her.
/// </summary>
public sealed partial class MainViewModel
{
    private readonly List<EffectDefinition> _masterPreviewEffects = [];
    private readonly Dictionary<EffectDefinition, bool> _masterPreviewBypassBefore = new(ReferenceEqualityComparer.Instance);
    private bool _masterPreviewBypassesExisting;

    /// <summary>Öffnet den Master-Assistenten.</summary>
    public IRelayCommand OpenMasterAssistantCommand { get; private set; } = null!;

    /// <summary>Der offene Master-Assistent (null ohne).</summary>
    public MasterAssistantViewModel? MasterAssistant { get; private set; }

    /// <summary>
    /// Vorhandene Geräte der Summe, wie sie nach dem Übernehmen hinter dem Vorschlag stünden: ohne Vorschau und ohne
    /// frühere Geräte des Assistenten, von ihm umgangene wieder eingeschaltet (Kopien).
    /// </summary>
    internal IReadOnlyList<EffectDefinition> ExistingMasterDevices
    {
        get
        {
            MasterAssistantSettings? previous = _project.MasterAssistant;
            return [.. _project.MasterEffects
                .Where(effect => !_masterPreviewEffects.Contains(effect) && previous?.EffectIdentifiers.Contains(effect.Identifier) != true)
                .Select(effect =>
                {
                    EffectDefinition copy = effect.Clone();
                    bool wasBypassed = _masterPreviewBypassBefore.TryGetValue(effect, out bool before) ? before : effect.IsBypassed;
                    copy.IsBypassed = wasBypassed && previous?.BypassedIdentifiers.Contains(effect.Identifier) != true;
                    return copy;
                })
                .Where(effect => !effect.IsBypassed)];
        }
    }

    /// <summary>
    /// Geräte der Summe, die im Vergleich „Original“ zu hören sind: der Stand vor der Vorschau samt früherer Geräte des
    /// Assistenten, ohne umgangene (Kopien).
    /// </summary>
    internal IReadOnlyList<EffectDefinition> OriginalMasterDevices
        => [.. _project.MasterEffects
            .Where(effect => !_masterPreviewEffects.Contains(effect)
                && !(_masterPreviewBypassBefore.TryGetValue(effect, out bool wasBypassed) ? wasBypassed : effect.IsBypassed))
            .Select(effect =>
            {
                EffectDefinition copy = effect.Clone();
                copy.IsBypassed = false;
                return copy;
            })];

    /// <summary>Erzeugt den Assistenten mit der letzten Wahl dieses Projekts (für Tests ohne Fenster).</summary>
    public MasterAssistantViewModel CreateMasterAssistant()
    {
        MasterAssistant?.Close(applied: false);
        MasterAssistant = new MasterAssistantViewModel(this, _localizationService, _project.MasterAssistant?.Clone());
        MasterAssistant.CloseRequested += (sender, _) =>
        {
            if (ReferenceEquals(sender, MasterAssistant))
            {
                MasterAssistant = null;
            }
        };
        return MasterAssistant;
    }

    /// <summary>Kopie des Projekts ohne Summen-Kette für die Analyse (mit den Zuständen offener Plugins).</summary>
    internal ProjectDocument CreateMasterAnalysisCopy()
    {
        _playbackEngine?.CapturePluginStates();
        return MasterRendering.CopyWithMasterChain(_project, []);
    }

    /// <summary>Fragt nach einer Audiodatei.</summary>
    internal string? ChooseAudioFile(string title) => _fileDialogService.ShowOpenAudioFileDialog(title);

    /// <summary>Setzt die Geräte des Vorschlags vorläufig vorne in die Summe (ersetzt eine frühere Vorschau).</summary>
    internal void ShowMasterPreview(IReadOnlyList<EffectDefinition> suggestion, bool bypassesExisting)
    {
        ArgumentNullException.ThrowIfNull(suggestion);
        RemoveMasterPreviewEffects();
        if (_masterPreviewBypassBefore.Count == 0)
        {
            foreach (EffectDefinition effect in _project.MasterEffects)
            {
                _masterPreviewBypassBefore[effect] = effect.IsBypassed;
            }
        }

        _masterPreviewBypassesExisting = bypassesExisting;
        _masterPreviewEffects.AddRange(suggestion.Select(effect => new EffectDefinition { Kind = effect.Kind, Parameters = new Dictionary<string, double>(effect.Parameters) }));
        _project.MasterEffects.InsertRange(0, _masterPreviewEffects);
        ApplyMasterPreviewBypass(isSuggestionActive: true);
    }

    /// <summary>Vergleich: Original oder mit Vorschlag (je mit Abhör-Korrektur in dB) oder Referenz (Song stumm, Referenz in Schleife).</summary>
    internal void SetMasterPreviewMode(MasterCompareMode mode, double monitorTrimDecibels, AudioSource? reference)
    {
        ApplyMasterPreviewBypass(isSuggestionActive: mode != MasterCompareMode.Original);
        if (_playbackEngine is null)
        {
            return;
        }

        if (mode == MasterCompareMode.Reference && reference is not null)
        {
            _playbackEngine.MonitorTrimDecibels = -120.0;
            _playbackEngine.Preview.StartAudio(reference, 0, isLooping: true);
            return;
        }

        _playbackEngine.Preview.StopAudio();
        _playbackEngine.MonitorTrimDecibels = monitorTrimDecibels;
    }

    /// <summary>Beendet die Vorschau: Summe wie vorher, Abhören ohne Korrektur.</summary>
    internal void EndMasterPreview()
    {
        RemoveMasterPreviewEffects();
        foreach ((EffectDefinition effect, bool wasBypassed) in _masterPreviewBypassBefore)
        {
            effect.IsBypassed = wasBypassed;
        }

        _masterPreviewBypassBefore.Clear();
        RefreshMasterChain();
        if (_playbackEngine is not null)
        {
            _playbackEngine.Preview.StopAudio();
            _playbackEngine.MonitorTrimDecibels = 0.0;
        }
    }

    /// <summary>
    /// Übernimmt den Vorschlag als einen Rückgängig-Schritt: frühere Geräte des Assistenten werden ersetzt, von ihm
    /// umgangene wieder eingeschaltet; auf Wunsch werden die übrigen Summen-Geräte umgangen. Vorher wird ein Stand gesichert.
    /// </summary>
    internal void ApplyMasterAssistant(IReadOnlyList<EffectDefinition> suggestion, MasterAssistantSettings settings, double resultLufs)
    {
        ArgumentNullException.ThrowIfNull(suggestion);
        ArgumentNullException.ThrowIfNull(settings);
        EndMasterPreview();
        if (SnapshotProjectFilePath is string projectFilePath && IsSnapshottingEnabled)
        {
            try
            {
                _playbackEngine?.CapturePluginStates();
                ProjectSnapshots.CreateFromJson(projectFilePath, ProjectSerializer.ToFileJson(_project), ProjectSnapshotKind.Assistant, DateTime.Now);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                StatusText = _localizationService["Status_BackupFailed"] + " " + exception.Message;
            }
        }

        ChangeStructure("Edit_MasterAssistant", () =>
        {
            MasterAssistantSettings? previous = _project.MasterAssistant;
            if (previous is not null)
            {
                _project.MasterEffects.RemoveAll(effect => previous.EffectIdentifiers.Contains(effect.Identifier));
                foreach (EffectDefinition effect in _project.MasterEffects.Where(effect => previous.BypassedIdentifiers.Contains(effect.Identifier)))
                {
                    effect.IsBypassed = false;
                }
            }

            settings.BypassedIdentifiers = [];
            if (settings.BypassesExisting)
            {
                foreach (EffectDefinition effect in _project.MasterEffects.Where(effect => !effect.IsBypassed))
                {
                    effect.IsBypassed = true;
                    settings.BypassedIdentifiers.Add(effect.Identifier);
                }
            }

            List<EffectDefinition> inserted = [.. suggestion.Select(effect => new EffectDefinition { Kind = effect.Kind, Parameters = new Dictionary<string, double>(effect.Parameters) })];
            _project.MasterEffects.InsertRange(0, inserted);
            settings.EffectIdentifiers = [.. inserted.Select(effect => effect.Identifier)];
            _project.MasterAssistant = settings;
        }, () => SelectedTrackIndex);
        MasterChannel?.ResetLoudnessCommand.Execute(null);
        StatusText = string.Format(_localizationService.CurrentCulture, _localizationService["Status_MasterApplied"], suggestion.Count,
            resultLufs.ToString("0.0", _localizationService.CurrentCulture));
    }

    private void InitializeMasterAssistant()
    {
        OpenMasterAssistantCommand = new RelayCommand(OpenMasterAssistant);
    }

    private void OpenMasterAssistant()
    {
        MasterAssistantViewModel assistant = CreateMasterAssistant();
        _dialogService.ShowMasterAssistant(assistant);
        assistant.Close(applied: false);
    }

    private void RemoveMasterPreviewEffects()
    {
        if (_masterPreviewEffects.Count == 0)
        {
            return;
        }

        _project.MasterEffects.RemoveAll(effect => _masterPreviewEffects.Contains(effect));
        _masterPreviewEffects.Clear();
    }

    // Vorschlag ein (bzw. umgangen im Vergleich „Original“); die übrigen Geräte wie nach dem Übernehmen bzw. wie vorher.
    private void ApplyMasterPreviewBypass(bool isSuggestionActive)
    {
        MasterAssistantSettings? previous = _project.MasterAssistant;
        foreach (EffectDefinition effect in _project.MasterEffects)
        {
            if (_masterPreviewEffects.Contains(effect))
            {
                effect.IsBypassed = !isSuggestionActive;
                continue;
            }

            bool wasBypassed = _masterPreviewBypassBefore.TryGetValue(effect, out bool before) ? before : effect.IsBypassed;
            if (!isSuggestionActive)
            {
                effect.IsBypassed = wasBypassed;
            }
            else if (previous?.EffectIdentifiers.Contains(effect.Identifier) == true)
            {
                effect.IsBypassed = true;
            }
            else
            {
                bool isOwnBypass = previous?.BypassedIdentifiers.Contains(effect.Identifier) == true;
                effect.IsBypassed = _masterPreviewBypassesExisting || (wasBypassed && !isOwnBypass);
            }
        }

        RefreshMasterChain();
    }

    private void RefreshMasterChain()
    {
        if (_devices is not null)
        {
            _devices.RefreshChainWithoutUndo(_devices.MasterTarget);
        }
        else
        {
            _playbackEngine?.MasterEffects.Synchronize();
        }
    }
}

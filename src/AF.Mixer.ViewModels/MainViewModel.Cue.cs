using AF.Mixer.Model;

namespace AF.Mixer.ViewModels;

/// <summary>Etappe 9: Kopfhörer-Mix (Cue) auf einem zweiten Ausgangspaar.</summary>
public sealed partial class MainViewModel
{
    /// <summary>Kopfhörer-Mix eingeschaltet (startet die Audioausgabe neu, weil sich die Kanalzahl ändert).</summary>
    public bool IsCueMixEnabled
    {
        get => _project.CueMix.IsEnabled;
        set
        {
            if (_project.CueMix.IsEnabled != value)
            {
                _project.CueMix.IsEnabled = value;
                ApplyCueStructure();
            }
        }
    }

    /// <summary>True = Kopie des Masters, false = eigene Mischung.</summary>
    public bool CueFollowsMaster
    {
        get => _project.CueMix.FollowsMaster;
        set
        {
            if (_project.CueMix.FollowsMaster != value)
            {
                _project.CueMix.FollowsMaster = value;
                _playbackEngine?.RefreshCueMix();
                RaiseCueChanged();
            }
        }
    }

    /// <summary>Eigene Mischung (für Bindungen).</summary>
    public bool CueHasOwnMix
    {
        get => !CueFollowsMaster;
        set => CueFollowsMaster = !value;
    }

    /// <summary>Lautstärke des Kopfhörer-Mix in dB.</summary>
    public double CueVolumeDecibels
    {
        get => _project.CueMix.VolumeDecibels;
        set
        {
            double clamped = Math.Clamp(value, -60.0, 6.0);
            if (Math.Abs(_project.CueMix.VolumeDecibels - clamped) > 0.001)
            {
                _project.CueMix.VolumeDecibels = clamped;
                _hasUnsavedChanges = true;
                OnPropertyChanged();
                OnPropertyChanged(nameof(CueVolumeText));
            }
        }
    }

    /// <summary>Lautstärke als Text.</summary>
    public string CueVolumeText => _project.CueMix.VolumeDecibels.ToString("+0.0;−0.0;0.0", _localizationService.CurrentCulture) + " dB";

    /// <summary>Metronom im Kopfhörer.</summary>
    public bool CueIncludesMetronome
    {
        get => _project.CueMix.IncludesMetronome;
        set
        {
            if (_project.CueMix.IncludesMetronome != value)
            {
                _project.CueMix.IncludesMetronome = value;
                RaiseCueChanged();
            }
        }
    }

    /// <summary>Metronom nur im Kopfhörer.</summary>
    public bool IsMetronomeOnlyInCue
    {
        get => _project.CueMix.IsMetronomeOnlyInCue;
        set
        {
            if (_project.CueMix.IsMetronomeOnlyInCue != value)
            {
                _project.CueMix.IsMetronomeOnlyInCue = value;
                RaiseCueChanged();
            }
        }
    }

    /// <summary>Ausgangspaare ab 3/4 („Ausgang 3/4“, „Ausgang 5/6“ …) laut Gerät.</summary>
    public IReadOnlyList<string> CueOutputChoices
        => [.. Enumerable.Range(1, Math.Max(0, (_audioOutputService.OutputChannelCount / 2) - 1))
            .Select(pair => string.Format(_localizationService.CurrentCulture, _localizationService["Cue_OutputPair"], (pair * 2) + 1, (pair * 2) + 2))];

    /// <summary>Gewähltes Ausgangspaar (0 = Ausgang 3/4).</summary>
    public int SelectedCueOutputIndex
    {
        get => Math.Max(0, (_project.CueMix.FirstOutputChannel / 2) - 1);
        set
        {
            int channel = (Math.Max(0, value) + 1) * 2;
            if (value >= 0 && _project.CueMix.FirstOutputChannel != channel)
            {
                _project.CueMix.FirstOutputChannel = channel;
                ApplyCueStructure();
            }
        }
    }

    /// <summary>True, wenn das Gerät mindestens vier Ausgänge hat.</summary>
    public bool IsCueOutputAvailable => _audioOutputService.OutputChannelCount >= 4;

    /// <summary>Hinweis zum Kopfhörer-Mix (Gerät mit zu wenigen Ausgängen, Ziel, Art).</summary>
    public string CueStatusText => !IsCueOutputAvailable
        ? string.Format(_localizationService.CurrentCulture, _localizationService["Cue_NeedsMoreOutputs"], _audioOutputService.OutputChannelCount)
        : !_project.CueMix.IsEnabled
            ? _localizationService["Cue_Off"]
            : string.Format(_localizationService.CurrentCulture, _localizationService[_project.CueMix.FollowsMaster ? "Cue_StatusMaster" : "Cue_StatusOwn"], _project.CueMix.FirstOutputChannel + 1, _project.CueMix.FirstOutputChannel + 2);

    /// <summary>True, wenn die Anteile je Spur gezeigt werden (eigene Mischung).</summary>
    public bool IsCueLevelVisible => _project.CueMix.IsEnabled && !_project.CueMix.FollowsMaster;

    private void ApplyCueStructure()
    {
        _hasUnsavedChanges = true;
        RaiseCueChanged();
        if (_playbackEngine is not null && _isAudioOutputRunning)
        {
            _isAudioOutputRunning = false;
            StopAudioOutputSafely();
            StartAudio();
        }

        Routing?.Refresh();
    }

    private void RaiseCueChanged()
    {
        _hasUnsavedChanges = true;
        _playbackEngine?.RefreshCueMix();
        OnPropertyChanged(nameof(IsCueMixEnabled));
        OnPropertyChanged(nameof(CueFollowsMaster));
        OnPropertyChanged(nameof(CueHasOwnMix));
        OnPropertyChanged(nameof(CueIncludesMetronome));
        OnPropertyChanged(nameof(IsMetronomeOnlyInCue));
        OnPropertyChanged(nameof(CueOutputChoices));
        OnPropertyChanged(nameof(SelectedCueOutputIndex));
        OnPropertyChanged(nameof(IsCueOutputAvailable));
        OnPropertyChanged(nameof(CueStatusText));
        OnPropertyChanged(nameof(IsCueLevelVisible));
        Inspector.RefreshCue();
    }
}

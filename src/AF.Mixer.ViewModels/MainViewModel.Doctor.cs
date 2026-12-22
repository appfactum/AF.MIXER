using AF.Mixer.Model;
using AF.Mixer.ViewModels.Assist;
using AF.Mixer.ViewModels.Settings;

namespace AF.Mixer.ViewModels;

/// <summary>Etappe 8: Smart Doctor – erkennt Übersteuerung, Aussetzer, fehlende Dateien und (bei „Immer“) Mix-Probleme.</summary>
public sealed partial class MainViewModel
{
    private readonly Dictionary<Guid, (bool WasClipped, int Generation)> _clipGenerations = [];
    private (bool WasClipped, int Generation) _masterClipGeneration;
    private int _doctorDropoutBaseline = -1;
    private long _lastDoctorTimestamp;

    /// <summary>Smart-Doctor-Leiste.</summary>
    public SmartDoctorViewModel SmartDoctor { get; private set; } = null!;

    /// <summary>True, wenn statt der Statusmeldung der Smart Doctor zu sehen ist.</summary>
    public bool IsStatusTextVisible => !SmartDoctor.IsVisible;

    private void InitializeDoctor()
    {
        SmartDoctor = new SmartDoctorViewModel(
            kind => _dialogService.Confirm(_localizationService["Doctor_DisableTitle"], string.Format(_localizationService.CurrentCulture, _localizationService["Doctor_DisableQuestion"], _localizationService["DoctorKind_" + kind])),
            kind =>
            {
                _settings.DisabledDoctorHints.Add(kind);
                SaveSettings();
            });
        SmartDoctor.PropertyChanged += (_, eventArguments) =>
        {
            if (eventArguments.PropertyName == nameof(SmartDoctorViewModel.IsVisible))
            {
                OnPropertyChanged(nameof(IsStatusTextVisible));
            }
        };
    }

    /// <summary>Etwa zehnmal pro Sekunde: Probleme sammeln und dem Doctor melden.</summary>
    private void RefreshDoctor()
    {
        if (_playbackEngine is null || Film.FilmClock.IsFilming)
        {
            return;
        }

        long now = Stopwatch.GetTimestamp();
        // Viermal je Sekunde genügt für Übersteuerung, Aussetzer und fehlende Dateien.
        if (Stopwatch.GetElapsedTime(_lastDoctorTimestamp, now).TotalSeconds < 0.25)
        {
            return;
        }

        _lastDoctorTimestamp = now;
        if (_settings.SmartDoctor == SmartDoctorMode.Off)
        {
            if (SmartDoctor.IsVisible)
            {
                SmartDoctor.Clear();
            }

            return;
        }

        SmartDoctor.Report(CollectDoctorIssues(), _settings.DisabledDoctorHints);
    }

    private void ResetDoctor()
    {
        _doctorDropoutBaseline = -1;
        SmartDoctor.Clear();
    }

    private List<DoctorIssue> CollectDoctorIssues()
    {
        List<DoctorIssue> issues = [];
        CultureInfo culture = _localizationService.CurrentCulture;
        string timeText = FormatTime(_playbackEngine!.EstimateAudiblePositionBeats() * 60.0 / _project.TempoBeatsPerMinute, culture);
        AddPluginIssues(issues, culture);

        // Übersteuerung je Spur (nach dem Fader).
        foreach (TrackViewModel track in Tracks)
        {
            Engine.Nodes.PeakMeter meter = track.Runtime.ChannelStrip.Meter;
            Guid trackIdentifier = track.Runtime.Definition.Identifier;
            (bool wasClipped, int generation) = _clipGenerations.TryGetValue(trackIdentifier, out var state) ? state : (false, 0);
            bool isClipped = meter.HasClipped;
            if (isClipped && !wasClipped)
            {
                generation++;
            }

            _clipGenerations[trackIdentifier] = (isClipped, generation);
            if (!isClipped)
            {
                continue;
            }

            TrackViewModel clippedTrack = track;
            double positionBeats = _playbackEngine.PositionBeats;
            ClipViewModel? audioClip = track.IsAudioTrack ? track.Clips.FirstOrDefault(clip => clip.IsAudio && clip.StartBeat <= positionBeats && clip.EndBeat > positionBeats) : null;
            string actionText = _localizationService[audioClip is not null ? "Doctor_ClipGainDown" : "Doctor_VolumeDown"];
            Action action = audioClip is not null
                ? () => clippedTrack.EditClip(audioClip, definition => definition.Audio!.GainDecibels = Math.Max(-24, definition.Audio.GainDecibels - 3), "Edit_ClipGain")
                : () => AdjustTrackVolumes(new Dictionary<Guid, double> { [trackIdentifier] = -3.0 }, "Edit_DoctorFix");
            issues.Add(new DoctorIssue(
                "clip",
                "clip:" + trackIdentifier + ":" + generation.ToString(CultureInfo.InvariantCulture),
                string.Format(culture, _localizationService["Doctor_TrackClips"], track.Name, timeText),
                actionText,
                action,
                30));
        }

        // Übersteuerung im Master.
        bool isMasterClipped = _playbackEngine.Master.Meter.HasClipped;
        if (isMasterClipped && !_masterClipGeneration.WasClipped)
        {
            _masterClipGeneration.Generation++;
        }

        _masterClipGeneration.WasClipped = isMasterClipped;
        if (isMasterClipped)
        {
            issues.Add(new DoctorIssue(
                "masterClip",
                "masterClip:" + _masterClipGeneration.Generation.ToString(CultureInfo.InvariantCulture),
                string.Format(culture, _localizationService["Doctor_MasterClips"], timeText),
                _localizationService["Doctor_AllTracksDown"],
                () => AdjustTrackVolumes(_project.Tracks.ToDictionary(track => track.Identifier, _ => -3.0), "Edit_DoctorFix"),
                40));
        }

        // Eingang übersteuert (Audiospur aufnahmebereit).
        foreach (TrackViewModel track in Tracks.Where(track => track.IsAudioTrack && track.IsRecordArmed && track.Runtime.AudioNode is not null))
        {
            if (track.Runtime.AudioNode!.InputPeak >= 0.98f)
            {
                issues.Add(new DoctorIssue("inputClip", "inputClip:" + track.Runtime.Definition.Identifier, string.Format(culture, _localizationService["Doctor_InputClips"], track.Name), string.Empty, null, 50));
            }
        }

        // Aussetzer seit dem Start.
        int dropouts = _playbackEngine.Performance.OverloadCount;
        if (_doctorDropoutBaseline < 0)
        {
            _doctorDropoutBaseline = dropouts;
        }
        else if (dropouts - _doctorDropoutBaseline >= 3)
        {
            issues.Add(new DoctorIssue("dropouts", "dropouts:" + (dropouts / 10), _localizationService["Doctor_Dropouts"], _localizationService["Doctor_OpenAudioSettings"], () =>
            {
                _doctorDropoutBaseline = dropouts;
                ShowAudioSettingsCommand.Execute(null);
            }, 20));
        }

        // Fehlende Audio-Dateien.
        if (_playbackEngine.AudioLoadProblems.Count > 0)
        {
            issues.Add(new DoctorIssue("missingAudio", "missingAudio", string.Format(culture, _localizationService["Doctor_MissingAudio"], _playbackEngine.AudioLoadProblems.Count), string.Empty, null, 25));
        }

        // Mix-Vorschläge nur bei „Immer“.
        if (_settings.SmartDoctor == SmartDoctorMode.Always && TopMixSuggestion is MixSuggestionViewModel suggestion && suggestion.PrimaryCommand is not null)
        {
            issues.Add(new DoctorIssue("mix", "mix:" + suggestion.Key, suggestion.Title + ".", suggestion.PrimaryActionText, () => suggestion.PrimaryCommand.Execute(null), 5));
        }

        return issues;
    }
}

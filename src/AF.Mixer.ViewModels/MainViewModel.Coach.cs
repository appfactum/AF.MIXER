using AF.Mixer.Engine.Playback;
using AF.Mixer.Model;
using AF.Mixer.ViewModels.Assist;
using AF.Mixer.ViewModels.Editing;
using AF.Mixer.ViewModels.Loops;
using CommunityToolkit.Mvvm.Input;

namespace AF.Mixer.ViewModels;

/// <summary>Etappe 8: Coach mit vier Lernpfaden.</summary>
public sealed partial class MainViewModel
{
    private long _lastCoachTimestamp;
    private bool _hasExportedOnce;
    private bool _hasCheckedInputLevel;
    private bool _isCoachOpen;

    /// <summary>Coach mit Lernpfaden.</summary>
    public CoachViewModel Coach { get; private set; } = null!;

    /// <summary>Coach in Standard und Experte geöffnet (im Einstieg ist er immer da).</summary>
    public bool IsCoachOpen
    {
        get => _isCoachOpen;
        set
        {
            if (SetProperty(ref _isCoachOpen, value))
            {
                OnPropertyChanged(nameof(IsCoachPanelVisible));
                OnPropertyChanged(nameof(IsBrowserPanelVisible));
                OnPropertyChanged(nameof(IsCoachClosable));
                RebuildMainMenu();
            }
        }
    }

    /// <summary>True, wenn der Coach geschlossen werden kann (ab Standard).</summary>
    public bool IsCoachClosable => Complexity.Browser.IsAtLeastStandard;

    /// <summary>Coach ein-/ausblenden (ab Standard).</summary>
    public IRelayCommand ToggleCoachCommand { get; private set; } = null!;

    private void InitializeCoach()
    {
        // Lernfortschritt gehört zum Projekt: Änderungen markieren das Projekt als geändert (gespeichert wird mit ihm).
        Coach = new CoachViewModel(_localizationService, () => _project is null ? new LearningState() : _project.Learning ??= new LearningState(), MarkProjectChanged, () => _settings.OfferLearningPaths);
        ToggleCoachCommand = new RelayCommand(() => IsCoachOpen = !IsCoachOpen);
        Coach.Paths = CreateLearningPaths();
    }

    /// <summary>Etwa jede Sekunde: Schritte prüfen.</summary>
    private void RefreshCoach()
    {
        long now = Stopwatch.GetTimestamp();
        // Läuft in jedem Bild: schlichte Schleife ohne LINQ, und nur, bis der Eingangspegel einmal gestimmt hat.
        if (!_hasCheckedInputLevel)
        {
            foreach (TrackViewModel track in Tracks)
            {
                if (track.IsAudioTrack && track.IsRecordArmed && track.Runtime.AudioNode is { InputPeak: > 0.1f and < 0.98f })
                {
                    _hasCheckedInputLevel = true;
                    break;
                }
            }
        }

        if (Stopwatch.GetElapsedTime(_lastCoachTimestamp, now).TotalSeconds >= 1.0 && IsCoachPanelVisible)
        {
            _lastCoachTimestamp = now;
            Coach.Refresh();
        }
    }

    private void MarkExported()
    {
        _hasExportedOnce = true;
        Coach.Refresh();
    }

    // ===== Zustände für die Schritte =====

    private bool HasDrumMaterial()
        => _project.Tracks.Any(track => (track.IsDrumTrack() && track.Clips.Any(clip => clip.Notes.Count > 0))
            || track.Clips.Any(clip => clip.Audio?.GeneratedLoopIdentifier is string loop && (loop.StartsWith("drums.", StringComparison.Ordinal) || loop.StartsWith("perc.", StringComparison.Ordinal))));

    private bool HasLoop(string prefix)
        => _project.Tracks.Any(track => track.Clips.Any(clip => clip.Audio?.GeneratedLoopIdentifier is string loop && loop.StartsWith(prefix, StringComparison.Ordinal)));

    private bool HasChords()
    {
        int bars = Math.Max(1, (int)Math.Ceiling(_project.CalculateLengthInBeats() / MeterMap.FromProject(_project).StartBeatsPerBar));
        return AccompanimentGenerator.ChordsPerBar(_project, Math.Min(bars, 256)).DetectedBars > 0 || HasLoop("keys.") || HasLoop("pad.");
    }

    private bool HasBass()
        => _project.Tracks.Any(track => track.Clips.Any(clip => clip.Notes.Count > 0) && (track.AccompanistPart == "bass" || track.Name.Contains("bass", StringComparison.OrdinalIgnoreCase)
            || (track.InstrumentKind is InstrumentKind.MonoSynth or InstrumentKind.FmSynth && track.Clips.SelectMany(clip => clip.Notes).Average(note => note.NoteNumber) < 50)))
           || HasLoop("bass.");

    private bool HasRecording()
    {
        string[] recordingNames = [_localizationService["Clip_RecordingName"], _localizationService["Clip_AudioRecordingName"]];
        return _project.Tracks.Any(track => track.Clips.Any(clip => recordingNames.Contains(clip.Name) || (clip.Audio is { } audio && audio.GeneratedLoopIdentifier.Length == 0 && audio.Takes.Count > 0 && track.AccompanistPart.Length == 0)));
    }

    private bool HasAudioRecording() => _project.Tracks.Any(track => track.InstrumentKind == InstrumentKind.Audio && track.Clips.Any(clip => clip.Audio is { GeneratedLoopIdentifier.Length: 0 }));

    private bool IsMixAnalyzed => _mixAnalyzer.AnalyzedSeconds >= MinimumAnalyzedSeconds;

    private bool HasNoSuggestion(params MixSuggestionKind[] kinds) => IsMixAnalyzed && !_mixSuggestions.Any(suggestion => kinds.Contains(suggestion.Kind));

    private bool IsLoudnessOnTarget()
    {
        if (_playbackEngine is null)
        {
            return false;
        }

        double integrated = _playbackEngine.Master.Loudness.IntegratedLufs;
        return integrated > -69.9 && Math.Abs(integrated - _settings.LoudnessTargetLufs) <= 1.5 && _playbackEngine.Master.Loudness.MaximumTruePeakDecibels <= 0.0;
    }

    // ===== Aktionen =====

    private void PlayFromStart()
    {
        if (_playbackEngine is null)
        {
            return;
        }

        _playbackEngine.SeekToBeat(0);
        _playbackEngine.Play();
    }

    private void InsertGeneratedLoop(string identifier)
    {
        if (Browser.Loops.AllLoops.FirstOrDefault(loop => loop.Generated?.Identifier == identifier) is LoopItemViewModel loop)
        {
            Browser.Loops.AddAsNewTrackCommand.Execute(loop);
        }
    }

    /// <summary>Neue Flügel-Spur mit der bekannten Akkordfolge der Tonart (vier Takte, ganze Noten).</summary>
    private void AddChordProgressionTrack()
    {
        int beatsPerBar = MeterMap.FromProject(_project).StartBeatsPerBar;
        MidiClipDefinition clip = new() { Name = _localizationService["Coach_ChordClipName"], StartBeat = 0, LengthBeats = 4 * beatsPerBar };
        IReadOnlyList<Chord> progression = ChordTheory.SuggestProgression(_project.KeyRootPitchClass, _project.KeyIsMinor);
        for (int bar = 0; bar < 4; bar++)
        {
            foreach (int note in progression[bar % progression.Count].Voicing(60))
            {
                clip.Notes.Add(new NoteDefinition { StartBeat = bar * beatsPerBar, LengthBeats = beatsPerBar - 0.05, NoteNumber = note, Velocity = 0.7 });
            }
        }

        InstrumentKindInfo kindInfo = InstrumentCatalog.Info(InstrumentKind.Keys);
        TrackDefinition chordTrack = new()
        {
            Name = _localizationService["Coach_ChordTrackName"],
            InstrumentKind = InstrumentKind.Keys,
            PresetIdentifier = kindInfo.DefaultPresetIdentifier,
            ColorToken = kindInfo.DefaultColorToken,
            VolumeDecibels = -8.0,
            Clips = [clip],
        };
        ChangeStructure("Edit_AddChords", () => _project.Tracks.Add(chordTrack), () => _project.Tracks.Count - 1);
        StatusText = _localizationService["Status_ChordsAdded"];
    }

    private void StartRecordingOnSuitableTrack(bool preferAudio)
    {
        TrackViewModel? target = preferAudio
            ? Tracks.FirstOrDefault(track => track.IsAudioTrack)
            : Tracks.FirstOrDefault(track => track.IsRecordArmed) ?? Tracks.FirstOrDefault(track => track.IsInstrumentTrack && !track.IsDrumTrack);
        if (target is null)
        {
            if (preferAudio)
            {
                AddAudioTrack();
                target = Tracks.LastOrDefault(track => track.IsAudioTrack);
            }

            if (target is null)
            {
                return;
            }
        }

        SelectTrack(target);
        if (!IsRecording)
        {
            ToggleRecordCommand.Execute(null);
        }
    }

    private void ArmFirstAudioTrack()
    {
        if (Tracks.FirstOrDefault(track => track.IsAudioTrack) is not TrackViewModel track)
        {
            AddAudioTrack();
            track = Tracks.Last(candidate => candidate.IsAudioTrack);
        }

        SelectTrack(track);
        track.IsRecordArmed = true;
        StatusText = _localizationService["Status_LevelTest"];
    }

    private void ApplyFirstSuggestion(params MixSuggestionKind[] kinds)
    {
        if (_mixSuggestions.FirstOrDefault(suggestion => kinds.Contains(suggestion.Kind)) is MixSuggestionViewModel suggestion)
        {
            suggestion.PrimaryCommand?.Execute(null);
        }
        else
        {
            PlayFromStart();
        }
    }

    private List<LearningPathDefinition> CreateLearningPaths() =>
    [
        new("first-song", "Path_FirstSong", "Path_FirstSongHint",
        [
            new("audio", "Step_Audio", "Step_AudioHint", "Step_AudioAction", () => IsAudioRunning, () => _playbackEngine?.StartTestTone()),
            new("drums", "Step_Drums", "Step_DrumsHint", "Step_DrumsAction", HasDrumMaterial, () => InsertGeneratedLoop("drums.pop")),
            new("chords", "Step_Chords", "Step_ChordsHint", "Step_ChordsAction", HasChords, AddChordProgressionTrack),
            new("bass", "Step_Bass", "Step_BassHint", "Step_BassAction", HasBass, () => Accompanist.OpenWith([AccompanistPart.Bass])),
            new("record", "Step_RecordMelody", "Step_RecordMelodyHint", "Step_RecordAction", HasRecording, () => StartRecordingOnSuitableTrack(preferAudio: false)),
            new("mix", "Step_CheckMix", "Step_CheckMixHint", "Step_PlayAction", () => HasNoSuggestion(MixSuggestionKind.TooLoud, MixSuggestionKind.TooQuiet) && IsMixAnalyzed, PlayFromStart),
            new("export", "Step_Export", "Step_ExportHint", "Step_ExportAction", () => _hasExportedOnce, () => ExportAudioCommand.Execute(null)),
        ]),
        new("vocals", "Path_Vocals", "Path_VocalsHint",
        [
            new("microphone", "Step_Microphone", "Step_MicrophoneHint", "Step_MicrophoneAction", () => _audioOutputService.InputChannelNames.Count > 0, () => ShowAudioSettingsCommand.Execute(null)),
            new("audioTrack", "Step_AudioTrack", "Step_AudioTrackHint", "Step_AudioTrackAction", () => _project.Tracks.Any(track => track.InstrumentKind == InstrumentKind.Audio && track.AudioInputChannel >= 0), AddAudioTrack),
            new("level", "Step_Level", "Step_LevelHint", "Step_LevelAction", () => _hasCheckedInputLevel, ArmFirstAudioTrack),
            new("take", "Step_RecordVerse", "Step_RecordVerseHint", "Step_RecordAction", HasAudioRecording, () => StartRecordingOnSuitableTrack(preferAudio: true)),
        ]),
        new("loops", "Path_Loops", "Path_LoopsHint",
        [
            new("drumLoop", "Step_DrumLoop", "Step_DrumLoopHint", "Step_InsertLoopAction", () => HasLoop("drums.") || HasLoop("perc."), () => InsertGeneratedLoop("drums.pop")),
            new("bassLoop", "Step_BassLoop", "Step_BassLoopHint", "Step_InsertLoopAction", () => HasLoop("bass."), () => InsertGeneratedLoop("bass.octave")),
            new("keysLoop", "Step_KeysLoop", "Step_KeysLoopHint", "Step_InsertLoopAction", () => HasLoop("keys.") || HasLoop("pad."), () => InsertGeneratedLoop("keys.pop-chords")),
            new("leadLoop", "Step_LeadLoop", "Step_LeadLoopHint", "Step_InsertLoopAction", () => HasLoop("lead."), () => InsertGeneratedLoop("lead.trance")),
            new("listen", "Step_Listen", "Step_ListenHint", "Step_PlayAction", () => IsMixAnalyzed, PlayFromStart),
        ]),
        new("mix", "Path_Mix", "Path_MixHint",
        [
            new("playThrough", "Step_PlayThrough", "Step_PlayThroughHint", "Step_PlayAction", () => _mixAnalyzer.AnalyzedSeconds >= Math.Min(20.0, Math.Max(MinimumAnalyzedSeconds, _project.CalculateLengthInBeats() * 60.0 / _project.TempoBeatsPerMinute * 0.8)), PlayFromStart),
            new("balance", "Step_Balance", "Step_BalanceHint", "Step_ApplySuggestionAction", () => HasNoSuggestion(MixSuggestionKind.TooLoud, MixSuggestionKind.TooQuiet), () => ApplyFirstSuggestion(MixSuggestionKind.TooLoud, MixSuggestionKind.TooQuiet)),
            new("lowEnd", "Step_LowEnd", "Step_LowEndHint", "Step_ApplySuggestionAction", () => HasNoSuggestion(MixSuggestionKind.LowEndOverlap, MixSuggestionKind.Muddy), () => ApplyFirstSuggestion(MixSuggestionKind.LowEndOverlap, MixSuggestionKind.Muddy)),
            new("loudness", "Step_Loudness", "Step_LoudnessHint", "Step_GainStagingAction", IsLoudnessOnTarget, () => GainStagingCommand.Execute(null)),
            new("export", "Step_Export", "Step_ExportHint", "Step_ExportAction", () => _hasExportedOnce, () => ExportAudioCommand.Execute(null)),
        ]),
    ];
}

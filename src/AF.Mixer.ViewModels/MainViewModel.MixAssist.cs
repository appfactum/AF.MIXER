using AF.Mixer.Dsp.Effects;
using AF.Mixer.Model;
using AF.Mixer.ViewModels.Assist;
using AF.Mixer.ViewModels.Editing;
using CommunityToolkit.Mvvm.Input;

namespace AF.Mixer.ViewModels;

/// <summary>Etappe 8: Mix-Analyse mit Vorschlägen, Bewertung in Worten, Gain-Staging.</summary>
public sealed partial class MainViewModel
{
    private const double MeasureIntervalSeconds = 0.5;
    private const double SuggestionIntervalSeconds = 2.0;
    private const double MinimumAnalyzedSeconds = 4.0;

    private readonly MixAnalyzer _mixAnalyzer = new();
    private long _lastMeasureTimestamp;
    private long _lastSuggestionTimestamp;
    private IReadOnlyList<MixSuggestionViewModel> _mixSuggestions = [];

    /// <summary>Messungen je Spur (für Tests und Anzeige).</summary>
    public MixAnalyzer MixAnalyzer => _mixAnalyzer;

    /// <summary>Aktuelle Mix-Vorschläge (Mix-Check, Einstieg „Mix-Hinweise“, Smart Doctor bei „Immer“).</summary>
    public IReadOnlyList<MixSuggestionViewModel> MixSuggestions
    {
        get => _mixSuggestions;
        private set
        {
            if (SetProperty(ref _mixSuggestions, value))
            {
                OnPropertyChanged(nameof(HasMixSuggestions));
                OnPropertyChanged(nameof(TopMixSuggestion));
            }
        }
    }

    /// <summary>True mit Vorschlägen.</summary>
    public bool HasMixSuggestions => _mixSuggestions.Count > 0;

    /// <summary>Wichtigster Vorschlag (einfacher Mix im Einstieg).</summary>
    public MixSuggestionViewModel? TopMixSuggestion => _mixSuggestions.Count > 0 ? _mixSuggestions[0] : null;

    /// <summary>„Vor 4 s analysiert“ bzw. „Spiel den Song ab, dann hört der Mix-Check mit“.</summary>
    public string MixAnalysisText => _mixAnalyzer.AnalyzedSeconds < MinimumAnalyzedSeconds
        ? _localizationService["MixCheck_ListenFirst"]
        : string.Format(_localizationService.CurrentCulture, _localizationService["MixCheck_AnalyzedAgo"], Math.Max(0, (int)(DateTime.UtcNow - _mixAnalyzer.LastAnalysis).TotalSeconds));

    /// <summary>Lautheit in Worten für den einfachen Mix („Lautheit gut“).</summary>
    public string LoudnessWordText { get; private set; } = string.Empty;

    /// <summary>Gain-Staging für alle Spuren.</summary>
    public IRelayCommand GainStagingCommand { get; private set; } = null!;

    /// <summary>Messungen verwerfen und neu zuhören.</summary>
    public IRelayCommand ReanalyzeMixCommand { get; private set; } = null!;

    /// <summary>Ändert die Lautstärke mehrerer Spuren als ein Rückgängig-Schritt.</summary>
    public void AdjustTrackVolumes(IReadOnlyDictionary<Guid, double> deltaDecibels, string descriptionKey)
    {
        ArgumentNullException.ThrowIfNull(deltaDecibels);
        Dictionary<Guid, (double Before, double After)> changes = [];
        foreach ((Guid identifier, double delta) in deltaDecibels)
        {
            if (_project.Tracks.FirstOrDefault(track => track.Identifier == identifier) is TrackDefinition track)
            {
                changes[identifier] = (track.VolumeDecibels, Math.Clamp(track.VolumeDecibels + delta, -60.0, 6.0));
            }
        }

        void Apply(bool useAfter)
        {
            foreach ((Guid identifier, (double before, double after)) in changes)
            {
                if (Tracks.FirstOrDefault(track => track.Runtime.Definition.Identifier == identifier) is TrackViewModel trackViewModel)
                {
                    trackViewModel.VolumeDecibels = useAfter ? after : before;
                }
            }
        }

        Apply(true);
        UndoHistory.Record(new DelegateEdit(() => Apply(false), () => Apply(true), descriptionKey));
    }

    private void InitializeMixAssist()
    {
        GainStagingCommand = new RelayCommand(ApplyGainStaging);
        ReanalyzeMixCommand = new RelayCommand(() =>
        {
            _mixAnalyzer.Reset();
            RefreshMixSuggestions();
        });
    }

    /// <summary>Pro Bild: beim Abspielen messen, alle zwei Sekunden Vorschläge und Worte neu bilden.</summary>
    private void RefreshMixAssist()
    {
        if (_playbackEngine is null)
        {
            return;
        }

        // Nur, wenn jemand die Vorschläge sehen kann (Mixer, einfacher Mix) oder der Smart Doctor sie zeigen soll: Die
        // Analyse rechnet ein Spektrum je Spur, die Vorschläge bauen ihre Liste neu – im Hintergrund wäre das verlorene Zeit.
        if (!IsMixAssistNeeded)
        {
            return;
        }

        long now = Stopwatch.GetTimestamp();
        if (_playbackEngine.IsPlaying && Stopwatch.GetElapsedTime(_lastMeasureTimestamp, now).TotalSeconds >= MeasureIntervalSeconds)
        {
            _lastMeasureTimestamp = now;
            _mixAnalyzer.Measure(_playbackEngine, MeasureIntervalSeconds);
        }

        if (Stopwatch.GetElapsedTime(_lastSuggestionTimestamp, now).TotalSeconds >= SuggestionIntervalSeconds)
        {
            _lastSuggestionTimestamp = now;
            RefreshMixSuggestions();
        }
    }

    /// <summary>True, wenn Mix-Analyse und Vorschläge gebraucht werden (sichtbarer Mix oder Smart Doctor „Immer“).</summary>
    internal bool IsMixAssistNeeded => IsMixerVisible || IsSimpleMixVisible || _settings.SmartDoctor == Settings.SmartDoctorMode.Always;

    private void ResetMixAssist()
    {
        _mixAnalyzer.Reset();
        MixSuggestions = [];
        foreach (TrackViewModel track in Tracks)
        {
            track.MixWordText = string.Empty;
            track.MixWordState = MixCheckState.Unknown;
        }
    }

    /// <summary>Bildet Vorschläge und Bewertungen aus den Messungen.</summary>
    internal void RefreshMixSuggestions()
    {
        OnPropertyChanged(nameof(MixAnalysisText));
        RefreshLoudnessWord();
        if (_mixAnalyzer.AnalyzedSeconds < MinimumAnalyzedSeconds)
        {
            MixSuggestions = [];
            foreach (TrackViewModel track in Tracks)
            {
                track.MixWordText = _localizationService["MixWord_Unknown"];
                track.MixWordState = MixCheckState.Unknown;
            }

            return;
        }

        List<MixSuggestionViewModel> suggestions = [];
        AddLowEndSuggestion(suggestions);
        AddMuddySuggestions(suggestions);
        AddBalanceSuggestions(suggestions);
        MixSuggestions = [.. suggestions.Where(suggestion => !_ignoredSuggestionKeys.Contains(suggestion.Key)).OrderByDescending(suggestion => suggestion.Severity)];
    }

    private readonly HashSet<string> _ignoredSuggestionKeys = [];

    private void RefreshLoudnessWord()
    {
        double integrated = _playbackEngine?.Master.Loudness.IntegratedLufs ?? -70;
        double difference = integrated - _settings.LoudnessTargetLufs;
        LoudnessWordText = integrated <= -69.9
            ? string.Empty
            : _localizationService[Math.Abs(difference) <= 1.5 ? "MixWord_LoudnessGood" : difference < 0 ? "MixWord_LoudnessQuiet" : "MixWord_LoudnessLoud"];
        OnPropertyChanged(nameof(LoudnessWordText));
    }

    private static bool IsDrumTrack(TrackDefinition track) => track.IsDrumTrack() || track.AccompanistPart == "drums";

    private static bool IsBassTrack(TrackDefinition track, TrackSoundProfile profile)
        => track.AccompanistPart == "bass"
           || track.Name.Contains("bass", StringComparison.OrdinalIgnoreCase)
           || (!IsDrumTrack(track) && profile.ShareBetween(MixAnalyzer.BandFrequencies, 35, 180) > 0.5);

    private static double ExpectedOffset(TrackDefinition track) => IsDrumTrack(track) ? 2.0 : track.AccompanistPart == "pad" ? -4.0 : 0.0;

    private static IReadOnlyList<double> NormalizedSpectrum(TrackSoundProfile profile)
    {
        double maximum = Enumerable.Range(0, MixAnalyzer.BandCount).Max(profile.BandDecibels);
        return [.. Enumerable.Range(0, MixAnalyzer.BandCount).Select(band => Math.Clamp((profile.BandDecibels(band) - maximum + 48.0) / 48.0, 0.0, 1.0))];
    }

    private void AddLowEndSuggestion(List<MixSuggestionViewModel> suggestions)
    {
        IReadOnlyList<double> frequencies = MixAnalyzer.BandFrequencies;
        var measured = Tracks.Select(track => (Track: track, Profile: _mixAnalyzer.ProfileOf(track.Runtime.Definition.Identifier))).Where(entry => entry.Profile is not null).ToList();
        var kick = measured.Where(entry => IsDrumTrack(entry.Track.Runtime.Definition)).OrderByDescending(entry => entry.Profile!.ShareBetween(frequencies, 45, 130)).FirstOrDefault();
        var bass = measured.Where(entry => !ReferenceEquals(entry.Track, kick.Track) && IsBassTrack(entry.Track.Runtime.Definition, entry.Profile!)).OrderByDescending(entry => entry.Profile!.ShareBetween(frequencies, 45, 130)).FirstOrDefault();
        if (kick.Profile is null || bass.Profile is null || kick.Profile.ShareBetween(frequencies, 45, 130) < 0.2 || bass.Profile.ShareBetween(frequencies, 45, 130) < 0.2)
        {
            return;
        }

        TrackDefinition bassDefinition = bass.Track.Runtime.Definition;
        TrackDefinition kickDefinition = kick.Track.Runtime.Definition;
        bool isAlreadyDucked = bassDefinition.Effects.Any(effect => effect.SidechainSourceIdentifier == kickDefinition.Identifier);
        if (isAlreadyDucked)
        {
            return;
        }

        double kickMax = Enumerable.Range(0, MixAnalyzer.BandCount).Max(kick.Profile.BandDecibels);
        double bassMax = Enumerable.Range(0, MixAnalyzer.BandCount).Max(bass.Profile.BandDecibels);
        List<int> overlapping = [.. Enumerable.Range(0, MixAnalyzer.BandCount).Where(band => frequencies[band] is >= 45 and <= 130
            && kick.Profile.BandDecibels(band) > kickMax - 9 && bass.Profile.BandDecibels(band) > bassMax - 9)];
        if (overlapping.Count == 0)
        {
            return;
        }

        int center = overlapping.OrderByDescending(band => Math.Min(kick.Profile.BandDecibels(band) - kickMax, bass.Profile.BandDecibels(band) - bassMax)).First();
        double centerHertz = Math.Round(frequencies[center]);
        CultureInfo culture = _localizationService.CurrentCulture;
        string rangeText = $"{Math.Round(frequencies[overlapping[0]]).ToString(culture)}–{Math.Round(frequencies[overlapping[^1]]).ToString(culture)} Hz";
        suggestions.Add(new MixSuggestionViewModel(
            MixSuggestionKind.LowEndOverlap,
            $"overlap:{kickDefinition.Identifier}:{bassDefinition.Identifier}",
            string.Format(culture, _localizationService["MixSuggest_OverlapTitle"], kick.Track.Name, bass.Track.Name),
            string.Format(culture, _localizationService["MixSuggest_OverlapDetail"], rangeText, bass.Track.Name),
            MixCheckState.Warning)
        {
            PrimaryActionText = _localizationService["MixSuggest_Ducking"],
            PrimaryCommand = new RelayCommand(() => ApplyDucking(kickDefinition.Identifier, bassDefinition.Identifier)),
            SecondaryActionText = _localizationService["MixSuggest_EqSuggestion"],
            SecondaryCommand = new RelayCommand(() => AddEqSuggestion(bassDefinition.Identifier, centerHertz)),
            FirstSpectrum = NormalizedSpectrum(kick.Profile),
            SecondSpectrum = NormalizedSpectrum(bass.Profile),
            HighlightFirstBand = overlapping[0],
            HighlightLastBand = overlapping[^1],
            HighlightText = rangeText,
            FirstName = kick.Track.Name,
            SecondName = bass.Track.Name,
            FirstColorKey = kick.Track.ColorResourceKey,
            SecondColorKey = bass.Track.ColorResourceKey,
        });
    }

    private void AddMuddySuggestions(List<MixSuggestionViewModel> suggestions)
    {
        IReadOnlyList<double> frequencies = MixAnalyzer.BandFrequencies;
        foreach (TrackViewModel track in Tracks)
        {
            TrackDefinition definition = track.Runtime.Definition;
            if (_mixAnalyzer.ProfileOf(definition.Identifier) is not TrackSoundProfile profile || IsDrumTrack(definition) || IsBassTrack(definition, profile))
            {
                continue;
            }

            bool hasLowCut = definition.Effects.Any(effect => effect.Kind == EqualizerEffect.Kind && effect.Parameters.TryGetValue("lowCut", out double lowCut) && lowCut >= 70);
            if (hasLowCut || profile.ShareBetween(frequencies, 30, 150) < 0.3)
            {
                continue;
            }

            Guid identifier = definition.Identifier;
            suggestions.Add(new MixSuggestionViewModel(
                MixSuggestionKind.Muddy,
                $"muddy:{identifier}",
                string.Format(_localizationService.CurrentCulture, _localizationService["MixSuggest_MuddyTitle"], track.Name),
                _localizationService["MixSuggest_MuddyDetail"],
                MixCheckState.Warning)
            {
                PrimaryActionText = _localizationService["MixSuggest_LowCut"],
                PrimaryCommand = new RelayCommand(() => AddLowCut(identifier)),
            });
        }
    }

    private void AddBalanceSuggestions(List<MixSuggestionViewModel> suggestions)
    {
        List<(TrackViewModel Track, double Level)> levels = [];
        foreach (TrackViewModel track in Tracks)
        {
            if (_mixAnalyzer.ProfileOf(track.Runtime.Definition.Identifier) is TrackSoundProfile profile && !track.IsMuted)
            {
                levels.Add((track, profile.AverageDecibels - ExpectedOffset(track.Runtime.Definition)));
            }
            else
            {
                track.MixWordText = _localizationService["MixWord_Unknown"];
                track.MixWordState = MixCheckState.Unknown;
            }
        }

        if (levels.Count < 2)
        {
            foreach ((TrackViewModel track, _) in levels)
            {
                track.MixWordText = _localizationService["MixWord_Good"];
                track.MixWordState = MixCheckState.Good;
            }

            return;
        }

        double[] sorted = [.. levels.Select(entry => entry.Level).Order()];
        double median = sorted.Length % 2 == 1 ? sorted[sorted.Length / 2] : (sorted[(sorted.Length / 2) - 1] + sorted[sorted.Length / 2]) / 2;
        foreach ((TrackViewModel track, double level) in levels)
        {
            double difference = level - median;
            (string wordKey, MixCheckState state) = difference switch
            {
                > 8 => ("MixWord_TooLoud", MixCheckState.Problem),
                > 4 => ("MixWord_BitLoud", MixCheckState.Warning),
                < -12 => ("MixWord_TooQuiet", MixCheckState.Problem),
                < -6 => ("MixWord_BitQuiet", MixCheckState.Warning),
                _ => ("MixWord_Good", MixCheckState.Good),
            };
            track.MixWordText = _localizationService[wordKey];
            track.MixWordState = state;
            if (state == MixCheckState.Good)
            {
                continue;
            }

            Guid identifier = track.Runtime.Definition.Identifier;
            bool isLoud = difference > 0;
            double step = isLoud ? -3.0 : 3.0;
            suggestions.Add(new MixSuggestionViewModel(
                isLoud ? MixSuggestionKind.TooLoud : MixSuggestionKind.TooQuiet,
                $"balance:{identifier}:{(isLoud ? "loud" : "quiet")}",
                string.Format(_localizationService.CurrentCulture, _localizationService[isLoud ? "MixSuggest_LoudTitle" : "MixSuggest_QuietTitle"], track.Name, _localizationService[wordKey]),
                _localizationService[isLoud ? "MixSuggest_LoudDetail" : "MixSuggest_QuietDetail"],
                state)
            {
                PrimaryActionText = string.Format(_localizationService.CurrentCulture, _localizationService["MixSuggest_VolumeStep"], step.ToString("+0;−0", _localizationService.CurrentCulture)),
                PrimaryCommand = new RelayCommand(() =>
                {
                    AdjustTrackVolumes(new Dictionary<Guid, double> { [identifier] = step }, "Edit_MixSuggestion");
                    _mixAnalyzer.Reset();
                    RefreshMixSuggestions();
                }),
            });
        }
    }

    /// <summary>Gain-Staging: alle Spuren gleichmäßig so verschieben, dass der Master etwa 6 dB Luft nach oben hat.</summary>
    private void ApplyGainStaging()
    {
        double truePeak = _playbackEngine?.Master.Loudness.MaximumTruePeakDecibels ?? -120;
        if (truePeak <= -119)
        {
            StatusText = _localizationService["MixCheck_ListenFirst"];
            return;
        }

        double delta = Math.Round(Math.Clamp(-6.0 - truePeak, -24.0, 12.0), 1);
        if (Math.Abs(delta) < 0.5)
        {
            StatusText = _localizationService["Status_GainStagingFine"];
            return;
        }

        AdjustTrackVolumes(_project.Tracks.ToDictionary(track => track.Identifier, _ => delta), "Edit_GainStaging");
        MasterChannel?.ResetLoudnessCommand.Execute(null);
        StatusText = string.Format(_localizationService.CurrentCulture, _localizationService["Status_GainStagingDone"], delta.ToString("+0.0;−0.0", _localizationService.CurrentCulture));
    }

    /// <summary>Ein Strukturumbau (Effekte, Sidechain) als Rückgängig-Schritt: Projektstand vorher und nachher.</summary>
    private void RecordStructureEdit(Action change, string descriptionKey)
    {
        ChangeStructure(descriptionKey, change, () => SelectedTrackIndex);
        _mixAnalyzer.Reset();
        RefreshMixSuggestions();
    }

    private void ApplyDucking(Guid kickIdentifier, Guid bassIdentifier)
    {
        if (_project.Tracks.FirstOrDefault(track => track.Identifier == bassIdentifier) is not TrackDefinition bass)
        {
            return;
        }

        RecordStructureEdit(() =>
        {
            EffectDefinition? compressor = bass.Effects.FirstOrDefault(effect => effect.Kind == CompressorEffect.Kind);
            if (compressor is null)
            {
                compressor = new EffectDefinition
                {
                    Kind = CompressorEffect.Kind,
                    Parameters = new Dictionary<string, double> { ["threshold"] = -30.0, ["ratio"] = 4.0, ["attack"] = 5.0, ["release"] = 150.0 },
                    SidechainFilter = SidechainFilter.LowPass,
                };
                int insertIndex = bass.Effects.Count > 0 && bass.Effects[^1].Kind == LimiterEffect.Kind ? bass.Effects.Count - 1 : bass.Effects.Count;
                bass.Effects.Insert(insertIndex, compressor);
            }

            compressor.SidechainSourceIdentifier = kickIdentifier;
        }, "Edit_MixDucking");
        StatusText = _localizationService["Status_DuckingAdded"];
    }

    private void AddEqSuggestion(Guid trackIdentifier, double centerHertz)
    {
        if (_project.Tracks.FirstOrDefault(track => track.Identifier == trackIdentifier) is not TrackDefinition track)
        {
            return;
        }

        RecordStructureEdit(() => track.Effects.Insert(0, new EffectDefinition
        {
            Kind = EqualizerEffect.Kind,
            Parameters = new Dictionary<string, double> { ["lowFrequency"] = Math.Clamp(centerHertz, 40, 500), ["lowGain"] = -3.0 },
        }), "Edit_MixEq");
        StatusText = _localizationService["Status_EqAdded"];
    }

    private void AddLowCut(Guid trackIdentifier)
    {
        if (_project.Tracks.FirstOrDefault(track => track.Identifier == trackIdentifier) is not TrackDefinition track)
        {
            return;
        }

        RecordStructureEdit(() =>
        {
            if (track.Effects.FirstOrDefault(effect => effect.Kind == EqualizerEffect.Kind) is EffectDefinition equalizer)
            {
                equalizer.Parameters["lowCut"] = 100.0;
            }
            else
            {
                track.Effects.Insert(0, new EffectDefinition { Kind = EqualizerEffect.Kind, Parameters = new Dictionary<string, double> { ["lowCut"] = 100.0 } });
            }
        }, "Edit_MixLowCut");
        StatusText = _localizationService["Status_LowCutAdded"];
    }
}

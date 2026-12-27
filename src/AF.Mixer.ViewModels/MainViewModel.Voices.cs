using AF.Mixer.Dsp.Effects;
using AF.Mixer.Dsp.Vocoder;
using AF.Mixer.Model;
using AF.Mixer.ViewModels.Devices;
using AF.Mixer.ViewModels.Services;
using AF.Mixer.ViewModels.Voices;

namespace AF.Mixer.ViewModels;

/// <summary>Stimmen für Vocoder: Auswahl, Mikrofon, getippter Satz und Aufnahme auf eine eigene Spur.</summary>
public sealed partial class MainViewModel : IVoiceSourceHost
{
    private const int MaximumPhraseFileName = 40;

    private readonly ISpeechService _speechService;

    ILocalizationService IVoiceSourceHost.VoiceTexts => _localizationService;

    IReadOnlyList<VoiceTrackChoice> IVoiceSourceHost.VoiceTracks => [.. _project.Tracks.Select(track => new VoiceTrackChoice(track.Identifier, track.Name))];

    IReadOnlyList<VoiceInputChoice> IVoiceSourceHost.VoiceInputs
    {
        get
        {
            IReadOnlyList<string> channelNames = _audioOutputService.InputChannelNames;
            List<VoiceInputChoice> inputs = [];
            for (int channel = 0; channel < channelNames.Count; channel++)
            {
                inputs.Add(new VoiceInputChoice(InputName(channelNames, channel, false), new RecordingSourceDefinition(), channel));
            }

            inputs.AddRange(_recordingSourceService.GetCaptureDevices().Select(device => new VoiceInputChoice(
                device.Name, new RecordingSourceDefinition { Kind = RecordingSourceKind.Device, Identifier = device.Identifier, DisplayName = device.Name }, 0)));
            return inputs;
        }
    }

    void IVoiceSourceHost.ChangeVoice(VoiceSlot slot, VoiceSourceDefinition? voice) => changeVoice(slot, voice);

    void IVoiceSourceHost.PickVoiceFile(VoiceSlot slot)
    {
        ArgumentNullException.ThrowIfNull(slot);
        if (_fileDialogService.ShowOpenAudioFileDialog(_localizationService["Voice_OpenFile"]) is not { Length: > 0 } path)
        {
            return;
        }

        VoiceSourceDefinition voice = slot.Read()?.Clone() ?? new VoiceSourceDefinition();
        voice.Kind = VoiceSourceKind.Sample;
        voice.FilePath = path;
        voice.Phrase = string.Empty;
        changeVoice(slot, voice);
    }

    async Task IVoiceSourceHost.SpeakPhraseAsync(VoiceSlot slot)
    {
        ArgumentNullException.ThrowIfNull(slot);
        IReadOnlyList<SpeechVoiceInfo> voices = _speechService.Voices;
        if (voices.Count == 0)
        {
            _dialogService.ShowMessage(_localizationService["Voice_TypePhrase"], _localizationService["Voice_NoSpeech"]);
            return;
        }

        VoiceSourceDefinition current = slot.Read() ?? new VoiceSourceDefinition();
        string language = _localizationService.CurrentCulture.TwoLetterISOLanguageName;
        List<SpeechVoiceInfo> voiceList = [.. voices];
        int preferred = voiceList.FindIndex(voice => voice.Identifier == current.PhraseVoice);
        if (preferred < 0)
        {
            preferred = Math.Max(0, voiceList.FindIndex(voice => voice.CultureName.StartsWith(language, StringComparison.OrdinalIgnoreCase)));
        }

        PromptAnswer? answer = _dialogService.PromptTextWithChoices(_localizationService["Voice_TypePhrase"], _localizationService["Voice_PhraseLabel"], current.Phrase,
            [new PromptChoice(_localizationService["Voice_PhraseVoice"], [.. voices.Select(voice => voice.DisplayName)], preferred)]);
        string phrase = answer?.Text.Trim() ?? string.Empty;
        if (phrase.Length == 0)
        {
            return;
        }

        SpeechVoiceInfo chosen = voices[Math.Clamp(answer!.SelectedIndices.Count > 0 ? answer.SelectedIndices[0] : preferred, 0, voices.Count - 1)];
        string path = CdTargetPath(phrase[..Math.Min(phrase.Length, MaximumPhraseFileName)].TrimEnd(' ', '.'));
        try
        {
            await _speechService.SpeakToFileAsync(phrase, chosen.Identifier, path).ConfigureAwait(true);
        }
        catch (Exception exception) when (exception is InvalidOperationException or IOException or UnauthorizedAccessException or NotSupportedException or System.Runtime.InteropServices.COMException)
        {
            StatusText = string.Format(_localizationService.CurrentCulture, _localizationService["Voice_SpeechFailed"], exception.Message);
            return;
        }

        VoiceSourceDefinition spoken = slot.Read()?.Clone() ?? new VoiceSourceDefinition();
        spoken.Kind = VoiceSourceKind.Sample;
        spoken.FilePath = path;
        spoken.Phrase = phrase;
        spoken.PhraseVoice = chosen.Identifier;
        changeVoice(slot, spoken);
    }

    void IVoiceSourceHost.RecordVoiceOnTrack(VoiceSlot slot)
    {
        ArgumentNullException.ThrowIfNull(slot);
        VoiceSourceDefinition voice = slot.Read()?.Clone() ?? new VoiceSourceDefinition();
        TrackDefinition recording = new()
        {
            Name = _localizationService["Voice_TrackName"],
            InstrumentKind = InstrumentKind.Audio,
            ColorToken = Engine.Playback.InstrumentCatalog.AudioTrackInfo.DefaultColorToken,
            RecordingSource = voice.Input.Clone(),
            AudioInputChannel = voice.InputChannel,
            IsRecordArmed = true,
            IsInputMonitoringEnabled = true,
            IsMuted = true,
        };
        voice.Kind = VoiceSourceKind.Track;
        voice.TrackIdentifier = recording.Identifier;
        voice.IsPreFader = true;
        int selectedTrack = SelectedTrackIndex;
        ChangeStructure("Edit_VoiceSource", () =>
        {
            _project.Tracks.Add(recording);
            slot.Write(voice);
        }, () => selectedTrack);
        StatusText = _localizationService["Voice_TrackReady"];
    }

    void IVoiceSourceHost.ShowVoiceAudioSettings() => ShowAudioSettingsCommand.Execute(null);

    string IVoiceSourceHost.VoiceHint(VoiceSourceDefinition voice)
    {
        ArgumentNullException.ThrowIfNull(voice);
        switch (voice.Kind)
        {
            case VoiceSourceKind.Track:
                return _project.Tracks.Any(track => track.Identifier == voice.TrackIdentifier) ? string.Empty : _localizationService["Voice_HintNoTrack"];
            case VoiceSourceKind.Microphone:
                if (voice.Input.Kind == RecordingSourceKind.Interface)
                {
                    return voice.InputChannel < _audioOutputService.InputChannelNames.Count ? _localizationService["Voice_HintHeadphones"] : _localizationService["Voice_HintNoInput"];
                }

                return RecordingSources.ProblemOf(voice.Input) == RecordingSourceProblem.None ? _localizationService["Voice_HintHeadphones"] : _localizationService["Voice_HintNoInput"];
            case VoiceSourceKind.Sample:
                return voice.FilePath.Length > 0 && File.Exists(ResolveAudioPath(voice.FilePath)) ? string.Empty : _localizationService["Voice_HintNoFile"];
            default:
                return string.Empty;
        }
    }

    bool IVoiceSourceHost.IsVoiceTrackMuted(Guid trackIdentifier)
        => Tracks.FirstOrDefault(track => track.Runtime.Definition.Identifier == trackIdentifier)?.IsMuted == true;

    void IVoiceSourceHost.SetVoiceTrackMuted(Guid trackIdentifier, bool isMuted)
    {
        if (Tracks.FirstOrDefault(track => track.Runtime.Definition.Identifier == trackIdentifier) is TrackViewModel track)
        {
            track.IsMuted = isMuted;
        }
    }

    /// <summary>Löst eine Stimmspur vom Vocoder; danach spricht wieder der mitgelieferte Satz.</summary>
    internal void ClearVoiceTrack(VoiceSourceDefinition voice)
    {
        int selectedTrack = SelectedTrackIndex;
        ChangeStructure("Edit_VoiceSource", () => voice.Kind = VoiceSourceKind.BuiltIn, () => selectedTrack);
    }

    /// <summary>Auswahl der Stimme für das Instrument einer Spur.</summary>
    internal VoiceSourceViewModel CreateVoiceSource(TrackViewModel track)
    {
        TrackDefinition definition = track.Runtime.Definition;
        return new VoiceSourceViewModel(this, new VoiceSlot(definition.Identifier, definition, () => definition.VoiceSource, voice => definition.VoiceSource = voice,
            () => (track.Runtime.InstrumentNode.Instrument as IVoiceInputInstrument)?.VoiceMeter));
    }

    // Auswahl der Stimme für einen Vocoder-Effekt.
    private VoiceSourceViewModel createVoiceSource(EffectViewModel effect)
    {
        EffectDefinition definition = effect.Definition;
        return new VoiceSourceViewModel(this, new VoiceSlot(effect.Target.Track?.Runtime.Definition.Identifier ?? Guid.Empty, definition,
            () => definition.VoiceSource, voice => definition.VoiceSource = voice, () => (effect.Instance as VocoderEffect)?.VoiceMeter));
    }

    /// <summary>Live-Eingänge, die gerade als Stimme gebraucht werden.</summary>
    private IEnumerable<RecordingSourceDefinition> wantedVoiceInputs()
        => _project.AllVoices()
            .Where(voice => voice.Kind == VoiceSourceKind.Microphone)
            .Select(voice => voice.Input);

    private void changeVoice(VoiceSlot slot, VoiceSourceDefinition? voice)
    {
        ArgumentNullException.ThrowIfNull(slot);
        VoiceSourceDefinition? before = slot.Read();
        if (voice?.Kind == VoiceSourceKind.Track && (before?.Kind != VoiceSourceKind.Track || before.TrackIdentifier != voice.TrackIdentifier))
        {
            // Die Stimmspur muss im Graph vor dem Vocoder rechnen: neu aufbauen.
            int selectedTrack = SelectedTrackIndex;
            ChangeStructure("Edit_VoiceSource", () => slot.Write(voice), () => selectedTrack);
            return;
        }

        void Apply(VoiceSourceDefinition? value)
        {
            slot.Write(value);
            SyncRecordingSources();
            _playbackEngine?.RefreshEffectBindings();
            refreshVoiceViews();
        }

        Apply(voice);
        UndoHistory.Record(new ValueEdit<VoiceSourceDefinition?>(slot.Target, "voice", before, voice, Apply, "Edit_VoiceSource"));
    }

    // Auswahl in offenen Fenstern und auf den Karten neu lesen.
    private void refreshVoiceViews()
    {
        foreach (Instruments.InstrumentEditorViewModel editor in InstrumentEditors)
        {
            editor.VoiceSource?.Refresh();
        }

        if (Devices is not null)
        {
            foreach (EffectViewModel effect in Devices.Targets.SelectMany(target => target.Effects))
            {
                effect.VoiceSource?.Refresh();
            }
        }
    }
}

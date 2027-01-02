using AF.Mixer.Dsp;
using AF.Mixer.Dsp.Instruments;
using AF.Mixer.Engine.Playback;
using AF.Mixer.Model;
using AF.Mixer.ViewModels.Midi;
using AF.Mixer.ViewModels.Services;
using CommunityToolkit.Mvvm.Input;

namespace AF.Mixer.ViewModels;

/// <summary>
/// MIDI-Geräte: Spuren spielen auf MIDI-Ausgängen mit, System Exclusive kommt an und lässt sich aufnehmen, angesteckte
/// Geräte erscheinen von selbst, und Ausdruck einzelner Noten landet in der Aufnahme.
/// </summary>
public sealed partial class MainViewModel
{
    private MidiOutputPump? _midiOutputPump;
    private SystemExclusiveViewModel? _systemExclusive;
    private IRelayCommand? _showSystemExclusiveCommand;

    /// <summary>Fenster „MIDI-Geräte und SysEx“.</summary>
    public SystemExclusiveViewModel SystemExclusive => _systemExclusive ??= new SystemExclusiveViewModel(this, _midiOutputService, _fileDialogService, _dialogService, _localizationService);

    /// <summary>Öffnet das Fenster „MIDI-Geräte und SysEx“.</summary>
    public IRelayCommand ShowSystemExclusiveCommand => _showSystemExclusiveCommand ??= new RelayCommand(() =>
    {
        SystemExclusive.Refresh();
        _dialogService.ShowSystemExclusive(SystemExclusive);
    });

    /// <summary>Die geöffneten MIDI-Eingänge mit ihren Fähigkeiten.</summary>
    public IReadOnlyList<MidiPortInformation> MidiInputPorts => _midiInputService.Ports;

    /// <summary>Windows spricht die Geräte über seine MIDI-2.0-Dienste an.</summary>
    public bool UsesMidi2Services => _midiInputService.UsesMidi2Services;

    /// <summary>AF.MIXER erscheint anderen Programmen als MIDI-Gerät; gilt für alle Projekte.</summary>
    public bool IsVirtualMidiPortOn
    {
        get => _settings.UsesVirtualMidiPort;
        set
        {
            if (value != _settings.UsesVirtualMidiPort)
            {
                _settings.UsesVirtualMidiPort = value;
                SaveSettings();
                applyVirtualMidiPort();
                RefreshMidiInputs();
                RefreshMidiOutputs();
                OnPropertyChanged();
            }
        }
    }

    /// <summary>Windows hat den virtuellen Anschluss nicht angelegt.</summary>
    public bool HasVirtualMidiPortFailed { get; private set; }

    private void applyVirtualMidiPort()
        => HasVirtualMidiPortFailed = !_midiInputService.SetVirtualPort(_settings.UsesVirtualMidiPort, SystemExclusiveViewModel.SoftwareVersion) && _settings.UsesVirtualMidiPort;

    /// <summary>
    /// Fügt eine System-Exclusive-Nachricht (mit F0 … F7) an der Abspielposition in den Clip der gewählten Spur ein; false
    /// ohne Noten-Clip an dieser Stelle.
    /// </summary>
    public bool InsertSystemExclusive(byte[] message)
    {
        ArgumentNullException.ThrowIfNull(message);
        if (_selectedTrack is not { IsInstrumentTrack: true } track || _playbackEngine is null)
        {
            return false;
        }

        double beat = _playbackEngine.TargetPositionBeats;
        ClipViewModel? clip = track.Clips.FirstOrDefault(candidate => !candidate.Definition.IsAudio && beat >= candidate.StartBeat && beat < candidate.StartBeat + candidate.LengthBeats);
        if (clip is null)
        {
            return false;
        }

        track.EditClip(clip, definition => definition.SystemExclusives = [.. definition.SystemExclusives ?? [], new ClipSystemExclusive(beat - definition.StartBeat, message)], "Edit_InsertSysex");
        return true;
    }

    // Noten bleiben, nur Ausdruck und Reglerverläufe entfallen.
    private static void RemoveExpression(MidiClipDefinition clip)
    {
        clip.Controllers = null;
        foreach (NoteDefinition note in clip.Notes)
        {
            note.Expression = null;
        }
    }

    private void InitializeMidiDevices()
    {
        _midiInputService.SystemExclusiveReceived += (_, input) => HandleSystemExclusive(input);
        _midiInputService.DevicesChanged += (_, _) => _dialogService.RunOnUiThread(() =>
        {
            RefreshMidiInputs();
            ConnectStoredControlSurface();
            RefreshMidiOutputs();
        });
    }

    // Thread des MIDI-Eingangs.
    private void HandleSystemExclusive(MidiSystemExclusiveInput input)
    {
        if (Volatile.Read(ref _mackie) is { } surface && surface.IsSurfaceDevice(input.DeviceName))
        {
            return;
        }

        SystemExclusive.Receive(input);

        // Aufnehmen nur, wenn die Spur die Nachricht beim Abspielen auch wieder senden kann.
        if (!input.Message.IsCapabilityInquiry && input.Message.Format == AF.Mixer.Midi.SystemExclusiveFormat.SevenBit && _noteRecorder.IsRecording
            && _playbackEngine is { } playbackEngine && Volatile.Read(ref _liveInputTrack) is { } recordTarget
            && recordTarget.MidiOutputDevice.Length > 0 && recordTarget.AcceptsMidiDevice(input.DeviceName))
        {
            _noteRecorder.AddSystemExclusive(input.Message.ToFramedBytes(), playbackEngine.EstimateAudiblePositionBeats());
        }
    }

    private void OnTrackMidiOutputChanged(object? sender, EventArgs eventArguments)
    {
        markEdited();
        RefreshMidiOutputs();
    }

    /// <summary>Verbindet die Spuren mit ihren MIDI-Ausgängen (nach dem Laden und nach jeder Änderung).</summary>
    private void RefreshMidiOutputs()
    {
        if (_playbackEngine is not { } playbackEngine)
        {
            return;
        }

        List<(MidiOutputRoute Route, MidiOutputFeed Feed)> feeds = [];
        IReadOnlyList<string>? outputNames = null;
        foreach (TrackViewModel track in Tracks)
        {
            if (!track.IsInstrumentTrack || track.MidiOutputDevice.Length == 0)
            {
                track.Runtime.InstrumentNode.OutputFeed = null;
                continue;
            }

            outputNames ??= _midiOutputService.DeviceNames;
            _midiOutputPump ??= new MidiOutputPump(_midiOutputService);
            MidiOutputFeed feed = track.Runtime.InstrumentNode.OutputFeed ?? _midiOutputPump.CreateFeed();
            feed.LatencySeconds = playbackEngine.OutputLatencySeconds;
            feeds.Add((new MidiOutputRoute(Midi.MidiDeviceNames.Resolve(track.MidiOutputDevice, outputNames), track.MidiOutputChannel), feed));
            track.Runtime.InstrumentNode.OutputFeed = feed;
        }

        _midiOutputPump?.SetFeeds(feeds);
    }

    // Regler für Aufnahme und nachträgliche Aufnahme: als Ausdruck der Noten oder als Verlauf des Clips (Thread des MIDI-Eingangs).
    private static void RecordController(Recording.ILivePerformanceRecorder recorder, TrackViewModel recordTarget, MidiEventType controllerType, double value, int noteNumber, int channel, double beat)
    {
        NoteExpressionKind? noteKind = controllerType switch
        {
            MidiEventType.NotePitch => NoteExpressionKind.Pitch,
            MidiEventType.PolyPressure => NoteExpressionKind.Pressure,
            MidiEventType.NoteTimbre => NoteExpressionKind.Timbre,
            MidiEventType.NoteVolume => NoteExpressionKind.Volume,
            MidiEventType.NotePan => NoteExpressionKind.Pan,
            _ => null,
        };
        if (noteKind is { } kind)
        {
            recorder.SetNoteExpression(kind, noteNumber, value, beat);
            return;
        }

        // MPE ohne Zonenansage: Kanal 2 bis 16 gehört einer Note, wenn der Klang auf MPE steht.
        if (channel != 0 && recordTarget.Runtime.InstrumentNode.Instrument is IMpeInstrument { UsesMpe: true } mpe)
        {
            switch (controllerType)
            {
                case MidiEventType.PitchBend:
                    recorder.SetChannelExpression(NoteExpressionKind.Pitch, channel, value * mpe.MpePitchBendSemitones, beat);
                    return;
                case MidiEventType.ChannelPressure:
                    recorder.SetChannelExpression(NoteExpressionKind.Pressure, channel, value, beat);
                    return;
                case MidiEventType.Slide:
                    recorder.SetChannelExpression(NoteExpressionKind.Timbre, channel, value, beat);
                    return;
            }
        }

        switch (controllerType)
        {
            case MidiEventType.SustainPedal:
                // Das Haltepedal verlängert die aufgenommenen Noten; ein eigener Verlauf würde doppelt wirken.
                recorder.SetSustainPedal(value >= 0.5, beat);
                break;
            case MidiEventType.PitchBend:
                recorder.SetController(ClipControllerPoint.PitchBend, value, beat);
                break;
            case MidiEventType.ChannelPressure:
                recorder.SetController(ClipControllerPoint.ChannelPressure, value, beat);
                break;
            default:
                if (MidiEventEncoder.ControllerOf(new MidiEvent(0, controllerType, noteNumber, (float)value)) is int controller)
                {
                    recorder.SetController(controller, value, beat);
                }

                break;
        }
    }
}

using System.Globalization;
using AF.Mixer.Model;
using AF.Mixer.ViewModels.Services;
using static AF.Mixer.ViewModels.Control.MackieControlProtocol;

namespace AF.Mixer.ViewModels.Control;

/// <summary>
/// Ein Mackie-Control-Pult: 8 Kanalzüge (Bank über die Spuren verschiebbar) mit Motorfader, V-Pot (Panorama), Rec,
/// Solo, Mute, Select und Display; dazu Master-Fader, Transport, Schleife, Metronom, Jog-Rad, Pfeile, Rückgängig,
/// Speichern und Automationsmodus. Eingaben kommen im UI-Thread an; <see cref="Refresh"/> schickt nur Änderungen
/// zurück (berührte Fader bleiben unangetastet).
/// </summary>
public sealed class MackieControlSurface
{
    private const int FaderSlots = StripCount + 1;

    private readonly MainViewModel _main;
    private readonly IMidiOutputService _output;
    private readonly bool[] _isTouched = new bool[FaderSlots];
    private readonly int[] _sentFaders = new int[FaderSlots];
    private readonly int[] _sentRings = new int[StripCount];
    private readonly int[] _sentMeters = new int[StripCount];
    private readonly Dictionary<int, bool> _sentLeds = [];
    private readonly char[] _sentTimecode = new char[TimecodeDigits];
    private string _sentTopRow = string.Empty;
    private string _sentBottomRow = string.Empty;
    private int _bankOffset;

    /// <summary>Verbindet das Pult (der Ausgang ist bereits geöffnet oder bleibt stumm).</summary>
    public MackieControlSurface(MainViewModel main, IMidiOutputService output, string inputDeviceName)
    {
        _main = main;
        _output = output;
        InputDeviceName = inputDeviceName;
        ForgetSentState();
    }

    /// <summary>MIDI-Eingang des Pults: seine Nachrichten spielen keine Noten.</summary>
    public string InputDeviceName { get; }

    /// <summary>Erste Spur der Bank (0-basiert).</summary>
    public int BankOffset
    {
        get => _bankOffset;
        private set => _bankOffset = Math.Clamp(value, 0, Math.Max(0, _main.Tracks.Count - 1));
    }

    /// <summary>True, wenn eine Nachricht von diesem Pult kommt.</summary>
    public bool IsSurfaceDevice(string deviceName) => InputDeviceName.Length > 0 && Midi.MidiDeviceNames.IsInput(InputDeviceName, deviceName);

    /// <summary>Verarbeitet eine Eingabe des Pults (UI-Thread).</summary>
    public void HandleInput(MidiInputMessage message)
    {
        switch (message.Kind)
        {
            case MidiInputMessageKind.PitchBend:
                MoveFader(message.Channel, FaderPositionFromPitchBend(message.Value));
                break;
            case MidiInputMessageKind.NoteOn:
                Press(message.NoteNumber);
                break;
            case MidiInputMessageKind.NoteOff:
                Release(message.NoteNumber);
                break;
            case MidiInputMessageKind.ControlChange:
                Turn(message.NoteNumber, RelativeTicks((int)Math.Round(message.Value * 127.0)));
                break;
        }
    }

    /// <summary>Löscht Display, Leuchten und fährt die Fader neu an (beim Verbinden und Trennen).</summary>
    public void Reset()
    {
        ForgetSentState();
        _output.SendSystemExclusive(DisplayMessage(0, new string(' ', RowCharacters * 2)));
        for (int note = 0; note < 0x76; note++)
        {
            _output.SendShortMessage(0x90, note, 0);
        }

        for (int strip = 0; strip < StripCount; strip++)
        {
            _output.SendShortMessage(0xB0, VPotRingBase + strip, 0);
        }
    }

    /// <summary>Schickt geänderte Fader, Leuchten, Ringe, Display, Zeitanzeige und Pegel an das Pult.</summary>
    public void Refresh()
    {
        TrackViewModel? selected = _main.SelectedTrack;
        System.Text.StringBuilder top = new(RowCharacters);
        System.Text.StringBuilder bottom = new(RowCharacters);
        for (int strip = 0; strip < StripCount; strip++)
        {
            TrackViewModel? track = TrackAt(strip);
            SendFader(strip, track is null ? 0.0 : DecibelsToFader(track.VolumeDecibels));
            SendLed(RecordArmBase + strip, track?.IsRecordArmed == true);
            SendLed(SoloBase + strip, track?.IsSoloed == true);
            SendLed(MuteBase + strip, track?.IsMuted == true);
            SendLed(SelectBase + strip, track is not null && ReferenceEquals(track, selected));
            SendRing(strip, track is null ? 0 : PanRing(track.Pan));
            SendMeter(strip, track is null ? 0 : MeterLevel(Math.Max(track.MeterLeftPosition, track.MeterRightPosition)));
            top.Append(Strip(track?.Name ?? string.Empty));
            bottom.Append(Strip(track is null ? string.Empty : VolumeLabel(track.VolumeDecibels), alignRight: true));
        }

        SendFader(MasterFaderChannel, DecibelsToFader(_main.MasterChannel?.VolumeDecibels ?? 0.0));
        SendRow(0, top.ToString(), ref _sentTopRow);
        SendRow(RowCharacters, bottom.ToString(), ref _sentBottomRow);

        SendLed(Play, _main.IsPlaying);
        SendLed(Stop, !_main.IsPlaying);
        SendLed(Record, _main.IsRecording);
        SendLed(Cycle, _main.IsLoopEnabled);
        SendLed(Click, _main.IsMetronomeEnabled);
        SendLed(BeatsLed, true);
        AutomationMode mode = selected is null ? AutomationMode.Read : _main.AutomationHub?.ModeOf(selected.ChannelKey) ?? AutomationMode.Read;
        SendLed(AutomationRead, selected is not null && mode == AutomationMode.Read);
        SendLed(AutomationWrite, mode == AutomationMode.Write);
        SendLed(AutomationTrim, mode == AutomationMode.Trim);
        SendLed(AutomationTouch, mode == AutomationMode.Touch);
        SendLed(AutomationLatch, mode == AutomationMode.Latch);
        SendTimecode(FormatBeats(_main.TempoTrack.MeterMap, _main.PlaybackEngineForPreview?.PositionBeats ?? 0.0));
    }

    private static string VolumeLabel(double decibels)
        => decibels <= -119.0 ? "-inf" : decibels.ToString("+0.0;-0.0;0.0", CultureInfo.InvariantCulture);

    private TrackViewModel? TrackAt(int strip)
    {
        int index = BankOffset + strip;
        return index >= 0 && index < _main.Tracks.Count ? _main.Tracks[index] : null;
    }

    private void MoveFader(int channel, double position)
    {
        if (channel == MasterFaderChannel)
        {
            if (_main.MasterChannel is { } master)
            {
                master.VolumeDecibels = FaderToDecibels(position);
            }

            _sentFaders[MasterFaderChannel] = FaderRaw(position);
            return;
        }

        if (channel is >= 0 and < StripCount && TrackAt(channel) is { } track)
        {
            track.VolumeDecibels = FaderToDecibels(position);
            _sentFaders[channel] = FaderRaw(position);
        }
    }

    private void Press(int note)
    {
        switch (note)
        {
            case >= RecordArmBase and < RecordArmBase + StripCount when TrackAt(note - RecordArmBase) is { } track:
                track.IsRecordArmed = !track.IsRecordArmed;
                break;
            case >= SoloBase and < SoloBase + StripCount when TrackAt(note - SoloBase) is { } track:
                track.IsSoloed = !track.IsSoloed;
                break;
            case >= MuteBase and < MuteBase + StripCount when TrackAt(note - MuteBase) is { } track:
                track.IsMuted = !track.IsMuted;
                break;
            case >= SelectBase and < SelectBase + StripCount when TrackAt(note - SelectBase) is { } track:
                _main.SelectTrack(track);
                break;
            case >= VPotPushBase and < VPotPushBase + StripCount when TrackAt(note - VPotPushBase) is { } track:
                track.Pan = 0.0;
                break;
            case >= FaderTouchBase and <= FaderTouchBase + StripCount:
                _isTouched[note - FaderTouchBase] = true;
                break;
            case BankLeft:
                BankOffset -= StripCount;
                break;
            case BankRight:
                BankOffset += StripCount;
                break;
            case ChannelLeft or CursorLeft:
                BankOffset -= 1;
                break;
            case ChannelRight or CursorRight:
                BankOffset += 1;
                break;
            case CursorUp:
                _main.SelectPreviousTrackCommand.Execute(null);
                break;
            case CursorDown:
                _main.SelectNextTrackCommand.Execute(null);
                break;
            case Play:
                Execute(_main.PlayCommand);
                break;
            case Stop:
                Execute(_main.StopCommand);
                break;
            case Record:
                Execute(_main.ToggleRecordCommand);
                break;
            case Rewind:
                _main.MoveTransportByBars(-1);
                break;
            case FastForward:
                _main.MoveTransportByBars(1);
                break;
            case Cycle:
                Execute(_main.ToggleLoopCommand);
                break;
            case Click:
                Execute(_main.ToggleMetronomeCommand);
                break;
            case Undo:
                Execute(_main.UndoCommand);
                break;
            case Save:
                Execute(_main.SaveProjectCommand);
                break;
            case AutomationRead:
                SetAutomationMode(AutomationMode.Read);
                break;
            case AutomationWrite:
                SetAutomationMode(AutomationMode.Write);
                break;
            case AutomationTrim:
                SetAutomationMode(AutomationMode.Trim);
                break;
            case AutomationTouch:
                SetAutomationMode(AutomationMode.Touch);
                break;
            case AutomationLatch:
                SetAutomationMode(AutomationMode.Latch);
                break;
        }
    }

    private void Release(int note)
    {
        if (note is >= FaderTouchBase and <= FaderTouchBase + StripCount)
        {
            int slot = note - FaderTouchBase;
            _isTouched[slot] = false;
            _sentFaders[slot] = -1; // nach dem Loslassen die gültige Stellung anfahren
        }
    }

    private void Turn(int controller, int ticks)
    {
        if (ticks == 0)
        {
            return;
        }

        if (controller is >= VPotBase and < VPotBase + StripCount && TrackAt(controller - VPotBase) is { } track)
        {
            track.Pan = Math.Clamp(track.Pan + (ticks * 0.02), -1.0, 1.0);
        }
        else if (controller == JogWheel)
        {
            _main.MoveTransportByBeats(ticks * 0.25);
        }
    }

    private void SetAutomationMode(AutomationMode mode)
    {
        if (_main.SelectedTrack is { } track)
        {
            _main.AutomationHub?.SetMode(track.ChannelKey, mode);
        }
    }

    private static void Execute(System.Windows.Input.ICommand command)
    {
        if (command.CanExecute(null))
        {
            command.Execute(null);
        }
    }

    private void ForgetSentState()
    {
        Array.Fill(_sentFaders, -1);
        Array.Fill(_sentRings, -1);
        Array.Fill(_sentMeters, -1);
        Array.Fill(_sentTimecode, '\0');
        _sentLeds.Clear();
        _sentTopRow = string.Empty;
        _sentBottomRow = string.Empty;
    }

    private void SendFader(int slot, double position)
    {
        // Kleinste Abweichungen (Rundung dB ↔ Stellung) nicht nachfahren – der Motor soll nicht zittern.
        int raw = FaderRaw(position);
        if (_isTouched[slot] || (_sentFaders[slot] >= 0 && Math.Abs(_sentFaders[slot] - raw) <= 2))
        {
            return;
        }

        _sentFaders[slot] = raw;
        _output.SendShortMessage(0xE0 | slot, raw & 0x7F, raw >> 7);
    }

    private void SendLed(int note, bool isOn)
    {
        if (_sentLeds.TryGetValue(note, out bool sent) && sent == isOn)
        {
            return;
        }

        _sentLeds[note] = isOn;
        _output.SendShortMessage(0x90, note, isOn ? 0x7F : 0x00);
    }

    private void SendRing(int strip, int value)
    {
        if (_sentRings[strip] != value)
        {
            _sentRings[strip] = value;
            _output.SendShortMessage(0xB0, VPotRingBase + strip, value);
        }
    }

    // Pegel fallen am Pult von selbst; gesendet wird bei Änderung und solange etwas klingt.
    private void SendMeter(int strip, int level)
    {
        if (level > 0 || _sentMeters[strip] != level)
        {
            _sentMeters[strip] = level;
            _output.SendShortMessage(0xD0, (strip << 4) | level, 0);
        }
    }

    private void SendRow(int offset, string text, ref string sent)
    {
        if (text != sent)
        {
            sent = text;
            _output.SendSystemExclusive(DisplayMessage(offset, text));
        }
    }

    private void SendTimecode(string text)
    {
        for (int index = 0; index < TimecodeDigits && index < text.Length; index++)
        {
            char character = text[index];
            if (_sentTimecode[index] != character)
            {
                _sentTimecode[index] = character;
                _output.SendShortMessage(0xB0, TimecodeDigitBase + (TimecodeDigits - 1 - index), TimecodeCharacter(character));
            }
        }
    }
}

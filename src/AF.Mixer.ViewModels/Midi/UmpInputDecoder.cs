using AF.Mixer.Midi;
using AF.Mixer.ViewModels.Services;

namespace AF.Mixer.ViewModels.Midi;

/// <summary>
/// Macht aus Universal MIDI Packets eines Anschlusses die Eingangsnachrichten von AF.MIXER. Gemeinsamer Weg für MIDI 1.0
/// und 2.0: Alles läuft in voller Auflösung durch; Tonhöhe, Klangfarbe und Lautstärke einzelner Noten sowie MPE-Zonen
/// werden zu Reglern der jeweiligen Taste. Für MIDI-CI stellt er die MPE-Zone um und berichtet den Stand der Regler. Je Anschluss ein Decoder, aufgerufen nur aus dessen Empfangs-Thread.
/// </summary>
public sealed class UmpInputDecoder : ICapabilityInquiryHost
{
    private const int ChannelCount = 16;
    private const int NoteCount = 128;
    private const int MpeConfigurationIndex = 6;
    private const double DefaultNoteBendSemitones = 48.0;
    private const int SlideController = 74;

    private readonly string _deviceName;
    private readonly Action<MidiInputMessage> _messageReceived;
    private readonly Action<SystemExclusiveMessage> _systemExclusiveReceived;
    private readonly MidiTranslator _translator = new();
    private readonly SystemExclusiveAssembler _assembler = new();
    private readonly ChannelStateMemory _state = new();
    private readonly double[] _noteBends = new double[ChannelCount * NoteCount];
    private readonly double[] _notePitchOffsets = new double[ChannelCount * NoteCount];
    private readonly double[] _noteVolumes = new double[ChannelCount * NoteCount];
    private readonly double[] _noteExpressions = new double[ChannelCount * NoteCount];
    private readonly double[] _sentPitches = new double[NoteCount];
    private readonly double[] _perNoteBendRanges = new double[ChannelCount];
    private readonly double[] _channelBendRanges = new double[ChannelCount];
    private readonly double[] _channelBends = new double[ChannelCount];
    private readonly double[] _channelSlides = new double[ChannelCount];
    private readonly UInt128[] _activeNotes = new UInt128[ChannelCount];
    private int _lowerZoneMembers;
    private int _upperZoneMembers;
    private bool _isProfileZone;

    /// <summary>Erzeugt einen Decoder.</summary>
    /// <param name="deviceName">Name des Anschlusses, wie ihn die Nachrichten tragen.</param>
    /// <param name="messageReceived">Nimmt Noten und Regler entgegen.</param>
    /// <param name="systemExclusiveReceived">Nimmt vollständige System-Exclusive-Nachrichten entgegen.</param>
    public UmpInputDecoder(string deviceName, Action<MidiInputMessage> messageReceived, Action<SystemExclusiveMessage> systemExclusiveReceived)
    {
        _deviceName = deviceName;
        _messageReceived = messageReceived;
        _systemExclusiveReceived = systemExclusiveReceived;
        Array.Fill(_perNoteBendRanges, DefaultNoteBendSemitones);
        Array.Fill(_channelBendRanges, DefaultNoteBendSemitones);
        Array.Fill(_channelSlides, -1.0);
        Array.Fill(_noteVolumes, 1.0);
        Array.Fill(_noteExpressions, 1.0);
    }

    /// <inheritdoc />
    public int MpeMemberChannels => _lowerZoneMembers;

    /// <inheritdoc />
    public void SetMpeZone(int memberChannels)
    {
        for (int channel = 0; channel < ChannelCount; channel++)
        {
            for (UInt128 notes = _activeNotes[channel]; notes != UInt128.Zero; notes &= notes - 1)
            {
                int note = (int)UInt128.TrailingZeroCount(notes);
                _state.Process(UniversalMidiPacket.NoteOff(channel, note));
                Send(MidiInputMessageKind.NoteOff, note, 0.5, channel);
                ResetNote(channel, note);
            }

            _activeNotes[channel] = UInt128.Zero;
        }

        Array.Clear(_channelBends);
        Array.Fill(_channelSlides, -1.0);
        Array.Fill(_channelBendRanges, DefaultNoteBendSemitones);
        _lowerZoneMembers = Math.Clamp(memberChannels, 0, ChannelCount - 1);
        _upperZoneMembers = Math.Min(_upperZoneMembers, Math.Max(0, ChannelCount - 2 - _lowerZoneMembers));
        _isProfileZone = _lowerZoneMembers > 0;
    }

    /// <inheritdoc />
    public uint[] Report(in MessageReportRequest request) => _state.Report(request);

    /// <summary>Verarbeitet ein Paket.</summary>
    public void Process(in UniversalMidiPacket packet)
    {
        switch (packet.MessageType)
        {
            case UmpMessageType.SystemExclusive7 or UmpMessageType.Data128:
                if (_assembler.Add(packet) is { } message)
                {
                    _systemExclusiveReceived(message);
                }

                break;
            case UmpMessageType.Midi1ChannelVoice:
                if (_translator.TryToMidi2(packet, out UniversalMidiPacket translated))
                {
                    ProcessChannelVoice(translated);
                }

                break;
            case UmpMessageType.Midi2ChannelVoice:
                ProcessChannelVoice(packet);
                break;
        }
    }

    private void ProcessChannelVoice(in UniversalMidiPacket packet)
    {
        _state.Process(packet);
        int channel = packet.Channel;
        int number = packet.Data1 & 0x7F;
        uint value = packet.Word1;
        switch ((Midi2Status)packet.Status)
        {
            case Midi2Status.NoteOn:
                StartNote(packet, channel, number);
                break;
            case Midi2Status.NoteOff:
                _activeNotes[channel] &= ~NoteBit(number);
                Send(MidiInputMessageKind.NoteOff, number, MidiScaling.ToUnit16((ushort)(value >> 16)), channel);
                break;
            case Midi2Status.PolyPressure:
                Send(MidiInputMessageKind.PolyPressure, number, MidiScaling.ToUnit32(value), channel);
                break;
            case Midi2Status.ControlChange:
                ProcessController(channel, number, MidiScaling.ToUnit32(value));
                break;
            case Midi2Status.ProgramChange:
                Send(MidiInputMessageKind.ProgramChange, (int)((value >> 24) & 0x7F), 0.0, channel);
                break;
            case Midi2Status.ChannelPressure:
                if (IsMember(channel))
                {
                    SendToActiveNotes(MidiInputMessageKind.PolyPressure, channel, MidiScaling.ToUnit32(value));
                }
                else
                {
                    Send(MidiInputMessageKind.ChannelPressure, 0, MidiScaling.ToUnit32(value), channel);
                }

                break;
            case Midi2Status.PitchBend:
                double bend = MidiScaling.ToBipolar32(value);
                if (IsMember(channel))
                {
                    _channelBends[channel] = bend;
                    for (UInt128 notes = _activeNotes[channel]; notes != UInt128.Zero; notes &= notes - 1)
                    {
                        SendPitch(channel, (int)UInt128.TrailingZeroCount(notes));
                    }

                }
                else
                {
                    Send(MidiInputMessageKind.PitchBend, 0, bend, channel);
                }

                break;
            case Midi2Status.PerNotePitchBend:
                _noteBends[Index(channel, number)] = MidiScaling.ToBipolar32(value);
                SendPitch(channel, number);
                break;
            case Midi2Status.RegisteredPerNoteController:
                ProcessNoteController(channel, number, packet.Data2, value);
                break;
            case Midi2Status.PerNoteManagement:
                if ((packet.Word0 & 1) != 0)
                {
                    ResetNote(channel, number);
                }

                break;
            case Midi2Status.RegisteredController when number == 0:
                ProcessRegisteredController(channel, packet.Data2 & 0x7F, value);
                break;
        }
    }

    private void StartNote(in UniversalMidiPacket packet, int channel, int note)
    {
        // Attribut 3: genaue Tonhöhe dieser Note als 7.9-Festkommazahl.
        _notePitchOffsets[Index(channel, note)] = packet.Data2 == 3 ? ((packet.Word1 & 0xFFFF) / 512.0) - note : 0.0;
        SendPitch(channel, note);
        if (IsMember(channel) && _channelSlides[channel] >= 0.0)
        {
            Send(MidiInputMessageKind.NoteTimbre, note, _channelSlides[channel], channel);
        }

        _activeNotes[channel] |= NoteBit(note);

        // In MIDI 2.0 ist ein Anschlag 0 eine ganz leise Note, kein Loslassen.
        Send(MidiInputMessageKind.NoteOn, note, Math.Max(1.0 / ushort.MaxValue, MidiScaling.ToUnit16((ushort)(packet.Word1 >> 16))), channel);
    }

    private void ProcessController(int channel, int controller, double value)
    {
        if (controller == SlideController && IsMember(channel))
        {
            _channelSlides[channel] = value;
            SendToActiveNotes(MidiInputMessageKind.NoteTimbre, channel, value);
            return;
        }

        (MidiInputMessageKind kind, int number) = controller switch
        {
            1 => (MidiInputMessageKind.ModulationWheel, 0),
            2 => (MidiInputMessageKind.Breath, 0),
            11 => (MidiInputMessageKind.Expression, 0),
            64 => (MidiInputMessageKind.SustainPedal, 0),
            66 => (MidiInputMessageKind.SostenutoPedal, 0),
            67 => (MidiInputMessageKind.SoftPedal, 0),
            SlideController => (MidiInputMessageKind.Slide, 0),
            _ => (MidiInputMessageKind.ControlChange, controller),
        };
        Send(kind, number, value, channel);
    }

    private void ProcessNoteController(int channel, int note, int controller, uint value)
    {
        int index = Index(channel, note);
        switch (controller)
        {
            case PerNoteControllers.Pitch:
                // Tonhöhe als 7.25-Festkommazahl.
                _notePitchOffsets[index] = (value / 33_554_432.0) - note;
                SendPitch(channel, note);
                break;
            case PerNoteControllers.Volume:
                _noteVolumes[index] = MidiScaling.ToUnit32(value);
                Send(MidiInputMessageKind.NoteVolume, note, _noteVolumes[index] * _noteExpressions[index], channel);
                break;
            case PerNoteControllers.Expression:
                _noteExpressions[index] = MidiScaling.ToUnit32(value);
                Send(MidiInputMessageKind.NoteVolume, note, _noteVolumes[index] * _noteExpressions[index], channel);
                break;
            case PerNoteControllers.Pan:
                Send(MidiInputMessageKind.NotePan, note, MidiScaling.ToBipolar32(value), channel);
                break;
            case PerNoteControllers.Brightness:
                Send(MidiInputMessageKind.NoteTimbre, note, MidiScaling.ToUnit32(value), channel);
                break;
        }
    }

    private void ProcessRegisteredController(int channel, int index, uint value)
    {
        // Bereiche: Halbtöne in den oberen sieben, Hundertstel in den nächsten sieben Bit.
        double range = (value >> 25) + (((value >> 18) & 0x7F) / 100.0);
        switch (index)
        {
            case UniversalMidiPacket.PitchBendRangeIndex:
                _channelBendRanges[channel] = range;
                if (_isProfileZone && channel == MpeProfile.ManagerChannel)
                {
                    // Beim MPE-Profil gilt der Bereich des Hauptkanals für alle Notenkanäle.
                    Array.Fill(_channelBendRanges, range, 1, _lowerZoneMembers);
                }

                break;
            case UniversalMidiPacket.PerNotePitchBendRangeIndex:
                _perNoteBendRanges[channel] = range;
                break;
            case MpeConfigurationIndex when channel is 0 or ChannelCount - 1:
                // MPE-Zone: Kanal 1 (untere) oder 16 (obere) ist der Hauptkanal, der Wert die Zahl der Notenkanäle.
                int members = Math.Min((int)(value >> 25), ChannelCount - 1);
                if (channel == 0)
                {
                    _isProfileZone = false;
                    _lowerZoneMembers = members;
                    _upperZoneMembers = Math.Min(_upperZoneMembers, Math.Max(0, ChannelCount - 2 - members));
                }
                else
                {
                    _upperZoneMembers = members;
                    _lowerZoneMembers = Math.Min(_lowerZoneMembers, Math.Max(0, ChannelCount - 2 - members));
                }

                break;
        }
    }

    private void ResetNote(int channel, int note)
    {
        int index = Index(channel, note);
        _noteBends[index] = 0.0;
        _notePitchOffsets[index] = 0.0;
        _noteVolumes[index] = 1.0;
        _noteExpressions[index] = 1.0;
        SendPitch(channel, note);
        Send(MidiInputMessageKind.NoteTimbre, note, -1.0, channel);
        Send(MidiInputMessageKind.NoteVolume, note, 1.0, channel);
        Send(MidiInputMessageKind.NotePan, note, 0.0, channel);
        Send(MidiInputMessageKind.PolyPressure, note, 0.0, channel);
    }

    private void SendPitch(int channel, int note)
    {
        int index = Index(channel, note);
        double pitch = _notePitchOffsets[index] + (_noteBends[index] * _perNoteBendRanges[channel]) + (IsMember(channel) ? _channelBends[channel] * _channelBendRanges[channel] : 0.0);
        if (pitch != _sentPitches[note])
        {
            _sentPitches[note] = pitch;
            Send(MidiInputMessageKind.NotePitch, note, pitch, channel);
        }
    }

    private bool IsMember(int channel)
        => (channel >= 1 && channel <= _lowerZoneMembers) || (channel < ChannelCount - 1 && channel >= ChannelCount - 1 - _upperZoneMembers);

    private void SendToActiveNotes(MidiInputMessageKind kind, int channel, double value)
    {
        for (UInt128 notes = _activeNotes[channel]; notes != UInt128.Zero; notes &= notes - 1)
        {
            Send(kind, (int)UInt128.TrailingZeroCount(notes), value, channel);
        }
    }

    private void Send(MidiInputMessageKind kind, int number, double value, int channel) => _messageReceived(new MidiInputMessage(kind, number, value, _deviceName, channel));

    private static int Index(int channel, int note) => (channel * NoteCount) + note;

    private static UInt128 NoteBit(int note) => UInt128.One << note;
}

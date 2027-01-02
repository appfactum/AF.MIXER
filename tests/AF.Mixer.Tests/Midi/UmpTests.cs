using AF.Mixer.Midi;
using AF.Mixer.ViewModels.Midi;
using AF.Mixer.ViewModels.Services;

namespace AF.Mixer.Tests.Midi;

/// <summary>Universal MIDI Packets: Auflösung, Übersetzung, System Exclusive und Decoder.</summary>
public sealed class UmpTests
{
    [Fact]
    public void Scaling_KeepsMinimumCenterMaximum_AndEverySevenBitValue()
    {
        Assert.Equal(0u, MidiScaling.ScaleUp(0, 7, 16));
        Assert.Equal(0x8000u, MidiScaling.ScaleUp(64, 7, 16));
        Assert.Equal(0xFFFFu, MidiScaling.ScaleUp(127, 7, 16));
        Assert.Equal(0x8000_0000u, MidiScaling.ScaleUp(8192, 14, 32));
        Assert.Equal(uint.MaxValue, MidiScaling.ScaleUp(16_383, 14, 32));
        for (uint value = 0; value < 128; value++)
        {
            Assert.Equal(value, MidiScaling.ScaleDown(MidiScaling.ScaleUp(value, 7, 32), 32, 7));
            Assert.Equal(value / 127.0, MidiScaling.ToUnit32(MidiScaling.ScaleUp(value, 7, 32)), 8);
            Assert.Equal(value / 127.0, MidiScaling.ToUnit16((ushort)MidiScaling.ScaleUp(value, 7, 16)), 2e-5);
        }

        for (uint value = 0; value < 16_384; value++)
        {
            Assert.Equal(value, MidiScaling.ScaleDown(MidiScaling.ScaleUp(value, 14, 32), 32, 14));
        }
    }

    [Fact]
    public void Scaling_RoundTripsNormalizedValues()
    {
        for (double value = -1.0; value <= 1.0; value += 0.01)
        {
            Assert.Equal(value, MidiScaling.ToBipolar32(MidiScaling.FromBipolar32(value)), 8);
            Assert.Equal(Math.Abs(value), MidiScaling.ToUnit32(MidiScaling.FromUnit32(Math.Abs(value))), 8);
        }

        Assert.Equal(0u, MidiScaling.FromUnit32(double.NaN));
    }

    [Fact]
    public void Packets_MatchTheSpecifiedBitLayout()
    {
        // Beispiele nach der Spezifikation: Nachrichtenart, Gruppe, Status, Kanal, Note | Wert.
        Assert.Equal((0x4593_3C00u, 0xABCD_0000u), Words(UniversalMidiPacket.NoteOn(3, 60, 0xABCD, group: 5)));
        Assert.Equal((0x40B2_4A00u, 0x1234_5678u), Words(UniversalMidiPacket.ControlChange(2, 74, 0x1234_5678)));
        Assert.Equal((0x4060_3C00u, 0x8000_0000u), Words(UniversalMidiPacket.PerNotePitchBend(0, 60, 0x8000_0000)));
        Assert.Equal((0x4020_0007u, 0x6000_0000u), Words(UniversalMidiPacket.RegisteredController(0, 0, 7, 0x6000_0000)));
        Assert.Equal((0x40C0_0001u, 0x0500_7903u), Words(UniversalMidiPacket.ProgramChange(0, 5, (0x79 << 7) | 3)));
        Assert.Equal((0x40F0_3C01u, 0u), Words(UniversalMidiPacket.PerNoteManagement(0, 60, detach: false, reset: true)));
        Assert.Equal((0x4090_3C03u, 0x8000_7880u), Words(UniversalMidiPacket.NoteOn(0, 60, 0x8000, pitch: 60.25)));
        Assert.Equal(0x2190_407Fu, UniversalMidiPacket.FromMidi1(0x90, 64, 127, group: 1).Word0);
        Assert.Equal(0xD010_0000u, UniversalMidiPacket.Tempo(120).Word0);
        Assert.Equal(50_000_000u, UniversalMidiPacket.Tempo(120).Word1);
    }

    [Fact]
    public void Translator_JoinsBankProgramAndParameterNumbers()
    {
        MidiTranslator translator = new();
        Assert.False(translator.TryToMidi2(UniversalMidiPacket.FromMidi1(0xB0, 0, 0x79), out _));
        Assert.False(translator.TryToMidi2(UniversalMidiPacket.FromMidi1(0xB0, 32, 3), out _));
        Assert.True(translator.TryToMidi2(UniversalMidiPacket.FromMidi1(0xC0, 5, 0), out UniversalMidiPacket program));
        Assert.Equal(UniversalMidiPacket.ProgramChange(0, 5, (0x79 << 7) | 3), program);

        Assert.False(translator.TryToMidi2(UniversalMidiPacket.FromMidi1(0xB0, 101, 0), out _));
        Assert.False(translator.TryToMidi2(UniversalMidiPacket.FromMidi1(0xB0, 100, 0), out _));
        Assert.True(translator.TryToMidi2(UniversalMidiPacket.FromMidi1(0xB0, 6, 12), out UniversalMidiPacket range));
        Assert.Equal((Midi2Status.RegisteredController, 12u), ((Midi2Status)range.Status, range.Word1 >> 25));

        // Ein zweiter Kanal kennt die Auswahl nicht.
        Assert.True(translator.TryToMidi2(UniversalMidiPacket.FromMidi1(0xB1, 6, 12), out UniversalMidiPacket plain));
        Assert.Equal(Midi2Status.ControlChange, (Midi2Status)plain.Status);
    }

    [Fact]
    public void Translator_TurnsEveryMidi1ChannelMessageThereAndBack()
    {
        MidiTranslator translator = new();
        int[] messages = new int[MidiTranslator.MaximumMidi1Messages];
        foreach (int status in (int[])[0x80, 0x90, 0xA0, 0xB0, 0xC0, 0xD0, 0xE0])
        {
            for (int data1 = 7; data1 < 95; data1 += 11)
            {
                for (int data2 = 1; data2 < 128; data2 += 9)
                {
                    int second = status is 0xC0 or 0xD0 ? 0 : data2;
                    Assert.True(translator.TryToMidi2(UniversalMidiPacket.FromMidi1(status | 4, data1, second), out UniversalMidiPacket translated));
                    Assert.Equal(1, MidiTranslator.ToMidi1(translated, messages));
                    Assert.Equal(status | 4 | (data1 << 8) | (second << 16), messages[0]);
                }
            }
        }

        // Ganz leise Noten bleiben Noten, denn Anschlag 0 hieße in MIDI 1.0 „Note aus“.
        Assert.Equal(1, MidiTranslator.ToMidi1(UniversalMidiPacket.NoteOn(0, 60, 1), messages));
        Assert.Equal(0x90 | (60 << 8) | (1 << 16), messages[0]);

        // Ausdruck einzelner Noten gibt es in MIDI 1.0 nicht.
        Assert.Equal(0, MidiTranslator.ToMidi1(UniversalMidiPacket.PerNotePitchBend(0, 60, 0), messages));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(6)]
    [InlineData(7)]
    [InlineData(4_104)]
    public void SystemExclusive_SurvivesPackets_InEveryForm(int length)
    {
        byte[] sevenBit = [.. Enumerable.Range(0, length).Select(index => (byte)(index & 0x7F))];
        byte[] eightBit = [.. Enumerable.Range(0, length).Select(index => (byte)(index * 37))];
        SystemExclusiveMessage seven = Assemble(SystemExclusivePackets.FromSevenBit([0xF0, .. sevenBit, 0xF7], group: 2));
        Assert.Equal((SystemExclusiveFormat.SevenBit, 2), (seven.Format, seven.Group));
        Assert.Equal(sevenBit, seven.Data);

        SystemExclusiveMessage eight = Assemble(SystemExclusivePackets.FromEightBit(eightBit, streamIdentifier: 9, group: 1));
        Assert.Equal((SystemExclusiveFormat.EightBit, 1), (eight.Format, eight.Group));
        Assert.Equal(eightBit, eight.Data);

        SystemExclusiveMessage mixed = Assemble(SystemExclusivePackets.FromMixedDataSet(eightBit, (1, 2, 3, 4), identifier: 3, chunkBytes: 1_000));
        Assert.Equal(SystemExclusiveFormat.MixedDataSet, mixed.Format);
        Assert.Equal(eightBit, mixed.Data);
    }

    [Fact]
    public void SystemExclusive_InterleavedStreamsDoNotMix_AndBrokenOnesAreDropped()
    {
        byte[] first = new byte[40];
        byte[] second = new byte[40];
        Array.Fill(second, (byte)7);
        uint[] firstWords = SystemExclusivePackets.FromEightBit(first, 1);
        uint[] secondWords = SystemExclusivePackets.FromEightBit(second, 2);
        SystemExclusiveAssembler assembler = new();
        List<SystemExclusiveMessage> messages = [];
        for (int offset = 0; offset < firstWords.Length; offset += 4)
        {
            foreach (uint[] words in (uint[][])[firstWords, secondWords])
            {
                if (assembler.Add(new UniversalMidiPacket(words[offset], words[offset + 1], words[offset + 2], words[offset + 3])) is { } message)
                {
                    messages.Add(message);
                }
            }
        }

        Assert.Equal([first, second], messages.Select(message => message.Data));

        // Ende ohne Anfang.
        Assert.Null(assembler.Add(new UniversalMidiPacket(0x3032_0102u, 0)));
    }

    [Fact]
    public void SystemExclusive_SplitsFiles_ReadsHexText_AndNamesTheDevice()
    {
        byte[] file = [0x00, 0xF0, 0x43, 0x10, 0xF7, 0xF0, 0x41, 0xF8, 0x02, 0xF7, 0xF0, 0x01];
        IReadOnlyList<byte[]> messages = SystemExclusiveMessage.SplitFramed(file);
        Assert.Equal(2, messages.Count);
        Assert.Equal([0xF0, 0x43, 0x10, 0xF7], messages[0]);

        Assert.Equal([0xF0, 0x7E, 0x7F, 0x06, 0x01, 0xF7], Assert.Single(SystemExclusiveMessage.ParseHex("f0 7E,7F 06-01 F7")!));
        Assert.Null(SystemExclusiveMessage.ParseHex("F0 7E 7F"));
        Assert.Null(SystemExclusiveMessage.ParseHex("F0 7E F7 12"));
        Assert.Null(SystemExclusiveMessage.ParseHex("Hallo"));

        Assert.Equal("Yamaha", new SystemExclusiveMessage(SystemExclusiveFormat.SevenBit, [0x43, 0, 9, 0x20]).Describe());
        Assert.Equal("Novation", new SystemExclusiveMessage(SystemExclusiveFormat.SevenBit, [0, 0x20, 0x29, 1]).Describe());
        Assert.Equal("Identity Reply · Roland", new SystemExclusiveMessage(SystemExclusiveFormat.SevenBit, [0x7E, 0x10, 6, 2, 0x41, 0, 0]).Describe());
    }

    [Fact]
    public void Decoder_GivesMidi1DevicesTheSameValuesAsBefore()
    {
        (UmpInputDecoder decoder, List<MidiInputMessage> messages, _) = CreateDecoder();
        decoder.Process(UniversalMidiPacket.FromMidi1(0x92, 60, 100));
        decoder.Process(UniversalMidiPacket.FromMidi1(0x92, 60, 0));
        decoder.Process(UniversalMidiPacket.FromMidi1(0xB2, 21, 3));
        decoder.Process(UniversalMidiPacket.FromMidi1(0xB2, 1, 127));
        decoder.Process(UniversalMidiPacket.FromMidi1(0xE2, 0, 64));
        Assert.Equal(
            [MidiInputMessageKind.NoteOn, MidiInputMessageKind.NoteOff, MidiInputMessageKind.ControlChange, MidiInputMessageKind.ModulationWheel, MidiInputMessageKind.PitchBend],
            messages.Select(message => message.Kind));
        Assert.Equal(100 / 127.0, messages[0].Value, 4);
        Assert.Equal(2, messages[0].Channel);
        Assert.Equal((21, 3), (messages[2].NoteNumber, (int)Math.Round(messages[2].Value * 127.0)));
        Assert.Equal(1.0, messages[3].Value, 9);
        Assert.Equal(0.0, messages[4].Value, 9);
    }

    [Fact]
    public void Decoder_TurnsPerNoteMessagesIntoSemitones()
    {
        (UmpInputDecoder decoder, List<MidiInputMessage> messages, _) = CreateDecoder();

        // Bereich 12 Halbtöne, halber Ausschlag nach oben.
        decoder.Process(UniversalMidiPacket.RegisteredController(0, 0, UniversalMidiPacket.PerNotePitchBendRangeIndex, 12u << 25));
        decoder.Process(UniversalMidiPacket.NoteOn(0, 60, 0xFFFF));
        decoder.Process(UniversalMidiPacket.PerNotePitchBend(0, 60, 0xC000_0000));
        MidiInputMessage pitch = messages.Last();
        Assert.Equal((MidiInputMessageKind.NotePitch, 60), (pitch.Kind, pitch.NoteNumber));
        Assert.Equal(6.0, pitch.Value, 5);

        // Genaue Tonhöhe im Anschlag: ein Viertelton über 62; die Verstimmung kommt vor dem Anschlag.
        messages.Clear();
        decoder.Process(UniversalMidiPacket.NoteOn(0, 62, 0x8000, pitch: 62.5));
        Assert.Equal([MidiInputMessageKind.NotePitch, MidiInputMessageKind.NoteOn], messages.Select(message => message.Kind));
        Assert.Equal(0.5, messages[0].Value, 6);

        messages.Clear();
        decoder.Process(UniversalMidiPacket.PerNoteManagement(0, 60, detach: false, reset: true));
        Assert.Contains(messages, message => message.Kind == MidiInputMessageKind.NotePitch && message.NoteNumber == 60 && message.Value == 0.0);
    }

    [Fact]
    public void Decoder_FollowsMpeZones()
    {
        (UmpInputDecoder decoder, List<MidiInputMessage> messages, _) = CreateDecoder();

        // MPE-Ansage auf Kanal 1: 15 Notenkanäle.
        foreach ((int controller, int value) in (ReadOnlySpan<(int, int)>)[(101, 0), (100, 6), (6, 15)])
        {
            decoder.Process(UniversalMidiPacket.FromMidi1(0xB0, controller, value));
        }

        decoder.Process(UniversalMidiPacket.FromMidi1(0x91, 60, 90));
        decoder.Process(UniversalMidiPacket.FromMidi1(0x92, 64, 90));
        messages.Clear();
        decoder.Process(UniversalMidiPacket.FromMidi1(0xE2, 127, 127));
        decoder.Process(UniversalMidiPacket.FromMidi1(0xD1, 127, 0));
        decoder.Process(UniversalMidiPacket.FromMidi1(0xB1, 74, 127));
        decoder.Process(UniversalMidiPacket.FromMidi1(0xE0, 127, 127));
        Assert.Equal(
            [(MidiInputMessageKind.NotePitch, 64, 48.0), (MidiInputMessageKind.PolyPressure, 60, 1.0), (MidiInputMessageKind.NoteTimbre, 60, 1.0), (MidiInputMessageKind.PitchBend, 0, 1.0)],
            messages.Select(message => (message.Kind, message.NoteNumber, Math.Round(message.Value, 6))));
    }

    [Fact]
    public void Decoder_AllocatesNothingForNotesAndControllers()
    {
        UmpInputDecoder decoder = new("Gerät", _ => { }, _ => { });
        UniversalMidiPacket on = UniversalMidiPacket.NoteOn(0, 60, 0x9000);
        UniversalMidiPacket bend = UniversalMidiPacket.PerNotePitchBend(0, 60, 0x9000_0000);
        UniversalMidiPacket controller = UniversalMidiPacket.ControlChange(0, 20, 5);
        for (int round = 0; round < 2; round++)
        {
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int repeat = 0; repeat < 1_000; repeat++)
            {
                decoder.Process(on);
                decoder.Process(bend);
                decoder.Process(controller);
            }

            if (round == 1)
            {
                Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
            }
        }
    }

    [Fact]
    public void DeviceNames_FindRenamedDevices_ButNeverGuess()
    {
        Assert.Equal("Roland A-88MK2 Keyboard Controller", MidiDeviceNames.Resolve("Roland A-88MK2 Keyboard Control", ["X-Touch", "Roland A-88MK2 Keyboard Controller"]));
        Assert.Equal("X-Touch", MidiDeviceNames.Resolve("X-Touch", ["MIDIIN2 (X-Touch)", "X-Touch"]));
        Assert.Equal("Keystep", MidiDeviceNames.Resolve("Keystep", ["Arturia KeyStep 32", "Arturia KeyStep 37"]));
    }

    private static (uint, uint) Words(in UniversalMidiPacket packet) => (packet.Word0, packet.Word1);

    private static SystemExclusiveMessage Assemble(ReadOnlySpan<uint> words)
    {
        SystemExclusiveAssembler assembler = new();
        List<SystemExclusiveMessage> messages = [];
        while (UniversalMidiPacket.TryRead(ref words, out UniversalMidiPacket packet))
        {
            if (assembler.Add(packet) is { } message)
            {
                messages.Add(message);
            }
        }

        Assert.True(words.IsEmpty);
        return Assert.Single(messages);
    }

    private static (UmpInputDecoder Decoder, List<MidiInputMessage> Messages, List<SystemExclusiveMessage> SystemExclusive) CreateDecoder()
    {
        List<MidiInputMessage> messages = [];
        List<SystemExclusiveMessage> systemExclusive = [];
        return (new UmpInputDecoder("Gerät", messages.Add, systemExclusive.Add), messages, systemExclusive);
    }
}

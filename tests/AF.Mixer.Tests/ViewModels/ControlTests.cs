using AF.Mixer.Model;
using AF.Mixer.ViewModels;
using AF.Mixer.ViewModels.Control;
using AF.Mixer.ViewModels.Devices;
using AF.Mixer.ViewModels.Menus;
using AF.Mixer.ViewModels.Services;
using Xunit;

namespace AF.Mixer.Tests.ViewModels;

/// <summary>Etappe 15: MIDI-Learn, Mackie Control und Vorlagen für Tastenkürzel.</summary>
public sealed class ControlTests
{
    [Fact]
    public void ControlInput_TranslatesControllersNotesAndPitchBend()
    {
        MidiControlInput cc = MidiControlInput.From(new MidiInputMessage(MidiInputMessageKind.ControlChange, 21, 100 / 127.0, "Pad", 2))!.Value;
        Assert.Equal((MidiMappingSource.ControlChange, 21, 2, 100, true), (cc.Source, cc.Number, cc.Channel, cc.RawValue, cc.IsPress));

        MidiControlInput wheel = MidiControlInput.From(new MidiInputMessage(MidiInputMessageKind.ModulationWheel, 0, 0.25))!.Value;
        Assert.Equal((MidiMappingSource.ControlChange, 1), (wheel.Source, wheel.Number));

        MidiControlInput note = MidiControlInput.From(new MidiInputMessage(MidiInputMessageKind.NoteOff, 36, 0.0))!.Value;
        Assert.Equal((MidiMappingSource.Note, 36, false), (note.Source, note.Number, note.IsPress));

        MidiControlInput bend = MidiControlInput.From(new MidiInputMessage(MidiInputMessageKind.PitchBend, 0, 0.5))!.Value;
        Assert.Equal(0.75, bend.Normalized, 9);
        Assert.Null(MidiControlInput.From(new MidiInputMessage(MidiInputMessageKind.ChannelPressure, 0, 0.3)));
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(5, 5)]
    [InlineData(127, -1)] // Zweierkomplement
    [InlineData(120, -8)]
    [InlineData(65, -1)]  // Vorzeichenbit
    [InlineData(70, -6)]
    [InlineData(64, 0)]
    public void RelativeEncoders_UnderstandBothCommonEncodings(int raw, int ticks)
        => Assert.Equal(ticks, MidiMappingEngine.RelativeTicks(raw));

    [Fact]
    public void MappingEngine_ModesBehaveAsDescribed()
    {
        MidiMappingEngine engine = new();
        MidiMappingDefinition absolute = new() { Source = MidiMappingSource.ControlChange, Number = 7, Mode = MidiMappingMode.Absolute };
        Assert.Equal(new MidiMappingAction(MidiMappingActionKind.SetValue, 0.3), engine.Evaluate(absolute, Cc(7, 0.3), 0.9));

        // Abholen: weit weg nichts, in der Nähe oder beim Überqueren greifen.
        MidiMappingDefinition pickup = new() { Source = MidiMappingSource.ControlChange, Number = 8, Mode = MidiMappingMode.Pickup };
        Assert.Equal(MidiMappingActionKind.None, engine.Evaluate(pickup, Cc(8, 0.1), 0.6).Kind);
        Assert.Equal(MidiMappingActionKind.None, engine.Evaluate(pickup, Cc(8, 0.4), 0.6).Kind);
        Assert.Equal(MidiMappingActionKind.SetValue, engine.Evaluate(pickup, Cc(8, 0.7), 0.6).Kind);

        MidiMappingDefinition relative = new() { Source = MidiMappingSource.ControlChange, Number = 9, Mode = MidiMappingMode.Relative };
        Assert.Equal(0.53, engine.Evaluate(relative, new MidiControlInput(MidiMappingSource.ControlChange, 9, 0, string.Empty, 3 / 127.0, 3, false), 0.5).Normalized, 9);
        Assert.Equal(0.49, engine.Evaluate(relative, new MidiControlInput(MidiMappingSource.ControlChange, 9, 0, string.Empty, 1.0, 127, true), 0.5).Normalized, 9);

        // Umschalten nur auf der steigenden Flanke (Taster schickt 127 und 0).
        MidiMappingDefinition toggle = new() { Source = MidiMappingSource.ControlChange, Number = 10, Mode = MidiMappingMode.Toggle };
        Assert.Equal(MidiMappingActionKind.Toggle, engine.Evaluate(toggle, Cc(10, 1.0), 0).Kind);
        Assert.Equal(MidiMappingActionKind.None, engine.Evaluate(toggle, Cc(10, 1.0), 1).Kind);
        Assert.Equal(MidiMappingActionKind.None, engine.Evaluate(toggle, Cc(10, 0.0), 1).Kind);
        Assert.Equal(MidiMappingActionKind.Toggle, engine.Evaluate(toggle, Cc(10, 1.0), 1).Kind);

        MidiMappingDefinition trigger = new() { Source = MidiMappingSource.Note, Number = 40, Mode = MidiMappingMode.Trigger };
        Assert.Equal(MidiMappingActionKind.Trigger, engine.Evaluate(trigger, new MidiControlInput(MidiMappingSource.Note, 40, 0, string.Empty, 0.8, 100, true), 0).Kind);
        Assert.Equal(MidiMappingActionKind.None, engine.Evaluate(trigger, new MidiControlInput(MidiMappingSource.Note, 40, 0, string.Empty, 0, 0, false), 0).Kind);

        Assert.True(MidiMappingEngine.Matches(new MidiMappingDefinition { Source = MidiMappingSource.ControlChange, Number = 7, Channel = -1 }, Cc(7, 0.5)));
        Assert.False(MidiMappingEngine.Matches(new MidiMappingDefinition { Source = MidiMappingSource.ControlChange, Number = 7, Channel = 3 }, Cc(7, 0.5)));
        Assert.False(MidiMappingEngine.Matches(new MidiMappingDefinition { Source = MidiMappingSource.ControlChange, Number = 7, DeviceName = "Other" }, Cc(7, 0.5)));
        Assert.Equal(MidiMappingMode.Toggle, MidiMappingEngine.DefaultMode(MidiMappingSource.ControlChange, isBooleanTarget: true, isCommand: false));
        Assert.Equal(MidiMappingMode.Trigger, MidiMappingEngine.DefaultMode(MidiMappingSource.Note, isBooleanTarget: false, isCommand: true));
    }

    [Fact]
    public void MidiLearn_LearnsAFaderAndThenControlsIt()
    {
        using MainViewModel main = AudioRecoveryTests.CreateMainViewModel(new AudioRecoveryTests.FakeAudioOutputService());
        TrackViewModel track = main.Tracks[0];
        main.IsMidiLearnActive = true;
        track.VolumeDecibels = -7.25; // Regler in AF.MIXER bewegen → Ziel
        Assert.Equal("MidiLearn_TargetChosen", main.StatusText);

        main.HandleMidiInput(new MidiInputMessage(MidiInputMessageKind.ControlChange, 21, 0.2, "Pad", 0));
        MidiMappingDefinition mapping = Assert.Single(main.MidiMappings);
        Assert.Equal((MidiMappingSource.ControlChange, 21, track.ChannelKey, RoutingKeys.Volume, MidiMappingMode.Absolute), (mapping.Source, mapping.Number, mapping.ChannelKey, mapping.TargetKey, mapping.Mode));
        Assert.Equal(-7.25, track.VolumeDecibels); // das Lernen selbst verstellt nichts
        main.IsMidiLearnActive = false;

        ControlTarget target = main.ResolveControlTarget(track.ChannelKey, RoutingKeys.Volume)!;
        main.HandleMidiInput(new MidiInputMessage(MidiInputMessageKind.ControlChange, 21, 1.0, "Pad", 0));
        Assert.Equal(target.Maximum, track.VolumeDecibels, 6);
        main.HandleMidiInput(new MidiInputMessage(MidiInputMessageKind.ControlChange, 21, 0.5, "Pad", 0));
        Assert.Equal(target.Minimum + ((target.Maximum - target.Minimum) * 0.5), track.VolumeDecibels, 6);

        // Andere Geräte und Regler bleiben frei.
        main.HandleMidiInput(new MidiInputMessage(MidiInputMessageKind.ControlChange, 22, 1.0, "Pad", 0));
        Assert.Equal(target.Minimum + ((target.Maximum - target.Minimum) * 0.5), track.VolumeDecibels, 6);
        Assert.Contains(main.MidiLearnMenu, entry => entry.Title.StartsWith("MidiLearn_SourceControl", StringComparison.Ordinal));
    }

    [Fact]
    public void MidiLearn_ButtonsToggleMuteAndTriggerCommands()
    {
        using MainViewModel main = AudioRecoveryTests.CreateMainViewModel(new AudioRecoveryTests.FakeAudioOutputService());
        TrackViewModel track = main.Tracks[1];
        main.IsMidiLearnActive = true;
        track.IsMuted = true;
        track.IsMuted = false;
        main.HandleMidiInput(new MidiInputMessage(MidiInputMessageKind.NoteOn, 36, 0.9, "Pad", 9));
        main.HandleMidiInput(new MidiInputMessage(MidiInputMessageKind.NoteOff, 36, 0.0, "Pad", 9));
        Assert.Equal(MidiMappingMode.Toggle, Assert.Single(main.MidiMappings).Mode);

        main.BeginLearnCommand("transport.metronome");
        main.HandleMidiInput(new MidiInputMessage(MidiInputMessageKind.NoteOn, 37, 0.9, "Pad", 9));
        main.HandleMidiInput(new MidiInputMessage(MidiInputMessageKind.NoteOff, 37, 0.0, "Pad", 9));
        Assert.Equal(2, main.MidiMappings.Count);
        Assert.Equal(MidiMappingMode.Trigger, main.MidiMappings[1].Mode);
        main.IsMidiLearnActive = false;

        main.HandleMidiInput(new MidiInputMessage(MidiInputMessageKind.NoteOn, 36, 0.9, "Pad", 9));
        Assert.True(track.IsMuted);
        main.HandleMidiInput(new MidiInputMessage(MidiInputMessageKind.NoteOff, 36, 0.0, "Pad", 9));
        Assert.True(track.IsMuted);
        main.HandleMidiInput(new MidiInputMessage(MidiInputMessageKind.NoteOn, 36, 0.9, "Pad", 9));
        Assert.False(track.IsMuted);

        bool metronome = main.IsMetronomeEnabled;
        main.HandleMidiInput(new MidiInputMessage(MidiInputMessageKind.NoteOn, 37, 0.9, "Pad", 9));
        Assert.NotEqual(metronome, main.IsMetronomeEnabled);

        main.RemoveMidiMapping(main.MidiMappings[0]);
        main.HandleMidiInput(new MidiInputMessage(MidiInputMessageKind.NoteOn, 36, 0.9, "Pad", 9));
        Assert.False(track.IsMuted);
        main.ClearMidiMappings();
        Assert.Empty(main.MidiMappings);
    }

    [Fact]
    public void MidiLearn_ControlsEffectParametersAndRelativeEncoders()
    {
        using MainViewModel main = AudioRecoveryTests.CreateMainViewModel(new AudioRecoveryTests.FakeAudioOutputService());
        TrackViewModel track = main.Tracks[0];
        DeviceTargetViewModel target = main.Devices!.TargetFor(track)!;
        main.Devices.AddEffect(target, "phaser");
        EffectDefinition phaser = target.ChainDefinitions.Single(effect => effect.Kind == "phaser");

        main.IsMidiLearnActive = true;
        main.Devices.ChangeParameter(phaser, "rate", 1.0);
        main.HandleMidiInput(new MidiInputMessage(MidiInputMessageKind.ControlChange, 70, 0.5));
        MidiMappingDefinition mapping = Assert.Single(main.MidiMappings);
        Assert.Equal(RoutingKeys.EffectParameter(phaser.Identifier, "rate"), mapping.TargetKey);
        main.IsMidiLearnActive = false;

        main.HandleMidiInput(new MidiInputMessage(MidiInputMessageKind.ControlChange, 70, 0.0));
        Assert.Equal(0.02, phaser.Parameters["rate"], 6);

        main.SetMidiMappingMode(mapping, MidiMappingMode.Relative);
        main.HandleMidiInput(new MidiInputMessage(MidiInputMessageKind.ControlChange, 70, 10 / 127.0));
        ControlTarget rate = main.ResolveControlTarget(track.ChannelKey, mapping.TargetKey)!;
        Assert.Equal(0.02 + ((rate.Maximum - rate.Minimum) * 0.1), phaser.Parameters["rate"], 6);
    }

    [Fact]
    public void MidiMappings_AreSavedWithTheProject()
    {
        ProjectDocument project = new();
        project.MidiMappings.Add(new MidiMappingDefinition { DeviceName = "Pad", Channel = 9, Source = MidiMappingSource.Note, Number = 36, ChannelKey = MidiMappingDefinition.CommandChannel, TargetKey = "transport.play", Mode = MidiMappingMode.Trigger });
        ProjectDocument loaded = ProjectSerializer.FromJson(ProjectSerializer.ToJson(project));
        MidiMappingDefinition mapping = Assert.Single(loaded.MidiMappings);
        Assert.Equal(("Pad", 9, MidiMappingSource.Note, 36, "transport.play", MidiMappingMode.Trigger, true), (mapping.DeviceName, mapping.Channel, mapping.Source, mapping.Number, mapping.TargetKey, mapping.Mode, mapping.IsCommand));
    }

    [Fact]
    public void Mackie_ProtocolHelpers()
    {
        Assert.Equal(6.0, MackieControlProtocol.FaderToDecibels(1.0), 9);
        Assert.Equal(-6.0, MackieControlProtocol.FaderToDecibels(0.5), 1);
        Assert.Equal(-120.0, MackieControlProtocol.FaderToDecibels(0.0));
        Assert.Equal(0.7079, MackieControlProtocol.DecibelsToFader(0.0), 3);
        Assert.Equal(16_383, MackieControlProtocol.FaderRaw(1.0));
        Assert.Equal(-3, MackieControlProtocol.RelativeTicks(0x43));
        Assert.Equal(3, MackieControlProtocol.RelativeTicks(0x03));
        Assert.Equal(6, MackieControlProtocol.PanRing(0.0));
        Assert.Equal("Baesse ", MackieControlProtocol.Strip("Bässe"));
        Assert.Equal("  -6.0 ", MackieControlProtocol.Strip("-6.0", alignRight: true));
        Assert.Equal([0xF0, 0x00, 0x00, 0x66, 0x14, 0x12, 56, (byte)'H', (byte)'i', 0xF7], MackieControlProtocol.DisplayMessage(56, "Hi"));
        Assert.Equal("  5 2 3500", MackieControlProtocol.FormatBeats(MeterMap.Constant(4, 4), 17.625));
        Assert.Equal('7', MackieControlProtocol.TimecodeCharacter('7'));
        Assert.Equal(1, MackieControlProtocol.TimecodeCharacter('A'));
    }

    [Fact]
    public void Mackie_FadersButtonsAndFeedback()
    {
        RecordingMidiOutput output = new();
        using MainViewModel main = CreateWithOutput(output);
        main.ConnectControlSurface("MCU", "MCU Out");
        MackieControlSurface surface = main.ControlSurface!;
        Assert.Equal("MCU Out", output.OpenDeviceName);
        TrackViewModel first = main.Tracks[0];
        TrackViewModel second = main.Tracks[1];
        Assert.Contains(output.SysEx, message => message[6] == 0 && System.Text.Encoding.ASCII.GetString(message, 7, message.Length - 8).StartsWith(MackieControlProtocol.Strip(first.Name), StringComparison.Ordinal));
        double panBefore = first.Pan;
        main.HandleMidiInput(new MidiInputMessage(MidiInputMessageKind.PitchBend, 0, 0.0, "MCU", 0)); // Mitte = −6 dB
        Assert.Equal(-6.0, first.VolumeDecibels, 1);
        main.HandleMidiInput(new MidiInputMessage(MidiInputMessageKind.NoteOn, 0x11, 1.0, "MCU", 0)); // Mute 2
        Assert.True(second.IsMuted);
        main.HandleMidiInput(new MidiInputMessage(MidiInputMessageKind.ControlChange, 0x10, 0x45 / 127.0, "MCU", 0)); // V-Pot 1: 5 Rasten links
        Assert.Equal(Math.Clamp(panBefore - 0.1, -1.0, 1.0), first.Pan, 6);
        main.HandleMidiInput(new MidiInputMessage(MidiInputMessageKind.NoteOn, 0x19, 1.0, "MCU", 0)); // Select 2
        Assert.Same(second, main.SelectedTrack!);

        output.Clear();
        surface.Refresh();
        Assert.Contains((0x90, 0x11, 0x7F), output.Short); // Mute-Leuchte 2
        Assert.Contains((0x90, 0x19, 0x7F), output.Short); // Select-Leuchte 2
        Assert.DoesNotContain(output.Short, message => message.Status == 0xE0); // Fader 1 steht schon dort

        // Nur Änderungen werden gesendet; ein berührter Fader wird nicht verstellt.
        output.Clear();
        surface.Refresh();
        Assert.DoesNotContain(output.Short, message => message.Status == 0x90);
        main.HandleMidiInput(new MidiInputMessage(MidiInputMessageKind.NoteOn, 0x69, 1.0, "MCU", 0)); // Fader 2 berührt
        second.VolumeDecibels = -20.0;
        surface.Refresh();
        Assert.DoesNotContain(output.Short, message => message.Status == 0xE1);
        main.HandleMidiInput(new MidiInputMessage(MidiInputMessageKind.NoteOff, 0x69, 0.0, "MCU", 0));
        surface.Refresh();
        Assert.Contains(output.Short, message => message.Status == 0xE1);

        // Bank weiter: Fader 1 steuert jetzt Spur 2.
        main.HandleMidiInput(new MidiInputMessage(MidiInputMessageKind.NoteOn, 0x31, 1.0, "MCU", 0));
        Assert.Equal(1, surface.BankOffset);
        main.HandleMidiInput(new MidiInputMessage(MidiInputMessageKind.PitchBend, 0, 1.0, "MCU", 0));
        Assert.Equal(6.0, second.VolumeDecibels, 1);

        // Transport und Jog-Rad.
        main.HandleMidiInput(new MidiInputMessage(MidiInputMessageKind.ControlChange, 0x3C, 8 / 127.0, "MCU", 0));
        Assert.Equal(2.0, main.PlaybackEngineForPreview!.TargetPositionBeats, 3);
        main.HandleMidiInput(new MidiInputMessage(MidiInputMessageKind.NoteOn, 0x5C, 1.0, "MCU", 0)); // Vorspulen
        Assert.Equal(4.0, main.PlaybackEngineForPreview.TargetPositionBeats, 3);
        bool loop = main.IsLoopEnabled;
        main.HandleMidiInput(new MidiInputMessage(MidiInputMessageKind.NoteOn, 0x56, 1.0, "MCU", 0)); // Cycle
        Assert.NotEqual(loop, main.IsLoopEnabled);

        // Nachrichten des Pults spielen keine Noten und lösen keine Zuweisungen aus.
        Assert.False(main.HandleControlInput(new MidiControlInput(MidiMappingSource.Note, 0x5E, 0, "Other", 1, 127, true)));

        main.ConnectControlSurface(string.Empty, string.Empty);
        Assert.Null(main.ControlSurface);
        Assert.Equal(string.Empty, main.AppSettings.MackieInputDeviceName);
    }

    [Fact]
    public void KeymapTemplates_SetFamiliarShortcutsAndResolveConflicts()
    {
        using MainViewModel main = AudioRecoveryTests.CreateMainViewModel(new AudioRecoveryTests.FakeAudioOutputService());
        string Shortcut(string identifier) => string.Join(",", main.CommandDefinitions.Single(definition => definition.Identifier == identifier).Shortcuts.Select(shortcut => shortcut.ToStorageText()));

        Assert.Equal("C", Shortcut("transport.metronome"));
        main.ApplyKeymapTemplate("logic");
        Assert.Equal("C", Shortcut("transport.loop"));
        Assert.Equal("K", Shortcut("transport.metronome"));
        Assert.Equal("X", Shortcut("view.mixer"));
        Assert.Equal("Keymap_Logic", main.KeymapTemplateName);
        Assert.Equal("logic", main.AppSettings.KeymapTemplate);
        Assert.Equal(1, main.KeyboardShortcuts.Count(binding => binding.Shortcut.ToStorageText() == "C"));

        main.ApplyKeymapTemplate("ableton");
        Assert.Equal("F9", Shortcut("transport.record"));
        Assert.Equal("Control+E", Shortcut("edit.split"));
        Assert.Equal("Control+Shift+R", Shortcut("project.export"));
        Assert.Equal("C", Shortcut("transport.metronome")); // Logic-Belegung ist weg

        foreach (KeymapTemplate template in KeymapTemplates.All)
        {
            Assert.All(template.Shortcuts.Keys, identifier => Assert.Contains(main.CommandDefinitions, definition => definition.Identifier == identifier));
            Assert.All(template.Shortcuts.Values, text => Assert.True(ShortcutKey.TryParse(text, out _), text));
            Assert.Equal(template.Shortcuts.Count, template.Shortcuts.Values.Distinct().Count());
        }

        main.ApplyKeymapTemplate(KeymapTemplates.DefaultIdentifier);
        Assert.Equal("Control+T", Shortcut("edit.split"));
        Assert.Empty(main.AppSettings.ShortcutOverrides);
    }

    private static MidiControlInput Cc(int number, double value)
        => new(MidiMappingSource.ControlChange, number, 0, string.Empty, value, (int)Math.Round(value * 127.0), value >= 0.5);

    private static MainViewModel CreateWithOutput(IMidiOutputService output) => new(
        new AudioRecoveryTests.KeyEchoLocalization(),
        new AudioRecoveryTests.FakeThemeService(),
        new AudioRecoveryTests.FakeAudioOutputService(),
        new AudioRecoveryTests.FakeFileDialogService(),
        new AudioRecoveryTests.ImmediateDialogService(),
        new AudioRecoveryTests.FakeMidiInputService(),
        midiOutputService: output);

    private sealed class RecordingMidiOutput : IMidiOutputService
    {
        public List<(int Status, int Data1, int Data2)> Short { get; } = [];

        public List<byte[]> SysEx { get; } = [];

        public IReadOnlyList<string> DeviceNames => ["MCU Out"];

        public string OpenDeviceName { get; private set; } = string.Empty;

        public bool Open(string deviceName)
        {
            OpenDeviceName = deviceName;
            return true;
        }

        public void Close() => OpenDeviceName = string.Empty;

        public void SendShortMessage(int status, int data1, int data2) => Short.Add((status, data1, data2));

        public void SendSystemExclusive(byte[] message) => SysEx.Add(message);

        public void Clear()
        {
            Short.Clear();
            SysEx.Clear();
        }

        public void Dispose()
        {
        }
    }
}

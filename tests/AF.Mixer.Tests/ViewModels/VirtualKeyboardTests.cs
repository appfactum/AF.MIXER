using AF.Mixer.Dsp;
using AF.Mixer.ViewModels;
using AF.Mixer.ViewModels.Recording;
using AF.Mixer.ViewModels.Settings;

namespace AF.Mixer.Tests.ViewModels;

/// <summary>Virtuelles MIDI-Keyboard: Klaviatur, Computer-Tastatur, Räder, Pedal, Oktave, Transponierung.</summary>
public sealed class VirtualKeyboardTests
{
    private readonly List<(bool On, int Note, double Velocity)> _notes = [];
    private readonly List<(MidiEventType Type, double Value)> _controllers = [];
    private int _closeCount;

    [Fact]
    public void ComputerKeys_PlayWithVelocityAndTranspose_AndReleaseTheRightNote()
    {
        VirtualKeyboardViewModel keyboard = Create();
        keyboard.Velocity = 127;
        Assert.True(keyboard.KeyDown("A"));
        Assert.Equal((true, 60, 1.0), _notes[^1]);
        Assert.True(keyboard.IsSounding(60));

        keyboard.Transpose = 2;
        Assert.True(keyboard.KeyUp("A"));
        Assert.Equal((false, 60, 0.0), _notes[^1]);
        keyboard.KeyDown("A");
        Assert.Equal(62, _notes[^1].Note);
        keyboard.KeyDown("OemPlus");
        Assert.Equal("C5", keyboard.OctaveText);
        keyboard.KeyUp("A");
        Assert.Equal((false, 62, 0.0), _notes[^1]);
        Assert.False(keyboard.KeyDown("Q"));
    }

    [Fact]
    public void ControlKeys_ChangeVelocity_AndXHoldsTheSustainPedal()
    {
        VirtualKeyboardViewModel keyboard = Create();
        keyboard.Velocity = 100;
        Assert.True(keyboard.KeyDown("C"));
        Assert.Equal(84, keyboard.Velocity);
        keyboard.KeyDown("V");
        keyboard.KeyDown("V");
        Assert.Equal(116, keyboard.Velocity);

        keyboard.KeyDown("X");
        Assert.True(keyboard.IsSustainOn);
        Assert.Equal((MidiEventType.SustainPedal, 1.0), _controllers[^1]);
        keyboard.KeyUp("X");
        Assert.False(keyboard.IsSustainOn);
        Assert.Equal((MidiEventType.SustainPedal, 0.0), _controllers[^1]);
    }

    [Fact]
    public void Mouse_PlaysGlidesAndReleases_VelocityFromThePositionOnTheKey()
    {
        VirtualKeyboardViewModel keyboard = Create();
        keyboard.Velocity = 127;
        keyboard.PressWithMouse(48, 1.0);
        Assert.Equal((true, 48, 1.0), _notes[^1]);
        keyboard.PressWithMouse(50, 0.0);
        Assert.Equal((false, 48, 0.0), _notes[^1]);
        Assert.Equal(50, _notes[^2].Note);
        Assert.Equal(0.55, _notes[^2].Velocity, 6);
        keyboard.ReleaseMouse();
        Assert.Equal((false, 50, 0.0), _notes[^1]);
        Assert.False(keyboard.IsSounding(50));
    }

    [Fact]
    public void SameNoteFromMouseAndKeys_SoundsUntilBothRelease()
    {
        VirtualKeyboardViewModel keyboard = Create();
        keyboard.KeyDown("A");
        keyboard.PressWithMouse(60, 1.0);
        keyboard.KeyUp("A");
        Assert.True(keyboard.IsSounding(60));
        Assert.DoesNotContain((false, 60, 0.0), _notes);
        keyboard.ReleaseMouse();
        Assert.Equal((false, 60, 0.0), _notes[^1]);
    }

    [Fact]
    public void Wheels_SendControllers_PanicStopsEverything()
    {
        VirtualKeyboardViewModel keyboard = Create();
        keyboard.PitchBend = 2.0;
        Assert.Equal((MidiEventType.PitchBend, 1.0), _controllers[^1]);
        keyboard.Modulation = 0.4;
        Assert.Equal((MidiEventType.ModulationWheel, 0.4), _controllers[^1]);
        keyboard.KeyDown("D");
        keyboard.IsSustainOn = true;

        keyboard.PanicCommand.Execute(null);
        Assert.Equal((false, 64, 0.0), _notes[^1]);
        Assert.False(keyboard.IsSustainOn);
        Assert.Equal(0.0, keyboard.PitchBend);
        Assert.Equal(MidiEventType.AllNotesOff, _controllers[^1].Type);
        keyboard.CloseCommand.Execute(null);
        Assert.Equal(1, _closeCount);
    }

    [Fact]
    public void ComputerKeyLabels_FollowOctaveAndTranspose()
    {
        VirtualKeyboardViewModel keyboard = Create();
        Assert.Equal("A", keyboard.ComputerKeyFor(60));
        Assert.Contains(keyboard.ComputerKeyFor(68), (string[])["Y", "Z"]);
        Assert.Equal("L", keyboard.ComputerKeyFor(74));
        Assert.Null(keyboard.ComputerKeyFor(59));
        keyboard.Transpose = -1;
        Assert.Equal("A", keyboard.ComputerKeyFor(59));
        keyboard.OctaveDownCommand.Execute(null);
        Assert.Equal("A", keyboard.ComputerKeyFor(47));
    }

    [Fact]
    public void WithAMidiKeyboardConnected_TheOnScreenKeyboardStaysHiddenAtStart()
    {
        using MainViewModel main = new(
            new AudioRecoveryTests.KeyEchoLocalization(),
            new AudioRecoveryTests.FakeThemeService(),
            new AudioRecoveryTests.FakeAudioOutputService(),
            new AudioRecoveryTests.FakeFileDialogService(),
            new AudioRecoveryTests.ImmediateDialogService(),
            new AudioRecoveryTests.FakeMidiInputService { DeviceNames = ["Keystation 61"] },
            new InMemorySettingsStore());
        Assert.False(main.IsComputerKeyboardEnabled);
        Assert.False(main.VirtualKeyboard.IsShown);
    }

    [Fact]
    public void ChordPlayer_AppearsForBeginners_AndFollowsTheKeyOfTheProject()
    {
        using MainViewModel main = new(
            new AudioRecoveryTests.KeyEchoLocalization(),
            new AudioRecoveryTests.FakeThemeService(),
            new AudioRecoveryTests.FakeAudioOutputService(),
            new AudioRecoveryTests.FakeFileDialogService(),
            new AudioRecoveryTests.ImmediateDialogService(),
            new AudioRecoveryTests.FakeMidiInputService(),
            new InMemorySettingsStore());
        VirtualKeyboardViewModel keyboard = main.VirtualKeyboard;
        main.SetAllLevelsCommand.Execute(ComplexityLevel.Standard);
        Assert.False(keyboard.IsChordPlayerVisible);
        main.SetAllLevelsCommand.Execute(ComplexityLevel.Beginner);
        Assert.True(keyboard.IsChordPlayerVisible);
        Assert.Equal(7, keyboard.ChordPads.Count);
        Assert.Equal(main.Project.KeyRootPitchClass, keyboard.ChordPads[0].Chord.RootPitchClass);
        Assert.True(keyboard.ChordPads[0].IsTonic);

        // Keyboard ausgeblendet: auch der Akkord-Spieler ist weg.
        main.IsComputerKeyboardEnabled = false;
        Assert.False(keyboard.IsChordPlayerVisible);
    }

    [Fact]
    public void OneFinger_PlaysTheChordOfTheKeyOnEachKey_AndReleasesAllItsNotes()
    {
        VirtualKeyboardViewModel keyboard = Create();
        keyboard.SetKey(0, isMinor: false);
        keyboard.Velocity = 127;

        // Ohne Akkord-Spieler (nicht Einsteiger oder ausgeblendet): einzelne Töne.
        keyboard.KeyDown("A");
        Assert.Equal([60], Sounding(keyboard));
        keyboard.KeyUp("A");

        keyboard.IsShown = true;
        keyboard.IsBeginner = true;
        Assert.True(keyboard.IsChordPlayerVisible);
        Assert.True(keyboard.IsOneFingerOn);
        keyboard.KeyDown("A"); // C → C-Dur
        Assert.Equal([60, 64, 67], Sounding(keyboard));
        keyboard.KeyDown("S"); // D → d-Moll
        Assert.Equal([60, 62, 64, 65, 67, 69], Sounding(keyboard));
        keyboard.KeyUp("A");
        Assert.Equal([62, 65, 69], Sounding(keyboard));
        keyboard.KeyUp("S");
        Assert.Empty(Sounding(keyboard));

        // Maus: Beim Gleiten wechselt der Akkord; nichts bleibt hängen.
        keyboard.PressWithMouse(67, 1.0); // G → G-Dur
        Assert.Equal([67, 71, 74], Sounding(keyboard));
        keyboard.PressWithMouse(69, 1.0); // A → a-Moll
        Assert.Equal([69, 72, 76], Sounding(keyboard));
        keyboard.ReleaseMouse();
        Assert.Empty(Sounding(keyboard));

        // Ausgeschaltet: wieder einzelne Töne.
        keyboard.IsOneFingerOn = false;
        keyboard.KeyDown("A");
        Assert.Equal([60], Sounding(keyboard));
        keyboard.KeyUp("A");
        Assert.All(_notes.Where(note => note.On), note => Assert.InRange(note.Note, 0, 127));
        Assert.Equal(_notes.Count(note => note.On), _notes.Count(note => !note.On));
    }

    [Fact]
    public void ChordPads_SoundWhileHeld_ByMouseOrNumberKey()
    {
        VirtualKeyboardViewModel keyboard = Create();
        keyboard.SetKey(9, isMinor: true); // a-Moll
        keyboard.IsShown = true;
        keyboard.IsBeginner = true;
        Assert.Equal(7, keyboard.ChordPads.Count);
        ChordPadViewModel tonic = keyboard.ChordPads[0];
        Assert.Equal(9, tonic.Chord.RootPitchClass);
        Assert.Equal(1, tonic.Number);

        keyboard.PressPad(tonic);
        Assert.True(tonic.IsPressed);
        Assert.Equal(3, Sounding(keyboard).Count);
        Assert.All(Sounding(keyboard), note => Assert.True(note % 12 is 9 or 0 or 4, note.ToString(System.Globalization.CultureInfo.InvariantCulture)));
        keyboard.PressPad(keyboard.ChordPads[3]); // gleiten: der vorige Akkord endet
        Assert.False(tonic.IsPressed);
        Assert.True(keyboard.ChordPads[3].IsPressed);
        Assert.Equal(3, Sounding(keyboard).Count);
        keyboard.ReleasePad();
        Assert.Empty(Sounding(keyboard));
        Assert.False(keyboard.ChordPads[3].IsPressed);

        // Zifferntasten 1 … 7 halten die Felder; Wiederholungen der Taste ändern nichts.
        Assert.True(keyboard.KeyDown("D1"));
        Assert.True(keyboard.KeyDown("D1"));
        Assert.True(tonic.IsPressed);
        Assert.Equal(3, Sounding(keyboard).Count);
        Assert.True(keyboard.KeyUp("D1"));
        Assert.False(tonic.IsPressed);
        Assert.Empty(Sounding(keyboard));
        Assert.False(keyboard.KeyDown("D9"));

        // Ohne Akkord-Spieler gehören die Ziffern nicht zum Keyboard.
        keyboard.IsBeginner = false;
        Assert.False(keyboard.KeyDown("D1"));
        Assert.Equal(_notes.Count(note => note.On), _notes.Count(note => !note.On));
    }

    private static List<int> Sounding(VirtualKeyboardViewModel keyboard)
        => [.. Enumerable.Range(0, 128).Where(keyboard.IsSounding)];

    [Fact]
    public void MainWindow_ShowsTheKeyboardWhileEnabled_AndTurningOffReleasesNotes()
    {
        using MainViewModel main = new(
            new AudioRecoveryTests.KeyEchoLocalization(),
            new AudioRecoveryTests.FakeThemeService(),
            new AudioRecoveryTests.FakeAudioOutputService(),
            new AudioRecoveryTests.FakeFileDialogService(),
            new AudioRecoveryTests.ImmediateDialogService(),
            new AudioRecoveryTests.FakeMidiInputService(),
            new InMemorySettingsStore());
        // Kein MIDI-Keyboard angeschlossen: Das Bildschirm-Keyboard steht von Anfang an da.
        Assert.True(main.VirtualKeyboard.IsShown);
        main.ToggleComputerKeyboardCommand.Execute(null);
        Assert.False(main.VirtualKeyboard.IsShown);
        Assert.False(main.HandleComputerKeyDown("A"));

        main.ToggleComputerKeyboardCommand.Execute(null);
        Assert.True(main.VirtualKeyboard.IsShown);
        Assert.True(main.HandleComputerKeyDown("A"));
        Assert.True(main.VirtualKeyboard.IsSounding(60));
        Assert.True(main.HandleComputerKeyDown("OemPlus"));
        Assert.Equal("C5", main.ComputerKeyboardOctaveText);

        main.VirtualKeyboard.CloseCommand.Execute(null);
        Assert.False(main.IsComputerKeyboardEnabled);
        Assert.False(main.VirtualKeyboard.IsShown);
        Assert.False(main.VirtualKeyboard.IsSounding(60));
    }

    private VirtualKeyboardViewModel Create() => new(new ComputerKeyboardPiano(),
        (isOn, note, velocity) => _notes.Add((isOn, note, velocity)),
        (type, value) => _controllers.Add((type, value)),
        new AudioRecoveryTests.KeyEchoLocalization(), () => "Piano", () => _closeCount++);
}

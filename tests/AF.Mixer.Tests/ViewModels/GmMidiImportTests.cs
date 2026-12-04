using AF.Mixer.Dsp.Instruments.General;
using AF.Mixer.Engine.Playback;
using AF.Mixer.Model;
using AF.Mixer.Model.Interchange;
using AF.Mixer.ViewModels;
using AF.Mixer.ViewModels.Settings;

namespace AF.Mixer.Tests.ViewModels;

/// <summary>MIDI-Import „Klänge der Datei beibehalten“: je Kanal eine AF-GMSynth-Spur mit den Werten der Datei.</summary>
public sealed class GmMidiImportTests
{
    private const int Ticks = 480;

    // Kanal 1: Streicher-Variation (Bank 8), leise, ganz links, viel Hall, Bend-Bereich 12, später Programm 50.
    // Kanal 10: Schlagzeug, Set 17 („Power“). Am Anfang der angegebene Reset-Befehl.
    private static StandardMidiFile BuildFile(byte[]? reset)
    {
        StandardMidiFile file = new(1, Ticks);
        MidiFileTrack conductor = new();
        conductor.Events.Add(new MidiFileEvent(0, MidiFileEventKind.TrackName, Text: "Sommerlied"));
        conductor.Events.Add(new MidiFileEvent(0, MidiFileEventKind.Tempo, Data1: 500_000));
        if (reset is not null)
        {
            conductor.Events.Add(new MidiFileEvent(0, MidiFileEventKind.SystemExclusive, Payload: reset));
        }

        file.Tracks.Add(conductor);

        MidiFileTrack strings = new();
        strings.Events.Add(new MidiFileEvent(0, MidiFileEventKind.TrackName, Text: "Streicher"));
        strings.Events.Add(new MidiFileEvent(0, MidiFileEventKind.ControlChange, 0, 0, 8));
        strings.Events.Add(new MidiFileEvent(0, MidiFileEventKind.ControlChange, 0, 32, 3));
        strings.Events.Add(new MidiFileEvent(0, MidiFileEventKind.ProgramChange, 0, 48));
        strings.Events.Add(new MidiFileEvent(0, MidiFileEventKind.ControlChange, 0, 7, 50));
        strings.Events.Add(new MidiFileEvent(0, MidiFileEventKind.ControlChange, 0, 10, 0));
        strings.Events.Add(new MidiFileEvent(0, MidiFileEventKind.ControlChange, 0, 91, 127));
        strings.Events.Add(new MidiFileEvent(0, MidiFileEventKind.ControlChange, 0, 93, 64));
        strings.Events.Add(new MidiFileEvent(0, MidiFileEventKind.ControlChange, 0, 101, 0));
        strings.Events.Add(new MidiFileEvent(0, MidiFileEventKind.ControlChange, 0, 100, 0));
        strings.Events.Add(new MidiFileEvent(0, MidiFileEventKind.ControlChange, 0, 6, 12));
        strings.Events.Add(new MidiFileEvent(0, MidiFileEventKind.NoteOn, 0, 60, 100));
        strings.Events.Add(new MidiFileEvent(Ticks * 4, MidiFileEventKind.NoteOff, 0, 60));
        strings.Events.Add(new MidiFileEvent(Ticks * 8, MidiFileEventKind.ProgramChange, 0, 49));
        strings.Events.Add(new MidiFileEvent(Ticks * 8, MidiFileEventKind.NoteOn, 0, 64, 100));
        strings.Events.Add(new MidiFileEvent(Ticks * 12, MidiFileEventKind.NoteOff, 0, 64));
        file.Tracks.Add(strings);

        MidiFileTrack drums = new();
        drums.Events.Add(new MidiFileEvent(0, MidiFileEventKind.ProgramChange, 9, 16));
        drums.Events.Add(new MidiFileEvent(0, MidiFileEventKind.NoteOn, 9, 36, 110));
        drums.Events.Add(new MidiFileEvent(Ticks, MidiFileEventKind.NoteOff, 9, 36));
        file.Tracks.Add(drums);
        return file;
    }

    private static readonly byte[] GsReset = [0x41, 0x10, 0x42, 0x12, 0x40, 0x00, 0x7F, 0x00, 0x41, 0xF7];
    private static readonly byte[] XgOn = [0x43, 0x10, 0x4C, 0x00, 0x00, 0x7E, 0x00, 0xF7];
    private static readonly byte[] Gm2On = [0x7E, 0x7F, 0x09, 0x03, 0xF7];
    private static readonly byte[] GmOn = [0x7E, 0x7F, 0x09, 0x01, 0xF7];

    private static (MainViewModel Main, AudioRecoveryTests.ImmediateDialogService Dialogs, InMemorySettingsStore Store) CreateMain()
    {
        AudioRecoveryTests.ImmediateDialogService dialogs = new() { ConfirmResult = true };
        InMemorySettingsStore store = new();
        return (new MainViewModel(
            new AudioRecoveryTests.KeyEchoLocalization(),
            new AudioRecoveryTests.FakeThemeService(),
            new AudioRecoveryTests.FakeAudioOutputService(),
            new AudioRecoveryTests.FakeFileDialogService(),
            dialogs,
            new AudioRecoveryTests.FakeMidiInputService(),
            store), dialogs, store);
    }

    private static string Save(StandardMidiFile file)
    {
        string path = Path.Combine(Path.GetTempPath(), "afmixer-gmimport-" + Guid.NewGuid().ToString("N") + ".mid");
        file.Save(path);
        return path;
    }

    [Fact]
    public void Import_ReadsBankControllersBendRangeAndLaterProgramChanges()
    {
        MidiImportResult result = MidiFileImport.Import(BuildFile(GsReset));
        Assert.Equal("GS", result.Standard);
        ImportedMidiTrack strings = result.Tracks.Single(track => !track.IsDrums);
        Assert.Equal((48, 8, 3), (strings.Program, strings.BankMsb, strings.BankLsb));
        Assert.Equal((50, 0, 127, 64, 12), (strings.Volume, strings.Pan, strings.Reverb, strings.Chorus, strings.BendRangeSemitones));
        Assert.Equal([(8.0, 49)], strings.ProgramChanges);
        ImportedMidiTrack drums = result.Tracks.Single(track => track.IsDrums);
        Assert.Equal(16, drums.Program);
        Assert.Null(drums.Volume);
        Assert.Empty(drums.ProgramChanges);
    }

    [Fact]
    public void Import_DetectsTheAnnouncedStandard()
    {
        Assert.Equal(string.Empty, MidiFileImport.Import(BuildFile(null)).Standard);
        Assert.Equal("GM", MidiFileImport.Import(BuildFile(GmOn)).Standard);
        Assert.Equal("GM2", MidiFileImport.Import(BuildFile(Gm2On)).Standard);
        Assert.Equal("XG", MidiFileImport.Import(BuildFile(XgOn)).Standard);
    }

    [Fact]
    public void KeepSounds_CreatesGmSynthTracksWithTheValuesOfTheFile()
    {
        string path = Save(BuildFile(GsReset));
        try
        {
            (MainViewModel main, _, _) = CreateMain();
            using (main)
            {
                int before = main.Tracks.Count;
                Assert.Equal(2, main.ImportMidiFile(path, keepSounds: true));
                TrackDefinition strings = main.Project.Tracks[before];
                TrackDefinition drums = main.Project.Tracks[before + 1];

                // GS: Controller 0 wählt die Variation.
                Assert.Equal((InstrumentKind.GmSynth, "gm.8.48", "Streicher"), (strings.InstrumentKind, strings.PresetIdentifier, strings.Name));
                GmSynthParameters settings = InstrumentCatalog.GmSettings(strings);
                Assert.Equal(1.0, settings.Reverb, 6);
                Assert.Equal(64.0 / 127.0, settings.Chorus, 6);
                Assert.Equal(12.0, settings.BendRangeSemitones);
                Assert.Equal(-1.0, strings.Pan, 6);
                Assert.Equal(-6.0 + (40.0 * Math.Log10(0.5)), strings.VolumeDecibels, 6);

                // Der Programmwechsel im Stück ist eine Automation auf „Klang“ (Programm 49 → 50, gehalten).
                AutomationLaneDefinition lane = Assert.Single(strings.AutomationLanes);
                Assert.Equal("inst:program", lane.TargetKey);
                Assert.Equal([(0.0, 49.0), (8.0, 50.0)], lane.Points.Select(point => (point.Beat, point.Value)));
                Assert.All(lane.Points, point => Assert.Equal(AutomationCurveShape.Hold, point.Shape));

                Assert.Equal((InstrumentKind.GmSynth, "gm.drums.16"), (drums.InstrumentKind, drums.PresetIdentifier));
                Assert.True(main.Tracks[before + 1].IsDrumTrack);
                Assert.Empty(drums.AutomationLanes);
                Assert.Equal(-6.0, drums.VolumeDecibels, 6);

                // Rückgängig nimmt die Spuren wieder heraus.
                main.UndoCommand.Execute(null);
                Assert.Equal(before, main.Tracks.Count);
            }
        }
        finally
        {
            TestFiles.DeleteFile(path);
        }
    }

    [Fact]
    public void KeepSounds_ReadsBankSelectAsTheFileAnnouncesIt()
    {
        string xgPath = Save(BuildFile(XgOn));
        string gm2Path = Save(BuildFile(Gm2On));
        try
        {
            (MainViewModel main, _, _) = CreateMain();
            using (main)
            {
                int before = main.Tracks.Count;
                main.ImportMidiFile(xgPath, keepSounds: true);

                // XG und GM2: Controller 32 wählt die Variation.
                Assert.Equal("gm.3.48", main.Project.Tracks[before].PresetIdentifier);
                main.ImportMidiFile(gm2Path, keepSounds: true);
                Assert.Equal("gm.3.48", main.Project.Tracks[before + 2].PresetIdentifier);

                // Feste Lesart im Projekt: die Werte der Datei bleiben unverändert in der Spur.
                GeneralMidiSettings fixedMode = main.GeneralMidi;
                fixedMode.BankSelect = nameof(GmBankSelectMode.Xg);
                main.ApplyGeneralMidi(fixedMode);
                main.ImportMidiFile(xgPath, keepSounds: true);
                TrackDefinition raw = main.Project.Tracks[before + 4];
                Assert.Equal("gm.8.48", raw.PresetIdentifier);
                Assert.Equal(3, InstrumentCatalog.GmSettings(raw).BankLsb);
            }
        }
        finally
        {
            TestFiles.DeleteFile(xgPath);
            TestFiles.DeleteFile(gm2Path);
        }
    }

    [Fact]
    public void WithoutAChoice_TheUserIsAsked_AndTheAnswerIsRemembered()
    {
        string path = Save(BuildFile(null));
        try
        {
            (MainViewModel main, AudioRecoveryTests.ImmediateDialogService dialogs, InMemorySettingsStore store) = CreateMain();
            using (main)
            {
                int before = main.Tracks.Count;

                // Abbruch der Frage: nichts wird importiert.
                Assert.Equal(0, main.ImportMidiFile(path));
                Assert.Equal(before, main.Tracks.Count);

                // „AF-Instrumente zuordnen“: wie bisher; die Wahl ist beim nächsten Mal vorgewählt.
                int offered = -1;
                dialogs.ItemPickerHandler = (items, selected) =>
                {
                    offered = selected;
                    Assert.Equal(2, items.Count);
                    return 1;
                };
                Assert.Equal(2, main.ImportMidiFile(path));
                Assert.Equal(0, offered);
                Assert.NotEqual(InstrumentKind.GmSynth, main.Project.Tracks[before].InstrumentKind);
                Assert.False(store.Load().MidiImportKeepsSounds);

                dialogs.ItemPickerHandler = (_, selected) =>
                {
                    offered = selected;
                    return 0;
                };
                main.ImportMidiFile(path);
                Assert.Equal(1, offered);
                Assert.Equal(InstrumentKind.GmSynth, main.Project.Tracks[before + 2].InstrumentKind);
            }
        }
        finally
        {
            TestFiles.DeleteFile(path);
        }
    }

    [Fact]
    public void SongInfo_NamesTracksByKindAndTheKeyFacts()
    {
        string path = Save(BuildFile(null));
        try
        {
            (MainViewModel main, _, _) = CreateMain();
            using (main)
            {
                main.IsArrangementOverviewVisible = false;
                main.ImportMidiFile(path, keepSounds: true);
                int total = main.Project.Tracks.Count;
                int drums = main.Project.Tracks.Count(track => track.IsDrumTrack());
                int audio = main.Project.Tracks.Count(track => track.InstrumentKind == InstrumentKind.Audio);
                main.IsArrangementOverviewVisible = true;

                // Die Test-Texte geben die Schlüssel zurück: geprüft wird, welche Teile erscheinen.
                List<string> expected = ["Song_TrackMany"];
                if (total - drums - audio > 0)
                {
                    expected.Add("Song_Instruments");
                }

                expected.Add("Song_Drums");
                if (audio > 0)
                {
                    expected.Add("Song_Audio");
                }

                Assert.Equal(string.Join(" · ", expected), main.SongTracksText);
                Assert.Equal(4, main.SongFactsText.Split(" · ").Length);
                Assert.Contains("BPM", main.SongFactsText, StringComparison.Ordinal);
                Assert.Contains("/", main.SongFactsText, StringComparison.Ordinal);
            }
        }
        finally
        {
            TestFiles.DeleteFile(path);
        }
    }

    [Fact]
    public void Export_WritesBankAndProgramOfGmSynthTracks()
    {
        ProjectDocument project = new();
        project.Tracks.Add(new TrackDefinition { Name = "Var", InstrumentKind = InstrumentKind.GmSynth, PresetIdentifier = "gm.8.48", Clips = [new MidiClipDefinition { LengthBeats = 4, Notes = [new NoteDefinition { StartBeat = 0, LengthBeats = 1, NoteNumber = 60, Velocity = 0.8 }] }] });
        project.Tracks.Add(new TrackDefinition { Name = "Kit", InstrumentKind = InstrumentKind.GmSynth, PresetIdentifier = "gm.drums.16", Clips = [new MidiClipDefinition { LengthBeats = 4, Notes = [new NoteDefinition { StartBeat = 0, LengthBeats = 1, NoteNumber = 36, Velocity = 0.8 }] }] });
        MidiImportResult result = MidiFileImport.Import(MidiFileExport.FromProject(project));
        ImportedMidiTrack melodic = result.Tracks.Single(track => !track.IsDrums);
        Assert.Equal((48, 8), (melodic.Program, melodic.BankMsb));
        ImportedMidiTrack drums = result.Tracks.Single(track => track.IsDrums);
        Assert.Equal((MidiFileExport.DrumChannel, 16), (drums.Channel, drums.Program));
    }
}

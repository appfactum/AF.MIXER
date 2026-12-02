using AF.Mixer.Dsp.Effects;
using AF.Mixer.Engine.Audio;
using AF.Mixer.Engine.Export;
using AF.Mixer.Model;
using AF.Mixer.ViewModels;
using AF.Mixer.ViewModels.Loops;
using static AF.Mixer.Tests.ViewModels.AudioRecoveryTests;

namespace AF.Mixer.Tests.ViewModels;

/// <summary>„Als Loop speichern …“ im Kontextmenü eines Clips.</summary>
public sealed class ClipLoopTests
{
    [Fact]
    public async Task MidiClip_IsRenderedWithActiveEffects_IntoLoopsFolder_WithTempoAndKeyInName()
    {
        string folder = Path.Combine(Path.GetTempPath(), "afmixer-cliploop-" + Guid.NewGuid().ToString("N"));
        try
        {
            ImmediateDialogService dialogs = new() { PromptResult = "Mein Groove" };
            using MainViewModel main = new(new KeyEchoLocalization(), new FakeThemeService(), new FakeAudioOutputService(), new FakeFileDialogService(), dialogs, new FakeMidiInputService());
            main.AppSettings.ProjectsFolder = folder;
            main.Project.KeyRootPitchClass = 9;
            main.Project.KeyIsMinor = true;
            main.Project.TempoBeatsPerMinute = 120.0;
            main.AddTrack(InstrumentKind.MonoSynth);
            TrackViewModel track = main.Tracks[^1];
            TrackDefinition definition = track.Runtime.Definition;
            definition.VolumeDecibels = -20.0;
            definition.Effects.Add(new EffectDefinition { Kind = LimiterEffect.Kind, Parameters = new() { ["inputGain"] = 12 } });
            ClipViewModel clip = track.AddClip(new MidiClipDefinition
            {
                Name = "Riff",
                StartBeat = 8.0,
                LengthBeats = 4.0,
                Notes = [new NoteDefinition { NoteNumber = 57, StartBeat = 0.0, LengthBeats = 1.0 }, new NoteDefinition { NoteNumber = 64, StartBeat = 2.0, LengthBeats = 1.0 }],
            }, "Edit_AddClip");

            Assert.Contains(main.BuildClipMenu(clip), entry => entry.Title == "ClipMenu_SaveAsLoop");

            ProjectDocument loopProject = main.BuildClipLoopProject(clip);
            TrackDefinition loopTrack = Assert.Single(loopProject.Tracks);
            Assert.Equal([0.0, 4.0], loopTrack.Clips.Select(loopClip => loopClip.StartBeat));
            Assert.Equal(0.0, loopTrack.VolumeDecibels);
            Assert.Single(loopTrack.Effects);
            Assert.NotSame(definition, loopTrack);
            Assert.Single(definition.Clips);

            float withEffect = PeakOf(OfflineRenderer.RenderLoop(loopProject, 4.0));
            loopTrack.Effects[0].IsBypassed = true;
            float bypassed = PeakOf(OfflineRenderer.RenderLoop(loopProject, 4.0));
            Assert.True(withEffect > bypassed * 1.3, $"mit Effekt {withEffect}, umgangen {bypassed}");

            string? path = await main.SaveClipAsLoopAsync(clip);
            Assert.NotNull(path);
            Assert.True(File.Exists(path));
            Assert.Equal(Path.Combine(folder, "Loops"), Path.GetDirectoryName(path));
            Assert.Equal("Mein Groove - 120 BPM - Am", Path.GetFileNameWithoutExtension(path));
            Assert.Contains(main.AppSettings.LoopFolders, loopFolder => loopFolder == Path.Combine(folder, "Loops"));
            UserLoopFile described = LoopLibrary.Describe(path!, 100.0);
            Assert.Equal(120.0, described.TempoBeatsPerMinute);
            Assert.Equal(9, described.KeyRootPitchClass);
            Assert.True(described.IsMinor);
            AudioSource saved = AudioSourceCache.Shared.Load(path!);
            Assert.Equal(2.0, saved.FrameCount / saved.SampleRate, 2);
            Assert.True(PeakOf(saved) > 0.01f);

            // Umbenennen im Browser: Die Datei bekommt den neuen Namen, die Endung bleibt; abgebrochen bleibt alles.
            LoopItemViewModel toRename = main.Browser.Loops.CreateFileItem(path!);
            dialogs.PromptResult = null;
            Assert.False(main.Browser.Loops.RenameLoop(toRename));
            Assert.True(File.Exists(path));
            toRename.IsFavorite = true;
            dialogs.PromptResult = "Anderer Name - 120 BPM - Am";
            Assert.True(main.Browser.Loops.RenameLoop(toRename));
            Assert.False(File.Exists(path));
            path = Path.Combine(folder, "Loops", "Anderer Name - 120 BPM - Am.wav");
            Assert.True(File.Exists(path));
            Assert.Contains("file:" + path, main.AppSettings.FavoriteLoops);
            Assert.Single(main.AppSettings.FavoriteLoops);
            Assert.Equal(120.0, LoopLibrary.Describe(path, 100.0).TempoBeatsPerMinute);

            // Beim Umbenennen lassen sich Art und Stil zuweisen – auch ohne den Namen zu ändern. Sie ziehen mit der Datei um.
            LoopItemViewModel tagged = main.Browser.Loops.CreateFileItem(path);
            Assert.Equal(LoopCategory.User, tagged.Category);
            Assert.Null(tagged.Genre);
            dialogs.PromptResult = "Anderer Name - 120 BPM - Am";
            dialogs.PromptChoiceResult = [1, 2];
            Assert.True(main.Browser.Loops.RenameLoop(tagged));
            Assert.Equal(["Browser_FilterArt", "Browser_FilterStyle"], dialogs.LastPromptChoices.Select(choice => choice.Label).ToArray());
            Assert.Equal("Loops_TagNone", dialogs.LastPromptChoices[0].Options[0]);
            Assert.DoesNotContain("Loops_CategoryUser", dialogs.LastPromptChoices[0].Options);
            Assert.True(File.Exists(path));
            LoopCategory firstArt = Enum.GetValues<LoopCategory>().First(category => category != LoopCategory.User);
            LoopGenre secondStyle = Enum.GetValues<LoopGenre>()[1];
            Assert.Equal(firstArt, tagged.Category);
            Assert.Equal(secondStyle, tagged.Genre);
            Assert.True(tagged.IsUserLoop);
            dialogs.PromptChoiceResult = null;
            Assert.False(main.Browser.Loops.RenameLoop(tagged)); // nichts geändert
            Assert.Equal([1, 2], dialogs.LastPromptChoices.Select(choice => choice.SelectedIndex).ToArray());
            dialogs.PromptResult = "Dritter Name - 120 BPM - Am";
            Assert.True(main.Browser.Loops.RenameLoop(tagged));
            path = Path.Combine(folder, "Loops", "Dritter Name - 120 BPM - Am.wav");
            LoopItemViewModel moved = main.Browser.Loops.CreateFileItem(path);
            Assert.Equal(firstArt, moved.Category);
            Assert.Equal(secondStyle, moved.Genre);
            dialogs.PromptChoiceResult = [0, 0];
            Assert.True(main.Browser.Loops.RenameLoop(moved));
            Assert.Equal(LoopCategory.User, moved.Category);
            Assert.Empty(main.AppSettings.LoopTags);
            dialogs.PromptChoiceResult = null;
            Assert.False(main.Browser.Loops.RenameLoop(main.Browser.Loops.AllLoops.First(loop => !loop.IsUserLoop)));
            dialogs.PromptResult = "Mein Groove";

            // Löschen im Browser: mit Rückfrage; abgelehnt bleibt die Datei.
            LoopItemViewModel item = main.Browser.Loops.CreateFileItem(path!);
            Assert.True(item.IsUserLoop);
            dialogs.ConfirmResult = false;
            Assert.False(main.Browser.Loops.DeleteLoop(item));
            Assert.True(File.Exists(path));
            dialogs.ConfirmResult = true;
            Assert.True(main.Browser.Loops.DeleteLoop(item));
            Assert.False(File.Exists(path));
            Assert.False(main.Browser.Loops.DeleteLoop(main.Browser.Loops.AllLoops.First(loop => !loop.IsUserLoop)));

            string? second = await main.SaveClipAsLoopAsync(clip);
            Assert.True(second is not null && second.EndsWith("Am.wav", StringComparison.Ordinal), second);
        }
        finally
        {
            if (Directory.Exists(folder))
            {
                Directory.Delete(folder, recursive: true);
            }
        }
    }

    [Fact]
    public void AudioClip_LoopProject_HasNoTrackEffects_AndSoundsLikeTheClip()
    {
        string folder = Path.Combine(Path.GetTempPath(), "afmixer-cliploop-audio-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            string wave = Path.Combine(folder, "Take.wav");
            AF.Mixer.Tests.Dsp.AfPadsCoreTests.WriteWave(wave, AF.Mixer.Tests.Dsp.AfPadsCoreTests.Sine(220.0, 0.5, 96_000), stereo: false);
            using MainViewModel main = CreateMainViewModel(new FakeAudioOutputService());
            main.AddAudioTrack();
            TrackViewModel track = main.Tracks[^1];
            track.Runtime.Definition.Effects.Add(new EffectDefinition { Kind = LimiterEffect.Kind });
            ClipViewModel clip = track.AddClip(new MidiClipDefinition
            {
                StartBeat = 4.0,
                LengthBeats = 4.0,
                Audio = new AudioClipContent { Takes = [new AudioTakeDefinition { FilePath = wave }] },
            }, "Edit_AddClip");
            ProjectDocument loopProject = main.BuildClipLoopProject(clip);
            Assert.Empty(loopProject.Tracks[0].Effects);
            Assert.Single(track.Runtime.Definition.Effects);
            Assert.True(PeakOf(OfflineRenderer.RenderLoop(loopProject, 4.0)) > 0.1f);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public async Task Cancel_SavesNothing_AndNamesAreCleaned()
    {
        string folder = Path.Combine(Path.GetTempPath(), "afmixer-cliploop-" + Guid.NewGuid().ToString("N"));
        ImmediateDialogService dialogs = new() { PromptResult = null };
        using MainViewModel main = new(new KeyEchoLocalization(), new FakeThemeService(), new FakeAudioOutputService(), new FakeFileDialogService(), dialogs, new FakeMidiInputService());
        main.AppSettings.ProjectsFolder = folder;
        main.AddTrack(InstrumentKind.DrumMachine);
        ClipViewModel clip = main.Tracks[^1].AddClip(new MidiClipDefinition { StartBeat = 0.0, LengthBeats = 4.0 }, "Edit_AddClip");
        Assert.Null(await main.SaveClipAsLoopAsync(clip));
        Assert.False(Directory.Exists(folder));
        Assert.Equal("Beat 1 a b", MainViewModel.SafeLoopName("  Beat/1:  a*b. "));
        Assert.Equal(string.Empty, MainViewModel.SafeLoopName("   "));
    }

    [Fact]
    public void Describe_PrefersKeyAfterTempo_AndKeepsOldNamingSchemes()
    {
        UserLoopFile ePiano = LoopLibrary.Describe("Groove E-Piano - 92 BPM - Am.wav", 120.0);
        Assert.Equal(9, ePiano.KeyRootPitchClass);
        Assert.True(ePiano.IsMinor);
        UserLoopFile classic = LoopLibrary.Describe("Am_Groove_120bpm.wav", 100.0);
        Assert.Equal(9, classic.KeyRootPitchClass);
        Assert.Equal(120.0, classic.TempoBeatsPerMinute);
    }

    private static float PeakOf(AudioSource source)
    {
        float peak = 0f;
        for (int index = 0; index < source.FrameCount; index++)
        {
            peak = MathF.Max(peak, MathF.Max(MathF.Abs(source.Left[index]), MathF.Abs(source.Right[index])));
        }

        return peak;
    }
}

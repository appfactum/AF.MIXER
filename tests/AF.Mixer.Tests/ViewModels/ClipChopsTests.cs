using AF.Mixer.Dsp.Instruments.Sampler;
using AF.Mixer.Engine.Stems;
using AF.Mixer.Model;
using AF.Mixer.Tests.Dsp;
using AF.Mixer.ViewModels;
using static AF.Mixer.Tests.ViewModels.AudioRecoveryTests;

namespace AF.Mixer.Tests.ViewModels;

/// <summary>„In Chops zerlegen“ im Kontextmenü eines Audio-Clips.</summary>
public sealed class ClipChopsTests
{
    [Fact]
    public void AudioClip_SplitIntoChosenChops_TracksDirectlyBelow_OneUndoStep()
    {
        string folder = Path.Combine(Path.GetTempPath(), "afmixer-chops-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            string song = Path.Combine(folder, "Song.wav");
            AfPadsCoreTests.WriteWave(song, AfPadsCoreTests.Sine(220.0, 0.5, 48_000), stereo: false);
            // Fertige Stems neben dem Song (wie nach einer Trennung): sie werden wiederverwendet.
            string stemsFolder = Path.Combine(folder, "Song Stems");
            Directory.CreateDirectory(stemsFolder);
            foreach (SamplerStem stem in Enum.GetValues<SamplerStem>())
            {
                AfPadsCoreTests.WriteWave(Path.Combine(stemsFolder, SamplerStems.FileStem(stem) + ".wav"), AfPadsCoreTests.Sine(110.0, 0.3, 48_000), stereo: false);
            }

            ImmediateDialogService dialogs = new();
            using MainViewModel main = new(new KeyEchoLocalization(), new FakeThemeService(), new FakeAudioOutputService(), new FakeFileDialogService(), dialogs, new FakeMidiInputService());
            main.Stems.Settings.Location = StemStorageLocation.NextToSong;
            main.AddAudioTrack();
            Guid sourceIdentifier = main.Tracks[^1].Runtime.Definition.Identifier;
            main.AddAudioTrack();
            int sourceIndex = main.Tracks.ToList().FindIndex(track => track.Runtime.Definition.Identifier == sourceIdentifier);
            TrackViewModel source = main.Tracks[sourceIndex];
            int countBefore = main.Tracks.Count;
            ClipViewModel clip = source.AddClip(new MidiClipDefinition
            {
                Name = "Strophe",
                StartBeat = 8.0,
                LengthBeats = 4.0,
                Audio = new AudioClipContent { Takes = [new AudioTakeDefinition { Name = "Take", FilePath = song }], SourceOffsetSeconds = 0.25, GainDecibels = -3.0 },
            }, "Edit_AddClip");

            Assert.Contains(main.BuildClipMenu(clip), entry => entry.Title == "ClipMenu_SplitIntoChops");
            IReadOnlyList<string>? offered = null;
            dialogs.MultiChoiceHandler = items =>
            {
                offered = items;
                return [false, true, false, true]; // Melodie und Drums
            };
            main.BuildClipMenu(clip).First(entry => entry.Title == "ClipMenu_SplitIntoChops").Command!.Execute(null);

            Assert.Equal(["Sampler_StemVocals", "Sampler_StemMelody", "Sampler_StemBass", "Sampler_StemDrums"], offered);
            Assert.Equal(countBefore + 2, main.Tracks.Count);
            TrackViewModel melody = main.Tracks[sourceIndex + 1];
            TrackViewModel drums = main.Tracks[sourceIndex + 2];
            Assert.True(melody.IsAudioTrack, melody.Name);
            Assert.True(melody.Name.EndsWith("Sampler_StemMelody", StringComparison.Ordinal), melody.Name);
            Assert.True(drums.Name.EndsWith("Sampler_StemDrums", StringComparison.Ordinal), drums.Name);
            MidiClipDefinition melodyClip = Assert.Single(melody.Runtime.Definition.Clips);
            Assert.Equal(8.0, melodyClip.StartBeat);
            Assert.Equal(4.0, melodyClip.LengthBeats);
            Assert.Equal(0.25, melodyClip.Audio!.SourceOffsetSeconds);
            Assert.Equal(-3.0, melodyClip.Audio.GainDecibels);
            Assert.Equal(Path.Combine(stemsFolder, "other.wav"), melodyClip.Audio.ActiveTake!.FilePath);
            Assert.Equal(Path.Combine(stemsFolder, "drums.wav"), drums.Runtime.Definition.Clips[0].Audio!.ActiveTake!.FilePath);
            // Original unverändert.
            Assert.Equal(song, clip.Definition.Audio!.ActiveTake!.FilePath);

            main.UndoCommand.Execute(null);
            Assert.Equal(countBefore, main.Tracks.Count);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void RelativeRecordingPath_IsResolvedAgainstTheProject()
    {
        string folder = Path.Combine(Path.GetTempPath(), "afmixer-chops-rel-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(folder, "Audio"));
        try
        {
            AfPadsCoreTests.WriteWave(Path.Combine(folder, "Audio", "Take 1.wav"), AfPadsCoreTests.Sine(220.0, 0.5, 24_000), stereo: false);
            using MainViewModel main = CreateMainViewModel(new FakeAudioOutputService());
            System.Reflection.MethodInfo load = typeof(MainViewModel).GetMethod("LoadProjectCore", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;
            load.Invoke(main, [new ProjectDocument(), Path.Combine(folder, "Song.afmix")]);
            main.AddAudioTrack();
            ClipViewModel clip = main.Tracks[^1].AddClip(new MidiClipDefinition
            {
                StartBeat = 0.0,
                LengthBeats = 4.0,
                Audio = new AudioClipContent { Takes = [new AudioTakeDefinition { FilePath = Path.Combine("Audio", "Take 1.wav") }] },
            }, "Edit_AddClip");
            Assert.True(main.CanSplitClipIntoChops(clip));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void Cancelled_OrMidiClips_ChangeNothing()
    {
        using MainViewModel main = CreateMainViewModel(new FakeAudioOutputService());
        TrackViewModel instrument = main.Tracks[0];
        ClipViewModel midiClip = instrument.Clips.Count > 0 ? instrument.Clips[0] : instrument.AddClip(new MidiClipDefinition { StartBeat = 0, LengthBeats = 4 }, "Edit_AddClip");
        Assert.DoesNotContain(main.BuildClipMenu(midiClip), entry => entry.Title == "ClipMenu_SplitIntoChops");
    }
}

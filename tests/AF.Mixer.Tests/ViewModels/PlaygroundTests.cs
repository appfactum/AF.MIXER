using AF.Mixer.Engine.Export;
using AF.Mixer.Model;
using AF.Mixer.ViewModels;
using AF.Mixer.ViewModels.Projects;
using AF.Mixer.ViewModels.Settings;
using static AF.Mixer.Tests.ViewModels.AudioRecoveryTests;

namespace AF.Mixer.Tests.ViewModels;

/// <summary>Etappe 17, A4: Spielplatz-Projekt.</summary>
public sealed class PlaygroundTests
{
    [Fact]
    public void JamSet_HasFourScenesInAMinorWithScaleLockAndPlayableClips()
    {
        ProjectDocument project = PlaygroundProject.Create(key => key);
        Assert.Equal(110.0, project.TempoBeatsPerMinute);
        Assert.Equal(9, project.KeyRootPitchClass);
        Assert.True(project.KeyIsMinor);
        Assert.Equal(PlaygroundProject.SceneCount, project.Scenes.Count);
        Assert.Equal(5, project.Tracks.Count);
        Assert.All(project.Tracks, track => Assert.Empty(track.Clips));
        Assert.All(project.Tracks.Skip(1), track => Assert.True(track.MidiEffects.IsEnabled && track.MidiEffects.IsScaleLocked));
        Assert.Equal(4, project.Tracks[0].LauncherSlots.Count);
        Assert.Equal(3, project.Tracks[1].LauncherSlots.Count);
        Assert.Single(project.Tracks[4].LauncherSlots);

        // Alles in a-Moll (ohne Drums) und innerhalb der vier Takte.
        int[] scale = [9, 11, 0, 2, 4, 5, 7];
        foreach (TrackDefinition track in project.Tracks)
        {
            foreach (LauncherSlotDefinition slot in track.LauncherSlots)
            {
                Assert.Equal(PlaygroundProject.ClipBeats, slot.Clip.LengthBeats);
                Assert.NotEmpty(slot.Clip.Notes);
                Assert.All(slot.Clip.Notes, note => Assert.InRange(note.StartBeat + note.LengthBeats, 0.0, PlaygroundProject.ClipBeats + 1e-9));
                if (track.InstrumentKind != InstrumentKind.Pads)
                {
                    Assert.All(slot.Clip.Notes, note => Assert.Contains(note.NoteNumber % 12, scale));
                }
            }
        }

        // Jede Szene klingt (Drums, Bass, Akkorde … aus dem Launcher).
        Assert.True(ProjectSerializer.FromJson(ProjectSerializer.ToJson(project)).Tracks[2].LauncherSlots.Count == 4);
    }

    [Fact]
    public async Task Playground_SavesNothingUntilKeptAndResetsInOneClick()
    {
        string root = Path.Combine(Path.GetTempPath(), "afmixer-no-presets-playground-" + Guid.NewGuid().ToString("N"));
        try
        {
            InMemorySettingsStore settings = new();
            ImmediateDialogService dialogs = new() { PromptResult = "Night Jam" };
            using MainViewModel main = new(new KeyEchoLocalization(), new FakeThemeService(), new FakeAudioOutputService(), new FakeFileDialogService(), dialogs, new FakeMidiInputService(), settings);
            main.SettingsPage.ProjectsFolder = root;

            main.OpenPlaygroundCommand.Execute(null);
            Assert.True(main.IsPlayground);
            Assert.Equal("Playground_Name", main.ProjectName);
            Assert.True(main.IsClipLauncherVisible);
            Assert.Null(main.SnapshotProjectFilePath);
            Assert.True(main.KeepPlaygroundCommand.CanExecute(null));
            Assert.False(Directory.Exists(root) && Directory.EnumerateFileSystemEntries(root).Any());

            // Ändern und neu aufbauen: der Spielplatz bleibt Spielplatz; Zurücksetzen holt das Set wieder.
            main.RenameTrack(main.Tracks[0], "Beat");
            main.AddTrack(InstrumentKind.Keys);
            Assert.True(main.IsPlayground);
            main.ResetPlaygroundCommand.Execute(null);
            Assert.Equal(5, main.Tracks.Count);
            Assert.Equal("Playground_Track_Drums", main.Tracks[0].Name);

            // Strg+S behält ihn als Projekt.
            await main.SaveProjectCommand.ExecuteAsync(null);
            Assert.False(main.IsPlayground);
            Assert.Equal("Night Jam", main.ProjectName);
            Assert.Equal(Path.Combine(root, "Night Jam"), main.Project.WorkingDirectory);
            Assert.True(File.Exists(Path.Combine(root, "Night Jam", "Night Jam" + ProjectSerializer.FileExtension)));
            Assert.NotNull(main.SnapshotProjectFilePath);
            Assert.False(main.KeepPlaygroundCommand.CanExecute(null));

            // Ein anderes Projekt beendet den Spielplatz.
            main.OpenPlaygroundCommand.Execute(null);
            main.LoadProject(new ProjectDocument { Name = "Other" }, projectFilePath: null);
            Assert.False(main.IsPlayground);
        }
        finally
        {
            if (Directory.Exists(root))
            {
                Directory.Delete(root, recursive: true);
            }
        }
    }

    [Fact]
    public void JamSet_RendersEveryScene()
    {
        ProjectDocument project = PlaygroundProject.Create(key => key);

        // Szene für Szene ins Arrangement legen und rechnen: jede klingt, keine übersteuert.
        foreach (int scene in Enumerable.Range(0, PlaygroundProject.SceneCount))
        {
            ProjectDocument copy = ProjectSerializer.FromJson(ProjectSerializer.ToJson(project));
            foreach (TrackDefinition track in copy.Tracks)
            {
                if (track.LauncherSlots.FirstOrDefault(slot => slot.SceneIndex == scene) is { } slot)
                {
                    track.Clips.Add(slot.Clip.Clone());
                }
            }

            AF.Mixer.Dsp.Analysis.LoudnessMeter meter = new();
            meter.Prepare(48_000);
            float[] left = new float[256];
            float[] right = new float[256];
            using NullSink sink = new();
            OfflineRenderResult result = OfflineRenderer.Render(copy, sink, 0.0, 8.0, 48_000, 256, 0.0, null, null, null, block =>
            {
                int frames = block.Length / 2;
                for (int index = 0; index < frames; index++)
                {
                    left[index] = block[index * 2];
                    right[index] = block[(index * 2) + 1];
                }

                meter.Process(left.AsSpan(0, frames), right.AsSpan(0, frames));
            }, CancellationToken.None);
            Console.WriteLine($"  playground scene {scene}: {meter.IntegratedLufs:F1} LUFS, peak {20 * Math.Log10(Math.Max(1e-6, result.PeakLevel)):F1} dBFS");
            Assert.InRange(meter.IntegratedLufs, -32.0, -8.0);
            Assert.True(result.PeakLevel < 1.05f, $"scene {scene}: peak {result.PeakLevel}");
        }
    }

    private sealed class NullSink : IAudioSampleSink
    {
        public void WriteInterleavedSamples(ReadOnlySpan<float> interleavedSamples)
        {
        }

        public void Dispose()
        {
        }
    }
}

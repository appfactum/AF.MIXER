using AF.Mixer.Dsp.Instruments.Sampler;
using AF.Mixer.Engine.Playback;
using AF.Mixer.Model;
using AF.Mixer.ViewModels;
using AF.Mixer.ViewModels.Editing;
using AF.Mixer.ViewModels.Instruments;
using AF.Mixer.ViewModels.Settings;

namespace AF.Mixer.Tests.ViewModels;

/// <summary>Werksklänge des AF Sampler im Editor (Schritt 7): Seite Klänge, Name, Bearbeiten und Zurück zum Werksklang.</summary>
public sealed class SamplerFactoryEditorTests
{
    [Fact]
    public void FactorySound_LoadsIntoTheEditor_AndRevertsAfterEditing()
    {
        string previous = SamplerFactorySounds.CacheFolder;
        SamplerFactorySounds.CacheFolder = string.Empty;
        try
        {
            using MainViewModel main = CreateMainViewModel();
            TrackViewModel track = SamplerTrack(main);
            SamplerEditorViewModel editor = Open(main, track);
            Assert.True(editor.IsEmpty);

            // Seite Klänge: alle Werksklänge, nach Kategorie.
            Assert.Equal(SamplerFactorySounds.All.Count, editor.Presets.Items.Count(item => !item.IsOwn));
            FmPresetItemViewModel vibes = editor.Presets.Items.Single(item => item.Identifier == "sampler.vibes");
            Assert.Equal("Sampled Vibraphone", vibes.Name);
            vibes.LoadCommand.Execute(null);

            Assert.Equal("sampler.vibes", track.Runtime.Definition.PresetIdentifier);
            Assert.False(editor.IsEmpty);
            Assert.Equal(9, editor.Sound.Zones.Count);
            Assert.Equal("Sampled Vibraphone", editor.SoundName);
            Assert.False(editor.IsEdited);
            Assert.False(editor.RevertToPresetCommand.CanExecute(null));
            Assert.Equal(0, editor.SelectedZoneIndex);
            Assert.False(editor.ShowFileCommand.CanExecute(null));
            Assert.Null(track.HasLoadProblem ? track.LoadProblemText : null);

            editor.ToneModules.Single(module => module.Id == "pitch").Knobs.Single(knob => knob.LabelKey == "Sampler_Transpose").Position = 0.75;
            Assert.True(editor.IsEdited);
            Assert.True(editor.RevertToPresetCommand.CanExecute(null));
            Assert.Equal("Sampled Vibraphone", editor.SoundName);
            Assert.Equal("Sampled Vibraphone", InstrumentCatalog.DescribeSound(track.Runtime.Definition, CultureInfo.GetCultureInfo("en")));

            editor.RevertToPresetCommand.Execute(null);
            Assert.Equal(string.Empty, track.Runtime.Definition.InstrumentData);
            Assert.Equal(0.0, editor.Sound.Tone.TransposeSemitones);
            Assert.False(editor.IsEdited);
            main.UndoCommand.Execute(null);
            Assert.Equal(12.0, editor.Sound.Tone.TransposeSemitones);
            Assert.True(editor.IsEdited);

            // Werks-Song: Art Chops mit 16 Chops und bekanntem Tempo.
            editor.Presets.Items.Single(item => item.Identifier == "sampler.soul-chops").LoadCommand.Execute(null);
            Assert.True(editor.IsChopsMode);
            Assert.True(editor.HasSong);
            Assert.Equal(16, editor.Sound.Chops.Count);
            Assert.Equal("Soul Song Chops 86", editor.SongFileText);
        }
        finally
        {
            SamplerFactorySounds.CacheFolder = previous;
            SamplerZoneBuilder.ClearCache();
        }
    }

    private static TrackViewModel SamplerTrack(MainViewModel main)
    {
        TrackViewModel track = main.Tracks.First(candidate => candidate.InstrumentKind == InstrumentKind.MonoSynth);
        track.ApplySoundAsync(new TrackSoundState(InstrumentKind.Sampler, string.Empty, string.Empty, string.Empty, 0), "Edit_ChangeInstrument").GetAwaiter().GetResult();
        return track;
    }

    private static SamplerEditorViewModel Open(MainViewModel main, TrackViewModel track)
    {
        main.OpenInstrumentEditor(track);
        return main.InstrumentEditors.Single(editor => ReferenceEquals(editor.Track, track)).SamplerEditor!;
    }

    private static MainViewModel CreateMainViewModel()
    {
        MainViewModel main = new(
            new AudioRecoveryTests.KeyEchoLocalization(),
            new AudioRecoveryTests.FakeThemeService(),
            new AudioRecoveryTests.FakeAudioOutputService(),
            new AudioRecoveryTests.FakeFileDialogService(),
            new AudioRecoveryTests.ImmediateDialogService(),
            new AudioRecoveryTests.FakeMidiInputService(),
            new InMemorySettingsStore());
        string empty = Path.Combine(Path.GetTempPath(), "afmixer-no-presets-" + Guid.NewGuid().ToString("N"));
        main.FmPresetLibrary.FolderPath = empty;
        main.MonoPresetLibrary.FolderPath = empty;
        main.WavePresetLibrary.FolderPath = empty;
        main.PolyPresetLibrary.FolderPath = empty;
        main.PadsPresetLibrary.FolderPath = empty;
        main.SamplerPresetLibrary.FolderPath = empty;
        return main;
    }
}

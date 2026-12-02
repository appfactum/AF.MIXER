using AF.Mixer.Model;
using AF.Mixer.ViewModels;
using AF.Mixer.ViewModels.Editing;
using AF.Mixer.ViewModels.Instruments;
using static AF.Mixer.Tests.ViewModels.AudioRecoveryTests;

namespace AF.Mixer.Tests.ViewModels;

/// <summary>Spurkopf in den Reiter „Klänge“ ziehen: eigenen Klang speichern bzw. Werksklang als Favorit merken.</summary>
public sealed class TrackSoundToBrowserTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "afmixer-sounddrop-" + Guid.NewGuid().ToString("N"));

    public TrackSoundToBrowserTests() => Directory.CreateDirectory(_folder);

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private MainViewModel Create()
    {
        MainViewModel main = CreateMainViewModel(new FakeAudioOutputService());
        foreach (UserPresetLibrary library in main.PresetLibraries)
        {
            library.FolderPath = Path.Combine(_folder, library.Instrument.ToString());
        }

        main.AppSettings.FavoriteSounds.Clear();
        return main;
    }

    [Fact]
    public async Task AnOwnSound_IsSavedToTheLibrary_ListedUnderOwn_AndCanBePutOnAnotherTrack()
    {
        using MainViewModel main = Create();
        main.AddTrack(InstrumentKind.Supersaw);
        TrackViewModel track = main.Tracks[^1];
        AF.Mixer.Dsp.Instruments.Saw.SawParameters own = AF.Mixer.Dsp.Instruments.Saw.SawPresets.Default.CreateParameters();
        own.Name = "Mein Lead";
        own.Stacks[0].Detune = 0.77;
        string data = AF.Mixer.Dsp.Instruments.Saw.SawSerializer.Encode(own);
        await track.ApplySoundAsync(new TrackSoundState(InstrumentKind.Supersaw, track.Runtime.Definition.PresetIdentifier, data, string.Empty, 0), "Edit_ChangeSound");
        track = main.Tracks.First(candidate => candidate.Runtime.Definition.InstrumentData == data);

        BrowserViewModel browser = main.Browser;
        browser.ActiveTab = BrowserTab.Sounds;
        Assert.True(browser.UpdateTrackDropHover(track));
        Assert.True(browser.HasDropHint);

        SoundItemViewModel? saved = browser.DropTrack(track);
        Assert.False(browser.HasDropHint);
        Assert.NotNull(saved);
        Assert.True(saved!.IsUserSound);
        Assert.Equal(data, saved.InstrumentData);
        Assert.Single(main.SawPresetLibrary.Presets);
        Assert.True(browser.SelectedCategory!.IsUser);
        Assert.Contains(saved, browser.FilteredSounds);
        Assert.All(browser.FilteredSounds, sound => Assert.True(sound.IsUserSound));

        // Noch einmal ablegen: kein zweiter Eintrag.
        browser.DropTrack(track);
        Assert.Single(main.SawPresetLibrary.Presets);

        // Der gespeicherte Klang lässt sich auf eine andere AF-Saw-Spur legen.
        main.AddTrack(InstrumentKind.Supersaw);
        TrackViewModel other = main.Tracks[^1];
        await browser.ApplyToTrackAsync(browser.FilteredSounds.First(sound => sound.IsUserSound), other);
        Assert.Equal(data, main.Tracks[^1].Runtime.Definition.InstrumentData);
    }

    [Fact]
    public void AFactorySound_BecomesAFavourite_AndAudioTracksOrOtherTabsDoNothing()
    {
        using MainViewModel main = Create();
        main.AddTrack(InstrumentKind.Organ);
        TrackViewModel organ = main.Tracks[^1];
        main.AddAudioTrack();
        TrackViewModel audio = main.Tracks.First(track => track.IsAudioTrack);
        BrowserViewModel browser = main.Browser;

        browser.ActiveTab = BrowserTab.Loops;
        Assert.False(browser.UpdateTrackDropHover(organ));
        Assert.Null(browser.DropTrack(organ));

        browser.ActiveTab = BrowserTab.Sounds;
        Assert.False(browser.UpdateTrackDropHover(audio));
        Assert.Null(browser.DropTrack(audio));

        Assert.True(browser.UpdateTrackDropHover(organ));
        SoundItemViewModel? favourite = browser.DropTrack(organ);
        Assert.NotNull(favourite);
        Assert.False(favourite!.IsUserSound);
        Assert.True(favourite.IsFavorite);
        Assert.Equal(organ.Runtime.Definition.PresetIdentifier, favourite.Preset.Identifier);
        Assert.Empty(main.OrganPresetLibrary.Presets);
    }
}

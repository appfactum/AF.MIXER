using AF.Mixer.Model;
using AF.Mixer.ViewModels;
using AF.Mixer.ViewModels.Services;
using Xunit;
using static AF.Mixer.Tests.ViewModels.AudioRecoveryTests;

namespace AF.Mixer.Tests.ViewModels;

/// <summary>Neue Spuren öffnen ihr Fenster; Ausgabegerät in der Statuszeile.</summary>
public sealed class NewTrackAndOutputTests
{
    [Fact]
    public void NewInstrumentTrack_OpensItsInstrumentWindow()
    {
        using MainViewModel main = CreateMainViewModel(new FakeAudioOutputService());
        main.AddTrack(InstrumentKind.FmSynth);
        TrackViewModel added = main.Tracks[^1];
        Assert.Same(added, main.SelectedTrack);
        Assert.Contains(main.InstrumentEditors, editor => ReferenceEquals(editor.Track, added));
    }

    [Fact]
    public void NewAudioTrack_OpensTheRecordingWindow()
    {
        using MainViewModel main = CreateMainViewModel(new FakeAudioOutputService());
        main.AddAudioTrack();
        TrackViewModel added = main.Tracks[^1];
        Assert.True(added.IsAudioTrack);
        Assert.Same(added, main.SelectedTrack);
        Assert.Contains(main.RecordingWindows, window => ReferenceEquals(window.Track, added));
    }

    [Fact]
    public void OutputDeviceMenu_ListsTheDevices_AndSwitches()
    {
        FakeAudioOutputService audio = new();
        using MainViewModel main = CreateMainViewModel(audio);
        IReadOnlyList<AF.Mixer.ViewModels.Menus.MenuEntryViewModel> menu = main.OutputDeviceMenu;
        Assert.Equal("Status_OutputDefaultDevice", menu[0].Title);
        Assert.Contains(menu, entry => entry.Title == "Headphones");
        Assert.Contains(menu, entry => entry.Title == "Menu_AudioSettings");

        int startsBefore = audio.StartCount;
        menu.First(entry => entry.Title == "Headphones").Command!.Execute(null);
        Assert.Equal("headphones", audio.CurrentSettings.DeviceIdentifier);
        Assert.Equal("headphones", main.AppSettings.AudioDevice);
        Assert.True(audio.StartCount > startsBefore);
        Assert.True(main.OutputDeviceMenu.First(entry => entry.Title == "Headphones").IsChecked);
    }
}

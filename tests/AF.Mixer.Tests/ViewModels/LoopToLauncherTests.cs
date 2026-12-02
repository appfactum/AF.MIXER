using AF.Mixer.ViewModels;
using AF.Mixer.ViewModels.Launcher;
using AF.Mixer.ViewModels.Loops;
using Xunit;

namespace AF.Mixer.Tests.ViewModels;

/// <summary>Loops aus dem Browser in einen Slot des Clip-Launchers legen.</summary>
public sealed class LoopToLauncherTests
{
    private static LauncherSlotViewModel Slot(MainViewModel main, bool audio)
        => main.ClipLauncher.Columns.First(column => column.Track.IsAudioTrack == audio).Slots[0];

    [Fact]
    public async Task OnAnInstrumentTrack_TheSlotGetsTheNotes_OnAnAudioTrackTheAudio_AndUndoEmptiesIt()
    {
        using MainViewModel main = AudioRecoveryTests.CreateMainViewModel(new AudioRecoveryTests.FakeAudioOutputService());
        main.AddAudioTrack();
        LoopItemViewModel loop = main.Browser.Loops.AllLoops.First(item => item.Generated is { IsKeyless: false });
        Assert.False(Slot(main, audio: false).HasClip);

        Assert.True(LoopBrowserViewModel.FitsSlot(loop, Slot(main, audio: false)));
        Assert.True(await main.Browser.Loops.DropOnSlotAsync(loop, Slot(main, audio: false)));
        LauncherSlotViewModel midiSlot = Slot(main, audio: false);
        Assert.True(midiSlot.HasClip);
        Assert.False(midiSlot.IsAudio);
        Assert.Equal(loop.Name, midiSlot.Name);
        Assert.Equal(0.0, midiSlot.Definition!.Clip.StartBeat);
        Assert.NotEmpty(midiSlot.Definition.Clip.Notes);
        Assert.Equal(loop.Generated!.LengthBeats, midiSlot.Definition.Clip.LengthBeats);

        Assert.True(await main.Browser.Loops.DropOnSlotAsync(loop, Slot(main, audio: true)));
        Assert.True(Slot(main, audio: true).IsAudio);

        main.UndoCommand.Execute(null);
        main.UndoCommand.Execute(null);
        Assert.False(Slot(main, audio: false).HasClip);
    }

    [Fact]
    public async Task AnAudioFile_DoesNotFitASlotOfAnInstrumentTrack()
    {
        using MainViewModel main = AudioRecoveryTests.CreateMainViewModel(new AudioRecoveryTests.FakeAudioOutputService());
        LoopItemViewModel file = main.Browser.Loops.CreateFileItem(Path.Combine(Path.GetTempPath(), "afmixer-nofile_120bpm.wav"));
        LauncherSlotViewModel slot = Slot(main, audio: false);

        Assert.False(LoopBrowserViewModel.FitsSlot(file, slot));
        Assert.False(await main.Browser.Loops.DropOnSlotAsync(file, slot));
        Assert.False(Slot(main, audio: false).HasClip);

        slot.IsDropTarget = true;
        Assert.True(slot.IsDropTarget);
    }
}

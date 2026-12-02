using AF.Mixer.ViewModels;
using AF.Mixer.ViewModels.Menus;
using Xunit;

namespace AF.Mixer.Tests.ViewModels;

/// <summary>Tastenkürzel einblenden, solange Alt gedrückt ist.</summary>
public sealed class ShortcutHintTests
{
    [Fact]
    public void HoldingAltAlone_ShowsTheHints_AndReleasingHidesThem()
    {
        ShortcutHintGesture gesture = new();
        gesture.AltPressed(1000);
        Assert.True(gesture.IsWaiting);
        Assert.False(gesture.Tick(1000 + ShortcutHintGesture.HoldMilliseconds - 1));
        // Tastenwiederholung startet die Wartezeit nicht neu.
        gesture.AltPressed(1300);
        Assert.True(gesture.Tick(1000 + ShortcutHintGesture.HoldMilliseconds));
        Assert.True(gesture.IsShowing);
        Assert.False(gesture.IsWaiting);
        // Loslassen blendet aus und meldet, dass die Menüleiste nicht aktiviert werden soll.
        Assert.True(gesture.AltReleased());
        Assert.False(gesture.IsShowing);
    }

    [Fact]
    public void AShortTapOrAnotherKey_ShowsNothing()
    {
        ShortcutHintGesture gesture = new();
        gesture.AltPressed(0);
        Assert.False(gesture.AltReleased()); // kurzer Tipp: Menüleiste wie gewohnt
        Assert.False(gesture.Tick(10_000));

        gesture.AltPressed(20_000);
        gesture.Cancel(); // Alt+S, Mausklick, Fensterwechsel
        Assert.False(gesture.Tick(30_000));
        Assert.False(gesture.IsShowing);

        // Während die Schilder zu sehen sind, blendet eine andere Taste sie aus.
        gesture.AltPressed(40_000);
        Assert.True(gesture.Tick(41_000));
        gesture.Cancel();
        Assert.False(gesture.IsShowing);
        Assert.False(gesture.AltReleased());
    }

    [Fact]
    public void TheHintsUseTheCommandTable_AndCanBeSwitchedOff()
    {
        using MainViewModel main = AudioRecoveryTests.CreateMainViewModel(new AudioRecoveryTests.FakeAudioOutputService());
        Assert.True(main.AppSettings.ShowShortcutHints);
        Assert.NotEqual(string.Empty, main.ShortcutTextFor(main.NewProjectCommand));
        Assert.Equal(string.Empty, main.ShortcutTextFor(null));

        List<string> changed = [];
        main.SettingsPage.PropertyChanged += (_, arguments) => changed.Add(arguments.PropertyName ?? string.Empty);
        main.SettingsPage.ShowShortcutHints = false;
        Assert.False(main.AppSettings.ShowShortcutHints);
        Assert.Contains(nameof(SettingsPageViewModel.ShowShortcutHints), changed);
    }
}

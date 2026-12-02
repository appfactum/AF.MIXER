using AF.Mixer.ViewModels;
using AF.Mixer.ViewModels.Devices;
using AF.Mixer.ViewModels.Settings;

namespace AF.Mixer.Tests.ViewModels;

/// <summary>Mixer-Kanalzug: Effektzeilen mit Ein/Aus; Geräte-Kette: Umordnen per Ziehen.</summary>
public sealed class MixerEffectRowTests
{
    [Fact]
    public void EffectRows_ShowEveryEffect_ClickTogglesAndOverflowCollapses()
    {
        using MainViewModel main = CreateMainViewModel();
        TrackViewModel track = main.Tracks[0];
        DeviceTargetViewModel target = main.Devices!.TargetFor(track)!;
        int existing = track.Runtime.Definition.Effects.Count;
        main.Devices.AddEffect(target, "saturation");
        main.Devices.AddEffect(target, "filter");
        main.Devices.AddEffect(target, "eq");
        int total = existing + 3;

        track.MixerEffectCapacity = total;
        Assert.Equal(total, track.MixerEffectRows.Count);
        Assert.All(track.MixerEffectRows, row => Assert.True(row.IsEnabled));

        MixerEffectRowViewModel last = track.MixerEffectRows[^1];
        last.Command.Execute(null);
        Assert.True(track.Runtime.Definition.Effects[^1].IsBypassed);
        Assert.False(track.MixerEffectRows[^1].IsEnabled);
        main.UndoCommand.Execute(null);
        Assert.False(track.Runtime.Definition.Effects[^1].IsBypassed);

        track.MixerEffectCapacity = 2;
        Assert.Equal(2, track.MixerEffectRows.Count);
        Assert.True(track.MixerEffectRows[1].IsOverflow);
        Assert.Contains("Mixer_MoreEffects", track.MixerEffectRows[1].Name, StringComparison.Ordinal);
    }

    [Fact]
    public void Effects_CanBeMovedByDragging()
    {
        using MainViewModel main = CreateMainViewModel();
        TrackViewModel track = main.Tracks[0];
        DeviceTargetViewModel target = main.Devices!.TargetFor(track)!;
        main.Devices.AddEffect(target, "saturation");
        main.Devices.AddEffect(target, "filter");
        main.Devices.AddEffect(target, "eq");
        target = main.Devices.TargetFor(track)!;
        EffectViewModel first = target.Effects[^3];
        EffectViewModel third = target.Effects[^1];
        Assert.True(first.CanMoveTo(third));
        Assert.False(first.CanMoveTo(first));

        first.MoveTo(third);
        Assert.Equal("saturation", track.Runtime.Definition.Effects[^1].Kind);
        main.UndoCommand.Execute(null);
        Assert.Equal("saturation", track.Runtime.Definition.Effects[^3].Kind);
    }

    private static MainViewModel CreateMainViewModel() => new(
        new AudioRecoveryTests.KeyEchoLocalization(),
        new AudioRecoveryTests.FakeThemeService(),
        new AudioRecoveryTests.FakeAudioOutputService(),
        new AudioRecoveryTests.FakeFileDialogService(),
        new AudioRecoveryTests.ImmediateDialogService(),
        new AudioRecoveryTests.FakeMidiInputService(),
        new InMemorySettingsStore());
}

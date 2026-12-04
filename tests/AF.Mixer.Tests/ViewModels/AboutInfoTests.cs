using AF.Mixer.ViewModels.Help;
using Xunit;

namespace AF.Mixer.Tests.ViewModels;

/// <summary>Angaben für „Über AF.MIXER“ und den Startbildschirm.</summary>
public sealed class AboutInfoTests
{
    [Fact]
    public void TheVersionIsShownWithoutItsBuildSuffix_ButCopiedInFull()
    {
        AboutInfo info = new("1.1.0+abc123", " 48 kHz · 256 Samples · 5,3 ms ", "Microsoft Windows 10.0.26100", ".NET 10.0.0");
        Assert.Equal("1.1.0", info.Version);
        Assert.Equal("1.1.0+abc123", info.FullVersion);
        Assert.Equal("48 kHz · 256 Samples · 5,3 ms", info.AudioText);
        Assert.Equal("Microsoft Windows 10.0.26100 · .NET 10.0.0", info.SystemText);
        string[] lines = info.ClipboardText.Split(Environment.NewLine);
        Assert.Equal(["AF.MIXER 1.1.0+abc123", "License: GPL-3.0-or-later", "Audio: 48 kHz · 256 Samples · 5,3 ms", "System: Microsoft Windows 10.0.26100 · .NET 10.0.0"], lines);
    }

    [Fact]
    public void MissingDetails_DoNotBreakTheText()
    {
        AboutInfo info = new(null, null, null, " ");
        Assert.Equal(string.Empty, info.Version);
        Assert.Equal(string.Empty, info.SystemText);
        Assert.True(info.ClipboardText.EndsWith("System: -", StringComparison.Ordinal));
        Assert.Equal("1.2.3", AboutInfo.DisplayVersion("1.2.3"));
        Assert.Equal("+x", AboutInfo.DisplayVersion("+x"));
    }

    [Fact]
    public void TheSloganIsTheSameInEveryLanguage()
        => Assert.Equal("Let's make some noise...", AboutInfo.Slogan);
}

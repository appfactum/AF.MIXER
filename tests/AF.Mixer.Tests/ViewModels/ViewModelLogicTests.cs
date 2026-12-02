using AF.Mixer.ViewModels;

namespace AF.Mixer.Tests.ViewModels;

public sealed class ViewModelLogicTests
{
    private static readonly CultureInfo German = CultureInfo.GetCultureInfo("de");
    private static readonly CultureInfo English = CultureInfo.GetCultureInfo("en");

    [Theory]
    [InlineData(0.0, "001.1.1")]
    [InlineData(1.25, "001.2.2")]
    [InlineData(4.0, "002.1.1")]
    [InlineData(17.75, "005.2.4")]
    public void PositionText_UsesBarBeatSixteenth(double positionBeats, string expectedText)
        => Assert.Equal(expectedText, MainViewModel.FormatPosition(positionBeats, beatsPerBar: 4));

    [Fact]
    public void KeyNames_FollowTheLanguage()
    {
        Assert.Equal("a-Moll", KeyNameFormatter.Format(9, isMinor: true, German));
        Assert.Equal("H-Dur", KeyNameFormatter.Format(11, isMinor: false, German));
        Assert.Equal("fis-Moll", KeyNameFormatter.Format(6, isMinor: true, German));
        Assert.Equal("B major", KeyNameFormatter.Format(11, isMinor: false, English));
        Assert.Equal("E♭ minor", KeyNameFormatter.Format(3, isMinor: true, English));
    }

    [Fact]
    public void DecibelText_UsesRealMinusSignAndCultureDecimalSeparator()
    {
        Assert.Equal("−2,4 dB", DisplayFormat.Decibels(-2.4, German));
        Assert.Equal("−2.4 dB", DisplayFormat.Decibels(-2.4, English));
        Assert.Equal("+1.5 dB", DisplayFormat.Decibels(1.5, English));
        Assert.Equal("0.0 dB", DisplayFormat.Decibels(0.0, English));
        Assert.Equal("−∞ dB", DisplayFormat.Decibels(-60.0, English));
    }

    [Fact]
    public void PanText_ShowsSideAndPercent()
    {
        Assert.Equal("C", DisplayFormat.Pan(0.0));
        Assert.Equal("L 30", DisplayFormat.Pan(-0.3));
        Assert.Equal("R 100", DisplayFormat.Pan(1.0));
    }

    [Fact]
    public void TimelineMath_ConvertsBetweenBeatsAndPixels()
    {
        Assert.Equal(200.0, TimelineMath.BeatToPixel(beatPosition: 12.0, horizontalOffsetBeats: 4.0, pixelsPerBeat: 25.0), precision: 9);
        Assert.Equal(12.0, TimelineMath.PixelToBeat(pixelPosition: 200.0, horizontalOffsetBeats: 4.0, pixelsPerBeat: 25.0), precision: 9);
        Assert.Equal(1, TimelineMath.BarLabelInterval(pixelsPerBeat: 30.0, beatsPerBar: 4));
        Assert.Equal(8, TimelineMath.BarLabelInterval(pixelsPerBeat: 2.0, beatsPerBar: 4));
    }

    [Fact]
    public void Arrangement_ZoomKeepsTheBeatUnderTheMouse()
    {
        ArrangementViewModel arrangement = new(_ => { }, _ => { }, _ => { }) { ViewportWidthPixels = 1_000.0, PixelsPerBeat = 20.0 };
        arrangement.HorizontalOffsetBeats = 8.0;
        double anchorPixelX = 300.0;
        double beatUnderMouseBefore = TimelineMath.PixelToBeat(anchorPixelX, arrangement.HorizontalOffsetBeats, arrangement.PixelsPerBeat);

        arrangement.ZoomAround(anchorPixelX, zoomFactor: 2.0);
        double beatUnderMouseAfter = TimelineMath.PixelToBeat(anchorPixelX, arrangement.HorizontalOffsetBeats, arrangement.PixelsPerBeat);

        Assert.Equal(40.0, arrangement.PixelsPerBeat, precision: 9);
        Assert.Equal(beatUnderMouseBefore, beatUnderMouseAfter, precision: 9);
    }

    [Fact]
    public void DesignTokenKeys_MapTokenNamesToResourceKeys()
    {
        Assert.Equal("Brush.Track.Green", DesignTokenKeys.BrushKeyForToken("track-green"));
        Assert.Equal("Brush.Status.Warn.Soft", DesignTokenKeys.BrushKeyForToken("status-warn-soft"));
        Assert.Equal("Brush.Track.Grey", DesignTokenKeys.BrushKeyForToken(string.Empty));
    }
}

using System.Globalization;
using AF.Mixer.Engine.Nodes;
using AF.Mixer.ViewModels;
using Xunit;

namespace AF.Mixer.Tests.ViewModels;

/// <summary>Regelweg der Mixer-Fader, Skala des Pegelfensters und der gehaltene Spitzenpegel.</summary>
public sealed class FaderLawTests
{
    [Fact]
    public void Position_HitsTheMarksOfTheScale()
    {
        Assert.Equal(1.0, FaderLaw.PositionOf(6.0), 6);
        Assert.Equal(0.78, FaderLaw.PositionOf(0.0), 6);
        Assert.Equal(0.48, FaderLaw.PositionOf(-12.0), 6);
        Assert.Equal(0.0, FaderLaw.PositionOf(-60.0), 6);
        Assert.Equal(0.0, FaderLaw.PositionOf(-200.0), 6);
        Assert.Equal(1.0, FaderLaw.PositionOf(20.0), 6);
        Assert.Equal(0.0, FaderLaw.PositionOf(double.NaN), 6);
    }

    [Fact]
    public void Position_RisesMonotonically_AndIsWidestAroundZero()
    {
        double previous = -1.0;
        for (double decibels = -60.0; decibels <= 6.0; decibels += 0.5)
        {
            double position = FaderLaw.PositionOf(decibels);
            Assert.True(position > previous, $"{decibels} dB");
            previous = position;
        }

        // Ein Dezibel bewegt die Kappe um 0 dB herum weiter als tief unten.
        double nearZero = FaderLaw.PositionOf(0.0) - FaderLaw.PositionOf(-1.0);
        double farDown = FaderLaw.PositionOf(-40.0) - FaderLaw.PositionOf(-41.0);
        Assert.True(nearZero > farDown * 3.0);
    }

    [Fact]
    public void DecibelsAt_IsTheInverseOfPosition()
    {
        for (double decibels = -60.0; decibels <= 6.0; decibels += 0.1)
        {
            Assert.Equal(decibels, FaderLaw.DecibelsAt(FaderLaw.PositionOf(decibels)), 6);
        }

        Assert.Equal(-60.0, FaderLaw.DecibelsAt(-0.5), 6);
        Assert.Equal(6.0, FaderLaw.DecibelsAt(1.5), 6);
        Assert.Equal(-60.0, FaderLaw.DecibelsAt(double.NaN), 6);
    }

    [Fact]
    public void MeterPosition_PutsZeroDecibelsNearTheTop()
    {
        Assert.Equal(0.9, FaderLaw.MeterPositionOf(0.0), 6);
        Assert.Equal(1.0, FaderLaw.MeterPositionOf(6.0), 6);
        Assert.Equal(0.0, FaderLaw.MeterPositionOf(-60.0), 6);

        // Die gleichmäßige Stelle der ViewModels (−60 … +6 dB) landet an derselben Stelle wie der Pegel selbst.
        double display = MeterScale.ToDisplayPosition(0.5);
        Assert.Equal(FaderLaw.MeterPositionOf(20.0 * Math.Log10(0.5)), FaderLaw.MeterPositionFromDisplay(display), 4);
        Assert.Equal(0.0, FaderLaw.MeterPositionFromDisplay(double.NaN), 6);
    }

    [Fact]
    public void PeakHold_ShowsTheHighestPeakUntilReset()
    {
        PeakMeter meter = new();
        ChannelPeakHold hold = new(meter, () => CultureInfo.GetCultureInfo("de-DE"));
        hold.Refresh(0);
        Assert.Equal("−∞", hold.Text);
        Assert.False(hold.HasClipped);

        meter.Update(0.5f, 0.25f, 480, 48_000);
        hold.Refresh(10);
        Assert.Equal("−6,0", hold.Text);
        Assert.False(hold.HasClipped);

        // Leiser weiter: die Zahl bleibt stehen.
        meter.Update(0.01f, 0.01f, 480, 48_000);
        hold.Refresh(20);
        Assert.Equal("−6,0", hold.Text);

        meter.Update(1.2f, 0.1f, 480, 48_000);
        hold.Refresh(30);
        Assert.True(hold.HasClipped);
        Assert.Equal("+1,6", hold.Text);

        hold.ResetCommand.Execute(null);
        Assert.Equal("−∞", hold.Text);
        Assert.False(hold.HasClipped);
        Assert.False(meter.HasClipped);
    }

    [Fact]
    public void PeakHold_MarkerStaysBrieflyThenFollowsTheLevel()
    {
        PeakMeter meter = new();
        ChannelPeakHold hold = new(meter, () => CultureInfo.InvariantCulture);
        meter.Update(0.5f, 0.5f, 480, 48_000);
        hold.Refresh(0);
        double held = hold.MarkerPosition;
        Assert.True(held > 0.7);

        // Der Pegel fällt (viele stille Blöcke), die Marke bleibt innerhalb der Haltezeit stehen.
        for (int block = 0; block < 200; block++)
        {
            meter.Update(0f, 0f, 480, 48_000);
        }

        hold.Refresh(ChannelPeakHold.MarkerHoldMilliseconds - 100);
        Assert.Equal(held, hold.MarkerPosition, 6);
        hold.Refresh(ChannelPeakHold.MarkerHoldMilliseconds + 100);
        Assert.True(hold.MarkerPosition < held - 0.2);
    }

    [Fact]
    public void PeakText_FormatsSignAndCulture()
    {
        Assert.Equal("−12.5", ChannelPeakHold.Format(-12.5, CultureInfo.InvariantCulture));
        Assert.Equal("0,0", ChannelPeakHold.Format(0.0, CultureInfo.GetCultureInfo("de-DE")));
        Assert.Equal("+0.4", ChannelPeakHold.Format(0.4, CultureInfo.InvariantCulture));
        Assert.Equal("−∞", ChannelPeakHold.Format(double.NegativeInfinity, CultureInfo.InvariantCulture));
    }
}

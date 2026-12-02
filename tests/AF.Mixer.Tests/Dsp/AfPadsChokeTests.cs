using AF.Mixer.Dsp.Instruments.Pads;
using static AF.Mixer.Tests.Dsp.AfPadsCoreTests;

namespace AF.Mixer.Tests.Dsp;

/// <summary>Choke-Gruppen: der neue Schlag klingt, der alte endet.</summary>
public sealed class AfPadsChokeTests
{
    [Theory]
    [InlineData(PadChokeMode.Cut)]
    [InlineData(PadChokeMode.Fade)]
    public void ChokingPad_ItselfIsAudible(PadChokeMode mode)
    {
        PadsParameters kit = SinglePad(Virtual("long-a", Constant(0.5f, 96_000)));
        kit.Pads[0].ChokeGroup = 1;
        kit.Pads[1].Layers = [Virtual("long-b", Constant(0.4f, 96_000))];
        kit.Pads[1].ChokeGroup = 1;
        kit.Pads[1].ChokeMode = mode;
        PadsInstrument pads = Create(kit);
        Hit(pads, 36);
        Render(pads, 2_400);
        Hit(pads, 37);
        (float[] after, _) = Render(pads, 9_600);
        Assert.True(Math.Abs(after[^1]) > 0.1f, $"choking pad silent: {after[^1]}");
        // Gleiches Pad erneut: wieder hörbar.
        Hit(pads, 37);
        (float[] again, _) = Render(pads, 9_600);
        Assert.True(Math.Abs(again[^1]) > 0.1f, $"retrigger silent: {again[^1]}");
    }

    [Fact]
    public void SimultaneousHits_InOneGroup_BothSound_LaterOnesChoke()
    {
        PadsParameters kit = SinglePad(Virtual("long-c", Constant(0.5f, 96_000)));
        kit.Pads[0].ChokeGroup = 1;
        kit.Pads[1].Layers = [Virtual("long-d", Constant(0.25f, 96_000))];
        kit.Pads[1].ChokeGroup = 1;
        PadsInstrument pads = Create(kit);
        // Kick und Hi-Hat auf demselben Schritt: beide klingen (0,5 + 0,25).
        Hit(pads, 36);
        Hit(pads, 37);
        (float[] together, _) = Render(pads, 2_400);
        Assert.True(together[^1] > 0.6f * (float)PadsInstrument.OutputHeadroom, $"simultaneous hit choked: {together[^1]}");
        // Später angeschlagen: würgt ab, nur noch der neue Schlag klingt.
        Hit(pads, 37);
        (float[] later, _) = Render(pads, 2_400);
        Assert.InRange(later[^1], 0.2f * (float)PadsInstrument.OutputHeadroom, 0.3f * (float)PadsInstrument.OutputHeadroom);
    }

    [Fact]
    public void FactoryKit_HiHatsInTheirChokeGroup_AllSound()
    {
        PadsParameters kit = PadsKits.Default.CreateParameters();
        PadsInstrument pads = Create(kit);
        foreach (int note in new[] { 42, 46, 44, 42, 46 })
        {
            Hit(pads, note, 0.9f);
            (float[] left, _) = Render(pads, 2_400);
            Assert.True(left.Max(Math.Abs) > 0.01f, $"note {note} silent");
        }
    }
}

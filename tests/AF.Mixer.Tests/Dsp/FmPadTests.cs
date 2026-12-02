using AF.Mixer.Dsp;
using AF.Mixer.Dsp.Instruments.Fm;
using AF.Mixer.Dsp.Instruments.MonoSynth;
using AF.Mixer.Engine.Playback;
using AF.Mixer.Model;

namespace AF.Mixer.Tests.Dsp;

/// <summary>Pad des FM-Synths: X, Y, Z als Quellen der Matrix, Lage aus der Gerätekarte, Morph der vier Ecken.</summary>
public sealed class FmPadTests
{
    private const double SampleRate = 48_000.0;
    private const int BlockSize = 256;

    [Fact]
    public void PadAxes_AreSourcesOfTheMatrix_AndComeFromTheCard()
    {
        FmPatch patch = SineCarrier();
        patch.ModulationSlots[0].Source = FmModulationSource.PadY;
        patch.ModulationSlots[0].Destination = FmModulationDestination.Operator1Level;
        patch.ModulationSlots[0].Amount = -0.5;
        double resting = Rms(Render(patch)[4_800..]);
        patch.PadY = 1.0;
        double pressed = Rms(Render(patch)[4_800..]);
        Assert.True(pressed < resting * 0.8, $"{pressed} / {resting}");

        // Lage aus den Reglern der Karte („Pad Y“ gesetzt oder automatisiert) – das Original bleibt.
        patch.PadY = 0.0;
        FmPatch sounding = (FmPatch)InstrumentMacros.Apply(InstrumentKind.FmSynth, patch, new Dictionary<string, double> { ["padY"] = 75.0 });
        Assert.Equal(0.75, sounding.PadY, 6);
        Assert.Equal(0.0, patch.PadY);
        Assert.Contains(InstrumentMacros.For(InstrumentKind.FmSynth), macro => macro.Identifier == "padZ");
        TrackDefinition track = new() { InstrumentKind = InstrumentKind.FmSynth, InstrumentData = FmPatchSerializer.Encode(new FmPatch { PadX = 0.4 }) };
        Assert.Equal(40.0, InstrumentMacros.CurrentValue(track, "padX"), 6);
    }

    [Fact]
    public void Morph_BlendsLevelsRatesAndFilter_TakesRatiosWavesAndRoutesFromTheNearestCorner()
    {
        FmPatch Corner(int level, double cutoff, int coarse, FmWaveform waveform, int feedbackSource)
        {
            FmPatch corner = SineCarrier();
            corner.Operator(1).OutputLevel = level;
            corner.Operator(1).Rates = [90, 50, 40, 60];
            corner.Operator(1).Coarse = coarse;
            corner.Operator(1).Waveform = waveform;
            corner.Filter.Type = FmFilterType.LowPass24;
            corner.Filter.CutoffHz = cutoff;
            corner.FeedbackSource = feedbackSource;
            corner.SetModulationDepth(2, 1, level / 99.0);
            return corner;
        }

        FmPatch patch = SineCarrier();
        patch.PadMode = PadMode.Morph;
        patch.MacroValues[0] = 0.7;
        patch.MorphCorners = [Corner(99, 8_000.0, 1, FmWaveform.Sine, 6), Corner(59, 2_000.0, 3, FmWaveform.Saw, 2), Corner(99, 8_000.0, 1, FmWaveform.Sine, 6),
            Corner(59, 2_000.0, 3, FmWaveform.Saw, 2)];
        patch.MorphCorners[1]!.Operator(1).Rates = [90, 50, 40, 20];
        patch.MorphCorners[3]!.Operator(1).Rates = [90, 50, 40, 20];

        // Pad X überblendet: sein Ziel aus der Ecke wirkt nicht mit; Pad Z bleibt eine Quelle.
        patch.MorphCorners[1]!.ModulationSlots[0] = new FmModulationSlot { Source = FmModulationSource.PadX, Destination = FmModulationDestination.Volume, Amount = 0.5 };
        patch.MorphCorners[1]!.ModulationSlots[1] = new FmModulationSlot { Source = FmModulationSource.PadZ, Destination = FmModulationDestination.Pan, Amount = 0.5 };
        patch.Normalize();
        Assert.True(patch.IsMorphActive);

        patch.PadX = 0.0;
        Assert.Equal(99, FmMorph.Resolve(patch).Operator(1).OutputLevel);

        patch.PadX = 0.6;
        FmPatch middle = FmMorph.Resolve(patch);
        Assert.Equal(75, middle.Operator(1).OutputLevel);
        Assert.Equal(36, middle.Operator(1).Rates[3]);
        Assert.Equal(Math.Exp((0.4 * Math.Log(8_000.0)) + (0.6 * Math.Log(2_000.0))), middle.Filter.CutoffHz, 3);
        Assert.Equal(((0.4 * 99) + (0.6 * 59)) / 99.0, middle.ModulationDepth(2, 1), 6);
        Assert.Equal(3, middle.Operator(1).Coarse);
        Assert.Equal(FmWaveform.Saw, middle.Operator(1).Waveform);
        Assert.Equal(2, middle.FeedbackSource);

        // Ergebnis ist ein einfacher Klang; Pad und Makros kommen aus dem Hauptklang.
        Assert.Equal(PadMode.Assign, middle.PadMode);
        Assert.DoesNotContain(middle.ModulationSlots, slot => slot.IsActive && slot.Source == FmModulationSource.PadX);
        Assert.Contains(middle.ModulationSlots, slot => slot.IsActive && slot.Source == FmModulationSource.PadZ);
        Assert.All(middle.MorphCorners, corner => Assert.Null(corner));
        Assert.Equal(0.6, middle.PadX);
        Assert.Equal(0.7, middle.MacroValues[0]);

        // Über die Karte: Pad X aus dem Regler, dann die Überblendung.
        FmPatch sounding = (FmPatch)InstrumentMacros.Apply(InstrumentKind.FmSynth, patch, new Dictionary<string, double> { ["padX"] = 100.0 });
        Assert.Equal(59, sounding.Operator(1).OutputLevel);
        FmPatch withoutCard = (FmPatch)InstrumentMacros.Apply(InstrumentKind.FmSynth, patch, new Dictionary<string, double>());
        Assert.Equal(75, withoutCard.Operator(1).OutputLevel);

        // Morph klingt (ohne Ausnahme) und folgt der Lage.
        Assert.True(Rms(Render(FmSynthesizer.PrepareForPlaying(middle))[4_800..]) > 0.01);
    }

    [Fact]
    public void PadAndCorners_SurviveSaving_OldSoundsGetDefaults_CornersHaveNoCorners()
    {
        FmPatch patch = SineCarrier();
        patch.PadX = 0.3;
        patch.PadReleaseBehavior = PadReleaseBehavior.SpringToCenter;
        patch.PadMode = PadMode.Morph;
        FmPatch corner = SineCarrier();
        corner.PadMode = PadMode.Morph;
        corner.MorphCorners[0] = SineCarrier();
        patch.MorphCorners[2] = corner;
        FmPatch copy = FmPatchSerializer.TryDecode(FmPatchSerializer.Encode(patch))!;
        Assert.Equal(0.3, copy.PadX);
        Assert.Equal(PadReleaseBehavior.SpringToCenter, copy.PadReleaseBehavior);
        Assert.NotNull(copy.MorphCorners[2]);
        Assert.Equal(PadMode.Assign, copy.MorphCorners[2]!.PadMode);
        Assert.All(copy.MorphCorners[2]!.MorphCorners, nested => Assert.Null(nested));
        Assert.False(copy.IsMorphActive);

        // Klänge von vor dem Pad: ohne die neuen Felder, mit allen Werten wie bisher.
        string old = FmPatchSerializer.Encode(SineCarrier());
        foreach (string field in (string[])["PadX", "PadY", "PadZ", "PadMode", "PadReleaseBehavior", "PadSpringMilliseconds", "PadPlayMode", "PadScale", "PadNoteNumber",
            "PadPhysics", "MorphCorners"])
        {
            old = RemoveField(old, field);
        }

        FmPatch legacy = FmPatchSerializer.TryDecode(old)!;
        Assert.Equal(PadMode.Assign, legacy.PadMode);
        Assert.Equal(4, legacy.MorphCorners.Length);
        Assert.Equal(0.0, legacy.PadX);
        Assert.Equal(PadReleaseBehavior.Hold, legacy.PadReleaseBehavior);
    }

    // Entfernt ein Feld der obersten Ebene aus dem JSON eines Klangs.
    private static string RemoveField(string encoded, string field)
    {
        System.Text.Json.Nodes.JsonObject json = System.Text.Json.Nodes.JsonNode.Parse(encoded[FmPatchSerializer.Prefix.Length..])!.AsObject();
        Assert.True(json.Remove(field), field);
        return FmPatchSerializer.Prefix + json.ToJsonString();
    }

    private static FmPatch SineCarrier()
    {
        FmPatch patch = new() { Name = "TEST" };
        for (int operatorNumber = 2; operatorNumber <= 8; operatorNumber++)
        {
            patch.Operator(operatorNumber).IsEnabled = false;
        }

        patch.Operator(1).IsCarrier = true;
        patch.Operator(1).OutputLevel = 99;
        return patch;
    }

    private static float[] Render(FmPatch patch)
    {
        FmSynthesizer synthesizer = new(patch);
        synthesizer.Prepare(SampleRate, BlockSize);
        synthesizer.HandleEvent(new MidiEvent(0, MidiEventType.NoteOn, 57, 0.9f));
        int blocks = (int)(0.4 * SampleRate / BlockSize);
        float[] left = new float[blocks * BlockSize];
        float[] right = new float[blocks * BlockSize];
        for (int block = 0; block < blocks; block++)
        {
            synthesizer.Render(left.AsSpan(block * BlockSize, BlockSize), right.AsSpan(block * BlockSize, BlockSize));
        }

        return left;
    }

    private static double Rms(float[] samples) => Math.Sqrt(samples.Average(sample => (double)sample * sample));
}

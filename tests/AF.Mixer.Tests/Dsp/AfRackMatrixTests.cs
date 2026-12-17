using AF.Mixer.Dsp.Instruments.Rack;
using AF.Mixer.Dsp;

namespace AF.Mixer.Tests.Dsp;

/// <summary>Tests des Matrix-Sequenzers (vier Reihen zu 16 Schritten) in AF.Rack.</summary>
public sealed class AfRackMatrixTests
{
    private const int SampleRate = 48_000;

    // Bei 120 BPM dauert ein Sechzehntel 125 ms.
    private const int SamplesPerStep = SampleRate / 8;

    /// <summary>Kette A–C: nach jedem Durchlauf die nächste Reihe, danach wieder A; „Ende“ feuert am Ende jedes Durchlaufs.</summary>
    [Fact]
    public void ChainMode_StepsThroughTheRows_AndTriggersEndAfterEachPass()
    {
        (RackInstrument rack, RackMatrixSequencerProcessor matrix) = create(("rowMode", 2), ("length", 1));
        rack.HandleEvent(new MidiEvent(0, MidiEventType.NoteOn, 60, 0.8f));

        List<(int Row, int Step)> visited = [];
        int endTriggers = 0;
        for (int stepIndex = 0; stepIndex < 8; stepIndex++)
        {
            // Mitte des Schritts abtasten.
            endTriggers += renderAndCountEnd(rack, matrix, stepIndex == 0 ? SamplesPerStep / 2 : SamplesPerStep);
            visited.Add((matrix.CurrentRow, matrix.CurrentStep));
        }

        Assert.Equal(
            [(0, 0), (0, 1), (1, 0), (1, 1), (2, 0), (2, 1), (0, 0), (0, 1)],
            visited);
        Assert.Equal(3, endTriggers);
    }

    /// <summary>Taste: die Oktave wählt die Reihe (C4 = A, C5 = B), transponiert wird nur innerhalb der Oktave.</summary>
    [Fact]
    public void KeyRowMode_OctaveSelectsTheRow_AndTransposesWithinTheOctave()
    {
        (RackInstrument rack, RackMatrixSequencerProcessor matrix) = create(("rowMode", 5), ("stepA1", 0), ("stepB1", 7));

        rack.HandleEvent(new MidiEvent(0, MidiEventType.NoteOn, 62, 0.8f));
        render(rack, 512);
        Assert.Equal(0, matrix.CurrentRow);
        Assert.Equal(2.0 / 12.0, matrix.Outputs[0][0], 6);

        rack.HandleEvent(new MidiEvent(0, MidiEventType.NoteOff, 62, 0f));
        render(rack, 512);
        rack.HandleEvent(new MidiEvent(0, MidiEventType.NoteOn, 74, 0.8f));
        render(rack, 512);
        Assert.Equal(1, matrix.CurrentRow);
        Assert.Equal(0, matrix.CurrentStep);
        Assert.Equal((7.0 + 2.0) / 12.0, matrix.Outputs[0][0], 6);

        // Unterhalb von C4 geht es reihum weiter: C3 wählt D.
        rack.HandleEvent(new MidiEvent(0, MidiEventType.NoteOff, 74, 0f));
        render(rack, 512);
        rack.HandleEvent(new MidiEvent(0, MidiEventType.NoteOn, 48, 0.8f));
        render(rack, 512);
        Assert.Equal(3, matrix.CurrentRow);
    }

    /// <summary>CV: 0–10 V wählen in vier Stufen die Reihe (6 V = C).</summary>
    [Fact]
    public void CvMode_SelectsTheRowByVoltage()
    {
        RackPatchBuilder builder = new();
        builder.Add(RackModuleCatalog.MidiType, 0, 0);
        int macro = builder.Add(RackModuleCatalog.MacroType, 0, 8, ("m1", 0.6));
        int matrixId = builder.Add("matrixSequencer", 1, 0, ("rowMode", 4));
        builder.Add(RackModuleCatalog.OutputType, 0, 24);
        builder.Cable(macro, "m1", matrixId, "row");
        RackInstrument rack = new(builder.Build());
        rack.Prepare(SampleRate, 512);
        rack.SetTempo(120.0);
        RackMatrixSequencerProcessor matrix = (RackMatrixSequencerProcessor)rack.FindProcessor(matrixId)!;

        rack.HandleEvent(new MidiEvent(0, MidiEventType.NoteOn, 60, 0.8f));
        render(rack, SamplesPerStep * 2);
        Assert.Equal(2, matrix.CurrentRow);
    }

    /// <summary>Manuell: eine andere Reihe gilt erst ab dem Ende des laufenden Durchlaufs.</summary>
    [Fact]
    public void ManualMode_SwitchesTheRowAtTheEndOfThePass()
    {
        (RackInstrument rack, RackMatrixSequencerProcessor matrix) = create(("rowMode", 0), ("length", 3));
        int matrixId = rack.Patch.Modules.First(module => module.Type == "matrixSequencer").Id;
        rack.HandleEvent(new MidiEvent(0, MidiEventType.NoteOn, 60, 0.8f));
        render(rack, SamplesPerStep / 2);
        Assert.Equal((0, 0), (matrix.CurrentRow, matrix.CurrentStep));

        rack.SetParameter(matrixId, "editRow", 3);
        render(rack, SamplesPerStep);
        Assert.Equal((0, 1), (matrix.CurrentRow, matrix.CurrentStep));

        render(rack, SamplesPerStep * 3);
        Assert.Equal((3, 0), (matrix.CurrentRow, matrix.CurrentStep));
    }

    /// <summary>Ansichten (Regler 1–16) werden nicht gespeichert und zeigen den Regler der gewählten Reihe.</summary>
    [Fact]
    public void ViewParameters_ResolveToTheRow_AndAreNotStored()
    {
        RackModuleDescriptor descriptor = RackModuleCatalog.Find("matrixSequencer")!;
        RackModuleState state = descriptor.CreateState(5, 1, 0);
        Assert.DoesNotContain("view1", state.Parameters.Keys);
        Assert.DoesNotContain("viewGate16", state.Parameters.Keys);
        Assert.Contains("stepD16", state.Parameters.Keys);

        RackParameterDescriptor view = descriptor.Parameters[descriptor.FindParameter("view3")];
        RackParameterDescriptor resolved = descriptor.ResolveView(view, 2);
        Assert.Equal("stepC3", resolved.Name);
        Assert.Equal(view.X, resolved.X);
        Assert.Equal(view.Control, resolved.Control);
        Assert.Equal(RackControlKind.Hidden, descriptor.Parameters[descriptor.FindParameter("stepC3")].Control);
        Assert.Equal("gateB16", descriptor.ResolveView(descriptor.Parameters[descriptor.FindParameter("viewGate16")], 1).Name);

        state.Parameters["view1"] = 5.0;
        descriptor.NormalizeParameters(state.Parameters);
        Assert.DoesNotContain("view1", state.Parameters.Keys);
    }

    // Rack mit MIDI, Matrix-Sequenzer (Betrieb Taste, Sechzehntel) und Ausgang.
    private static (RackInstrument Rack, RackMatrixSequencerProcessor Matrix) create(params (string Name, double Value)[] parameters)
    {
        RackPatchBuilder builder = new();
        builder.Add(RackModuleCatalog.MidiType, 0, 0);
        int matrixId = builder.Add("matrixSequencer", 1, 0, [("mode", 1), ("rate", 1), .. parameters]);
        int output = builder.Add(RackModuleCatalog.OutputType, 0, 24);
        builder.Cable(matrixId, "gate", output, "left");
        RackInstrument rack = new(builder.Build());
        rack.Prepare(SampleRate, 512);
        rack.SetTempo(120.0);
        return (rack, (RackMatrixSequencerProcessor)rack.FindProcessor(matrixId)!);
    }

    // Rendert in kleinen Blöcken und zählt steigende Flanken am Ausgang „Ende“.
    private static int renderAndCountEnd(RackInstrument rack, RackMatrixSequencerProcessor matrix, int frames)
    {
        int triggers = 0;
        bool wasHigh = false;
        float[] left = new float[32];
        float[] right = new float[32];
        for (int offset = 0; offset < frames; offset += 32)
        {
            int count = Math.Min(32, frames - offset);
            rack.Render(left.AsSpan(0, count), right.AsSpan(0, count));
            bool isHigh = matrix.Outputs[2].Any(value => value > 1.0);
            if (isHigh && !wasHigh)
            {
                triggers++;
            }

            wasHigh = isHigh;
        }

        return triggers;
    }

    // Rendert Rahmen in Blöcken zu 512.
    private static void render(RackInstrument rack, int frames)
    {
        float[] left = new float[512];
        float[] right = new float[512];
        for (int offset = 0; offset < frames; offset += 512)
        {
            int count = Math.Min(512, frames - offset);
            rack.Render(left.AsSpan(0, count), right.AsSpan(0, count));
        }
    }
}

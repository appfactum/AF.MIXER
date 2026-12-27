using AF.Mixer.Dsp;
using AF.Mixer.Dsp.Instruments;
using AF.Mixer.Dsp.Instruments.Rack;
using AF.Mixer.Engine.Playback;
using AF.Mixer.Model;

namespace AF.Mixer.Tests.Dsp;

/// <summary>AF.Rack: Plan, Spannungsnormen, Module und Integration.</summary>
public sealed class AfRackTests
{
    private const int SampleRate = 48_000;

    [Fact]
    public void Vco_TracksOneVoltPerOctave_WithinOneCent_OverEightOctaves()
    {
        RackPatchBuilder builder = new();
        builder.Add(RackModuleCatalog.MidiType, 0, 0);
        int vco = builder.Add("vco", 0, 8);
        int output = builder.Add(RackModuleCatalog.OutputType, 0, 18);
        builder.Cable(vco, "sine", output, "left");
        RackPatch patch = builder.Build();

        for (int note = 24; note <= 120; note += 12)
        {
            RackInstrument rack = new(patch.Clone());
            rack.Prepare(SampleRate, 512);
            rack.HandleEvent(new MidiEvent(0, MidiEventType.NoteOn, note, 0.8f));
            float[] left = render(rack, SampleRate * 2);
            double measured = measureFrequency(left.AsSpan(SampleRate / 2));
            double expected = 440.0 * Math.Pow(2.0, (note - 69) / 12.0);
            double cents = 1_200.0 * Math.Log2(measured / expected);
            Assert.True(Math.Abs(cents) < 1.0, $"note {note}: {measured:F3} Hz instead of {expected:F3} Hz ({cents:F2} cent)");
        }
    }

    [Fact]
    public void BasicPatch_SoundsWhileHeld_AndFallsSilentAfterRelease()
    {
        RackInstrument rack = new(RackFactoryPatches.CreateBasicPatch());
        rack.Prepare(SampleRate, 512);
        Assert.True(peak(render(rack, SampleRate / 10)) < 1e-4, "silent before the first note");

        rack.HandleEvent(new MidiEvent(0, MidiEventType.NoteOn, 48, 0.8f));
        double held = peak(render(rack, SampleRate / 2));
        rack.HandleEvent(new MidiEvent(0, MidiEventType.NoteOff, 48, 0f));
        render(rack, SampleRate * 2);
        double afterRelease = peak(render(rack, SampleRate / 4));

        Assert.True(held > 0.05, $"held note too quiet: {held}");
        Assert.True(held <= 1.0, "output stays below full scale");
        Assert.True(afterRelease < 1e-3, $"still sounding after release: {afterRelease}");
    }

    [Fact]
    public void FeedbackLoop_IsDetected_AndStaysStable()
    {
        RackPatchBuilder builder = new();
        builder.Add(RackModuleCatalog.MidiType, 0, 0);
        int vco = builder.Add("vco", 0, 8, ("fm", 1.0));
        int mixer = builder.Add("mixer", 0, 18, ("level1", 1.0), ("level2", 1.0));
        int output = builder.Add(RackModuleCatalog.OutputType, 0, 26);
        builder.Cable(vco, "saw", mixer, "in1")
            .Cable(mixer, "sum", mixer, "in2")
            .Cable(mixer, "sum", vco, "fm")
            .Cable(mixer, "sum", output, "left");
        RackInstrument rack = new(builder.Build());
        rack.Prepare(SampleRate, 512);
        Assert.True(rack.CurrentPlan!.FeedbackLoopCount >= 1);

        rack.HandleEvent(new MidiEvent(0, MidiEventType.NoteOn, 60, 1f));
        float[] left = render(rack, SampleRate);
        Assert.All(left, sample => Assert.True(float.IsFinite(sample) && Math.Abs(sample) <= 1.0f));
        Assert.True(peak(left) > 0.01);
    }

    [Fact]
    public void InvalidModuleOutput_IsReplacedBySilence_AndTheModuleIsReset()
    {
        RackModuleDescriptor broken = new(
            "broken", new("Broken", "Kaputt"), RackModuleGroup.Utilities, 4, [], [], [new RackPortDescriptor("out", new("Out", "Out"), RackSignalType.Audio, 0.5, 256)],
            descriptor => new NaNProcessor(descriptor));
        NaNProcessor processor = (NaNProcessor)broken.CreateProcessor();
        processor.Prepare(new RackContext());
        RackPatch patch = new() { Modules = [new RackModuleState { Type = "broken", Id = 1 }] };
        RackPlan plan = RackPlan.Compile(patch, _ => processor);
        int resetsBefore = processor.ResetCount;

        plan.Process(RackModuleProcessor.BlockSize);

        Assert.All(processor.Outputs[0], sample => Assert.Equal(0.0, sample));
        Assert.True(processor.ResetCount > resetsBefore);
    }

    [Fact]
    public void Serializer_RoundTrips_AndKeepsUnknownModulesWithTheirCables()
    {
        RackPatch patch = RackFactoryPatches.CreateBasicPatch();
        patch.Name = "Mein Patch";
        patch.Modules.Add(new RackModuleState { Type = "future-module", Id = 99, Row = 1, Position = 0, Parameters = { ["x"] = 1.0 } });
        patch.Cables.Add(new RackCable(99, "out", patch.Modules.First(module => module.Type == "ladder").Id, "cv2", 3));
        patch.Cables.RemoveAll(cable => cable.ToPort == "cv2" && cable.FromModule != 99);

        RackPatch? decoded = RackSerializer.TryDecode(RackSerializer.Encode(patch));

        Assert.NotNull(decoded);
        Assert.Equal("Mein Patch", decoded!.Name);
        Assert.Contains(decoded.Modules, module => module.Type == "future-module" && module.Parameters["x"] == 1.0);
        Assert.Contains(decoded.Cables, cable => cable.FromModule == 99);
        Assert.Equal(RackPlan.ComputeStructureKey(patch.Normalize()), RackPlan.ComputeStructureKey(decoded));
        Assert.Null(RackSerializer.TryDecode("afrack1:{kaputt"));
    }

    [Fact]
    public void Normalize_KeepsOneCablePerInput_AndAddsTheFixedModules()
    {
        RackPatch patch = new()
        {
            Modules = [new RackModuleState { Type = "vco", Id = 1 }, new RackModuleState { Type = "vca", Id = 2, Position = 10 }],
            Cables = [new RackCable(1, "saw", 2, "audio", 0), new RackCable(1, "pulse", 2, "audio", 1), new RackCable(1, "nope", 2, "cv", 2)],
        };

        patch.Normalize();

        Assert.Single(patch.Cables);
        Assert.Equal("saw", patch.Cables[0].FromPort);
        Assert.Contains(patch.Modules, module => module.Type == RackModuleCatalog.MidiType);
        Assert.Contains(patch.Modules, module => module.Type == RackModuleCatalog.OutputType);
        Assert.Equal(0.5, patch.Modules[0].Parameters["pulseWidth"]);
    }

    [Fact]
    public void Midi_PlaysTheLastNoteOfAChord_AndReturnsToHeldNotes()
    {
        RackInstrument rack = new(RackFactoryPatches.CreateBasicPatch());
        rack.Prepare(SampleRate, 512);
        RackMidiProcessor midi = rack.CurrentPlan!.Midi!;
        rack.HandleEvent(new MidiEvent(0, MidiEventType.NoteOn, 60, 0.8f));
        rack.HandleEvent(new MidiEvent(0, MidiEventType.NoteOn, 64, 0.8f));
        rack.HandleEvent(new MidiEvent(0, MidiEventType.NoteOn, 67, 0.8f));
        render(rack, 256);
        Assert.Equal(67, midi.CurrentNote);
        rack.HandleEvent(new MidiEvent(0, MidiEventType.NoteOff, 67, 0f));
        render(rack, 256);
        Assert.Equal(64, midi.CurrentNote);
        rack.SetParameter(rack.Patch.Modules.First(module => module.Type == RackModuleCatalog.MidiType).Id, "priority", 1);
        render(rack, 256);
        rack.HandleEvent(new MidiEvent(0, MidiEventType.NoteOn, 72, 0.8f));
        render(rack, 256);
        Assert.Equal(60, midi.CurrentNote);
    }

    [Fact]
    public void Sequencer_InKeyMode_RunsWhileHeld_AndIsTransposedByTheKey()
    {
        RackPatchBuilder builder = new();
        builder.Add(RackModuleCatalog.MidiType, 0, 0);
        int sequencer = builder.Add("sequencer", 0, 8, ("mode", 1), ("rate", 1), ("step1", 0), ("step2", 12), ("step3", 7), ("step4", 3));
        int output = builder.Add(RackModuleCatalog.OutputType, 0, 24);
        builder.Add("vco", 0, 30);
        builder.Cable(sequencer, "gate", output, "left");
        RackInstrument rack = new(builder.Build());
        rack.Prepare(SampleRate, 512);
        rack.SetTempo(120.0);
        RackSequencerProcessor processor = (RackSequencerProcessor)rack.FindProcessor(sequencer)!;

        render(rack, 4_800);
        Assert.Equal(-1, processor.CurrentStep);

        rack.HandleEvent(new MidiEvent(0, MidiEventType.NoteOn, 62, 0.8f));
        render(rack, 512);
        Assert.Equal(0, processor.CurrentStep);
        Assert.Equal(2.0 / 12.0, processor.Outputs[0][0], 6);

        // Bei 120 BPM dauert ein Sechzehntel 125 ms: nach gut 250 ms läuft Schritt 3 (Index 2), transponiert um 2 Halbtöne.
        render(rack, (int)(SampleRate * 0.26) - 512);
        Assert.Equal(2, processor.CurrentStep);
        Assert.Equal((7.0 + 2.0) / 12.0, processor.Outputs[0][0], 6);

        rack.HandleEvent(new MidiEvent(0, MidiEventType.NoteOff, 62, 0f));
        render(rack, 4_800);
        Assert.All(processor.Outputs[1], gate => Assert.Equal(0.0, gate));
    }

    [Fact]
    public void LoadPatch_WithTheSameStructure_OnlyChangesKnobs_OtherwiseSwapsThePlan()
    {
        RackPatch patch = RackInstrument.PrepareForPlaying(RackFactoryPatches.CreateBasicPatch());
        RackInstrument rack = new(patch);
        rack.Prepare(SampleRate, 512);
        RackPlan firstPlan = rack.CurrentPlan!;

        RackPatch louder = RackInstrument.PrepareForPlaying(patch.Clone());
        louder.Modules.First(module => module.Type == "ladder").Parameters["cutoff"] = 5_000.0;
        rack.LoadPatch(louder);
        Assert.Same(firstPlan, rack.CurrentPlan);

        RackPatch rewired = patch.Clone();
        rewired.Cables.RemoveAll(cable => cable.ToPort == "cv2");
        rack.LoadPatch(RackInstrument.PrepareForPlaying(rewired));
        SpinWait.SpinUntil(() => !ReferenceEquals(firstPlan, rack.CurrentPlan), TimeSpan.FromSeconds(60));
        Assert.NotSame(firstPlan, rack.CurrentPlan);
        Assert.Same(firstPlan.Midi, rack.CurrentPlan!.Midi);
    }

    [Fact]
    public void Scope_ShowsTheOutputWithoutACable()
    {
        RackInstrument rack = new(RackFactoryPatches.CreateBasicPatch());
        rack.Prepare(SampleRate, 512);
        int scopeId = rack.Patch.Modules.First(module => module.Type == "scope").Id;
        rack.HandleEvent(new MidiEvent(0, MidiEventType.NoteOn, 57, 1f));
        render(rack, SampleRate / 2);
        RackScopeProcessor scope = (RackScopeProcessor)rack.FindProcessor(scopeId)!;
        float[] recent = new float[4_800];

        Assert.Equal(recent.Length, scope.CopyRecent(recent));
        Assert.True(recent.Max(Math.Abs) > 0.5f, "scope sees volts of the output");
        Assert.InRange(scope.FrequencyHz, 215.0, 225.0);
    }

    [Fact]
    public void Quantizer_RoundsToTheScale()
    {
        int minor = RackQuantizerProcessor.ScaleMasks[2];
        Assert.Equal(0, RackQuantizerProcessor.Quantize(0.2, minor, 9));
        Assert.Equal(2, RackQuantizerProcessor.Quantize(1.6, minor, 9));
        Assert.Equal(-3, RackQuantizerProcessor.Quantize(-3.4, minor, 9));
        Assert.Equal(13, RackQuantizerProcessor.Quantize(13.0, RackQuantizerProcessor.ScaleMasks[0], 0));
    }

    [Fact]
    public void EveryModule_RendersFiniteSignals_WithAllInputsPatched()
    {
        foreach (RackModuleDescriptor descriptor in RackModuleCatalog.All.Where(descriptor => !descriptor.IsFixed))
        {
            RackPatchBuilder builder = new();
            builder.Add(RackModuleCatalog.MidiType, 0, 0);
            int lfo = builder.Add("lfo", 0, 8, ("rate", 7.0));
            int vco = builder.Add("vco", 0, 16);
            int module = builder.Add(descriptor.Type, 1, 0);
            int output = builder.Add(RackModuleCatalog.OutputType, 0, 26);
            foreach (RackPortDescriptor input in descriptor.Inputs.Where(port => !port.IsHidden))
            {
                builder.Cable(input.Signal == RackSignalType.Audio ? vco : lfo, input.Signal == RackSignalType.Audio ? "saw" : "pulse", module, input.Name);
            }

            RackPortDescriptor? firstOutput = descriptor.Outputs.FirstOrDefault(port => !port.IsHidden);
            if (firstOutput is not null)
            {
                builder.Cable(module, firstOutput.Name, output, "left");
            }

            RackInstrument rack = new(builder.Build());
            rack.Prepare(SampleRate, 512);
            rack.HandleEvent(new MidiEvent(0, MidiEventType.NoteOn, 60, 0.8f));
            float[] left = render(rack, SampleRate / 2);
            Assert.All(left, sample => Assert.True(float.IsFinite(sample) && Math.Abs(sample) <= 1.0f, descriptor.Type));
        }
    }

    [Fact]
    public void Catalog_HasNoOverlappingControls_AndEveryPortFitsThePanel()
    {
        foreach (RackModuleDescriptor descriptor in RackModuleCatalog.All)
        {
            Assert.True(descriptor.Inputs.Select(port => port.Name).Distinct().Count() == descriptor.Inputs.Count, descriptor.Type);
            Assert.True(descriptor.Outputs.Select(port => port.Name).Distinct().Count() == descriptor.Outputs.Count, descriptor.Type);
            double width = (descriptor.WidthHp * RackModuleCatalog.PixelsPerHp) - 2.0;
            List<(double X, double Y, string Name)> controls =
            [
                .. descriptor.Parameters.Where(parameter => parameter.Control != RackControlKind.Hidden).Select(parameter => (parameter.X * width, parameter.Y, parameter.Name)),
                .. descriptor.Inputs.Concat(descriptor.Outputs).Where(port => !port.IsHidden).Select(port => (port.X * width, port.Y, "port " + port.Name)),
            ];
            foreach ((double x, double y, string name) in controls)
            {
                Assert.InRange(x, 6.0, width - 6.0);
                Assert.InRange(y, 20.0, RackModuleCatalog.PanelHeight - 10.0);
            }

            for (int first = 0; first < controls.Count; first++)
            {
                for (int second = first + 1; second < controls.Count; second++)
                {
                    double distance = Math.Sqrt(Math.Pow(controls[first].X - controls[second].X, 2) + Math.Pow(controls[first].Y - controls[second].Y, 2));
                    Assert.True(distance >= 14.0, $"{descriptor.Type}: {controls[first].Name} overlaps {controls[second].Name}");
                }
            }
        }
    }

    [Fact]
    public void FactoryPatches_AreValid_NonOverlapping_AndSound()
    {
        foreach (RackFactoryPatch factory in RackPresets.Factory)
        {
            RackPatch patch = factory.Preset.CreateParameters();
            foreach (RackModuleState module in patch.Modules)
            {
                RackModuleDescriptor descriptor = RackModuleCatalog.Find(module.Type)!;
                Assert.True(RackLayout.IsFree(patch, module.Row, module.Position, descriptor.WidthHp, module.Id), $"{factory.Preset.Identifier}: {module.Type} overlaps");
            }

            Assert.False(string.IsNullOrWhiteSpace(factory.Notes.German));
            Assert.False(string.IsNullOrWhiteSpace(factory.Notes.English));
            RackInstrument rack = new(patch);
            rack.Prepare(SampleRate, 512);
            rack.HandleEvent(new MidiEvent(0, MidiEventType.NoteOn, 48, 0.8f));
            double level = peak(render(rack, SampleRate * 2));
            Assert.True(level > 0.01 && level <= 1.0, $"{factory.Preset.Identifier}: peak {level}");
        }
    }

    [Fact]
    public void Integration_CatalogFactoryMacrosAndTrim()
    {
        Assert.Contains(InstrumentCatalog.Kinds, info => info.Kind == InstrumentKind.Rack);
        TrackDefinition track = new() { InstrumentKind = InstrumentKind.Rack, PresetIdentifier = RackPresets.DefaultIdentifier };
        Assert.IsType<RackInstrument>(InstrumentFactory.CreateForTrack(track));
        Assert.Equal(0.0, InstrumentLevelCalibration.TrimDecibels(new TrackDefinition { InstrumentKind = InstrumentKind.Rack, InstrumentData = RackSerializer.Encode(RackFactoryPatches.CreateBasicPatch()) }));

        track.InstrumentMacros["volume"] = -6.0;
        RackPatch withVolume = (RackPatch)InstrumentFactory.CreateParameters(track);
        Assert.Equal(-6.0, withVolume.VolumeDecibels);
        Assert.Equal(-6.0, InstrumentMacros.CurrentValue(track, "volume"));
    }

    [Fact]
    public void Library_Has45Patches_MostlySequences_AllTrimmed()
    {
        Assert.Equal(45, RackPresets.All.Count);
        Assert.Equal(RackPresets.All.Count, RackPresets.All.Select(preset => preset.Identifier).Distinct().Count());
        Assert.Equal(14, RackPresets.Factory.Count(entry => entry.Category == RackPresetCategories.Sequences));
        Assert.Equal(5, RackPresets.Factory.Count(entry => entry.Category == RackPresetCategories.Techno));
        Assert.Equal(8, RackPresets.Factory.Count(entry => entry.Category == RackPresetCategories.Vocoder));
        foreach (RackFactoryPatch factory in RackPresets.Factory)
        {
            Assert.True(RackLevelTrims.TrimDecibels.ContainsKey(factory.Preset.Identifier), factory.Preset.Identifier + ": no level trim");
            Assert.False(string.IsNullOrWhiteSpace(factory.Preset.Name.German));
            RackPatch patch = factory.Preset.CreateParameters();
            Assert.Equal(RackPatch.RowCount, patch.Rows);
            Assert.All(patch.Modules, module => Assert.True(module.Row < RackPatch.RowCount && module.Position + RackModuleCatalog.Find(module.Type)!.WidthHp <= RackPatch.DefaultRowWidthHp, factory.Preset.Identifier));
            if (factory.Category == RackPresetCategories.Sequences)
            {
                Assert.Contains(patch.Modules, module => module.Type == "sequencer");
            }

            if (factory.Category == RackPresetCategories.Techno)
            {
                Assert.Contains(patch.Modules, module => module.Type == "matrixSequencer");
            }
        }
    }

    [Fact]
    public void Peaks_StayBelowMinusOneDbfs_WithTheLevelTrim()
    {
        List<string> loud = [];
        foreach (InstrumentPreset<RackPatch> preset in RackPresets.All)
        {
            ProjectDocument project = new() { TempoBeatsPerMinute = 120 };
            MidiClipDefinition clip = new() { LengthBeats = 8 };
            foreach (int note in InstrumentLevelCalibration.MeasurementNotes(InstrumentKind.Rack))
            {
                clip.Notes.Add(new NoteDefinition { StartBeat = 0, LengthBeats = 2, NoteNumber = note, Velocity = 1.0 });
            }

            project.Tracks.Add(new TrackDefinition { Name = "Peak", InstrumentKind = InstrumentKind.Rack, PresetIdentifier = preset.Identifier, Clips = [clip] });
            using PlaybackEngine engine = new(project, workerThreadCount: 0);
            engine.AppliesMacrosSynchronously = true;
            engine.StopsAtSongEnd = false;
            engine.Prepare(48_000, 512);
            engine.Play();
            float[] interleaved = new float[1_024];
            double peak = 0.0;
            for (int block = 0; block < 48_000 * 3 / 512; block++)
            {
                engine.RenderInterleaved(interleaved);
                foreach (float sample in interleaved)
                {
                    peak = Math.Max(peak, Math.Abs(sample));
                }
            }

            Console.WriteLine($"AF.Rack peak {preset.Identifier}: {20.0 * Math.Log10(peak):F1} dBFS");
            if (peak >= 0.891)
            {
                loud.Add($"{preset.Identifier} {20.0 * Math.Log10(peak):F1} dBFS");
            }
        }

        Assert.True(loud.Count == 0, "too loud: " + string.Join(", ", loud));
    }

    [Fact]
    public void EditingAFactoryPatch_MovesTheTrackTrimIntoThePatch_WithoutDoubling()
    {
        ProjectDocument project = new() { TempoBeatsPerMinute = 120 };
        TrackDefinition definition = new() { Name = "Rack", InstrumentKind = InstrumentKind.Rack, PresetIdentifier = "rack.fat-bass" };
        project.Tracks.Add(definition);
        using PlaybackEngine engine = new(project, workerThreadCount: 0);
        engine.Prepare(48_000, 512);
        float[] interleaved = new float[1_024];
        engine.RenderInterleaved(interleaved);
        TrackRuntime track = engine.Tracks[0];
        float factoryTrim = track.InstrumentNode.LevelTrim;
        Assert.True(factoryTrim < 0.9f);

        // Wie der Editor: Abgleich in den Patch, eigene Daten in die Spur, dann live übernehmen.
        RackPatch edited = RackPresets.FindByIdentifier("rack.fat-bass")!.CreateParameters();
        edited.OutputTrimDecibels += InstrumentLevelCalibration.TrimDecibels(definition);
        definition.InstrumentData = RackSerializer.Encode(edited);
        engine.RefreshInstrumentMacros(track);
        engine.RenderInterleaved(interleaved);

        Assert.Equal(1f, track.InstrumentNode.LevelTrim);
    }

    [Fact]
    public void BasicPatch_RendersFastEnough()
    {
        RackInstrument rack = new(RackFactoryPatches.CreateBasicPatch());
        rack.Prepare(SampleRate, 512);
        rack.HandleEvent(new MidiEvent(0, MidiEventType.NoteOn, 48, 0.8f));
        render(rack, SampleRate);

        // Die schnellste von zehn Sekunden zählt: Andere Last auf dem Rechner darf den Test nicht scheitern lassen.
        TimeSpan fastest = TimeSpan.MaxValue;
        for (int second = 0; second < 10; second++)
        {
            Stopwatch watch = Stopwatch.StartNew();
            render(rack, SampleRate);
            fastest = watch.Elapsed < fastest ? watch.Elapsed : fastest;
        }

        Console.WriteLine($"AF.Rack basic patch: 1 s audio in {fastest.TotalMilliseconds:F0} ms");
        Assert.True(fastest < TimeSpan.FromSeconds(0.3 * CpuBudgetGroup.Factor), $"too slow: {fastest}");
    }

    // Rendert in Blöcken zu 512 Frames und liefert den linken Kanal.
    private static float[] render(RackInstrument rack, int frames)
    {
        float[] left = new float[frames];
        float[] right = new float[512];
        for (int offset = 0; offset < frames; offset += 512)
        {
            int count = Math.Min(512, frames - offset);
            rack.Render(left.AsSpan(offset, count), right.AsSpan(0, count));
        }

        return left;
    }

    private static double peak(float[] samples) => samples.Length == 0 ? 0.0 : samples.Max(sample => Math.Abs((double)sample));

    // Frequenz über steigende Nulldurchgänge mit linearer Interpolation (erster bis letzter Durchgang).
    private static double measureFrequency(ReadOnlySpan<float> samples)
    {
        double first = -1.0;
        double last = -1.0;
        int crossings = 0;
        for (int index = 1; index < samples.Length; index++)
        {
            if (samples[index - 1] <= 0f && samples[index] > 0f)
            {
                double position = index - 1 + (samples[index - 1] / (double)(samples[index - 1] - samples[index]));
                if (first < 0.0)
                {
                    first = position;
                }
                else
                {
                    crossings++;
                }

                last = position;
            }
        }

        return crossings * (double)SampleRate / (last - first);
    }

    // Modul, das ungültige Werte liefert (für den Schutz vor NaN).
    private sealed class NaNProcessor(RackModuleDescriptor descriptor) : RackModuleProcessor(descriptor)
    {
        public int ResetCount { get; private set; }

        public override void Reset() => ResetCount++;

        public override void Process(in RackInputs inputs, int firstSample, int endSample)
        {
            Array.Fill(Outputs[0], double.NaN, firstSample, endSample - firstSample);
        }
    }
}

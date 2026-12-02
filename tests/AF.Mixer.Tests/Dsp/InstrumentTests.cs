using AF.Mixer.Dsp;
using AF.Mixer.Dsp.Instruments;
using AF.Mixer.Dsp.Instruments.Drums;
using AF.Mixer.Dsp.Instruments.Fm;
using AF.Mixer.Dsp.Instruments.Keys;
using AF.Mixer.Dsp.Instruments.Organ;
using AF.Mixer.Dsp.Instruments.Sampler;
using AF.Mixer.Dsp.Sampling;
using AF.Mixer.Engine.Playback;
using AF.Mixer.Model;

namespace AF.Mixer.Tests.Dsp;

public sealed class InstrumentTests
{
    private const int SampleRate = 48_000;

    [Fact]
    public void Dx7Voice_PackAndUnpack_RoundTrips()
    {
        Dx7VoiceData originalVoice = FmPresets.BrassSection.CreateParameters();

        Dx7VoiceData repackedVoice = Dx7VoiceData.FromPacked(originalVoice.ToPacked());

        Assert.Equal(Convert.ToBase64String(originalVoice.ToParameterBytes()), Convert.ToBase64String(repackedVoice.ToParameterBytes()));
        Assert.Equal("BRASS SECT", repackedVoice.Name);
        Assert.Equal(22, repackedVoice.AlgorithmNumber);
    }

    [Fact]
    public void Dx7Sysex_ReadsBanksAndSingleVoices_WithValidChecksums()
    {
        List<Dx7VoiceData> presetVoices = [.. FmPresets.All.Select(preset => preset.CreateParameters())];
        byte[] bankMessage = Dx7Sysex.CreateBankMessage(presetVoices);
        byte[] singleMessage = Dx7Sysex.CreateSingleVoiceMessage(presetVoices[2]);

        Dx7Sysex.ReadResult bankResult = Dx7Sysex.Read(bankMessage);
        Dx7Sysex.ReadResult combinedResult = Dx7Sysex.Read([.. singleMessage, .. bankMessage]);

        Assert.Equal(32, bankResult.Voices.Count);
        Assert.False(bankResult.HasChecksumErrors);
        Assert.Equal(presetVoices[1].Name, bankResult.Voices[1].Name);
        Assert.Equal(33, combinedResult.Voices.Count);
        Assert.Equal(presetVoices[2].Name, combinedResult.Voices[0].Name);
        Assert.Equal(4104, bankMessage.Length);
    }

    [Fact]
    public void Dx7Sysex_DetectsChecksumErrors()
    {
        byte[] bankMessage = Dx7Sysex.CreateBankMessage([FmPresets.Marimba.CreateParameters()]);
        bankMessage[^2] ^= 0x01;

        Assert.True(Dx7Sysex.Read(bankMessage).HasChecksumErrors);
    }

    [Fact]
    public void Dx7Algorithms_HaveTheDocumentedCarriers()
    {
        Assert.Equal(2, Dx7Algorithms.Get(1).CarrierCount);
        Assert.Equal(1, Dx7Algorithms.Get(16).CarrierCount);
        Assert.Equal(3, Dx7Algorithms.Get(5).CarrierCount);
        Assert.Equal(6, Dx7Algorithms.Get(32).CarrierCount);
        Assert.True(Dx7Algorithms.Get(1).Modulates(2, 1));
        Assert.Equal(4, Dx7Algorithms.Get(4).FeedbackSourceOperator);
        Assert.Equal(6, Dx7Algorithms.Get(4).FeedbackTargetOperator);
        for (int algorithmNumber = 1; algorithmNumber <= 32; algorithmNumber++)
        {
            Assert.True(Dx7Algorithms.Get(algorithmNumber).IsCarrier(1), $"Operator 1 is a carrier in algorithm {algorithmNumber}");
        }
    }

    [Fact]
    public void FmSynth_OrganPreset_PlaysTheRightPitch()
    {
        FmSynthesizer synthesizer = new(FmPresets.DrawbarFm.CreateParameters());
        float[] renderedSamples = RenderNote(synthesizer, noteNumber: 69, velocity: 0.8f, holdSeconds: 1.0, totalSeconds: 1.0);

        // Algorithmus 32 mit Teiltönen ×0,5 … ×8: Grundton (220 Hz, ×0,5) muss klar vorhanden sein.
        Assert.True(GoertzelMagnitude(renderedSamples, 0.2, 0.8, 220.0) > GoertzelMagnitude(renderedSamples, 0.2, 0.8, 233.1) * 10.0);
        Assert.True(GoertzelMagnitude(renderedSamples, 0.2, 0.8, 440.0) > GoertzelMagnitude(renderedSamples, 0.2, 0.8, 466.2) * 10.0);
    }

    [Fact]
    public void FmSynth_VelocityChangesBrightness()
    {
        Dx7VoiceData electricPianoVoice = FmPresets.TineElectricPiano.CreateParameters();
        float[] softNote = RenderNote(new FmSynthesizer(electricPianoVoice), 60, 0.25f, 0.5, 0.5);
        float[] hardNote = RenderNote(new FmSynthesizer(electricPianoVoice), 60, 1.0f, 0.5, 0.5);

        Assert.True(Peak(hardNote) > Peak(softNote) * 1.5);
    }

    [Fact]
    public void EveryFactoryPreset_SoundsAndFallsSilentAfterRelease()
    {
        foreach (InstrumentKindInfo kindInfo in InstrumentCatalog.Kinds.Where(kindInfo => kindInfo.Kind != InstrumentKind.Sampler))
        {
            foreach (InstrumentPresetInfo preset in InstrumentCatalog.PresetsFor(kindInfo.Kind))
            {
                TrackDefinition trackDefinition = new() { InstrumentKind = kindInfo.Kind, PresetIdentifier = preset.Identifier };
                IInstrument instrument = InstrumentFactory.CreateForTrack(trackDefinition);
                int noteNumber = kindInfo.Kind.IsDrumKit() ? 38 : 60;
                float[] renderedSamples = RenderNote(instrument, noteNumber, 0.9f, holdSeconds: 0.4, totalSeconds: 9.0);

                // Lautstärke über den ganzen Ton (manche DX7-Effekte setzen langsam ein).
                float notePeak = Peak(renderedSamples.AsSpan(0, renderedSamples.Length - (SampleRate / 4)));
                float tailPeak = Peak(renderedSamples.AsSpan(renderedSamples.Length - (SampleRate / 4)));
                FmPatch? fmPatch = kindInfo.Kind == InstrumentKind.FmSynth ? FmPresets.FindPatch(preset.Identifier)!.CreateParameters() : null;

                // Geräusch-Effekte der DX7-Bänke mit sehr langen Hüllkurven: langsamer Einsatz bzw. langer Nachhall.
                // Juno-60 „Space Sound 2“: Attack 10 (gut drei Sekunden), in 0,4 s gehaltener Taste noch fast stumm.
                bool risesSlowlyByDesign = preset.Identifier is "dx7rom.take-off" or "dx7rom.evolution" or "poly.juno60-space-sound-2";
                // Juno-60-Klänge mit Release 9 oder 10: klingen wie das Original zehn Sekunden und länger nach.
                bool hasLongTailByDesign = preset.Identifier is "dx7rom.explosion" or "dx7rom.lasersweep"
                    or "poly.juno60-space-harp" or "poly.juno60-mysterious-invention" or "poly.juno60-space-sound-2";
                // Mitgelieferte DX7-Voices: weiche Streicher erreichen in 0,4 s gehaltener Taste weniger Pegel.
                float minimumPeak = preset.Identifier.StartsWith("dx7rom.", StringComparison.Ordinal) ? 0.005f : 0.01f;
                Assert.True(notePeak > minimumPeak || risesSlowlyByDesign, $"{preset.Identifier} is too quiet ({notePeak})");
                Assert.True(notePeak < 1.0f, $"{preset.Identifier} clips ({notePeak})");

                // DX7-Voices mit Release-Pegel über null an einem Träger klingen absichtlich weiter (z. B. TRAIN).
                bool sustainsByDesign = fmPatch is not null && fmPatch.Operators.Any(op => op.IsEnabled && op.IsCarrier && op.Levels[3] > 0);
                Assert.True(sustainsByDesign || hasLongTailByDesign || tailPeak < notePeak * 0.01f || tailPeak < 1e-3f, $"{preset.Identifier} does not fade out ({tailPeak})");
                Assert.False(renderedSamples.Any(float.IsNaN), $"{preset.Identifier} produced NaN");
            }
        }
    }

    [Fact]
    public void DrumMachine_ClosedHiHatChokesOpenHiHat()
    {
        DrumMachine drumMachine = new(DrumKitPresets.ClassicAnalog.CreateParameters());
        drumMachine.Prepare(SampleRate, 256);
        float[] leftChannel = new float[SampleRate / 2];
        float[] rightChannel = new float[SampleRate / 2];

        drumMachine.HandleEvent(new MidiEvent(0, MidiEventType.NoteOn, 46, 1f));
        drumMachine.Render(leftChannel.AsSpan(0, 4_800), rightChannel.AsSpan(0, 4_800));
        float openHatLevel = Peak(leftChannel.AsSpan(3_800, 1_000));
        drumMachine.HandleEvent(new MidiEvent(0, MidiEventType.NoteOn, 42, 0.1f));
        drumMachine.Render(leftChannel.AsSpan(4_800), rightChannel.AsSpan(4_800));
        float levelAfterChoke = Peak(leftChannel.AsSpan(4_800 + 4_000, 2_000));

        Assert.True(openHatLevel > 0.01f);
        Assert.True(levelAfterChoke < openHatLevel * 0.05f, $"open {openHatLevel}, after choke {levelAfterChoke}");
    }

    [Fact]
    public void Organ_EightFootDrawbar_PlaysTheKeyPitch()
    {
        TonewheelOrganParameters parameters = new()
        {
            Drawbars = [0, 0, 8, 0, 0, 0, 0, 0, 0],
            VibratoMode = OrganVibratoMode.Off,
            IsRotarySpeakerEnabled = false,
            KeyClick = 0.0,
            Drive = 0.0,
        };
        float[] renderedSamples = RenderNote(new TonewheelOrgan(parameters), 69, 0.8f, 1.0, 1.0);

        Assert.True(GoertzelMagnitude(renderedSamples, 0.2, 0.9, 440.0) > GoertzelMagnitude(renderedSamples, 0.2, 0.9, 880.0) * 10.0);
        Assert.True(GoertzelMagnitude(renderedSamples, 0.2, 0.9, 440.0) > GoertzelMagnitude(renderedSamples, 0.2, 0.9, 220.0) * 10.0);
    }

    [Fact]
    public void Sampler_PlaysSampleAtTransposedPitch()
    {
        SampleData sineSample = CreateSineSample(frequencyHz: 440.0, seconds: 1.0);
        SampleZone zone = new() { Sample = sineSample, RootKey = 69, ReleaseSeconds = 0.05 };
        zone.ClampPositions();
        Sampler sampler = new([zone]);

        float[] renderedSamples = RenderNote(sampler, 81, 1.0f, 0.4, 0.45);

        Assert.True(GoertzelMagnitude(renderedSamples, 0.05, 0.4, 880.0) > GoertzelMagnitude(renderedSamples, 0.05, 0.4, 440.0) * 20.0);
    }

    [Fact]
    public void Sampler_LoopsWhileKeyIsHeld()
    {
        SampleData shortSample = CreateSineSample(440.0, 0.1);
        SampleZone zone = new() { Sample = shortSample, RootKey = 69, LoopMode = SampleLoopMode.Sustain, LoopStartIndex = 0, LoopEndIndex = shortSample.Samples.Length, ReleaseSeconds = 0.05 };
        zone.ClampPositions();

        float[] renderedSamples = RenderNote(new Sampler([zone]), 69, 1.0f, 1.0, 1.5);

        Assert.True(Peak(renderedSamples.AsSpan((int)(0.8 * SampleRate), 1_000)) > 0.1f);
        Assert.True(Peak(renderedSamples.AsSpan((int)(1.4 * SampleRate), 1_000)) < 0.01f);
    }

    [Fact]
    public void SoundFont2_ReadsPresetsZonesAndTuning()
    {
        byte[] soundFontBytes = MinimalSoundFontBuilder.Build(rootKey: 64, lowKey: 40, highKey: 80);
        using MemoryStream soundFontStream = new(soundFontBytes);

        SoundFont2Bank bank = SoundFont2Bank.Read(soundFontStream, "Test");
        IReadOnlyList<SampleZone> zones = bank.CreateZones(bank.Presets[0].Index);

        Assert.Equal("Test Bank", bank.BankName);
        Assert.Equal("Sine Lead", bank.Presets[0].Name);
        Assert.Equal(1, zones.Count);
        Assert.Equal(64, zones[0].RootKey, 3);
        Assert.Equal(40, zones[0].LowKey);
        Assert.Equal(80, zones[0].HighKey);
        Assert.Equal(SampleLoopMode.Continuous, zones[0].LoopMode);
        Assert.Equal(-6.0, zones[0].VolumeDecibels, 3);
    }

    [Fact]
    public void Sfz_ParsesHierarchyNotesAndPathsWithSpaces()
    {
        string sfzText = """
            // Testinstrument
            <control> default_path=Samples/
            <global> ampeg_release=0.5 volume=-3
            <group> lovel=1 hivel=64
            <region> sample=Soft Piano C4.wav lokey=c4 hikey=e4 pitch_keycenter=c4
            <group> lovel=65 hivel=127 volume=-1
            <region> sample=Hard\Piano C#4.wav key=c#4
            <region> sample=Release.wav trigger=release
            """;
        List<string> requestedPaths = [];
        SfzInstrument instrument = SfzReader.Parse(sfzText, "/library", "Test", requestedPath =>
        {
            requestedPaths.Add(requestedPath);
            return CreateSineSample(261.63, 0.2);
        });

        // Seit dem AF Sampler werden Loslass-Regionen mitgelesen (trigger=release).
        Assert.Equal(3, instrument.Zones.Count);
        Assert.Equal(SampleTrigger.Release, instrument.Zones[2].Trigger);
        Assert.Equal(60, instrument.Zones[0].LowKey);
        Assert.Equal(64, instrument.Zones[0].HighKey);
        Assert.Equal(64, instrument.Zones[0].HighVelocity);
        Assert.Equal(-3.0, instrument.Zones[0].VolumeDecibels, 3);
        Assert.Equal(0.5, instrument.Zones[0].ReleaseSeconds, 3);
        Assert.Equal(61, instrument.Zones[1].LowKey);
        Assert.Equal(61, instrument.Zones[1].RootKey, 3);
        Assert.Equal(-1.0, instrument.Zones[1].VolumeDecibels, 3);
        Assert.Contains("Soft Piano C4.wav", requestedPaths[0], StringComparison.Ordinal);
        Assert.Contains("Piano C#4.wav", requestedPaths[1], StringComparison.Ordinal);
    }

    [Fact]
    public void Sfz_ParsesNoteNames()
    {
        Assert.Equal(60, SfzReader.ParseNote("c4"));
        Assert.Equal(61, SfzReader.ParseNote("C#4"));
        Assert.Equal(58, SfzReader.ParseNote("bb3"));
        Assert.Equal(21, SfzReader.ParseNote("a0"));
        Assert.Equal(72, SfzReader.ParseNote("72"));
    }

    [Fact]
    public void WaveReader_ReadsSixteenBitStereoAndLoops()
    {
        byte[] waveBytes = MinimalSoundFontBuilder.BuildWave16BitStereo(frameCount: 100, rootKey: 57, loopStart: 10, loopEndInclusive: 89);
        using MemoryStream waveStream = new(waveBytes);

        SampleData sampleData = WaveFileReader.Read(waveStream, "Test");

        Assert.Equal(100, sampleData.Samples.Length);
        Assert.NotNull(sampleData.RightSamples);
        Assert.Equal(57, sampleData.RootKeyFromFile);
        Assert.Equal((10L, 90L), sampleData.LoopFromFile);
        Assert.Equal(0.5, sampleData.Samples[1], 3);
        Assert.Equal(-0.5, sampleData.RightSamples![1], 3);
    }

    private static float[] RenderNote(IInstrument instrument, int noteNumber, float velocity, double holdSeconds, double totalSeconds, bool prepare = true)
    {
        if (prepare)
        {
            instrument.Prepare(SampleRate, 256);
        }

        int totalFrames = (int)(totalSeconds * SampleRate);
        int releaseFrame = (int)(holdSeconds * SampleRate);
        float[] leftChannel = new float[totalFrames];
        float[] rightChannel = new float[totalFrames];
        instrument.HandleEvent(new MidiEvent(0, MidiEventType.NoteOn, noteNumber, velocity));
        bool isReleased = false;
        for (int framePosition = 0; framePosition < totalFrames; framePosition += 256)
        {
            if (!isReleased && framePosition >= releaseFrame)
            {
                instrument.HandleEvent(new MidiEvent(0, MidiEventType.NoteOff, noteNumber, 0f));
                isReleased = true;
            }

            int frameCount = Math.Min(256, totalFrames - framePosition);
            instrument.Render(leftChannel.AsSpan(framePosition, frameCount), rightChannel.AsSpan(framePosition, frameCount));
        }

        for (int frameIndex = 0; frameIndex < totalFrames; frameIndex++)
        {
            leftChannel[frameIndex] = (leftChannel[frameIndex] + rightChannel[frameIndex]) * 0.5f;
        }

        return leftChannel;
    }

    private static float Peak(ReadOnlySpan<float> samples)
    {
        float peakLevel = 0f;
        foreach (float sampleValue in samples)
        {
            peakLevel = MathF.Max(peakLevel, MathF.Abs(sampleValue));
        }

        return peakLevel;
    }

    private static double GoertzelMagnitude(float[] samples, double startSeconds, double endSeconds, double frequencyHz)
    {
        int startIndex = (int)(startSeconds * SampleRate);
        int endIndex = Math.Min(samples.Length, (int)(endSeconds * SampleRate));
        double coefficient = 2.0 * Math.Cos(2.0 * Math.PI * frequencyHz / SampleRate);
        double previousState = 0.0;
        double olderState = 0.0;
        for (int sampleIndex = startIndex; sampleIndex < endIndex; sampleIndex++)
        {
            double windowValue = 0.5 - (0.5 * Math.Cos(2.0 * Math.PI * (sampleIndex - startIndex) / (endIndex - startIndex)));
            double state = (samples[sampleIndex] * windowValue) + (coefficient * previousState) - olderState;
            olderState = previousState;
            previousState = state;
        }

        return Math.Sqrt((previousState * previousState) + (olderState * olderState) - (coefficient * previousState * olderState));
    }

    private static SampleData CreateSineSample(double frequencyHz, double seconds)
    {
        float[] sineSamples = new float[(int)(seconds * SampleRate)];
        for (int sampleIndex = 0; sampleIndex < sineSamples.Length; sampleIndex++)
        {
            sineSamples[sampleIndex] = (float)(0.5 * Math.Sin(2.0 * Math.PI * frequencyHz * sampleIndex / SampleRate));
        }

        return new SampleData("Sine", sineSamples, SampleRate);
    }
}

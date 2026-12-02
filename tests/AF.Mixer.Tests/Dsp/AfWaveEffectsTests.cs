using AF.Mixer.Dsp;
using AF.Mixer.Dsp.Instruments.Keys;
using AF.Mixer.Dsp.Instruments.MonoSynth;
using AF.Mixer.Dsp.Instruments.Organ;
using AF.Mixer.Dsp.Instruments.Wave;
using AF.Mixer.Engine.Graph;
using AF.Mixer.Engine.Nodes;
using AF.Mixer.Engine.Playback;
using AF.Mixer.Model;

namespace AF.Mixer.Tests.Dsp;

/// <summary>Effekte, Morph und Physik-Modus des Pads (Etappe W4).</summary>
public sealed class AfWaveEffectsTests
{
    private const double SampleRate = 48_000.0;

    [Fact]
    public void EveryEffect_ChangesTheSound_AndStaysFinite()
    {
        float[] dry = RenderNote(AfWaveModulationTests.SawSound(), 0.4, 0.8);
        foreach (Action<WaveEffectSettings> enable in (Action<WaveEffectSettings>[])
        [
            effects => { effects.Drive.IsEnabled = true; effects.Drive.Amount = 0.7; },
            effects => { effects.Chorus.IsEnabled = true; effects.Chorus.Mix = 0.6; },
            effects => { effects.Delay.IsEnabled = true; effects.Delay.Mix = 0.4; },
            effects => { effects.Reverb.IsEnabled = true; effects.Reverb.Mix = 0.4; },
        ])
        {
            WaveParameters sound = AfWaveModulationTests.SawSound();
            enable(sound.Effects);
            float[] wet = RenderNote(sound, 0.4, 0.8);
            Assert.False(wet.Any(float.IsNaN));
            Assert.True(wet.Max(Math.Abs) < 1f);
            double difference = Math.Sqrt(wet.Zip(dry, (first, second) => (double)(first - second) * (first - second)).Average());
            Assert.True(difference > 0.002, $"effect has no audible effect: {difference}");
        }
    }

    [Fact]
    public void Reverb_AndDelay_LeaveATail_TheDryVoiceDoesNot()
    {
        WaveParameters dry = AfWaveModulationTests.SawSound();
        dry.Envelopes[0].ReleaseMilliseconds = 20.0;
        WaveParameters wet = dry.Clone();
        wet.Effects.Reverb.IsEnabled = true;
        wet.Effects.Reverb.Mix = 0.4;
        wet.Effects.Delay.IsEnabled = true;
        double dryTail = Rms(RenderNote(dry, 0.3, 0.8)[^9_600..]);
        double wetTail = Rms(RenderNote(wet, 0.3, 0.8)[^9_600..]);
        Assert.True(dryTail < 1e-5, $"dry tail {dryTail}");
        Assert.True(wetTail > 1e-4, $"wet tail {wetTail}");
    }

    [Fact]
    public void TempoSyncedDelay_EchoesOnTheBeat()
    {
        WaveParameters sound = AfWaveModulationTests.SawSound();
        sound.Envelopes[0].ReleaseMilliseconds = 5.0;
        sound.Effects.Delay.IsEnabled = true;
        sound.Effects.Delay.IsTempoSynced = true;
        sound.Effects.Delay.Division = WaveSyncDivision.Quarter;
        sound.Effects.Delay.IsPingPong = false;
        sound.Effects.Delay.Mix = 0.5;
        sound.Effects.Delay.Feedback = 0.0;

        // 120 BPM: Viertel = 500 ms. Ein kurzer Ton von 50 ms, das Echo kommt 500 ms nach dem Anschlag.
        float[] output = RenderNote(sound, 0.05, 1.0);
        double beforeEcho = Rms(output[(int)(0.2 * SampleRate)..(int)(0.45 * SampleRate)]);
        double echo = Rms(output[(int)(0.5 * SampleRate)..(int)(0.56 * SampleRate)]);
        Assert.True(echo > beforeEcho * 10.0, $"{beforeEcho} → {echo}");
    }

    [Fact]
    public void SpaceMacro_AddsReverb_EvenWhenTheReverbIsOff()
    {
        WaveParameters sound = AfWaveModulationTests.SawSound();
        WavetableSynthesizer synthesizer = Play(sound, 4);
        Assert.Equal(0.0, synthesizer.EffectiveReverbMix);
        sound.SpaceOffset = 0.8;
        synthesizer = Play(sound, 4);
        Assert.Equal(0.28, synthesizer.EffectiveReverbMix, 6);
    }

    [Fact]
    public void EffectModulation_ComesFromTheNewestVoice()
    {
        WaveParameters sound = AfWaveModulationTests.SawSound();
        sound.Effects.Reverb.IsEnabled = true;
        sound.Modulate(WaveModSource.Velocity, WaveModDestination.FxReverb, 0.5);
        WavetableSynthesizer synthesizer = new(sound);
        synthesizer.Prepare(SampleRate, 256);
        synthesizer.HandleEvent(new MidiEvent(0, MidiEventType.NoteOn, 60, 0.2f));
        Render(synthesizer, 2);
        Assert.Equal(0.1, synthesizer.EffectModulation(WaveModDestination.FxReverb), 5);
        synthesizer.HandleEvent(new MidiEvent(0, MidiEventType.NoteOn, 64, 1.0f));
        Render(synthesizer, 2);
        Assert.Equal(0.5, synthesizer.EffectModulation(WaveModDestination.FxReverb), 5);
    }

    [Fact]
    public void PadDistanceAndAngle_FollowThePad()
    {
        WaveParameters sound = AfWaveModulationTests.SawSound();
        sound.PadX = 1.0;
        sound.PadY = 0.5;
        sound.Modulate(WaveModSource.PadDistance, WaveModDestination.PositionA, 1.0);
        sound.Modulate(WaveModSource.PadAngle, WaveModDestination.LevelA, 1.0);
        WavetableSynthesizer synthesizer = Play(sound, 2);
        WaveVoice voice = synthesizer.VoiceList.First(candidate => candidate.IsActive);
        Assert.Equal(Math.Sqrt(0.5), voice.ModulationOf(WaveModDestination.PositionA), 6);
        Assert.Equal(0.0, voice.ModulationOf(WaveModDestination.LevelA), 6);

        sound.PadX = 0.5;
        sound.PadY = 1.0;
        voice = Play(sound, 2).VoiceList.First(candidate => candidate.IsActive);
        Assert.Equal(0.25, voice.ModulationOf(WaveModDestination.LevelA), 6);
    }

    [Fact]
    public void Morph_BlendsTheCorners()
    {
        WaveParameters main = MorphSound();
        main.PadX = 0.0;
        main.PadY = 0.0;
        WaveParameters bottomLeft = WaveMorph.Resolve(main);
        Assert.Equal(0.1, bottomLeft.Oscillators[0].Position, 6);
        Assert.Equal(200.0, bottomLeft.Filters[0].CutoffHz, 3);
        Assert.Equal("analog.basic", bottomLeft.Oscillators[0].Table);
        Assert.Equal(PadMode.Assign, bottomLeft.PadMode);

        main.PadX = 1.0;
        main.PadY = 1.0;
        WaveParameters topRight = WaveMorph.Resolve(main);
        Assert.Equal(0.9, topRight.Oscillators[0].Position, 6);
        Assert.Equal(8_000.0, topRight.Filters[0].CutoffHz, 1);
        Assert.Equal("additive.bells", topRight.Oscillators[0].Table);

        main.PadX = 0.5;
        main.PadY = 0.5;
        main.MacroValues[2] = 0.7;
        main.OutputGainDecibels = -9.0;
        WaveParameters middle = WaveMorph.Resolve(main);
        Assert.Equal(0.5, middle.Oscillators[0].Position, 6);
        double geometricMean = Math.Pow(200.0 * 1_000.0 * 2_000.0 * 8_000.0, 0.25);
        Assert.Equal(geometricMean, middle.Filters[0].CutoffHz, 1);
        Assert.Equal(0.7, middle.MacroValues[2], 9);
        Assert.Equal(-9.0, middle.OutputGainDecibels, 9);
        Assert.Equal(0.5, middle.PadX, 9);
    }

    [Fact]
    public void Morph_FollowsThePadMacrosInTheEngine()
    {
        WaveParameters main = MorphSound();
        TrackDefinition track = new()
        {
            InstrumentKind = InstrumentKind.Wavetable,
            PresetIdentifier = WavePresets.DefaultIdentifier,
            InstrumentData = WaveSerializer.Encode(main),
        };
        track.InstrumentMacros["padX"] = 100.0;
        track.InstrumentMacros["padY"] = 0.0;
        WaveParameters sounding = (WaveParameters)InstrumentFactory.CreateParameters(track);
        Assert.Equal(0.6, sounding.Oscillators[0].Position, 6);
        Assert.Equal(1_000.0, sounding.Filters[0].CutoffHz, 1);
        Assert.NotNull(sounding.ResolvedTables);
    }

    [Fact]
    public void Serializer_KeepsEffectsPadAndCorners()
    {
        WaveParameters sound = MorphSound();
        sound.Effects.Delay.IsEnabled = true;
        sound.Effects.Delay.Division = WaveSyncDivision.EighthTriplet;
        sound.Effects.Drive.Type = WaveDriveType.Tube;
        sound.PadPhysics.IsEnabled = true;
        sound.PadPhysics.Walls = PadWallMode.Wrap;
        sound.PadPhysics.BumpHeight = 0.8;
        WaveParameters copy = WaveSerializer.TryDecode(WaveSerializer.Encode(sound))!;
        Assert.True(copy.Effects.Delay.IsEnabled);
        Assert.Equal(WaveSyncDivision.EighthTriplet, copy.Effects.Delay.Division);
        Assert.Equal(WaveDriveType.Tube, copy.Effects.Drive.Type);
        Assert.True(copy.PadPhysics.IsEnabled);
        Assert.Equal(PadWallMode.Wrap, copy.PadPhysics.Walls);
        Assert.Equal(0.8, copy.PadPhysics.BumpHeight, 9);
        Assert.Equal(PadMode.Morph, copy.PadMode);
        Assert.Equal("additive.bells", copy.MorphCorners[3]!.Oscillators[0].Table);

        WaveParameters clone = sound.Clone();
        clone.PadPhysics.Friction = 0.9;
        clone.Effects.Reverb.Mix = 0.9;
        clone.MorphCorners[0]!.Filters[0].CutoffHz = 50.0;
        Assert.NotEqual(0.9, sound.PadPhysics.Friction);
        Assert.NotEqual(0.9, sound.Effects.Reverb.Mix);
        Assert.Equal(200.0, sound.MorphCorners[0]!.Filters[0].CutoffHz);
    }

    [Fact]
    public void PhysicsSettings_TravelWithMonoOrganAndKeys()
    {
        MonoSynthParameters mono = new();
        mono.PadPhysics.IsEnabled = true;
        mono.PadPhysics.Friction = 0.6;
        Assert.Equal(0.6, MonoSynthSerializer.TryDecode(MonoSynthSerializer.Encode(mono))!.PadPhysics.Friction, 9);
        Assert.False(ReferenceEquals(mono.PadPhysics, mono.Clone().PadPhysics));

        TonewheelOrganParameters organ = new();
        organ.PadPhysics.IsLaunchedOnNote = true;
        Assert.True(OrganSerializer.TryDecode(OrganSerializer.Encode(organ))!.PadPhysics.IsLaunchedOnNote);
        Assert.False(ReferenceEquals(organ.PadPhysics, organ.Clone().PadPhysics));

        KeysParameters keys = new();
        keys.PadPhysics.BumpShape = PadBumpShape.Plateau;
        Assert.Equal(PadBumpShape.Plateau, KeysSerializer.TryDecode(KeysSerializer.Encode(keys))!.PadPhysics.BumpShape);

        // Alte Klänge ohne Physik-Angaben: Standardwerte.
        PadPhysicsSettings broken = new() { Friction = double.NaN, BumpRadius = 9.0, Walls = (PadWallMode)7 };
        broken.Normalize();
        Assert.Equal(0.25, broken.Friction);
        Assert.Equal(1.5, broken.BumpRadius);
        Assert.Equal(PadWallMode.Bounce, broken.Walls);
    }

    [Fact]
    public void PhysicsBall_SettlesInAValley_AndIsPushedOffAHill()
    {
        PadPhysicsSettings valley = new() { IsEnabled = true, BumpHeight = -1.0, Friction = 0.4 };
        PadPhysicsBall ball = new();
        ball.Place(0.1, 0.85);
        Simulate(ball, valley, 8.0);
        Assert.InRange(ball.X, 0.47, 0.53);
        Assert.InRange(ball.Y, 0.47, 0.53);
        Assert.False(ball.IsMoving);

        PadPhysicsSettings hill = new() { IsEnabled = true, BumpHeight = 1.0, BumpRadius = 1.5, Friction = 0.6 };
        ball.Place(0.55, 0.5);
        Simulate(ball, hill, 6.0);
        Assert.True(ball.Distance > 0.6, $"distance {ball.Distance}");
    }

    [Fact]
    public void PhysicsBall_BouncesOrWrapsAtTheWalls()
    {
        PadPhysicsSettings bounce = new() { IsEnabled = true, BumpHeight = 0.0, Friction = 0.0, Bounciness = 0.5 };
        PadPhysicsBall ball = new();
        ball.Place(0.9, 0.5);
        ball.Hold(0.9, 0.5, 0.01);
        ball.Hold(0.92, 0.5, 0.01);
        ball.Release();
        double speedBefore = ball.VelocityX;
        Assert.True(speedBefore > 0.0);
        Simulate(ball, bounce, 0.5);
        Assert.True(ball.VelocityX < 0.0, "bounced back");
        Assert.InRange(-ball.VelocityX / speedBefore, 0.45, 0.55);
        Assert.InRange(ball.X, 0.0, 1.0);

        PadPhysicsSettings wrap = new() { IsEnabled = true, BumpHeight = 0.0, Friction = 0.0, Walls = PadWallMode.Wrap };
        ball.Place(0.9, 0.5);
        ball.Launch(new PadPhysicsSettings { LaunchAngleDegrees = 0.0, LaunchSpeed = 0.0 });
        Simulate(ball, wrap, 0.5);
        Assert.InRange(ball.X, 0.0, 0.2);
        Assert.True(ball.VelocityX > 0.0, "keeps its direction");
    }

    [Fact]
    public void PhysicsBall_LaunchesInItsDirection_AndRepeatsPerSeed()
    {
        PadPhysicsSettings settings = new() { IsEnabled = true, BumpHeight = 0.0, LaunchAngleDegrees = 90.0, LaunchSpeed = 0.5, LaunchSpread = 0.5 };
        PadPhysicsBall first = new(7);
        PadPhysicsBall second = new(7);
        first.Launch(settings);
        second.Launch(settings);
        Assert.Equal(first.VelocityX, second.VelocityX);
        Assert.True(first.VelocityY > 0.0, "upwards");
        Simulate(first, settings, 1.0);
        Simulate(second, settings, 1.0);
        Assert.Equal(first.X, second.X);
        Assert.Equal(first.Y, second.Y);

        PadPhysicsSettings sticky = new() { IsEnabled = true, BumpHeight = 0.0, Friction = 1.0 };
        first.Launch(sticky);
        Simulate(first, sticky, 2.0);
        Assert.False(first.IsMoving);
    }

    [Fact]
    public void InstrumentNode_CountsNoteOns()
    {
        using InstrumentNode node = new("Test", new WavetableSynthesizer());
        node.Prepare(SampleRate, 256);
        int before = node.NoteOnCount;
        node.TryQueueEvent(new MidiEvent(0, MidiEventType.NoteOn, 60, 0.8f));
        node.TryQueueEvent(new MidiEvent(10, MidiEventType.NoteOn, 64, 0.0f));
        node.TryQueueEvent(new MidiEvent(20, MidiEventType.NoteOn, 67, 0.8f));
        node.Process(new ProcessContext(SampleRate, 256, 0, 120, true));
        Assert.Equal(before + 2, node.NoteOnCount);
    }

    private static WaveParameters MorphSound()
    {
        WaveParameters main = AfWaveModulationTests.SawSound();
        main.PadMode = PadMode.Morph;
        (double Position, double Cutoff, string Table)[] corners =
        [
            (0.1, 200.0, "analog.basic"),
            (0.6, 1_000.0, "analog.basic"),
            (0.4, 2_000.0, "additive.harmonics"),
            (0.9, 8_000.0, "additive.bells"),
        ];
        for (int index = 0; index < 4; index++)
        {
            WaveParameters corner = AfWaveModulationTests.SawSound();
            corner.Oscillators[0].Position = corners[index].Position;
            corner.Oscillators[0].Table = corners[index].Table;
            corner.Filters[0].IsEnabled = true;
            corner.Filters[0].CutoffHz = corners[index].Cutoff;
            main.MorphCorners[index] = corner;
        }

        return main.Normalize();
    }

    private static void Simulate(PadPhysicsBall ball, PadPhysicsSettings settings, double seconds)
    {
        for (double time = 0.0; time < seconds; time += 1.0 / 60.0)
        {
            ball.Step(settings, 1.0 / 60.0);
        }
    }

    private static WavetableSynthesizer Play(WaveParameters sound, int blocks)
    {
        WavetableSynthesizer synthesizer = new(sound.Clone());
        synthesizer.Prepare(SampleRate, 256);
        synthesizer.HandleEvent(new MidiEvent(0, MidiEventType.NoteOn, 60, 0.8f));
        Render(synthesizer, blocks);
        return synthesizer;
    }

    // Ein Ton der Länge noteSeconds, insgesamt totalSeconds gerendert (linker Kanal).
    private static float[] RenderNote(WaveParameters sound, double noteSeconds, double totalSeconds)
    {
        WavetableSynthesizer synthesizer = new(sound.Clone());
        synthesizer.Prepare(SampleRate, 256);
        synthesizer.SetTempo(120.0);
        synthesizer.HandleEvent(new MidiEvent(0, MidiEventType.NoteOn, 57, 0.8f));
        int total = (int)(totalSeconds * SampleRate);
        int release = (int)(noteSeconds * SampleRate);
        float[] output = new float[total];
        float[] left = new float[256];
        float[] right = new float[256];
        bool isReleased = false;
        for (int start = 0; start < total; start += 256)
        {
            if (!isReleased && start >= release)
            {
                synthesizer.HandleEvent(new MidiEvent(0, MidiEventType.NoteOff, 57, 0f));
                isReleased = true;
            }

            synthesizer.Render(left, right);
            left.AsSpan(0, Math.Min(256, total - start)).CopyTo(output.AsSpan(start));
        }

        return output;
    }

    private static void Render(WavetableSynthesizer synthesizer, int blocks)
    {
        float[] left = new float[256];
        float[] right = new float[256];
        for (int block = 0; block < blocks; block++)
        {
            synthesizer.Render(left, right);
        }
    }

    private static double Rms(float[] samples) => Math.Sqrt(samples.Average(value => (double)value * value));
}

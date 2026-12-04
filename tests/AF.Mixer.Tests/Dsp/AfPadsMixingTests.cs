using System.Diagnostics;
using AF.Mixer.Dsp;
using AF.Mixer.Dsp.Effects;
using AF.Mixer.Dsp.Instruments.Pads;
using AF.Mixer.Engine.Audio;
using AF.Mixer.Engine.Playback;
using AF.Mixer.Model;

namespace AF.Mixer.Tests.Dsp;

/// <summary>Mischen in AF Pads (Etappe D4): Pad-Effekte, Busse, Sends, Summe, Spielweisen, Parameter-Locks.</summary>
[Collection(CpuBudgetGroup.Name)]
public sealed class AfPadsMixingTests
{
    private const int SampleRate = 48_000;

    private static PadsParameters ConstantPad(float value = 0.5f, int length = 96_000)
        => AfPadsCoreTests.SinglePad(AfPadsCoreTests.Virtual("mix-constant-" + value.ToString(CultureInfo.InvariantCulture) + "-" + length.ToString(CultureInfo.InvariantCulture), AfPadsCoreTests.Constant(value, length)));

    private static float Level(PadsParameters kit, int frames = 2_400, int at = 1_200)
    {
        PadsInstrument pads = AfPadsCoreTests.Create(kit);
        AfPadsCoreTests.Hit(pads, 36);
        return AfPadsCoreTests.Render(pads, frames).Left[at];
    }

    [Fact]
    public void PadsWithoutMixing_SoundExactlyAsBefore_AndBusRoutingFollowsLevelPanAndMute()
    {
        float direct = Level(ConstantPad());
        Assert.Equal(0.5 * PadsInstrument.OutputHeadroom, direct, 4);

        // Über Bus 1 mit −6 dB: halber Pegel.
        PadsParameters routed = ConstantPad();
        routed.Pads[0].OutputBus = 1;
        routed.Buses[0].LevelDecibels = -6.0206;
        Assert.Equal(direct * 0.5, Level(routed), 3);

        routed.Buses[0].IsMuted = true;
        Assert.Equal(0f, Level(routed));

        // Send auf Bus 2 (halb) zusätzlich zum direkten Weg.
        PadsParameters sent = ConstantPad();
        sent.Pads[0].Sends[1] = 0.5;
        Assert.Equal(direct * 1.5, Level(sent), 3);
    }

    [Fact]
    public void PadEffects_ShapeOnlyTheirPad()
    {
        float[] tone = AfPadsCoreTests.Sine(5_000.0, 0.5, 48_000);
        PadsParameters kit = AfPadsCoreTests.SinglePad(AfPadsCoreTests.Virtual("mix-tone-5k", tone));
        kit.Pads[1].Layers = [AfPadsCoreTests.Virtual("mix-tone-5k-b", tone)];
        kit.Pads[1].VelocityToLevel = 0.0;
        PadEffectSettings lowPass = PadsMixing.Effect(FilterEffect.Kind);
        lowPass.Parameters["type"] = 0;
        lowPass.Parameters["cutoff"] = 300;
        kit.Pads[1].Effects.Add(lowPass);

        PadsInstrument pads = AfPadsCoreTests.Create(kit);
        AfPadsCoreTests.Hit(pads, 36);
        double open = Rms(AfPadsCoreTests.Render(pads, 9_600).Left[2_400..]);
        pads.Reset();
        AfPadsCoreTests.Hit(pads, 37);
        double filtered = Rms(AfPadsCoreTests.Render(pads, 9_600).Left[2_400..]);
        Assert.True(filtered < open * 0.1, $"{filtered:F4} vs {open:F4}");

        // Nicht erlaubte Effekte (Hall auf einem Pad) werden beim Normalisieren entfernt.
        kit.Pads[1].Effects.Add(PadsMixing.Effect(ReverbEffect.Kind));
        Assert.Single(kit.Normalize().Pads[1].Effects);
    }

    [Fact]
    public void BusReverb_KeepsItsTailWhenThePadLevelChanges()
    {
        PadsParameters kit = ConstantPad(0.5f, 2_400);
        kit.Pads[0].Sends[0] = 1.0;
        PadEffectSettings reverb = PadsMixing.Effect(ReverbEffect.Kind);
        kit.Buses[0].Effects.Add(reverb);
        PadsInstrument pads = AfPadsCoreTests.Create(kit);
        AfPadsCoreTests.Hit(pads, 36);
        AfPadsCoreTests.Render(pads, 4_800);

        // Pegel des Pads ändern (neue Parameter): derselbe Hall läuft weiter.
        PadsParameters changed = kit.Clone();
        changed.Pads[0].LevelDecibels = -3.0;
        pads.LoadParameters(PadsInstrument.PrepareForPlaying(changed));
        float[] tail = AfPadsCoreTests.Render(pads, 9_600).Left;
        Assert.True(Rms(tail[..4_800]) > 1e-4, "reverb tail continues");
    }

    [Fact]
    public void SeparateBus_LeavesTheSumAndIsReadableAsItsOwnOutput()
    {
        PadsParameters kit = ConstantPad();
        kit.Pads[0].OutputBus = 3;
        kit.Buses[2].IsSeparateOutput = true;
        PadsInstrument pads = AfPadsCoreTests.Create(kit);
        AfPadsCoreTests.Hit(pads, 36);
        float[] main = AfPadsCoreTests.Render(pads, 256).Left;
        Assert.All(main, sample => Assert.Equal(0f, sample));
        Assert.True(pads.TryGetBusOutput(2, out ReadOnlySpan<float> busLeft, out _));
        Assert.Equal(256, busLeft.Length);
        Assert.Equal(0.5 * PadsInstrument.OutputHeadroom, busLeft[200], 4);
        Assert.False(pads.TryGetBusOutput(0, out _, out _));
    }

    [Fact]
    public void MasterLimiter_KeepsThePeakDown()
    {
        PadsParameters kit = ConstantPad(0.9f);
        kit.OutputGainDecibels = 9.0;
        float loud = Level(kit);
        PadEffectSettings limiter = PadsMixing.Effect(LimiterEffect.Kind);
        limiter.Parameters["ceiling"] = -6.0;
        kit.MasterEffects.Add(limiter);
        float limited = Math.Abs(Level(kit, 9_600, 9_000));
        Assert.True(limited < loud * 0.8, $"{limited:F3} vs {loud:F3}");
    }

    [Fact]
    public void MuteAndSolo_DecideWhichPadsSound()
    {
        PadsParameters kit = ConstantPad();
        kit.Pads[1].Layers = [AfPadsCoreTests.Virtual("mix-solo-b", AfPadsCoreTests.Constant(0.25f, 96_000))];
        kit.Pads[1].VelocityToLevel = 0.0;
        kit.Pads[1].IsSoloed = true;
        PadsInstrument pads = AfPadsCoreTests.Create(kit);
        AfPadsCoreTests.Hit(pads, 36);
        AfPadsCoreTests.Hit(pads, 37);
        Assert.Equal(0.25 * PadsInstrument.OutputHeadroom, AfPadsCoreTests.Render(pads, 512).Left[300], 4);

        kit.Pads[1].IsSoloed = false;
        kit.Pads[0].IsMuted = true;
        pads.LoadParameters(PadsInstrument.PrepareForPlaying(kit));
        pads.Reset();
        AfPadsCoreTests.Hit(pads, 36);
        Assert.Equal(0f, AfPadsCoreTests.Render(pads, 512).Left[300]);
    }

    private static int[] Onsets(float[] signal)
    {
        // Ein Klick je Schlag: Stellen, an denen das Signal von null auf einen Wert springt.
        List<int> onsets = [];
        for (int index = 0; index < signal.Length; index++)
        {
            float previous = index > 0 ? Math.Abs(signal[index - 1]) : 0f;
            if (Math.Abs(signal[index]) > 1e-4f && Math.Abs(signal[index]) > (previous * 1.5f) + 1e-4f && (onsets.Count == 0 || index - onsets[^1] > 48))
            {
                onsets.Add(index);
            }
        }

        return [.. onsets];
    }

    private static PadsParameters ClickPad(PadArticulation articulation)
    {
        float[] click = new float[240];
        click[0] = 0.8f;
        PadsParameters kit = AfPadsCoreTests.SinglePad(AfPadsCoreTests.Virtual("mix-click", click));
        kit.Pads[0].VelocityToLevel = 1.0;
        kit.Pads[0].Articulation = articulation;
        kit.Pads[0].FlamMilliseconds = 20.0;
        kit.Pads[0].GraceLevel = 0.5;
        return kit;
    }

    [Fact]
    public void Flam_Drag_AndRoll_PlayGraceNotesAndRepeats()
    {
        PadsInstrument flam = AfPadsCoreTests.Create(ClickPad(PadArticulation.Flam));
        AfPadsCoreTests.Hit(flam, 36, 1.0f);
        float[] flamOut = AfPadsCoreTests.Render(flam, 4_800).Left;
        Assert.Equal([0, 960], Onsets(flamOut));
        Assert.True(flamOut[0] < flamOut[960] * 0.5f, "grace note is softer");

        PadsInstrument drag = AfPadsCoreTests.Create(ClickPad(PadArticulation.Drag));
        AfPadsCoreTests.Hit(drag, 36, 1.0f);
        Assert.Equal([0, 480, 960], Onsets(AfPadsCoreTests.Render(drag, 4_800).Left));

        // Wirbel bei 120 BPM in 1/32: alle 62,5 ms (3 000 Samples), bis die Taste losgelassen wird.
        PadsInstrument roll = AfPadsCoreTests.Create(ClickPad(PadArticulation.Roll));
        roll.SetTempo(120.0);
        AfPadsCoreTests.Hit(roll, 36, 1.0f);
        float[] held = AfPadsCoreTests.Render(roll, 12_100).Left;
        Assert.Equal([0, 3_000, 6_000, 9_000, 12_000], Onsets(held));
        roll.HandleEvent(new MidiEvent(0, MidiEventType.NoteOff, 36, 0f));
        Assert.Empty(Onsets(AfPadsCoreTests.Render(roll, 12_000).Left));
    }

    [Fact]
    public void ParameterLocks_ChangePitchFilterStartAndLengthOfOneHit()
    {
        float[] ramp = [.. Enumerable.Range(0, 48_000).Select(index => index / 48_000f)];
        PadsParameters kit = AfPadsCoreTests.SinglePad(AfPadsCoreTests.Virtual("mix-ramp", ramp));
        PadsInstrument pads = AfPadsCoreTests.Create(kit);

        // Start bei der Hälfte: der erste volle Wert liegt bei 0,5 der Rampe.
        pads.HandleEvent(new MidiEvent(0, MidiEventType.ParameterLock, 36, 0.5f, ParameterLockKind.Start));
        AfPadsCoreTests.Hit(pads, 36);
        float[] started = AfPadsCoreTests.Render(pads, 2_400).Left;
        Assert.Equal(0.5 * PadsInstrument.OutputHeadroom, started[100], 2);

        // Der nächste Schlag ohne Lock beginnt wieder am Anfang.
        pads.Reset();
        AfPadsCoreTests.Hit(pads, 36);
        Assert.True(AfPadsCoreTests.Render(pads, 2_400).Left[100] < 0.01f);

        // Länge ein Viertel: endet nach 12 000 Samples.
        pads.Reset();
        pads.HandleEvent(new MidiEvent(0, MidiEventType.ParameterLock, 36, 0.25f, ParameterLockKind.Length));
        AfPadsCoreTests.Hit(pads, 36);
        float[] shortened = AfPadsCoreTests.Render(pads, 24_000).Left;
        Assert.InRange(Array.FindLastIndex(shortened, value => value != 0f), 11_900, 12_000);

        // Tonhöhe +12: doppelt so schnell (halbe Länge).
        pads.Reset();
        pads.HandleEvent(new MidiEvent(0, MidiEventType.ParameterLock, 36, 12f, ParameterLockKind.Pitch));
        AfPadsCoreTests.Hit(pads, 36);
        float[] octave = AfPadsCoreTests.Render(pads, 48_000).Left;
        Assert.InRange(Array.FindLastIndex(octave, value => value != 0f), 23_900, 24_100);

        // Filter −4 Oktaven: ein heller Ton wird dunkel.
        PadsParameters bright = AfPadsCoreTests.SinglePad(AfPadsCoreTests.Virtual("mix-bright", AfPadsCoreTests.Sine(8_000.0, 0.5, 48_000)));
        PadsInstrument brightPads = AfPadsCoreTests.Create(bright);
        AfPadsCoreTests.Hit(brightPads, 36);
        double open = Rms(AfPadsCoreTests.Render(brightPads, 9_600).Left[2_400..]);
        brightPads.Reset();
        brightPads.HandleEvent(new MidiEvent(0, MidiEventType.ParameterLock, 36, -4f, ParameterLockKind.Filter));
        AfPadsCoreTests.Hit(brightPads, 36);
        double dark = Rms(AfPadsCoreTests.Render(brightPads, 9_600).Left[2_400..]);
        Assert.True(dark < open * 0.5, $"{dark:F4} vs {open:F4}");
    }

    [Fact]
    public void Engine_PlaysLocksFromTheDrumEditor_AndRoutesABusToItsOwnTrack()
    {
        ProjectDocument project = new() { TempoBeatsPerMinute = 120 };
        PadsParameters kit = PadsKits.Default.CreateParameters();
        kit.Pads[2].OutputBus = 2;
        kit.Buses[1].IsSeparateOutput = true;
        TrackDefinition padsTrack = new() { Name = "Pads", InstrumentKind = InstrumentKind.Pads, InstrumentData = PadsSerializer.Encode(kit) };
        padsTrack.Clips.Add(new MidiClipDefinition
        {
            LengthBeats = 4,
            Notes =
            [
                new NoteDefinition { StartBeat = 0, LengthBeats = 0.25, NoteNumber = 36, Velocity = 1.0, Locks = new NoteParameterLocks { Pitch = 12 } },
                new NoteDefinition { StartBeat = 1, LengthBeats = 0.25, NoteNumber = 38, Velocity = 1.0 },
            ],
        });
        TrackDefinition busTrack = new() { Name = "Pads – Bus 2", InstrumentKind = InstrumentKind.Audio, InstrumentBusSource = InstrumentBusTap.Format(padsTrack.Identifier, 1) };
        project.Tracks.Add(busTrack);
        project.Tracks.Add(padsTrack);

        using PlaybackEngine engine = new(project, workerThreadCount: 0);
        engine.Prepare(SampleRate, 256);
        engine.Play();
        float[] block = new float[512];
        double padsEnergyBeforeSnare = 0.0;
        double busEnergyBeforeSnare = 0.0;
        double busEnergyAfterSnare = 0.0;
        for (int index = 0; index < SampleRate / 256; index++)
        {
            engine.RenderInterleaved(block);
            double padsEnergy = Energy(engine.Tracks[1].ChannelStrip.OutputBuffer.GetChannel(0, 256));
            double busEnergy = Energy(engine.Tracks[0].ChannelStrip.OutputBuffer.GetChannel(0, 256));
            if ((index + 1) * 256 <= SampleRate / 2)
            {
                padsEnergyBeforeSnare += padsEnergy;
                busEnergyBeforeSnare += busEnergy;
            }
            else
            {
                busEnergyAfterSnare += busEnergy;
            }
        }

        // Kick (mit Lock) im Pads-Kanal, Snare (Bus 2) im eigenen Kanal.
        Assert.True(padsEnergyBeforeSnare > 1e-3, "kick in the pads channel");
        Assert.Equal(0.0, busEnergyBeforeSnare, 6);
        Assert.True(busEnergyAfterSnare > 1e-4, "snare in the bus channel");

        // Der Lock wird als Ereignis vor dem Anschlag erzeugt.
        NoteEventSequence sequence = new(padsTrack.Clips);
        Assert.Equal(5, sequence.EventCount);
    }

    [Fact]
    public void Serializer_KeepsBusesEffectsAndArticulation()
    {
        PadsParameters kit = PadsKits.Default.CreateParameters();
        kit.Pads[3].Effects.Add(PadsMixing.Effect(CompressorEffect.Kind, 1));
        kit.Pads[3].Sends[2] = 0.4;
        kit.Pads[3].Articulation = PadArticulation.Flam;
        kit.Buses[2].Effects.Add(PadsMixing.Effect(DelayEffect.Kind));
        kit.Buses[2].IsSeparateOutput = true;
        kit.MasterEffects.Add(PadsMixing.Effect(LimiterEffect.Kind));
        PadsParameters decoded = PadsSerializer.TryDecode(PadsSerializer.Encode(kit))!;
        Assert.Equal(CompressorEffect.Kind, decoded.Pads[3].Effects[0].Kind);
        Assert.Equal(kit.Pads[3].Effects[0].Parameters, decoded.Pads[3].Effects[0].Parameters);
        Assert.Equal(0.4, decoded.Pads[3].Sends[2]);
        Assert.Equal(PadArticulation.Flam, decoded.Pads[3].Articulation);
        Assert.True(decoded.Buses[2].IsSeparateOutput);
        Assert.Equal(DelayEffect.Kind, decoded.Buses[2].Effects[0].Kind);
        Assert.Equal(LimiterEffect.Kind, decoded.MasterEffects[0].Kind);

        PadsParameters copy = kit.Clone();
        copy.Pads[3].Sends[2] = 0.9;
        copy.Buses[2].Effects.Clear();
        Assert.Equal(0.4, kit.Pads[3].Sends[2]);
        Assert.Single(kit.Buses[2].Effects);
    }

    [Fact]
    public void SixtyFourVoices_WithPadEffectsAndABusReverb_StayBelowTenPercentOfACore()
    {
        float[] noise = [.. Enumerable.Range(0, 96_000).Select(index => (float)Math.Sin(index * 0.37) * 0.3f)];
        PadsParameters kit = new();
        for (int index = 0; index < 16; index++)
        {
            PadSettings pad = kit.Pads[index];
            pad.Layers = [AfPadsCoreTests.Virtual("mix-cpu-" + index.ToString(CultureInfo.InvariantCulture), noise, [.. noise.Select(sample => -sample)])];
            pad.FilterType = PadFilterType.LowPass;
            pad.CutoffHz = 3_000.0 + (index * 200.0);
            pad.Resonance = 0.4;
            pad.LayerMode = PadLayerMode.All;
            pad.Effects = [PadsMixing.Effect(EqualizerEffect.Kind, 2), PadsMixing.Effect(CompressorEffect.Kind, 1)];
            pad.Sends[0] = 0.2;
        }

        kit.Buses[0].Effects.Add(PadsMixing.Effect(ReverbEffect.Kind));
        PadsInstrument pads = AfPadsCoreTests.Create(kit);
        float[] left = new float[256];
        float[] right = new float[256];
        double best = double.MaxValue;
        for (int attempt = 0; attempt < 8; attempt++)
        {
            pads.Reset();
            for (int round = 0; round < 4; round++)
            {
                for (int note = 36; note < 52; note++)
                {
                    AfPadsCoreTests.Hit(pads, note);
                }
            }

            Stopwatch stopwatch = Stopwatch.StartNew();
            for (int offset = 0; offset < SampleRate; offset += 256)
            {
                pads.Render(left, right);
            }

            stopwatch.Stop();
            Assert.Equal(64, pads.ActiveVoiceCount);
            best = Math.Min(best, stopwatch.Elapsed.TotalSeconds);
        }

        Console.WriteLine($"AF Pads CPU: 64 voices on 16 pads, filter + EQ + compressor per pad, bus reverb: {best * 100.0:F1} % of one core");
        Assert.True(best < 0.10 * CpuBudgetGroup.Factor, $"load {best * 100.0:F1} %");
    }

    [Fact]
    public void BusChannel_IsCreatedAfterThePadsTrackAndRemovedAgain()
    {
        ProjectDocument project = new();
        TrackDefinition padsTrack = new() { Name = "Pads", InstrumentKind = InstrumentKind.Pads, PresetIdentifier = PadsKits.DefaultIdentifier, ColorToken = "track-red" };
        project.Tracks.Add(padsTrack);
        project.Tracks.Add(new TrackDefinition { Name = "Bass" });
        Assert.True(AF.Mixer.ViewModels.Instruments.PadsBusChannels.Set(project, padsTrack, 1, true, "Pads – Bus 2"));
        Assert.Equal(["Pads", "Pads – Bus 2", "Bass"], project.Tracks.Select(track => track.Name));
        TrackDefinition channel = project.Tracks[1];
        Assert.Equal(InstrumentKind.Audio, channel.InstrumentKind);
        Assert.Equal("track-red", channel.ColorToken);
        Assert.Equal(-1, channel.AudioInputChannel);
        Assert.True(PadsSerializer.TryDecode(padsTrack.InstrumentData)!.Buses[1].IsSeparateOutput);
        Assert.False(AF.Mixer.ViewModels.Instruments.PadsBusChannels.Set(project, padsTrack, 1, true, "again"));

        Assert.True(AF.Mixer.ViewModels.Instruments.PadsBusChannels.Set(project, padsTrack, 1, false, string.Empty));
        Assert.Equal(["Pads", "Bass"], project.Tracks.Select(track => track.Name));
        Assert.False(PadsSerializer.TryDecode(padsTrack.InstrumentData)!.Buses[1].IsSeparateOutput);
    }

    private static double Rms(float[] signal) => Math.Sqrt(signal.Average(sample => (double)sample * sample));

    private static double Energy(ReadOnlySpan<float> signal)
    {
        double sum = 0.0;
        foreach (float sample in signal)
        {
            sum += sample * (double)sample;
        }

        return sum;
    }
}

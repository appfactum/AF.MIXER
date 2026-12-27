using AF.Mixer.Dsp.Instruments.Poly;
using AF.Mixer.Dsp.Vocoder;
using AF.Mixer.Engine.Audio;
using AF.Mixer.Engine.Playback;
using AF.Mixer.Model;

namespace AF.Mixer.Tests.Engine;

/// <summary>Stimme aus Spur, Mikrofon und Datei in Instrumenten und Effekten.</summary>
public sealed class VoiceRoutingTests
{
    private const int SampleRate = 48_000;
    private const int BlockSize = 256;

    [Fact]
    public void TrackVoice_ShapesTheSynthEvenWhenMuted()
    {
        ProjectDocument project = Project(out TrackDefinition singer, out TrackDefinition synth);
        synth.VoiceSource = new VoiceSourceDefinition { Kind = VoiceSourceKind.Track, TrackIdentifier = singer.Identifier };
        singer.IsMuted = true;
        using PlaybackEngine engine = Engine(project);
        float[] first = Render(engine, 1.0);

        // Die Stimme klingt nur in der ersten halben Sekunde: danach muss der Vocoder schweigen.
        Assert.True(Rms(first.AsSpan(SampleRate / 5, SampleRate / 2)) > 0.003, "voice");
        Assert.True(Rms(first.AsSpan(SampleRate * 7 / 5)) < Rms(first.AsSpan(SampleRate / 5, SampleRate / 2)) * 0.05, "silence");
        Assert.Empty(engine.RoutingProblems);
    }

    [Fact]
    public void TrackVoice_OrderOfTracksDoesNotMatter()
    {
        ProjectDocument project = Project(out TrackDefinition singer, out TrackDefinition synth);
        synth.VoiceSource = new VoiceSourceDefinition { Kind = VoiceSourceKind.Track, TrackIdentifier = singer.Identifier };
        singer.IsMuted = true;
        using PlaybackEngine engine = Engine(project);
        float[] expected = Render(engine, 0.5);
        project.Tracks.Reverse();
        using PlaybackEngine reversed = Engine(project);
        Assert.Equal(expected, Render(reversed, 0.5));
    }

    [Fact]
    public void Loop_IsReportedAndDoesNotCrash()
    {
        ProjectDocument project = Project(out TrackDefinition singer, out TrackDefinition synth);
        synth.VoiceSource = new VoiceSourceDefinition { Kind = VoiceSourceKind.Track, TrackIdentifier = singer.Identifier };
        singer.VoiceSource = new VoiceSourceDefinition { Kind = VoiceSourceKind.Track, TrackIdentifier = synth.Identifier };
        using PlaybackEngine engine = Engine(project);
        Render(engine, 0.1);
        Assert.Single(engine.RoutingProblems);
    }

    [Fact]
    public void Microphone_ReachesInstrumentAndEffect()
    {
        ProjectDocument project = Project(out TrackDefinition singer, out TrackDefinition synth);
        project.Tracks.Remove(singer);
        synth.VoiceSource = new VoiceSourceDefinition { Kind = VoiceSourceKind.Microphone };
        using PlaybackEngine engine = Engine(project);
        engine.LiveInput.Configure(1);
        Assert.True(Rms(RenderWithMicrophone(engine, 0.5, isSpeaking: true).AsSpan(SampleRate / 2)) > 0.003);

        using PlaybackEngine silent = Engine(project);
        silent.LiveInput.Configure(1);
        Assert.True(Rms(RenderWithMicrophone(silent, 0.5, isSpeaking: false).AsSpan(SampleRate / 2)) < 1e-4);

        synth.InstrumentData = string.Empty;
        synth.VoiceSource = null;
        synth.Effects.Add(new EffectDefinition { Kind = "vocoder", VoiceSource = new VoiceSourceDefinition { Kind = VoiceSourceKind.Microphone } });
        using PlaybackEngine effect = Engine(project);
        effect.LiveInput.Configure(1);
        Assert.True(Rms(RenderWithMicrophone(effect, 0.5, isSpeaking: true).AsSpan(SampleRate / 2)) > 0.003);
    }

    [Fact]
    public void EffectVoiceFromTrack_IsLinked()
    {
        ProjectDocument project = Project(out TrackDefinition singer, out TrackDefinition synth);
        synth.InstrumentData = string.Empty;
        singer.IsMuted = true;
        synth.Effects.Add(new EffectDefinition { Kind = "vocoder", VoiceSource = new VoiceSourceDefinition { Kind = VoiceSourceKind.Track, TrackIdentifier = singer.Identifier } });
        using PlaybackEngine engine = Engine(project);
        float[] output = Render(engine, 1.0);
        Assert.True(Rms(output.AsSpan(SampleRate / 5, SampleRate / 2)) > 0.003);
        Assert.True(Rms(output.AsSpan(SampleRate * 7 / 5)) < Rms(output.AsSpan(SampleRate / 5, SampleRate / 2)) * 0.05);
    }

    [Fact]
    public void LatencyOfTheVoiceTrack_IsCompensated()
    {
        ProjectDocument project = Project(out TrackDefinition singer, out TrackDefinition synth);
        synth.VoiceSource = new VoiceSourceDefinition { Kind = VoiceSourceKind.Track, TrackIdentifier = singer.Identifier };
        singer.Effects.Add(new EffectDefinition { Kind = "limiter" });
        using PlaybackEngine engine = Engine(project);
        int singerLatency = engine.Tracks[0].ChannelStrip.LatencySamples;
        Assert.True(singerLatency > 0);
        Assert.Equal(singerLatency, engine.Tracks[1].ChannelStrip.LatencySamples);
    }

    [Fact]
    public void MissingFile_IsReportedAndSilent()
    {
        ProjectDocument project = Project(out _, out TrackDefinition synth);
        synth.VoiceSource = new VoiceSourceDefinition { Kind = VoiceSourceKind.Sample, FilePath = "/gibt/es/nicht.wav" };
        using PlaybackEngine engine = Engine(project);
        Assert.Single(engine.VoiceLoadProblems);
        Render(engine, 0.1);
    }

    [Fact]
    public void VoiceSource_SurvivesTheProjectFile()
    {
        ProjectDocument project = Project(out TrackDefinition singer, out TrackDefinition synth);
        synth.VoiceSource = new VoiceSourceDefinition { Kind = VoiceSourceKind.Track, TrackIdentifier = singer.Identifier, IsPreFader = false };
        singer.Effects.Add(new EffectDefinition { Kind = "vocoder", VoiceSource = new VoiceSourceDefinition { BuiltInIdentifier = "stars" } });
        ProjectDocument loaded = ProjectSerializer.FromJson(ProjectSerializer.ToJson(project));
        Assert.True(loaded.Tracks[1].VoiceSource!.IsSameAs(synth.VoiceSource));
        Assert.Equal("stars", loaded.Tracks[0].Effects[0].VoiceSource!.BuiltInIdentifier);
        Assert.Null(loaded.Tracks[0].VoiceSource);
    }

    // Spur 1: „Stimme“ (Ton in der ersten halben Sekunde), Spur 2: AF Poly mit Vocoder, hält zwei Sekunden einen Akkord.
    private static ProjectDocument Project(out TrackDefinition singer, out TrackDefinition synth)
    {
        PolyParameters sound = new() { Vocoder = new VocoderSettings { IsEnabled = true, Leveling = 0.0, VoiceGainDecibels = 12.0 } };
        sound.AmplitudeEnvelope.SustainLevel = 1.0;
        singer = new TrackDefinition { Name = "Singer", InstrumentKind = InstrumentKind.MonoSynth, PresetIdentifier = "mono.saw-lead" };
        singer.Clips.Add(new MidiClipDefinition { LengthBeats = 4, Notes = [new NoteDefinition { NoteNumber = 57, LengthBeats = 1.0 }] });
        synth = new TrackDefinition { Name = "Synth", InstrumentKind = InstrumentKind.Poly, PresetIdentifier = "poly.obx-warm-strings", InstrumentData = PolySerializer.Encode(sound) };
        synth.Clips.Add(new MidiClipDefinition { LengthBeats = 4, Notes = [new NoteDefinition { NoteNumber = 45, LengthBeats = 4.0 }, new NoteDefinition { NoteNumber = 57, LengthBeats = 4.0 }] });
        ProjectDocument project = new() { TempoBeatsPerMinute = 120.0 };
        project.Tracks.Add(singer);
        project.Tracks.Add(synth);
        return project;
    }

    private static PlaybackEngine Engine(ProjectDocument project)
    {
        PlaybackEngine engine = PlaybackEngine.CreateOffline(project, workerThreadCount: 0);
        engine.Prepare(SampleRate, BlockSize);
        engine.StopsAtSongEnd = false;
        engine.Metronome.IsEnabled = false;
        engine.Play();
        return engine;
    }

    // Verschachtelte Stereo-Samples.
    private static float[] Render(PlaybackEngine engine, double seconds)
    {
        float[] output = new float[(int)(seconds * SampleRate) / BlockSize * BlockSize * 2];
        for (int position = 0; position < output.Length; position += BlockSize * 2)
        {
            engine.RenderInterleaved(output.AsSpan(position, BlockSize * 2));
        }

        return output;
    }

    private static float[] RenderWithMicrophone(PlaybackEngine engine, double seconds, bool isSpeaking)
    {
        float[] block = new float[BlockSize];
        float[] output = new float[(int)(seconds * SampleRate) / BlockSize * BlockSize * 2];
        long written = 0;
        void Speak(int blocks)
        {
            for (int count = 0; count < blocks; count++)
            {
                for (int frame = 0; frame < BlockSize; frame++, written++)
                {
                    double phase = written * 180.0 / SampleRate;
                    block[frame] = isSpeaking ? (float)(0.3 * ((2.0 * (phase - Math.Floor(phase))) - 1.0)) : 0f;
                }

                engine.LiveInput.Write(block, 1);
            }
        }

        Speak((LiveInputBuffer.BufferingFrames / BlockSize) + 2);
        for (int position = 0; position < output.Length; position += BlockSize * 2)
        {
            Speak(1);
            engine.RenderInterleaved(output.AsSpan(position, BlockSize * 2));
        }

        return output;
    }

    private static double Rms(ReadOnlySpan<float> samples)
    {
        double sum = 0.0;
        foreach (float sample in samples)
        {
            sum += sample * (double)sample;
        }

        return Math.Sqrt(sum / Math.Max(1, samples.Length));
    }
}

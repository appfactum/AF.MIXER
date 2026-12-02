using AF.Mixer.Engine.Playback;
using AF.Mixer.Model;
using AF.Mixer.ViewModels.Instruments;

namespace AF.Mixer.Tests.Engine;

public class InstrumentDemoTests
{
    private const int SampleRate = 48_000;
    private const int BlockSize = 256;

    [Fact]
    public void EveryFamily_HasThreeDifferentDemos_OfAboutFifteenSeconds()
    {
        HashSet<string> titles = [];
        foreach (DemoFamily family in Enum.GetValues<DemoFamily>())
        {
            IReadOnlyList<InstrumentDemo> demos = InstrumentDemos.For(family);
            Assert.Equal(3, demos.Count);
            foreach (InstrumentDemo demo in demos)
            {
                Assert.True(titles.Add(demo.TitleKey), demo.TitleKey);
                Assert.InRange(demo.Seconds, 13.0, 16.5);
                Assert.True(demo.Clip.Notes.Count >= 16, demo.TitleKey);
                Assert.All(demo.Clip.Notes, note =>
                {
                    Assert.InRange(note.NoteNumber, 21, 108);
                    Assert.True(note.StartBeat >= 0 && note.StartBeat + note.LengthBeats <= demo.Clip.LengthBeats + 1e-9, demo.TitleKey);
                    Assert.True(note.LengthBeats > 0);
                });
            }

            // Verschieden: kein Beispiel teilt Tempo und Notenzahl mit einem anderen derselben Art.
            Assert.Equal(3, demos.Select(demo => (demo.BeatsPerMinute, demo.Clip.Notes.Count)).Distinct().Count());
        }

        Assert.Equal(DemoFamily.Drums, InstrumentEditorViewModel.FamilyOf(InstrumentKind.Pads));
        Assert.Equal(DemoFamily.Poly, InstrumentEditorViewModel.FamilyOf(InstrumentKind.Wavetable));
        Assert.Equal(DemoFamily.General, InstrumentEditorViewModel.FamilyOf(InstrumentKind.Sampler));
    }

    [Fact]
    public void Demo_PlaysWithoutTheTransport_Loops_ReportsProgress_AndStops()
    {
        ProjectDocument project = DemoProjectFactory.CreateStageOneDemo();
        using PlaybackEngine engine = new(project, workerThreadCount: 0);
        engine.Prepare(SampleRate, BlockSize);
        TrackRuntime track = engine.Tracks.First(candidate => !candidate.IsAudioTrack);
        float[] block = new float[BlockSize * 2];

        // Ohne Beispiel und ohne Wiedergabe: Stille.
        Assert.Equal(0f, RenderPeak(engine, block, 0.5));
        Assert.Null(track.Demo.ActiveClip);

        // Kurzes Beispiel: zwei Schläge bei 120 BPM = eine Sekunde je Durchgang.
        MidiClipDefinition clip = new() { LengthBeats = 2, Notes = [new NoteDefinition { StartBeat = 0, LengthBeats = 0.5, NoteNumber = 60, Velocity = 0.9 }] };
        engine.StartDemo(track, clip, 120);
        Assert.Same(clip, track.Demo.ActiveClip);
        Assert.False(engine.IsPlaying);
        Assert.True(RenderPeak(engine, block, 0.3) > 0.001f, "the demo sounds while the transport stands still");
        Assert.InRange(engine.DemoProgress(track), 0.25, 0.35);

        // Nach einem ganzen Durchgang beginnt es von vorn und klingt wieder.
        _ = RenderPeak(engine, block, 0.8);
        Assert.InRange(engine.DemoProgress(track), 0.05, 0.15);
        Assert.True(RenderPeak(engine, block, 0.2) > 0.001f, "second pass sounds again");

        // Anhalten: Töne werden losgelassen, danach wird es still.
        engine.StopDemo(track);
        Assert.Null(track.Demo.ActiveClip);
        _ = RenderPeak(engine, block, 3.0);
        Assert.True(RenderPeak(engine, block, 1.2) < 0.001f, "silent after stopping");
        Assert.Equal(0.0, engine.DemoProgress(track));
    }

    private static float RenderPeak(PlaybackEngine engine, float[] block, double seconds)
    {
        float peak = 0f;
        for (int index = 0; index < (int)(seconds * SampleRate / BlockSize); index++)
        {
            engine.RenderInterleaved(block);
            peak = Math.Max(peak, block.Max(Math.Abs));
        }

        return peak;
    }
}

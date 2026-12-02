using AF.Mixer.Engine.Playback;
using AF.Mixer.Model;

namespace AF.Mixer.Tests.Drums;

public sealed class DrumTimingTests
{
    [Fact]
    public void Swing_MovesOnlyTheOffSixteenths()
    {
        MidiClipDefinition clip = new() { LengthBeats = 4, SwingPercent = 66.6667 };
        Assert.Equal(0.0, NoteTiming.PlayedStartBeat(clip, new NoteDefinition { StartBeat = 0.0 }), 6);
        Assert.Equal(0.5, NoteTiming.PlayedStartBeat(clip, new NoteDefinition { StartBeat = 0.5 }), 6);
        Assert.Equal(1.0 / 3.0, NoteTiming.PlayedStartBeat(clip, new NoteDefinition { StartBeat = 0.25 }), 3);
        clip.SwingPercent = 50;
        Assert.Equal(0.25, NoteTiming.PlayedStartBeat(clip, new NoteDefinition { StartBeat = 0.25 }), 6);
    }

    [Fact]
    public void RollsMuteSoloAndProbability_ShapeTheEventSequence()
    {
        MidiClipDefinition clip = new()
        {
            LengthBeats = 4,
            Notes =
            [
                new NoteDefinition { StartBeat = 0, LengthBeats = 0.25, NoteNumber = 36, Repeats = 3 },
                new NoteDefinition { StartBeat = 1, LengthBeats = 0.25, NoteNumber = 38, IsMuted = true },
                new NoteDefinition { StartBeat = 2, LengthBeats = 0.25, NoteNumber = 42, Probability = 0 },
            ],
        };
        Assert.Equal(6, new NoteEventSequence([clip]).EventCount);

        clip.Notes[1].IsMuted = false;
        clip.SoloNoteNumbers = [38];
        Assert.Equal(2, new NoteEventSequence([clip]).EventCount);

        // Wahrscheinlichkeit: fest gewürfelt (gleiches Ergebnis bei jedem Aufbau) und ungefähr der eingestellte Anteil.
        MidiClipDefinition probable = new() { LengthBeats = 400 };
        for (int index = 0; index < 1600; index++)
        {
            probable.Notes.Add(new NoteDefinition { StartBeat = index * 0.25, LengthBeats = 0.1, NoteNumber = 42, Probability = 0.5 });
        }

        int first = new NoteEventSequence([probable]).EventCount;
        Assert.Equal(first, new NoteEventSequence([probable]).EventCount);
        Assert.InRange(first / 2, 650, 950);
    }

    [Fact]
    public void NewNoteFields_SurviveSavingAndOldFilesGetDefaults()
    {
        ProjectDocument project = DemoProjectFactory.CreateStageOneDemo();
        MidiClipDefinition clip = project.Tracks[0].Clips[0];
        clip.SwingPercent = 58;
        clip.Notes[0].Probability = 0.25;
        clip.Notes[0].Repeats = 3;
        clip.Notes[0].IsMuted = true;
        MidiClipDefinition loaded = ProjectSerializer.FromJson(ProjectSerializer.ToJson(project)).Tracks[0].Clips[0];
        Assert.Equal(58, loaded.SwingPercent);
        Assert.Equal(0.25, loaded.Notes[0].Probability);
        Assert.Equal(3, loaded.Notes[0].Repeats);
        Assert.True(loaded.Notes[0].IsMuted);
        Assert.Equal(1.0, loaded.Notes[1].Probability);
        Assert.Equal(1, loaded.Notes[1].Repeats);

        string json = ProjectSerializer.ToJson(DemoProjectFactory.CreateStageOneDemo())
            .Replace("\"swingPercent\": 50,", string.Empty, StringComparison.Ordinal)
            .Replace("\"probability\": 1,", string.Empty, StringComparison.Ordinal)
            .Replace("\"repeats\": 1,", string.Empty, StringComparison.Ordinal);
        MidiClipDefinition old = ProjectSerializer.FromJson(json).Tracks[0].Clips[0];
        Assert.Equal(50, old.SwingPercent);
        Assert.Equal(1.0, old.Notes[0].Probability);
        Assert.Equal(1, old.Notes[0].Repeats);
    }
}

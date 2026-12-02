using AF.Mixer.Model;
using AF.Mixer.ViewModels;
using AF.Mixer.ViewModels.Assist;
using AF.Mixer.ViewModels.Editing;
using static AF.Mixer.Tests.ViewModels.AudioRecoveryTests;

namespace AF.Mixer.Tests.ViewModels;

public sealed class AccompanistTests
{
    [Fact]
    public void Generator_PlaysEveryStyleWithAllParts()
    {
        ProjectDocument project = new() { KeyRootPitchClass = 9, KeyIsMinor = true };
        project.Sections.Add(new SongSection { KindKey = "verse", StartBeat = 0, LengthBeats = 16 });
        project.Sections.Add(new SongSection { KindKey = "chorus", StartBeat = 16, LengthBeats = 16 });
        foreach (AccompanimentStyle style in Enum.GetValues<AccompanimentStyle>())
        {
            List<AccompanimentTrack> tracks = AccompanimentGenerator.Generate(project, style, Enum.GetValues<AccompanistPart>(), AccompanimentGenerator.SectionsOf(project), 1, part => part.ToString());
            Assert.Equal(4, tracks.Count);
            foreach (AccompanimentTrack track in tracks)
            {
                Assert.Equal(2, track.Track.Clips.Count);
                Assert.All(track.Track.Clips, clip => Assert.NotEmpty(clip.Notes));
                Assert.All(track.Track.Clips.SelectMany(clip => clip.Notes), note => Assert.InRange(note.StartBeat, 0, 16 - 1e-9));
                Assert.All(track.Track.Clips.SelectMany(clip => clip.Notes), note => Assert.InRange(note.NoteNumber, 20, 100));
            }

            // Refrain voller als Strophe.
            AccompanimentTrack drums = tracks.Single(track => track.Part == AccompanistPart.Drums);
            Assert.True(drums.Track.Clips[1].Notes.Count >= drums.Track.Clips[0].Notes.Count, style.ToString());
        }
    }

    [Fact]
    public void Generator_FollowsTheChordsOfOwnTracks()
    {
        ProjectDocument project = new() { KeyRootPitchClass = 0 };
        TrackDefinition piano = new() { InstrumentKind = InstrumentKind.Keys };
        MidiClipDefinition clip = new() { LengthBeats = 8 };
        foreach (int note in new[] { 53, 57, 60 })
        {
            clip.Notes.Add(new NoteDefinition { StartBeat = 0, LengthBeats = 4, NoteNumber = note });
        }

        foreach (int note in new[] { 55, 59, 62 })
        {
            clip.Notes.Add(new NoteDefinition { StartBeat = 4, LengthBeats = 4, NoteNumber = note });
        }

        piano.Clips.Add(clip);
        project.Tracks.Add(piano);

        (Chord[] chords, int detected) = AccompanimentGenerator.ChordsPerBar(project, 2);
        Assert.Equal(2, detected);
        Assert.Equal(5, chords[0].RootPitchClass);
        Assert.Equal(7, chords[1].RootPitchClass);

        List<AccompanimentTrack> tracks = AccompanimentGenerator.Generate(project, AccompanimentStyle.Ballad, [AccompanistPart.Bass], AccompanimentGenerator.SectionsOf(project), 1, part => "Bass");
        NoteDefinition firstBass = tracks[0].Track.Clips[0].Notes.OrderBy(note => note.StartBeat).First();
        Assert.Equal(5, firstBass.NoteNumber % 12);
    }

    [Fact]
    public void Apply_ReplacesThePreviousAccompanimentAndUndoRemovesIt()
    {
        using MainViewModel mainViewModel = CreateMainViewModel(new FakeAudioOutputService());
        int ownTracks = mainViewModel.Tracks.Count;
        AccompanistViewModel accompanist = mainViewModel.Accompanist;
        accompanist.Open();

        accompanist.ApplyCommand.Execute(null);
        Assert.Equal(ownTracks + 3, mainViewModel.Tracks.Count);
        mainViewModel.UndoCommand.Execute(null);
        Assert.Equal(ownTracks, mainViewModel.Tracks.Count);
        mainViewModel.RedoCommand.Execute(null);
        Assert.Equal(ownTracks + 3, mainViewModel.Tracks.Count);

        // Neu würfeln ersetzt die Begleitung, statt sie zu verdoppeln.
        accompanist.RerollCommand.Execute(null);
        Assert.Equal(ownTracks + 3, mainViewModel.Tracks.Count);
        accompanist.RemoveCommand.Execute(null);
        Assert.Equal(ownTracks, mainViewModel.Tracks.Count);
    }
}

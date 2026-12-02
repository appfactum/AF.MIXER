using AF.Mixer.Engine.Audio;
using AF.Mixer.Engine.Playback;
using AF.Mixer.Model;
using Xunit;

namespace AF.Mixer.Tests.Engine;

/// <summary>Überblendungen überlappender Audio-Clips: Finden, Fenster, Verläufe, Wiedergabe-Einstellungen, Speichern.</summary>
public sealed class ClipCrossfadeTests
{
    private static MidiClipDefinition AudioClip(double start, double length, Action<AudioClipContent>? setup = null)
    {
        AudioClipContent audio = new() { Takes = [new AudioTakeDefinition { FilePath = "a.wav" }] };
        setup?.Invoke(audio);
        return new MidiClipDefinition { StartBeat = start, LengthBeats = length, Audio = audio };
    }

    [Fact]
    public void Find_PairsOverlappingAudioClips_AndUsesTheWholeOverlapByDefault()
    {
        MidiClipDefinition first = AudioClip(0.0, 4.0);
        MidiClipDefinition second = AudioClip(3.0, 4.0);
        MidiClipDefinition inside = AudioClip(1.0, 1.0);
        MidiClipDefinition apart = AudioClip(10.0, 2.0);
        MidiClipDefinition midi = new() { StartBeat = 3.5, LengthBeats = 4.0 };

        ClipCrossfade crossfade = Assert.Single(ClipCrossfades.Find([second, midi, apart, inside, first]));

        Assert.Same(first, crossfade.Earlier);
        Assert.Same(second, crossfade.Later);
        Assert.Equal((3.0, 4.0, 3.0, 4.0), (crossfade.OverlapStartBeat, crossfade.OverlapEndBeat, crossfade.FadeStartBeat, crossfade.FadeEndBeat));
        Assert.Equal(FadeCurve.EqualPower, crossfade.Curve);
        Assert.True(crossfade.UsesWholeOverlap);
    }

    [Fact]
    public void Find_AppliesInsetsAndCurveOfTheLaterClip()
    {
        MidiClipDefinition first = AudioClip(0.0, 4.0);
        MidiClipDefinition second = AudioClip(2.0, 4.0, audio =>
        {
            audio.CrossfadeInsetStartBeats = 0.5;
            audio.CrossfadeInsetEndBeats = 0.25;
            audio.CrossfadeCurve = FadeCurve.SCurve;
        });

        ClipCrossfade crossfade = Assert.Single(ClipCrossfades.Find([first, second]));

        Assert.Equal((2.5, 3.75, FadeCurve.SCurve), (crossfade.FadeStartBeat, crossfade.FadeEndBeat, crossfade.Curve));
        Assert.Equal(1.25, crossfade.FadeBeats, 9);
        Assert.False(crossfade.UsesWholeOverlap);
    }

    [Fact]
    public void Window_StaysInsideTheOverlapAndKeepsAMinimumLength()
    {
        // Einzüge größer als die Überlappung (der Clip wurde nach dem Einstellen verschoben): die Blende bleibt gültig.
        (double start, double end) = ClipCrossfades.Window(4.0, 5.0, 3.0, 3.0);
        Assert.InRange(start, 4.0, 5.0);
        Assert.Equal(5.0, end, 9);
        Assert.Equal(ClipCrossfades.MinimumFadeBeats, end - start, 9);

        Assert.Equal((4.0, 5.0), ClipCrossfades.Window(4.0, 5.0, -1.0, double.NaN));
        Assert.Equal((4.0, 4.0), ClipCrossfades.Window(4.0, 4.0, 0.0, 0.0));

        // Überlappung kürzer als die Mindestlänge: die Blende ist die ganze Überlappung.
        (double tinyStart, double tinyEnd) = ClipCrossfades.Window(1.0, 1.001, 0.5, 0.5);
        Assert.Equal((1.0, 1.001), (tinyStart, tinyEnd));
    }

    [Fact]
    public void Curves_StartSilentEndFull_AndKeepTheirSum()
    {
        foreach (FadeCurve curve in Enum.GetValues<FadeCurve>())
        {
            Assert.Equal(0.0, ClipCrossfades.Gain(0.0, curve), 9);
            Assert.Equal(1.0, ClipCrossfades.Gain(1.0, curve), 9);
            Assert.Equal(ClipCrossfades.Gain(0.3, curve), AudioTrackNode.FadeGain(0.3, curve), 6);
        }

        for (double position = 0.0; position <= 1.0; position += 0.125)
        {
            // Linear und S-Kurve: die Pegel ergänzen sich zu 1; gleiche Leistung: die Leistungen.
            Assert.Equal(1.0, ClipCrossfades.Gain(position, FadeCurve.Linear) + ClipCrossfades.Gain(1.0 - position, FadeCurve.Linear), 9);
            Assert.Equal(1.0, ClipCrossfades.Gain(position, FadeCurve.SCurve) + ClipCrossfades.Gain(1.0 - position, FadeCurve.SCurve), 9);
            double fadeIn = ClipCrossfades.Gain(position, FadeCurve.EqualPower);
            double fadeOut = ClipCrossfades.Gain(1.0 - position, FadeCurve.EqualPower);
            Assert.Equal(1.0, (fadeIn * fadeIn) + (fadeOut * fadeOut), 9);
        }

        // Die S-Kurve beginnt flacher als die Gerade und überholt sie nach der Mitte.
        Assert.True(ClipCrossfades.Gain(0.2, FadeCurve.SCurve) < 0.2);
        Assert.True(ClipCrossfades.Gain(0.8, FadeCurve.SCurve) > 0.8);
    }

    [Fact]
    public void Playback_UsesTheChosenWindowAndCurve()
    {
        AudioSource source = new(new float[10], new float[10], 48_000);
        MidiClipDefinition firstClip = AudioClip(0.0, 4.0);
        MidiClipDefinition secondClip = AudioClip(2.0, 4.0, audio =>
        {
            audio.CrossfadeInsetStartBeats = 0.5;
            audio.CrossfadeInsetEndBeats = 0.25;
            audio.CrossfadeCurve = FadeCurve.Linear;
        });
        AudioClipPlayback first = new(0.0, 4.0, source, 0, 1f, 0.0, 3.0, FadeOutCurve: FadeCurve.EqualPower, Owner: firstClip);
        AudioClipPlayback second = new(2.0, 4.0, source, 0, 1f, 0.1, 0.0, Owner: secondClip);

        IReadOnlyList<AudioClipPlayback> result = PlaybackEngine.ApplyOverlapCrossfades([second, first]);

        AudioClipPlayback fadedFirst = result.Single(playback => ReferenceEquals(playback.Owner, firstClip));
        AudioClipPlayback fadedSecond = result.Single(playback => ReferenceEquals(playback.Owner, secondClip));
        // Früherer Clip: blendet 1,25 Schläge aus und ist 0,25 Schläge vor seinem Ende still.
        Assert.Equal((1.25, FadeCurve.Linear, 0.25), (fadedFirst.FadeOutBeats, fadedFirst.FadeOutCurve, fadedFirst.FadeOutLeadBeats));
        // Späterer Clip: schweigt 0,5 Schläge und blendet dann 1,25 Schläge ein.
        Assert.Equal((1.25, FadeCurve.Linear, 0.5), (fadedSecond.FadeInBeats, fadedSecond.FadeInCurve, fadedSecond.FadeInDelayBeats));
        Assert.Equal((0.0, 0.0), (fadedFirst.FadeInDelayBeats, fadedSecond.FadeOutLeadBeats));
    }

    [Fact]
    public void Playback_DefaultCrossfadeIsUnchanged()
    {
        AudioSource source = new(new float[10], new float[10], 48_000);
        MidiClipDefinition firstClip = AudioClip(0.0, 4.0);
        MidiClipDefinition secondClip = AudioClip(3.0, 4.0);
        AudioClipPlayback first = new(0.0, 4.0, source, 0, 1f, 0.0, 0.0, Owner: firstClip);
        AudioClipPlayback second = new(3.0, 4.0, source, 0, 1f, 0.0, 0.0, Owner: secondClip);

        IReadOnlyList<AudioClipPlayback> result = PlaybackEngine.ApplyOverlapCrossfades([first, second]);

        Assert.All(result, playback => Assert.Equal((0.0, 0.0), (playback.FadeInDelayBeats, playback.FadeOutLeadBeats)));
        Assert.Equal((1.0, FadeCurve.EqualPower), (result[0].FadeOutBeats, result[0].FadeOutCurve));
        Assert.Equal((1.0, FadeCurve.EqualPower), (result[1].FadeInBeats, result[1].FadeInCurve));
    }

    [Fact]
    public void Settings_SurviveSavingAndCloning_AndOldProjectsGetEqualPower()
    {
        ProjectDocument project = new();
        project.Tracks.Add(new TrackDefinition
        {
            Name = "Audio",
            Clips = [AudioClip(0.0, 4.0, audio =>
            {
                audio.CrossfadeCurve = FadeCurve.SCurve;
                audio.CrossfadeInsetStartBeats = 0.5;
                audio.CrossfadeInsetEndBeats = 0.125;
            })],
        });

        string json = ProjectSerializer.ToJson(project);
        AudioClipContent loaded = ProjectSerializer.FromJson(json).Tracks[0].Clips[0].Audio!;
        AudioClipContent copy = loaded.Clone();

        Assert.Equal((FadeCurve.SCurve, 0.5, 0.125), (loaded.CrossfadeCurve, loaded.CrossfadeInsetStartBeats, loaded.CrossfadeInsetEndBeats));
        Assert.Equal((FadeCurve.SCurve, 0.5, 0.125), (copy.CrossfadeCurve, copy.CrossfadeInsetStartBeats, copy.CrossfadeInsetEndBeats));
        Assert.Equal(FadeCurve.EqualPower, new AudioClipContent().CrossfadeCurve);
    }
}

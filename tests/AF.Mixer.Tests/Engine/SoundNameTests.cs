using System.Globalization;
using AF.Mixer.Dsp.Instruments.Wave;
using AF.Mixer.Engine.Playback;
using AF.Mixer.Model;
using AF.Mixer.ViewModels.Examples;

namespace AF.Mixer.Tests.Engine;

/// <summary>Anzeigename von Klängen, die auf einem Werksklang beruhen, aber keinen eigenen Namen haben.</summary>
public sealed class SoundNameTests
{
    /// <summary>Statt der internen Kennung steht der Name des Werksklangs da.</summary>
    [Fact]
    public void EditedSoundWithoutNameShowsPresetName()
    {
        TrackDefinition track = new() { InstrumentKind = InstrumentKind.Wavetable, PresetIdentifier = "wave.vowel-lead", InstrumentData = WaveSerializer.Encode(new WaveParameters { Name = string.Empty }) };
        Assert.Equal("Vokal-Lead", InstrumentCatalog.DescribeSound(track, CultureInfo.GetCultureInfo("de")));
    }

    /// <summary>In keinem Demo-Song ist eine interne Kennung zu sehen.</summary>
    [Fact]
    public void ExampleSongsShowNoIdentifiers()
    {
        foreach (ExampleProjectInfo example in ExampleProjects.All)
        {
            foreach (TrackDefinition track in ExampleProjects.Create(example.Kind, key => key).Tracks.Where(track => track.InstrumentKind != InstrumentKind.Audio))
            {
                Assert.NotEqual(track.PresetIdentifier, InstrumentCatalog.DescribeSound(track, CultureInfo.GetCultureInfo("de")));
            }
        }
    }
}

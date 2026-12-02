using AF.Mixer.Engine.Playback;
using AF.Mixer.Model;
using AF.Mixer.ViewModels;

namespace AF.Mixer.Tests.ViewModels;

/// <summary>Browser › Klänge: Werksklänge des AF Sampler mit Chops sind beim Vorhören zu hören.</summary>
public sealed class SamplerChopPreviewTests
{
    private const double SampleRate = 48_000;
    private const int BlockSize = 256;

    [Theory]
    [InlineData("sampler.break-chops")]
    [InlineData("sampler.soul-chops")]
    public void ChopSounds_PlayTheirChops_InThePreview(string identifier)
    {
        string previousCache = SamplerFactorySounds.CacheFolder;
        SamplerFactorySounds.CacheFolder = string.Empty;
        try
        {
            TrackDefinition sound = new() { InstrumentKind = InstrumentKind.Sampler, PresetIdentifier = identifier };
            IReadOnlyList<NoteDefinition> phrase = BrowserViewModel.CreatePreviewPhrase(sound, 0, false);
            Assert.True(phrase.Count >= 4);
            Assert.Equal(24, phrase[0].NoteNumber);
            Assert.True(phrase.Max(note => note.StartBeat + note.LengthBeats) <= 8.0 + 1e-9);

            Assert.True(PreviewPeak(sound, phrase) > 0.01f, "chops silent");
            // Früher: ein Motiv ab C3 – oberhalb aller Chops, also stumm.
            Assert.True(PreviewPeak(sound, BrowserViewModel.CreatePreviewPhrase(InstrumentKind.Sampler, 0, false)) < 1e-4f);
        }
        finally
        {
            SamplerFactorySounds.CacheFolder = previousCache;
        }
    }

    [Fact]
    public void OtherSounds_KeepTheMotifInTheProjectKey()
    {
        TrackDefinition sound = new() { InstrumentKind = InstrumentKind.Sampler, PresetIdentifier = "sampler.vibes" };
        Assert.Equal(48 + 2, BrowserViewModel.CreatePreviewPhrase(sound, 2, false)[0].NoteNumber);
    }

    private static float PreviewPeak(TrackDefinition sound, IReadOnlyList<NoteDefinition> phrase)
    {
        ProjectDocument project = new() { TempoBeatsPerMinute = 120.0 };
        project.Tracks.Add(new TrackDefinition { Name = "Test", PresetIdentifier = "classic-lead" });
        using PlaybackEngine playbackEngine = new(project, workerThreadCount: 0);
        playbackEngine.Prepare(SampleRate, BlockSize);
        Assert.Null(playbackEngine.StartPreview(sound, phrase));
        float[] block = new float[BlockSize * 2];
        float peak = 0f;
        for (int index = 0; index < (int)(1.5 * SampleRate / BlockSize); index++)
        {
            playbackEngine.RenderInterleaved(block);
            foreach (float sample in block)
            {
                peak = MathF.Max(peak, MathF.Abs(sample));
            }
        }

        return peak;
    }
}

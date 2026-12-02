using AF.Mixer.Engine.Audio;
using AF.Mixer.Model;
using AF.Mixer.ViewModels;
using static AF.Mixer.Tests.ViewModels.AudioRecoveryTests;

namespace AF.Mixer.Tests.ViewModels;

/// <summary>Gefüllte Wellenform mit Pegelkern: Effektivwerte und Tonumfang der Clip-Anzeige.</summary>
public sealed class ClipWaveformLevelsTests
{
    [Fact]
    public void Rms_OfFullScaleSine_IsAboutSeventyPercentOfPeak()
    {
        const int frames = 4096;
        float[] samples = new float[frames];
        for (int index = 0; index < frames; index++)
        {
            samples[index] = MathF.Sin(2f * MathF.PI * index / 64f);
        }

        AudioSource source = new(samples, samples, 48_000);
        float[] peaks = source.CalculatePeaks(256);
        float[] rms = source.CalculateRms(256);
        Assert.Equal(peaks.Length, rms.Length);
        Assert.All(rms, level => Assert.InRange(level, 0.69f, 0.72f));
        Assert.All(peaks, peak => Assert.InRange(peak, 0.99f, 1.0f));
    }

    [Fact]
    public void LevelsBetween_ReturnsPeakAndRms_WithClipGain_AndPitchRangeNamesNotes()
    {
        using MainViewModel main = CreateMainViewModel(new FakeAudioOutputService());
        main.AddAudioTrack();
        ClipViewModel clip = main.Tracks[^1].AddClip(new MidiClipDefinition
        {
            StartBeat = 0.0,
            LengthBeats = 4.0,
            Audio = new AudioClipContent { Takes = [new AudioTakeDefinition { FilePath = string.Empty }] },
        }, "Edit_AddClip");
        float[] peaks = Enumerable.Repeat(0.8f, 1000).ToArray();
        float[] rms = Enumerable.Repeat(0.4f, 1000).ToArray();
        clip.SetWaveform(peaks, 48_000, rms);
        (float peak, float level) = clip.LevelsBetween(0.0, 1.0);
        Assert.Equal(0.8f, peak, 3);
        Assert.Equal(0.4f, level, 3);
        Assert.Equal(clip.PeakBetween(0.0, 1.0), peak, 5);

        clip.SetWaveform(peaks, 48_000);
        Assert.Equal(0f, clip.LevelsBetween(0.0, 1.0).Rms);
        Assert.Empty(clip.WaveformRms);

        ClipViewModel midi = main.Tracks[^1].AddClip(new MidiClipDefinition
        {
            StartBeat = 8.0,
            LengthBeats = 4.0,
            Notes = [new NoteDefinition { NoteNumber = 60, LengthBeats = 1.0 }, new NoteDefinition { NoteNumber = 72, StartBeat = 1.0, LengthBeats = 1.0 }],
        }, "Edit_AddClip");
        Assert.Equal("C4–C5", midi.PitchRangeText(System.Globalization.CultureInfo.InvariantCulture));
    }
}

/// <summary>Linker Griff: Anfang eines Clips verschieben, Ende bleibt.</summary>
public sealed class ClipTrimStartTests
{
    [Fact]
    public void MidiClip_TrimStart_ShiftsNotes_DropsCutNotes_AndDraggingBackRestoresThem()
    {
        using MainViewModel main = CreateMainViewModel(new FakeAudioOutputService());
        main.AddAudioTrack();
        TrackViewModel track = main.Tracks[^1];
        ClipViewModel clip = track.AddClip(new MidiClipDefinition
        {
            StartBeat = 4.0,
            LengthBeats = 8.0,
            Notes = [new NoteDefinition { NoteNumber = 60, StartBeat = 0.0, LengthBeats = 1.0 }, new NoteDefinition { NoteNumber = 64, StartBeat = 3.0, LengthBeats = 1.0 }],
        }, "Edit_AddClip");
        MidiClipDefinition origin = clip.Definition.Clone();
        track.BeginClipEdit();
        track.TrimClipStart(clip, origin, 6.0);
        Assert.Equal(6.0, clip.StartBeat, 6);
        Assert.Equal(12.0, clip.EndBeat, 6);
        NoteDefinition remaining = Assert.Single(clip.Definition.Notes);
        Assert.Equal(1.0, remaining.StartBeat, 6);

        track.TrimClipStart(clip, origin, 2.0);
        Assert.Equal(2.0, clip.StartBeat, 6);
        Assert.Equal(10.0, clip.LengthBeats, 6);
        Assert.Equal([2.0, 5.0], clip.Definition.Notes.Select(note => note.StartBeat));

        track.TrimClipStart(clip, origin, 20.0);
        Assert.Equal(12.0 - ClipViewModel.MinimumLengthBeats, clip.StartBeat, 6);
        track.CommitClipEdit("Edit_ResizeClip");
    }

    [Fact]
    public void AudioClip_TrimStart_MovesFileOffset_AndStopsAtStartOfRecording()
    {
        using MainViewModel main = CreateMainViewModel(new FakeAudioOutputService());
        main.AddAudioTrack();
        TrackViewModel track = main.Tracks[^1];
        double secondsPerBeat = 60.0 / main.Tracks[^1].ProjectTempoBeatsPerMinute;
        ClipViewModel clip = track.AddClip(new MidiClipDefinition
        {
            StartBeat = 8.0,
            LengthBeats = 8.0,
            Audio = new AudioClipContent { SourceOffsetSeconds = 2.0 * secondsPerBeat, Takes = [new AudioTakeDefinition { FilePath = string.Empty }] },
        }, "Edit_AddClip");
        MidiClipDefinition origin = clip.Definition.Clone();
        track.TrimClipStart(clip, origin, 9.0);
        Assert.Equal(3.0 * secondsPerBeat, clip.Definition.Audio!.SourceOffsetSeconds, 6);
        track.TrimClipStart(clip, origin, 0.0);
        Assert.Equal(6.0, clip.StartBeat, 6);
        Assert.Equal(0.0, clip.Definition.Audio!.SourceOffsetSeconds, 6);
        Assert.Equal(16.0, clip.EndBeat, 6);
    }
}

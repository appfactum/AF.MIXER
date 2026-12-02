using AF.Mixer.Engine.Audio;
using Xunit;

namespace AF.Mixer.Tests.Engine;

/// <summary>Tonhöhenerkennung und Tonhöhenkorrektur für den Audio-Editor.</summary>
public sealed class PitchDetectorTests
{
    // Töne mit Obertönen (wie eine Stimme), dazwischen kurze Pausen.
    private static AudioSource Melody((double Pitch, double Seconds)[] notes, int sampleRate = 48_000, double gapSeconds = 0.08)
    {
        List<float> samples = [];
        foreach ((double pitch, double seconds) in notes)
        {
            double frequency = 440.0 * Math.Pow(2.0, (pitch - 69.0) / 12.0);
            int count = (int)(seconds * sampleRate);
            for (int index = 0; index < count; index++)
            {
                double time = index / (double)sampleRate;
                double fade = Math.Min(1.0, Math.Min(index, count - 1 - index) / (0.01 * sampleRate));
                samples.Add((float)(fade * 0.4 * (Math.Sin(2.0 * Math.PI * frequency * time) + (0.4 * Math.Sin(4.0 * Math.PI * frequency * time)) + (0.2 * Math.Sin(6.0 * Math.PI * frequency * time)))));
            }

            samples.AddRange(new float[(int)(gapSeconds * sampleRate)]);
        }

        samples.AddRange(new float[sampleRate / 4]);
        float[] data = [.. samples];
        return new AudioSource(data, (float[])data.Clone(), sampleRate);
    }

    [Fact]
    public void NotesAreFound_WithTheirPitchWithinAFewCents()
    {
        (double Pitch, double Seconds)[] melody = [(57.0, 0.30), (60.0, 0.25), (64.35, 0.30), (52.0, 0.40)];
        IReadOnlyList<DetectedNote> notes = PitchDetector.DetectNotes(Melody(melody));
        Assert.Equal(melody.Length, notes.Count);
        double expectedStart = 0.0;
        for (int index = 0; index < melody.Length; index++)
        {
            Assert.InRange(notes[index].Pitch, melody[index].Pitch - 0.08, melody[index].Pitch + 0.08);
            Assert.InRange(notes[index].StartSeconds, expectedStart - 0.05, expectedStart + 0.05);
            Assert.InRange(notes[index].EndSeconds - notes[index].StartSeconds, melody[index].Seconds - 0.09, melody[index].Seconds + 0.05);
            expectedStart += melody[index].Seconds + 0.08;
        }
    }

    [Fact]
    public void SilenceAndNoise_HaveNoNotes_AndAJumpWithoutPauseStartsANewNote()
    {
        Assert.Empty(PitchDetector.DetectNotes(new AudioSource(new float[48_000], new float[48_000], 48_000)));
        Random random = new(3);
        float[] noise = [.. Enumerable.Range(0, 48_000).Select(_ => (float)((random.NextDouble() - 0.5) * 0.5))];
        Assert.True(PitchDetector.DetectNotes(new AudioSource(noise, (float[])noise.Clone(), 48_000)).Count <= 1);

        // Zwei Töne direkt hintereinander (ohne Pause): zwei Töne.
        IReadOnlyList<DetectedNote> legato = PitchDetector.DetectNotes(Melody([(60.0, 0.3), (65.0, 0.3)], gapSeconds: 0.0));
        Assert.Equal(2, legato.Count);
        Assert.InRange(legato[1].Pitch, 64.9, 65.1);
    }

    [Fact]
    public void ShiftingASegment_ChangesOnlyThatNote_AndKeepsTheLength()
    {
        AudioSource source = Melody([(60.0, 0.4), (62.0, 0.4)]);
        IReadOnlyList<DetectedNote> before = PitchDetector.DetectNotes(source);
        Assert.Equal(2, before.Count);

        // Den zweiten Ton um 1,5 Halbtöne anheben.
        AudioSource corrected = AudioProcessing.ShiftSegments(source, [(before[1].StartSeconds, before[1].EndSeconds, 1.5)]);
        Assert.Equal(source.FrameCount, corrected.FrameCount);
        IReadOnlyList<DetectedNote> after = PitchDetector.DetectNotes(corrected);
        Assert.Equal(2, after.Count);
        Assert.InRange(after[0].Pitch, 59.9, 60.1);
        Assert.InRange(after[1].Pitch, 63.3, 63.7);
        // Die Quelle selbst bleibt unverändert; ohne Verschiebung ändert sich nichts.
        Assert.InRange(PitchDetector.DetectNotes(source)[1].Pitch, 61.9, 62.1);
        AudioSource untouched = AudioProcessing.ShiftSegments(source, [(0.1, 0.3, 0.0)]);
        Assert.Equal(source.Left, untouched.Left);
    }
}

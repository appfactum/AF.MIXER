using AF.Mixer.Engine.Audio;
using AF.Mixer.Model;
using AF.Mixer.ViewModels;
using AF.Mixer.ViewModels.Loops;
using Xunit;

namespace AF.Mixer.Tests.ViewModels;

/// <summary>Kleine Bilder der Loops in der Liste des Browsers: Noten oder Wellenform.</summary>
public sealed class LoopThumbnailTests
{
    [Fact]
    public void Notes_BecomeBarsBetweenZeroAndOne()
    {
        List<NoteDefinition> notes =
        [
            new() { StartBeat = 0.0, LengthBeats = 1.0, NoteNumber = 48 },
            new() { StartBeat = 2.0, LengthBeats = 4.0, NoteNumber = 60 }, // ragt über das Ende: wird gekürzt
            new() { StartBeat = 1.0, LengthBeats = 0.5, NoteNumber = 54 },
            new() { StartBeat = 9.0, LengthBeats = 1.0, NoteNumber = 72 }, // hinter dem Ende: entfällt
        ];
        LoopThumbnail thumbnail = LoopThumbnail.FromNotes(notes, 4.0)!;
        Assert.True(thumbnail.IsNotes);
        Assert.Empty(thumbnail.Peaks);
        Assert.Equal(3, thumbnail.Notes.Count);
        Assert.Equal([0.0, 0.25, 0.5], thumbnail.Notes.Select(note => note.Start));
        Assert.Equal(0.5, thumbnail.Notes[2].Length, 6);
        Assert.Equal(0.0, thumbnail.Notes[0].Row, 6);
        Assert.Equal(0.25, thumbnail.Notes[1].Row, 6);
        Assert.All(thumbnail.Notes, note => Assert.InRange(note.Start + note.Length, 0.0, 1.0 + 1e-9));

        Assert.Null(LoopThumbnail.FromNotes([], 4.0));
        Assert.Null(LoopThumbnail.FromNotes(notes, 0.0));
        // Eine einzige Tonhöhe (z. B. nur Bassdrum) liegt in der Mitte.
        Assert.Equal(0.5, LoopThumbnail.FromNotes([new() { StartBeat = 0.0, LengthBeats = 1.0, NoteNumber = 36 }], 4.0)!.Notes[0].Row);
    }

    [Fact]
    public void Audio_BecomesNormalizedPeaks()
    {
        AudioSource source = Ramp(48_000);
        LoopThumbnail thumbnail = LoopThumbnail.FromAudio(source)!;
        Assert.False(thumbnail.IsNotes);
        Assert.Equal(LoopThumbnail.PeakCount, thumbnail.Peaks.Count);
        Assert.Equal(1.0, thumbnail.Peaks.Max(), 6);
        Assert.True(thumbnail.Peaks[0] < thumbnail.Peaks[^1]);
        Assert.All(thumbnail.Peaks, peak => Assert.InRange(peak, 0.0, 1.0));

        Assert.Null(LoopThumbnail.FromAudio(new AudioSource(new float[48_000], new float[48_000], 48_000)));
        Assert.Null(LoopThumbnail.FromAudio(new AudioSource(new float[8], new float[8], 48_000)));
    }

    [Fact]
    public async Task Rows_ShowNotesAtOnce_AndTheWaveformOfOwnFilesAfterReading()
    {
        using MainViewModel main = AudioRecoveryTests.CreateMainViewModel(new AudioRecoveryTests.FakeAudioOutputService());
        LoopBrowserViewModel loops = main.Browser.Loops;
        LoopItemViewModel shipped = loops.AllLoops.First(loop => !loop.IsUserLoop);
        Assert.True(shipped.Thumbnail is { IsNotes: true });
        Assert.All(loops.AllLoops.Where(loop => !loop.IsUserLoop), loop => Assert.NotNull(loop.Thumbnail));

        string folder = Path.Combine(Path.GetTempPath(), "afmixer-thumb-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            string path = Path.Combine(folder, "Kiesweg - 100 BPM.wav");
            LoopLibrary.WriteWave(Ramp(24_000), path);
            LoopItemViewModel own = loops.CreateFileItem(path);
            Assert.NotEqual(shipped.KindText, own.KindText); // „MIDI“ gegenüber „Audio“
            // Die Meldung kommt aus dem Hintergrund und kann kurz nach dem Bild selbst eintreffen: unter Sperre sammeln
            // und auf beides warten.
            List<string> changed = [];
            own.PropertyChanged += (_, arguments) =>
            {
                lock (changed)
                {
                    changed.Add(arguments.PropertyName ?? string.Empty);
                }
            };
            bool wasAnnounced()
            {
                lock (changed)
                {
                    return changed.Contains(nameof(LoopItemViewModel.Thumbnail));
                }
            }

            _ = own.Thumbnail; // erstes Hinsehen stößt das Lesen an
            await loops.ThumbnailsLoaded;
            for (int attempt = 0; attempt < 500 && (own.Thumbnail is null || !wasAnnounced()); attempt++)
            {
                await Task.Delay(10);
            }

            Assert.True(own.Thumbnail is { IsNotes: false });
            Assert.Equal(LoopThumbnail.PeakCount, own.Thumbnail!.Peaks.Count);
            Assert.True(wasAnnounced());

            // Eine zweite Zeile zur selben Datei bekommt das Bild ohne erneutes Lesen.
            LoopItemViewModel again = loops.CreateFileItem(path);
            Assert.NotNull(again.Thumbnail);

            // Unlesbare Datei: kein Bild, kein Fehler.
            string broken = Path.Combine(folder, "Kaputt.wav");
            File.WriteAllText(broken, "kein Audio");
            LoopItemViewModel unreadable = loops.CreateFileItem(broken);
            _ = unreadable.Thumbnail;
            await loops.ThumbnailsLoaded;
            Assert.Null(unreadable.Thumbnail);
        }
        finally
        {
            TestFiles.DeleteDirectory(folder);
        }
    }

    private static AudioSource Ramp(int frames)
    {
        float[] left = new float[frames];
        float[] right = new float[frames];
        for (int frame = 0; frame < frames; frame++)
        {
            float value = (float)(Math.Sin(frame * 0.2) * (0.1 + (0.8 * frame / frames)));
            left[frame] = value;
            right[frame] = value;
        }

        return new AudioSource(left, right, 48_000);
    }
}

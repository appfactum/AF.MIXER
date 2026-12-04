using AF.Mixer.Engine.Audio;
using AF.Mixer.Model;
using AF.Mixer.ViewModels;
using AF.Mixer.ViewModels.Loops;
using AF.Mixer.ViewModels.Recording;
using Xunit;

namespace AF.Mixer.Tests.ViewModels;

/// <summary>Audio-Editor, Ebene „Spektrum“: Reparaturen (rückgängig) und „Schreibe“ (endgültig).</summary>
public sealed class AudioEditorRepairTests
{
    private const int SampleRate = 48_000;

    // Zwei Sekunden bei 120 BPM = 4 Schläge: 300 Hz und 3 kHz zusammen.
    private static string WriteTwoTones()
    {
        float[] samples = [.. Enumerable.Range(0, 2 * SampleRate).Select(index =>
            (float)((0.3 * Math.Sin(2.0 * Math.PI * 300.0 * index / SampleRate)) + (0.3 * Math.Sin(2.0 * Math.PI * 3000.0 * index / SampleRate))))];
        string path = Path.Combine(Path.GetTempPath(), "afmixer-repair-" + Guid.NewGuid().ToString("N") + ".wav");
        LoopLibrary.WriteWave(new AudioSource(samples, (float[])samples.Clone(), SampleRate), path);
        return path;
    }

    private static double Level(float[] data, double hertz, int from, int to, double rate)
    {
        double real = 0.0;
        double imaginary = 0.0;
        for (int index = from; index < to; index++)
        {
            real += data[index] * Math.Cos(2.0 * Math.PI * hertz * index / rate);
            imaginary += data[index] * Math.Sin(2.0 * Math.PI * hertz * index / rate);
        }

        return 2.0 * Math.Sqrt((real * real) + (imaginary * imaginary)) / (to - from);
    }

    private static async Task<(MainViewModel Main, AudioEditorViewModel Editor, string Path, AudioRecoveryTests.ImmediateDialogService Dialogs)> OpenAsync()
    {
        string path = WriteTwoTones();
        AudioRecoveryTests.ImmediateDialogService dialogs = new();
        MainViewModel main = new(
            new AudioRecoveryTests.KeyEchoLocalization(),
            new AudioRecoveryTests.FakeThemeService(),
            new AudioRecoveryTests.FakeAudioOutputService(),
            new AudioRecoveryTests.FakeFileDialogService(),
            dialogs,
            new AudioRecoveryTests.FakeMidiInputService());
        main.Project.TempoBeatsPerMinute = 120.0;
        ClipViewModel clip = main.InsertAudioLoop("Zwei Töne", path, 120.0, 4.0, string.Empty, newTrack: true)!;
        main.Arrangement.SelectClip(clip);
        main.AudioEditor.Layer = AudioEditorLayer.Spectrum;
        await main.AudioEditor.SpectrumTask;
        return (main, main.AudioEditor, path, dialogs);
    }

    [Fact]
    public async Task SpectrumIsShown_AndAMarkedBoxIsAttenuated_Undoably()
    {
        (MainViewModel main, AudioEditorViewModel editor, string path, _) = await OpenAsync();
        using MainViewModel disposable = main;
        try
        {
            Assert.True(editor.IsSpectrumLayer);
            Assert.False(editor.IsAnalyzingSpectrum);
            Spectrogram before = editor.Spectrum!;
            int column = (int)(1.0 / before.SecondsPerColumn);
            int highRow = (int)before.RowOfHertz(3000.0);
            int lowRow = (int)before.RowOfHertz(300.0);
            int loud = before.ValueAt(column, highRow);
            Assert.True(loud > 200);

            // Ohne Markierung kein Abschwächen; die Reparaturen ohne Rahmen gelten für den ganzen Clip.
            Assert.False(editor.AttenuateCommand.CanExecute(null));
            Assert.True(editor.DeclickCommand.CanExecute(null));

            // Schlag 1 bis 3 = 0,5 s bis 1,5 s; 2–5 kHz; um 24 dB.
            editor.SetSelection(1.0, 3.0);
            editor.SetFrequencySelection(5000.0, 2000.0);
            Assert.True(editor.HasFrequencySelection);
            Assert.Equal(2000.0, editor.SelectionLowHertz);
            editor.AttenuateDecibels = -24.0;
            editor.AttenuateCommand.Execute(null);
            await main.AudioEditor.SpectrumTask;

            AudioRepair repair = Assert.Single(main.Arrangement.SelectedClip!.Definition.Audio!.Repairs);
            Assert.Equal(AudioRepairKind.Attenuate, repair.Kind);
            Assert.Equal(0.5, repair.StartSeconds, 3);
            Assert.Equal(1.5, repair.EndSeconds, 3);
            Assert.Equal(2000.0, repair.LowHertz);
            Assert.Equal(-24.0, repair.Amount);
            Assert.Equal(1, main.AudioEditor.Clip!.RepairCount);
            Assert.True(main.AudioEditor.WriteCommand.CanExecute(null));

            // Das Bild zeigt das Ergebnis: 3 kHz in der Mitte deutlich dunkler, 300 Hz und der Rand unverändert.
            Spectrogram after = main.AudioEditor.Spectrum!;
            Assert.True(after.ValueAt(column, highRow) < loud - 50);
            Assert.InRange(after.ValueAt(column, lowRow), before.ValueAt(column, lowRow) - 3, before.ValueAt(column, lowRow) + 3);
            Assert.InRange(after.ValueAt((int)(0.2 / after.SecondsPerColumn), highRow), loud - 3, loud + 3);

            // Rückgängig: Reparatur weg, Bild wieder wie vorher.
            main.UndoCommand.Execute(null);
            await main.AudioEditor.SpectrumTask;
            Assert.Empty(main.Arrangement.SelectedClip!.Definition.Audio!.Repairs);
            Assert.InRange(main.AudioEditor.Spectrum!.ValueAt(column, highRow), loud - 3, loud + 3);
        }
        finally
        {
            TestFiles.DeleteFile(path);
        }
    }

    [Fact]
    public async Task Repairs_AreAddedInOrder_AndCanBeTakenBack()
    {
        (MainViewModel main, AudioEditorViewModel editor, string path, _) = await OpenAsync();
        using MainViewModel disposable = main;
        try
        {
            editor.RepairStrength = 0.8;
            editor.DeclickCommand.Execute(null);
            main.AudioEditor.DeclipCommand.Execute(null);
            main.AudioEditor.SetSelection(0.0, 2.0);
            main.AudioEditor.DenoiseCommand.Execute(null);
            List<AudioRepair> repairs = main.Arrangement.SelectedClip!.Definition.Audio!.Repairs;
            Assert.Equal(3, repairs.Count);
            Assert.Equal(AudioRepairKind.Declick, repairs[0].Kind);
            Assert.Equal(0.8, repairs[0].Amount, 6);
            Assert.Equal(2.0, repairs[0].EndSeconds, 3);
            Assert.Equal(AudioRepairKind.Denoise, repairs[2].Kind);
            Assert.Equal(1.0, repairs[2].EndSeconds, 3);

            main.AudioEditor.Clip!.RemoveLastRepairCommand.Execute(null);
            Assert.Equal(2, main.Arrangement.SelectedClip!.Definition.Audio!.Repairs.Count);
            main.AudioEditor.Clip!.ClearRepairsCommand.Execute(null);
            Assert.Empty(main.Arrangement.SelectedClip!.Definition.Audio!.Repairs);
            Assert.False(main.AudioEditor.Clip!.ClearRepairsCommand.CanExecute(null));
            main.UndoCommand.Execute(null);
            Assert.Equal(2, main.Arrangement.SelectedClip!.Definition.Audio!.Repairs.Count);
            // Teilen und Kopieren behalten die Reparaturen.
            Assert.Equal(2, main.Arrangement.SelectedClip!.Definition.Audio!.Clone().Repairs.Count);
        }
        finally
        {
            TestFiles.DeleteFile(path);
        }
    }

    [Fact]
    public async Task Write_BakesEverythingIntoANewFile_AndCannotBeUndone()
    {
        (MainViewModel main, AudioEditorViewModel editor, string path, AudioRecoveryTests.ImmediateDialogService dialogs) = await OpenAsync();
        using MainViewModel disposable = main;
        string? written = null;
        try
        {
            editor.SetSelection(1.0, 3.0);
            editor.SetFrequencySelection(2000.0, 5000.0);
            editor.AttenuateDecibels = -24.0;
            editor.AttenuateCommand.Execute(null);
            // Pegelkurve: zweite Hälfte um 6 dB leiser.
            main.AudioEditor.Clip!.AddGainPoint(0.0, 0.0);
            main.AudioEditor.Clip!.AddGainPoint(3.4, 0.0);
            main.AudioEditor.Clip!.AddGainPoint(3.5, -6.0);
            main.AudioEditor.Clip!.GainDecibels = -3.0;

            // Abgelehnt: nichts geschieht.
            dialogs.ConfirmResult = false;
            main.AudioEditor.WriteCommand.Execute(null);
            Assert.Single(main.Arrangement.SelectedClip!.Definition.Audio!.Repairs);
            Assert.True(main.UndoCommand.CanExecute(null));

            dialogs.ConfirmResult = true;
            main.AudioEditor.WriteCommand.Execute(null);
            AudioClipContent audio = main.Arrangement.SelectedClip!.Definition.Audio!;
            written = audio.ActiveTake!.FilePath;
            Assert.NotEqual(path, written);
            Assert.True(File.Exists(written));
            Assert.True(File.Exists(path));
            Assert.Empty(audio.Repairs);
            Assert.Empty(audio.GainPoints);
            Assert.Single(audio.Takes);
            // Pegel und Blenden bleiben einstellbar.
            Assert.Equal(-3.0, audio.GainDecibels, 6);
            // Kein Zurück.
            Assert.False(main.UndoCommand.CanExecute(null));
            Assert.False(main.AudioEditor.WriteCommand.CanExecute(null));
            Assert.True(main.AudioEditor.IsActive);

            // Die Datei enthält das Ergebnis: 3 kHz in der Mitte um rund 24 dB leiser, 300 Hz nicht; am Ende −6 dB.
            AudioSource file = AudioSourceCache.Decode(written);
            Assert.InRange(file.DurationSeconds, 1.99, 2.01);
            double rate = file.SampleRate;
            int from = (int)(0.8 * rate);
            int to = (int)(1.2 * rate);
            Assert.InRange(Level(file.Left, 3000.0, from, to, rate), 0.3 * 0.04, 0.3 * 0.1);
            Assert.InRange(Level(file.Left, 300.0, from, to, rate), 0.28, 0.32);
            Assert.InRange(Level(file.Left, 300.0, (int)(1.8 * rate), (int)(1.98 * rate), rate), 0.14, 0.16);
        }
        finally
        {
            TestFiles.DeleteFile(path);
            if (written is not null)
            {
                TestFiles.DeleteFile(written);
            }
        }
    }
}

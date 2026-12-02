using AF.Mixer.Model;
using AF.Mixer.Tests.Dsp;
using AF.Mixer.ViewModels;
using AF.Mixer.ViewModels.Instruments;
using static AF.Mixer.Tests.ViewModels.AudioRecoveryTests;

namespace AF.Mixer.Tests.ViewModels;

/// <summary>Sound-Dateien laden, während das Instrument-Fenster offen ist (AF Sampler, AF Pads › Zerlegen).</summary>
public sealed class LoadWithOpenEditorTests
{
    // Wie die Auswahl (ComboBox) im Fenster: bekommt sie eine neue Liste, setzt sie SelectedIndex auf −1 und dann auf
    // den Wert der Bindung zurück. Früher änderte das −1 den Klang, was die Liste erneuerte – ein Stapelüberlauf.
    [Fact]
    public void Sampler_PresetSelection_DoesNotFeedBack_WhenTheListChanges()
    {
        string folder = Path.Combine(Path.GetTempPath(), "afmixer-sf2-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            string sf2 = Path.Combine(folder, "Lead.sf2");
            File.WriteAllBytes(sf2, MinimalSoundFontBuilder.Build(rootKey: 64, lowKey: 40, highKey: 80));
            using MainViewModel main = CreateMainViewModel(new FakeAudioOutputService());
            main.AddTrack(InstrumentKind.Sampler);
            TrackViewModel track = main.Tracks[^1];
            SamplerEditorViewModel sampler = main.InstrumentEditors.Single(editor => ReferenceEquals(editor.Track, track)).SamplerEditor!;
            int depth = 0;
            int maximumDepth = 0;
            int writes = 0;
            object? lastList = sampler.LibraryPresets;
            sampler.PropertyChanged += (_, changed) =>
            {
                if (changed.PropertyName is not (nameof(SamplerEditorViewModel.LibraryPresets) or "" or null)
                    || ReferenceEquals(lastList, sampler.LibraryPresets) || writes > 200)
                {
                    return;
                }

                lastList = sampler.LibraryPresets;
                depth++;
                maximumDepth = Math.Max(maximumDepth, depth);
                writes++;
                sampler.LibraryPresetIndex = -1;
                sampler.LibraryPresetIndex = sampler.LibraryPresetIndex;
                depth--;
            };

            main.LoadSoundFileFromPathAsync(track, sf2).GetAwaiter().GetResult();
            SamplerEditorViewModel reloaded = main.InstrumentEditors.Single(editor => ReferenceEquals(editor.Track, track)).SamplerEditor!;
            reloaded.LibraryPresetIndex = -1;
            Assert.Equal(0, reloaded.LibraryPresetIndex);
            Assert.True(writes < 20, $"feedback loop: {writes} writes");
            Assert.True(maximumDepth <= 1, $"nested depth {maximumDepth}");
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void Sampler_LoadSoundFile_WithTheEditorOpen()
    {
        string folder = Path.Combine(Path.GetTempPath(), "afmixer-load-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            string wave = Path.Combine(folder, "tone.wav");
            AfPadsCoreTests.WriteWave(wave, AfPadsCoreTests.Sine(220.0, 0.5, 24_000), stereo: false);
            using MainViewModel main = CreateMainViewModel(new FakeAudioOutputService());
            main.AddTrack(InstrumentKind.Sampler);
            TrackViewModel track = main.Tracks[^1];
            Assert.Contains(main.InstrumentEditors, editor => ReferenceEquals(editor.Track, track));

            main.LoadSoundFileFromPathAsync(track, wave).GetAwaiter().GetResult();
            Assert.Equal(wave, track.Runtime.Definition.SoundFilePath);
            Assert.Contains(main.InstrumentEditors, editor => ReferenceEquals(editor.Track, track));

            // Zweites Mal (Fenster schon umgebaut).
            main.LoadSoundFileFromPathAsync(track, wave).GetAwaiter().GetResult();
            InstrumentEditorViewModel window = main.InstrumentEditors.Single(editor => ReferenceEquals(editor.Track, track));
            Assert.NotNull(window.SamplerEditor);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }
}

using AF.Mixer.Engine.Export;
using AF.Mixer.Model;
using AF.Mixer.Model.Interchange;
using AF.Mixer.ViewModels;
using AF.Mixer.ViewModels.Export;
using AF.Mixer.ViewModels.Settings;
using Xunit;

namespace AF.Mixer.Tests.ViewModels;

/// <summary>Export-Dialog und MIDI-Import/-Export im Hauptfenster.</summary>
public sealed class ExportAndMidiTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "afmixer-vm-export-" + Guid.NewGuid().ToString("N"));

    public ExportAndMidiTests() => Directory.CreateDirectory(_folder);

    public void Dispose()
    {
        try
        {
            Directory.Delete(_folder, recursive: true);
        }
        catch (IOException)
        {
        }
    }

    [Fact]
    public void ExportDialog_OffersRangesFormatsAndTargets()
    {
        ProjectDocument project = new() { Name = "Morgenlicht", LoopStartBeat = 8, LoopEndBeat = 16 };
        project.Sections.Add(new SongSection { KindKey = "chorus", StartBeat = 16, LengthBeats = 16 });
        project.Tracks.Add(new TrackDefinition { Name = "A", Clips = [new MidiClipDefinition { LengthBeats = 4 }] });
        project.Tracks.Add(new TrackDefinition { Name = "B" });
        ExportViewModel dialog = Create(project, new ExportSettings());

        Assert.Equal(["song", "loop", "section:0"], dialog.Ranges.Select(range => range.Key));
        Assert.Equal((8.0, 16.0), (dialog.Ranges[1].StartBeat!.Value, dialog.Ranges[1].EndBeat!.Value));
        Assert.Equal(6, dialog.Formats.Count);
        Assert.Equal(LoudnessTarget.Presets.Count + 1, dialog.Normalizations.Count);
        Assert.Equal("Morgenlicht", dialog.FileName);
        Assert.Equal(1, dialog.StemTrackCount);
        Assert.True(dialog.IsLosslessFormat);
        Assert.Equal(3, dialog.SampleFormats.Count);
        Assert.True(dialog.CanExport);

        dialog.SelectedFormat = dialog.Formats.Single(format => format.Value == AudioExportFormat.Flac);
        Assert.Equal(2, dialog.SampleFormats.Count);
        Assert.Equal("Morgenlicht.flac", dialog.SummaryText);

        dialog.SelectedFormat = dialog.Formats.Single(format => format.Value == AudioExportFormat.Mp3);
        Assert.True(dialog.IsCompressedFormat);
        Assert.Equal([44_100, 48_000], dialog.SampleRates.Select(rate => rate.Value));

        dialog.ExportMix = false;
        dialog.ExportStems = false;
        Assert.False(dialog.CanExport);
        Assert.Equal("Export_NothingSelected", dialog.SummaryText);
    }

    [Fact]
    public void ExportDialog_UsesTheSystemEncoderFirstAndRemembersTheChoice()
    {
        FakeEncoder encoder = new();
        ExportSettings settings = new() { Format = AudioExportFormat.Mp3, BitrateKilobitsPerSecond = 320, NormalizationKey = "apple-music", RangeKey = "missing", Artist = "AF" };
        ExportViewModel dialog = Create(new ProjectDocument { Name = "Song" }, settings, encoder);

        Assert.Equal(AudioExportFormat.Mp3, dialog.SelectedFormat.Value);
        Assert.Same(encoder, dialog.ResolveEncoder()!);
        Assert.True(dialog.IsFormatAvailable);
        Assert.Equal("Export_EncoderUsed", dialog.EncoderText);
        Assert.Equal("song", dialog.SelectedRange.Key);

        AudioExportOptions options = dialog.Options();
        Assert.Equal(320, options.BitrateKilobitsPerSecond);
        Assert.Equal(-16.0, options.Normalization!.IntegratedLufs);
        Assert.Equal("AF", options.Artist);

        dialog.SelectedFormat = dialog.Formats.Single(format => format.Value == AudioExportFormat.Opus);
        dialog.FfmpegPath = Path.Combine(_folder, "nothing-here");
        dialog.SelectedNormalization = dialog.Normalizations[0];
        dialog.ExportStems = true;
        ExportSettings stored = new();
        dialog.StoreTo(stored);
        Assert.Equal(AudioExportFormat.Opus, stored.Format);
        Assert.Equal(string.Empty, stored.NormalizationKey);
        Assert.True(stored.ExportStems);
        Assert.Equal(Path.Combine(_folder, "nothing-here"), stored.FfmpegPath);
        Assert.Equal(48_000, dialog.Options().SampleRate);
    }

    [Fact]
    public void ExportCommand_ShowsTheDialogExportsAndStoresSettings()
    {
        AudioRecoveryTests.ImmediateDialogService dialogService = new();
        InMemorySettingsStore settingsStore = new();
        using MainViewModel main = new(
            new AudioRecoveryTests.KeyEchoLocalization(),
            new AudioRecoveryTests.FakeThemeService(),
            new AudioRecoveryTests.FakeAudioOutputService(),
            new AudioRecoveryTests.FakeFileDialogService(),
            dialogService,
            new AudioRecoveryTests.FakeMidiInputService(),
            settingsStore);
        dialogService.ExportHandler = dialog =>
        {
            dialog.SelectedFormat = dialog.Formats.Single(format => format.Value == AudioExportFormat.Flac);
            dialog.SelectedRange = dialog.Ranges[0];
            dialog.OutputFolder = _folder;
            dialog.FileName = "Demo";
            return true;
        };

        main.ExportAudioCommand.ExecuteAsync(null).GetAwaiter().GetResult();

        Assert.True(File.Exists(Path.Combine(_folder, "Demo.flac")));
        Assert.Equal(AudioExportFormat.Flac, main.AppSettings.Export.Format);
        Assert.NotNull(main.LastExportResult);
        Assert.Equal("Status_ExportedLoudness", main.StatusText);
    }

    [Fact]
    public void MidiImport_AddsTracksWithMatchingInstrumentsAndAdoptsTempo()
    {
        ProjectDocument source = new() { Name = "Quelle", TempoBeatsPerMinute = 96.0, TimeSignatureNumerator = 3, TimeSignatureDenominator = 4 };
        source.Tracks.Add(new TrackDefinition { Name = "Bass", InstrumentKind = InstrumentKind.MonoSynth, PresetIdentifier = "mono.warm-bass", Clips = [new MidiClipDefinition { LengthBeats = 3, Notes = [new NoteDefinition { StartBeat = 0, LengthBeats = 1, NoteNumber = 36 }] }] });
        source.Tracks.Add(new TrackDefinition { Name = "Beat", InstrumentKind = InstrumentKind.DrumMachine, Clips = [new MidiClipDefinition { LengthBeats = 3, Notes = [new NoteDefinition { StartBeat = 0, LengthBeats = 0.25, NoteNumber = 36 }] }] });
        string path = Path.Combine(_folder, "song.mid");
        MidiFileExport.FromProject(source).Save(path);

        AudioRecoveryTests.ImmediateDialogService dialogService = new() { ConfirmResult = true };
        using MainViewModel main = new(
            new AudioRecoveryTests.KeyEchoLocalization(),
            new AudioRecoveryTests.FakeThemeService(),
            new AudioRecoveryTests.FakeAudioOutputService(),
            new AudioRecoveryTests.FakeFileDialogService(),
            dialogService,
            new AudioRecoveryTests.FakeMidiInputService());
        int trackCountBefore = main.Tracks.Count;

        Assert.Equal(2, main.ImportMidiFile(path, keepSounds: false));

        Assert.Equal(trackCountBefore + 2, main.Tracks.Count);
        Assert.Equal(["Bass", "Beat"], main.Tracks.Skip(trackCountBefore).Select(track => track.Name));
        Assert.True(main.Tracks[^1].IsDrumTrack);
        Assert.Equal("96", main.TempoText);
        Assert.Equal("3/4", main.TimeSignatureText);
        Assert.Equal("Status_MidiImported", main.StatusText);
    }

    [Fact]
    public void MidiImport_ReportsBrokenAndEmptyFiles()
    {
        using MainViewModel main = AudioRecoveryTests.CreateMainViewModel(new AudioRecoveryTests.FakeAudioOutputService());
        string broken = Path.Combine(_folder, "broken.mid");
        File.WriteAllBytes(broken, [1, 2, 3, 4, 5]);
        Assert.Equal(0, main.ImportMidiFile(broken));
        Assert.True(main.StatusText.StartsWith("Status_MidiImportFailed", StringComparison.Ordinal));

        string empty = Path.Combine(_folder, "empty.mid");
        MidiFileExport.FromProject(new ProjectDocument()).Save(empty);
        Assert.Equal(0, main.ImportMidiFile(empty));
        Assert.Equal("Status_MidiImportEmpty", main.StatusText);
    }

    [Fact]
    public void MidiExport_WritesProjectAndClip()
    {
        AudioRecoveryTests.FakeFileDialogService fileDialogService = new() { MidiFileToSave = Path.Combine(_folder, "projekt.mid") };
        using MainViewModel main = new(
            new AudioRecoveryTests.KeyEchoLocalization(),
            new AudioRecoveryTests.FakeThemeService(),
            new AudioRecoveryTests.FakeAudioOutputService(),
            fileDialogService,
            new AudioRecoveryTests.ImmediateDialogService(),
            new AudioRecoveryTests.FakeMidiInputService());

        main.ExportMidiCommand.Execute(null);

        MidiImportResult projectFile = MidiFileImport.Load(fileDialogService.MidiFileToSave);
        Assert.True(projectFile.NoteCount > 0);
        Assert.Equal("Status_MidiExported", main.StatusText);

        ClipViewModel clip = main.Tracks.SelectMany(track => track.Clips).First(candidate => !candidate.IsAudio && candidate.Definition.Notes.Count > 0);
        string clipPath = Path.Combine(_folder, "clip.mid");
        Assert.True(main.ExportClipMidi(clip, clipPath));
        Assert.True(MidiFileImport.Load(clipPath).NoteCount > 0);
        Assert.Contains(main.BuildClipMenu(clip), entry => entry.Title == "ClipMenu_ExportMidi");

        // „Schleife über Clip“ setzt die Schleife genau auf den Clip.
        main.BuildClipMenu(clip).First(entry => entry.Title == "ClipMenu_LoopClip").Command!.Execute(null);
        Assert.True(main.IsLoopEnabled);
        Assert.Equal(clip.StartBeat, main.LoopStartBeat, 6);
        Assert.Equal(clip.StartBeat + clip.LengthBeats, main.LoopEndBeat, 6);
    }

    [Theory]
    [InlineData(0, false, InstrumentKind.Keys)]
    [InlineData(5, false, InstrumentKind.Keys)]
    [InlineData(17, false, InstrumentKind.Organ)]
    [InlineData(33, false, InstrumentKind.MonoSynth)]
    [InlineData(48, false, InstrumentKind.FmSynth)]
    [InlineData(81, false, InstrumentKind.MonoSynth)]
    [InlineData(89, false, InstrumentKind.Supersaw)]
    [InlineData(0, true, InstrumentKind.DrumMachine)]
    public void GeneralMidiPrograms_MapToOwnInstruments(int program, bool isDrums, InstrumentKind expected)
        => Assert.Equal(expected, MainViewModel.InstrumentForGeneralMidi(program, isDrums).Kind);

    [Fact]
    public void MidiFiles_AreRecognizedByExtension()
    {
        Assert.True(MainViewModel.IsMidiFile("song.MID"));
        Assert.True(MainViewModel.IsMidiFile("song.midi"));
        Assert.False(MainViewModel.IsMidiFile("song.wav"));
    }

    private ExportViewModel Create(ProjectDocument project, ExportSettings settings, IAudioEncoder? encoder = null)
        => new(project, settings, _folder, new AudioRecoveryTests.KeyEchoLocalization(), new AudioRecoveryTests.FakeFileDialogService(), encoder);

    private sealed class FakeEncoder : IAudioEncoder
    {
        public string Name => "Test";

        public bool CanEncode(AudioExportFormat format) => format == AudioExportFormat.Mp3;

        public void Encode(string sourceWaveFilePath, string outputFilePath, AudioExportOptions options, CancellationToken cancellationToken)
            => File.Copy(sourceWaveFilePath, outputFilePath, overwrite: true);
    }
}

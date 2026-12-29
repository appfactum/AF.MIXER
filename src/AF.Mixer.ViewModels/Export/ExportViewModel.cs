using System.Collections.ObjectModel;
using AF.Mixer.Engine.Export;
using AF.Mixer.Model;
using AF.Mixer.ViewModels.Services;
using AF.Mixer.ViewModels.Settings;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AF.Mixer.ViewModels.Export;

/// <summary>Eine Auswahl im Export-Dialog.</summary>
/// <typeparam name="TValue">Art des Werts.</typeparam>
/// <param name="Value">Wert.</param>
/// <param name="DisplayName">Angezeigter Text.</param>
public sealed record ExportChoice<TValue>(TValue Value, string DisplayName)
{
    /// <inheritdoc />
    public override string ToString() => DisplayName;
}

/// <summary>Bereich eines Exports.</summary>
/// <param name="StartBeat">Anfang (null = Songanfang).</param>
/// <param name="EndBeat">Ende (null = Songende).</param>
/// <param name="DisplayName">Angezeigter Text.</param>
/// <param name="Key">Kennung zum Merken („song“, „loop“, „section:2“).</param>
public sealed record ExportRangeChoice(double? StartBeat, double? EndBeat, string DisplayName, string Key)
{
    /// <inheritdoc />
    public override string ToString() => DisplayName;
}

/// <summary>
/// Dialog „Exportieren“: Format, Auflösung, Abtastrate, Bitrate, Bereich (Song, Schleife, Abschnitt), Lautheitsziel je
/// Plattform, Stems, Titel und Interpret, Zielordner und Dateiname. Für MP3, Ogg Vorbis und Opus zeigt er, womit die
/// Datei entsteht (Windows oder ffmpeg), und lässt den Pfad zu ffmpeg einstellen.
/// </summary>
public sealed class ExportViewModel : ObservableObject
{
    private readonly ILocalizationService _localizationService;
    private readonly IFileDialogService _fileDialogService;
    private readonly IAudioEncoder? _systemEncoder;
    private ExportChoice<AudioExportFormat> _selectedFormat;
    private ExportChoice<WaveSampleFormat>? _selectedSampleFormat;
    private ExportChoice<int>? _selectedSampleRate;
    private ExportChoice<int>? _selectedBitrate;
    private ExportRangeChoice _selectedRange;
    private ExportChoice<string> _selectedNormalization;
    private bool _exportMix = true;
    private bool _exportStems;
    private bool _stemsIncludeMasterEffects;
    private string _title;
    private string _artist;
    private string _outputFolder;
    private string _fileName;
    private string _ffmpegPath;
    private FfmpegAudioEncoder? _ffmpegEncoder;
    private string _ffmpegEncoderPath = string.Empty;

    /// <summary>Erzeugt den Dialog.</summary>
    /// <param name="project">Projekt (Bereiche, Name, Spuren für Stems).</param>
    /// <param name="settings">Zuletzt verwendete Einstellungen (werden bei <see cref="StoreTo"/> übernommen).</param>
    /// <param name="outputFolder">Vorgeschlagener Ordner.</param>
    /// <param name="localizationService">Texte.</param>
    /// <param name="fileDialogService">Ordner- und Programmauswahl.</param>
    /// <param name="systemEncoder">Encoder des Systems (Windows: MP3), null ohne.</param>
    public ExportViewModel(ProjectDocument project, ExportSettings settings, string outputFolder, ILocalizationService localizationService, IFileDialogService fileDialogService, IAudioEncoder? systemEncoder)
    {
        ArgumentNullException.ThrowIfNull(project);
        ArgumentNullException.ThrowIfNull(settings);
        _localizationService = localizationService;
        _fileDialogService = fileDialogService;
        _systemEncoder = systemEncoder;
        _title = project.Name;
        _artist = settings.Artist;
        _outputFolder = outputFolder;
        _fileName = string.IsNullOrWhiteSpace(project.Name) ? "Export" : project.Name.Trim();
        _ffmpegPath = settings.FfmpegPath;
        StemTrackCount = project.Tracks.Count(track => !track.IsMuted && track.Clips.Count > 0);

        Formats =
        [
            new(AudioExportFormat.Wav, Text("Export_FormatWav")),
            new(AudioExportFormat.Aiff, Text("Export_FormatAiff")),
            new(AudioExportFormat.Flac, Text("Export_FormatFlac")),
            new(AudioExportFormat.Mp3, Text("Export_FormatMp3")),
            new(AudioExportFormat.OggVorbis, Text("Export_FormatOgg")),
            new(AudioExportFormat.Opus, Text("Export_FormatOpus")),
        ];
        Ranges = [.. BuildRanges(project, localizationService)];
        Normalizations =
        [
            new(string.Empty, Text("Export_NormalizeNone")),
            .. LoudnessTarget.Presets.Select(target => new ExportChoice<string>(
                target.Key,
                string.Format(Culture, Text("Export_NormalizeFormat"), Text("Export_Target_" + target.Key), FormatDecibels(target.IntegratedLufs), FormatDecibels(target.TruePeakDecibels)))),
        ];

        _selectedFormat = Formats.FirstOrDefault(choice => choice.Value == settings.Format) ?? Formats[0];
        _selectedRange = Ranges.FirstOrDefault(choice => choice.Key == settings.RangeKey) ?? Ranges[0];
        _selectedNormalization = Normalizations.FirstOrDefault(choice => choice.Value == settings.NormalizationKey) ?? Normalizations[0];
        _exportMix = settings.ExportMix || !settings.ExportStems;
        _exportStems = settings.ExportStems;
        _stemsIncludeMasterEffects = settings.StemsIncludeMasterEffects;
        RefreshFormatChoices(settings.SampleFormat, settings.SampleRate, settings.BitrateKilobitsPerSecond);

        BrowseFolderCommand = new RelayCommand(BrowseFolder);
        BrowseFfmpegCommand = new RelayCommand(BrowseFfmpeg);
    }

    /// <summary>Formate.</summary>
    public IReadOnlyList<ExportChoice<AudioExportFormat>> Formats { get; }

    /// <summary>Auflösungen des gewählten Formats.</summary>
    public ObservableCollection<ExportChoice<WaveSampleFormat>> SampleFormats { get; } = [];

    /// <summary>Abtastraten des gewählten Formats.</summary>
    public ObservableCollection<ExportChoice<int>> SampleRates { get; } = [];

    /// <summary>Bitraten des gewählten Formats.</summary>
    public ObservableCollection<ExportChoice<int>> Bitrates { get; } = [];

    /// <summary>Bereiche: Song, Schleife, Abschnitte.</summary>
    public IReadOnlyList<ExportRangeChoice> Ranges { get; }

    /// <summary>Lautheitsziele.</summary>
    public IReadOnlyList<ExportChoice<string>> Normalizations { get; }

    /// <summary>Gewähltes Format.</summary>
    public ExportChoice<AudioExportFormat> SelectedFormat
    {
        get => _selectedFormat;
        set
        {
            if (value is not null && SetProperty(ref _selectedFormat, value))
            {
                RefreshFormatChoices(_selectedSampleFormat?.Value ?? WaveSampleFormat.Pcm24, _selectedSampleRate?.Value ?? 48_000, _selectedBitrate?.Value ?? 256);
                RaiseStateChanged();
            }
        }
    }

    /// <summary>Gewählte Auflösung.</summary>
    public ExportChoice<WaveSampleFormat>? SelectedSampleFormat
    {
        get => _selectedSampleFormat;
        set => SetProperty(ref _selectedSampleFormat, value);
    }

    /// <summary>Gewählte Abtastrate.</summary>
    public ExportChoice<int>? SelectedSampleRate
    {
        get => _selectedSampleRate;
        set => SetProperty(ref _selectedSampleRate, value);
    }

    /// <summary>Gewählte Bitrate.</summary>
    public ExportChoice<int>? SelectedBitrate
    {
        get => _selectedBitrate;
        set => SetProperty(ref _selectedBitrate, value);
    }

    /// <summary>Gewählter Bereich.</summary>
    public ExportRangeChoice SelectedRange
    {
        get => _selectedRange;
        set
        {
            if (value is not null)
            {
                SetProperty(ref _selectedRange, value);
            }
        }
    }

    /// <summary>Gewähltes Lautheitsziel (leere Kennung = keins).</summary>
    public ExportChoice<string> SelectedNormalization
    {
        get => _selectedNormalization;
        set
        {
            if (value is not null && SetProperty(ref _selectedNormalization, value))
            {
                OnPropertyChanged(nameof(NormalizationHint));
            }
        }
    }

    /// <summary>Hinweis zum Lautheitsziel.</summary>
    public string NormalizationHint => _selectedNormalization.Value.Length == 0 ? Text("Export_NormalizeNoneHint") : Text("Export_NormalizeHint");

    /// <summary>Gesamtmix exportieren.</summary>
    public bool ExportMix
    {
        get => _exportMix;
        set
        {
            if (SetProperty(ref _exportMix, value))
            {
                RaiseStateChanged();
            }
        }
    }

    /// <summary>Stems exportieren.</summary>
    public bool ExportStems
    {
        get => _exportStems;
        set
        {
            if (SetProperty(ref _exportStems, value))
            {
                RaiseStateChanged();
            }
        }
    }

    /// <summary>Stems mit Master-Effekten.</summary>
    public bool StemsIncludeMasterEffects
    {
        get => _stemsIncludeMasterEffects;
        set => SetProperty(ref _stemsIncludeMasterEffects, value);
    }

    /// <summary>Spuren, die als Stem exportiert würden.</summary>
    public int StemTrackCount { get; }

    /// <summary>Titel (Metadaten).</summary>
    public string Title
    {
        get => _title;
        set => SetProperty(ref _title, value ?? string.Empty);
    }

    /// <summary>Interpret (Metadaten).</summary>
    public string Artist
    {
        get => _artist;
        set => SetProperty(ref _artist, value ?? string.Empty);
    }

    /// <summary>Zielordner.</summary>
    public string OutputFolder
    {
        get => _outputFolder;
        set
        {
            if (SetProperty(ref _outputFolder, value ?? string.Empty))
            {
                RaiseStateChanged();
            }
        }
    }

    /// <summary>Dateiname ohne Endung.</summary>
    public string FileName
    {
        get => _fileName;
        set
        {
            if (SetProperty(ref _fileName, value ?? string.Empty))
            {
                RaiseStateChanged();
            }
        }
    }

    /// <summary>Pfad zu ffmpeg (Datei oder Ordner; leer = in PATH suchen).</summary>
    public string FfmpegPath
    {
        get => _ffmpegPath;
        set
        {
            if (SetProperty(ref _ffmpegPath, value ?? string.Empty))
            {
                RaiseStateChanged();
            }
        }
    }

    /// <summary>True für WAV, AIFF und FLAC.</summary>
    public bool IsLosslessFormat => !Options().IsCompressed;

    /// <summary>True, wenn eine Abtastrate wählbar ist (nicht bei Opus).</summary>
    public bool IsSampleRateSelectable => _selectedFormat.Value != AudioExportFormat.Opus;

    /// <summary>True für Formate mit Encoder.</summary>
    public bool IsCompressedFormat => Options().IsCompressed;

    /// <summary>True, wenn das gewählte Format geschrieben werden kann.</summary>
    public bool IsFormatAvailable => !IsCompressedFormat || ResolveEncoder() is not null;

    /// <summary>Womit die Datei entsteht oder was fehlt.</summary>
    public string EncoderText
    {
        get
        {
            if (!IsCompressedFormat)
            {
                return string.Empty;
            }

            IAudioEncoder? encoder = ResolveEncoder();
            return encoder is null
                ? Text(_selectedFormat.Value == AudioExportFormat.Mp3 ? "Export_EncoderMissingMp3" : "Export_EncoderMissing")
                : string.Format(Culture, Text("Export_EncoderUsed"), encoder.Name);
        }
    }

    /// <summary>Was entsteht („Song.flac“, „+ 5 Stems“).</summary>
    public string SummaryText
    {
        get
        {
            string extension = AudioExportOptions.ExtensionOf(_selectedFormat.Value);
            List<string> parts = [];
            if (_exportMix)
            {
                parts.Add(_fileName.Trim() + extension);
            }

            if (_exportStems)
            {
                parts.Add(string.Format(Culture, Text("Export_StemCount"), StemTrackCount));
            }

            return parts.Count == 0 ? Text("Export_NothingSelected") : string.Join(" + ", parts);
        }
    }

    /// <summary>True, wenn exportiert werden kann.</summary>
    public bool CanExport => IsFormatAvailable
                             && (_exportMix || (_exportStems && StemTrackCount > 0))
                             && !string.IsNullOrWhiteSpace(_outputFolder)
                             && !string.IsNullOrWhiteSpace(_fileName);

    /// <summary>Ordner wählen.</summary>
    public IRelayCommand BrowseFolderCommand { get; }

    /// <summary>ffmpeg wählen.</summary>
    public IRelayCommand BrowseFfmpegCommand { get; }

    private CultureInfo Culture => _localizationService.CurrentCulture;

    /// <summary>Einstellungen für den Export.</summary>
    public AudioExportOptions Options() => new()
    {
        Format = _selectedFormat.Value,
        SampleFormat = _selectedSampleFormat?.Value ?? WaveSampleFormat.Pcm24,
        SampleRate = _selectedFormat.Value == AudioExportFormat.Opus ? 48_000 : _selectedSampleRate?.Value ?? 48_000,
        BitrateKilobitsPerSecond = _selectedBitrate?.Value ?? 256,
        StartBeat = _selectedRange.StartBeat,
        EndBeat = _selectedRange.EndBeat,
        Normalization = LoudnessTarget.Find(_selectedNormalization.Value),
        ExportMix = _exportMix,
        ExportStems = _exportStems,
        StemsIncludeMasterEffects = _stemsIncludeMasterEffects,
        Title = _title.Trim(),
        Artist = _artist.Trim(),
    };

    /// <summary>Encoder für das gewählte Format (zuerst der des Systems, dann ffmpeg); null, wenn keiner es kann.</summary>
    public IAudioEncoder? ResolveEncoder()
    {
        AudioExportFormat format = _selectedFormat.Value;
        if (_systemEncoder?.CanEncode(format) == true)
        {
            return _systemEncoder;
        }

        string? executable = FfmpegAudioEncoder.FindExecutable(_ffmpegPath);
        if (executable is null)
        {
            return null;
        }

        if (_ffmpegEncoder is null || !string.Equals(_ffmpegEncoderPath, executable, StringComparison.Ordinal))
        {
            _ffmpegEncoder = new FfmpegAudioEncoder(executable);
            _ffmpegEncoderPath = executable;
        }

        return _ffmpegEncoder.CanEncode(format) ? _ffmpegEncoder : null;
    }

    /// <summary>Merkt die Auswahl für das nächste Mal.</summary>
    public void StoreTo(ExportSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        settings.Format = _selectedFormat.Value;
        settings.SampleFormat = _selectedSampleFormat?.Value ?? settings.SampleFormat;
        settings.SampleRate = _selectedSampleRate?.Value ?? settings.SampleRate;
        settings.BitrateKilobitsPerSecond = _selectedBitrate?.Value ?? settings.BitrateKilobitsPerSecond;
        settings.RangeKey = _selectedRange.Key;
        settings.NormalizationKey = _selectedNormalization.Value;
        settings.ExportMix = _exportMix;
        settings.ExportStems = _exportStems;
        settings.StemsIncludeMasterEffects = _stemsIncludeMasterEffects;
        settings.Artist = _artist.Trim();
        settings.FfmpegPath = _ffmpegPath.Trim();
    }

    /// <summary>Bereiche eines Songs: alles, die Schleife, jeder Abschnitt.</summary>
    internal static IEnumerable<ExportRangeChoice> BuildRanges(ProjectDocument project, ILocalizationService localizationService)
    {
        CultureInfo culture = localizationService.CurrentCulture;
        yield return new ExportRangeChoice(null, null, localizationService["Export_RangeSong"], "song");
        if (project.LoopEndBeat > project.LoopStartBeat + 1e-6)
        {
            MeterMap meter = MeterMap.FromProject(project);
            yield return new ExportRangeChoice(
                project.LoopStartBeat,
                project.LoopEndBeat,
                string.Format(culture, localizationService["Export_RangeLoop"], meter.BarAtBeat(project.LoopStartBeat) + 1, meter.BarAtBeat(project.LoopEndBeat - 1e-6) + 1),
                "loop");
        }

        for (int sectionIndex = 0; sectionIndex < project.Sections.Count; sectionIndex++)
        {
            SongSection section = project.Sections[sectionIndex];
            string name = section.CustomName.Length > 0 ? section.CustomName : localizationService["Section_" + section.KindKey];
            yield return new ExportRangeChoice(section.StartBeat, section.StartBeat + section.LengthBeats, string.Format(culture, localizationService["Export_RangeSection"], name), "section:" + sectionIndex.ToString(CultureInfo.InvariantCulture));
        }
    }

    private void RefreshFormatChoices(WaveSampleFormat preferredSampleFormat, int preferredSampleRate, int preferredBitrate)
    {
        AudioExportFormat format = _selectedFormat.Value;
        SampleFormats.Clear();
        SampleFormats.Add(new(WaveSampleFormat.Pcm16, Text("Export_Bits16")));
        SampleFormats.Add(new(WaveSampleFormat.Pcm24, Text("Export_Bits24")));
        if (format == AudioExportFormat.Wav)
        {
            SampleFormats.Add(new(WaveSampleFormat.IeeeFloat32Bit, Text("Export_Bits32Float")));
        }

        SelectedSampleFormat = SampleFormats.FirstOrDefault(choice => choice.Value == preferredSampleFormat) ?? SampleFormats[1];

        int[] rates = format is AudioExportFormat.Mp3 ? [44_100, 48_000] : [44_100, 48_000, 88_200, 96_000];
        SampleRates.Clear();
        foreach (int rate in rates)
        {
            SampleRates.Add(new(rate, (rate / 1000.0).ToString("0.#", Culture) + " kHz"));
        }

        SelectedSampleRate = SampleRates.FirstOrDefault(choice => choice.Value == preferredSampleRate) ?? SampleRates.First(choice => choice.Value == 48_000);

        int[] bitrates = format switch
        {
            AudioExportFormat.Opus => [96, 128, 160, 192, 256],
            AudioExportFormat.OggVorbis => [128, 192, 256, 320],
            _ => [128, 192, 256, 320],
        };
        Bitrates.Clear();
        foreach (int bitrate in bitrates)
        {
            Bitrates.Add(new(bitrate, bitrate.ToString(Culture) + " kbit/s"));
        }

        SelectedBitrate = Bitrates.FirstOrDefault(choice => choice.Value == preferredBitrate)
                          ?? Bitrates.MinBy(choice => Math.Abs(choice.Value - preferredBitrate));
    }

    private void BrowseFolder()
    {
        if (_fileDialogService.ShowFolderDialog(Text("Export_ChooseFolder"), _outputFolder) is string folder)
        {
            OutputFolder = folder;
        }
    }

    private void BrowseFfmpeg()
    {
        if (_fileDialogService.ShowOpenProgramDialog(Text("Export_ChooseFfmpeg")) is string path)
        {
            FfmpegPath = path;
        }
    }

    private void RaiseStateChanged()
    {
        OnPropertyChanged(nameof(IsLosslessFormat));
        OnPropertyChanged(nameof(IsCompressedFormat));
        OnPropertyChanged(nameof(IsSampleRateSelectable));
        OnPropertyChanged(nameof(IsFormatAvailable));
        OnPropertyChanged(nameof(EncoderText));
        OnPropertyChanged(nameof(SummaryText));
        OnPropertyChanged(nameof(CanExport));
    }

    private string Text(string key) => _localizationService[key];

    private string FormatDecibels(double value) => value.ToString("0.#", Culture).Replace("-", "−", StringComparison.Ordinal);
}

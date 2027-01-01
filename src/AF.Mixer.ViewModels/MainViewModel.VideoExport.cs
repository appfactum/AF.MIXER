using AF.Mixer.Engine.Export;
using AF.Mixer.Model;
using AF.Mixer.ViewModels.Rondo;
using AF.Mixer.ViewModels.Visualizer;
using CommunityToolkit.Mvvm.Input;

namespace AF.Mixer.ViewModels;

/// <summary>Song als Video: Visualizer und Ton in einer MP4-Datei, immer in Full HD.</summary>
public sealed partial class MainViewModel
{
    private const int VideoWidth = 1_920;
    private const int VideoHeight = 1_080;

    /// <summary>Fragt nach dem Speicherort und schreibt das Video.</summary>
    public IAsyncRelayCommand ExportVideoCommand => field ??= new AsyncRelayCommand(exportVideoAsync);

    /// <summary>Zeigt im Visualizer den Reiter „Video“: Dort stehen Bereich und Einstellungen vor dem Export.</summary>
    public IRelayCommand ShowVideoExportCommand => field ??= new RelayCommand(() =>
    {
        Visualizer.PanelTab = VisualizerPanelTab.Video;
        ActiveView = WorkspaceView.Visualizer;
    });

    /// <summary>Encoder des Systems; ohne ihn hilft ein installiertes ffmpeg.</summary>
    internal IVideoEncoder VideoEncoder { get; set; } = OperatingSystem.IsMacOS() ? new AvFoundationVideoEncoder() : new MediaFoundationVideoEncoder();

    /// <summary>Bilder je Sekunde (wird gemerkt).</summary>
    internal int VideoFramesPerSecond
    {
        get => _settings.Export.VideoFramesPerSecond > 30 ? 60 : 30;
        set
        {
            _settings.Export.VideoFramesPerSecond = value;
            SaveSettings();
        }
    }

    /// <summary>True: Das Video blendet am Ende nach Schwarz (wird gemerkt).</summary>
    internal bool FadesOutVideo
    {
        get => _settings.Export.VideoFadesOut;
        set
        {
            _settings.Export.VideoFadesOut = value;
            SaveSettings();
        }
    }

    /// <summary>Breite des Einstellbereichs im Visualizer (wird gemerkt).</summary>
    internal double VisualizerPanelWidth
    {
        get => _settings.VisualizerPanelWidth;
        set
        {
            _settings.VisualizerPanelWidth = value;
            SaveSettings();
        }
    }

    /// <summary>Bereiche, aus denen ein Video entstehen kann: Song, Schleife, Abschnitte.</summary>
    internal IReadOnlyList<Export.ExportRangeChoice> VideoRanges() => _project is null ? [] : [.. Export.ExportViewModel.BuildRanges(_project, _localizationService)];

    /// <summary>Schreibt das Video mit fertigen Einstellungen (Dialog, Tests).</summary>
    internal async Task RunVideoExportAsync(string outputFilePath, VideoFormat format, bool usesGraphicsCard = true)
    {
        _rondo?.CommitPendingEdit();
        RondoConductor.UpdateIfNeeded();
        ProjectDocument projectSnapshot = ProjectSerializer.FromJson(ProjectSerializer.ToJson(_project));

        // Die Schleife kann sich seit der Auswahl verschoben haben.
        Visualizer.RefreshVideoRanges();
        VideoExportRequest request = new(outputFilePath, format, Visualizer.VideoRange?.StartBeat, Visualizer.VideoRange?.EndBeat, FadesOutVideo);
        string ffmpegPath = _settings.Export.FfmpegPath;
        using CancellationTokenSource exportCancellation = new();
        _exportCancellation = exportCancellation;
        IsExporting = true;
        ExportProgress = 0.0;
        StatusText = _localizationService["Status_ExportingVideo"];
        Progress<VideoExportProgress> progress = new(showVideoProgress);
        try
        {
            // Ein eigener Thread: Der Zeichenkontext der Grafikkarte gehört dem Thread, der ihn anlegt.
            TimeSpan duration = await Task.Factory.StartNew(
                () =>
                {
                    Thread.CurrentThread.Priority = ThreadPriority.BelowNormal;
                    IVideoEncoder encoder = VideoEncoder.IsAvailable ? VideoEncoder
                        : FfmpegAudioEncoder.FindExecutable(ffmpegPath) is string executablePath ? new FfmpegVideoEncoder(executablePath)
                        : throw new NotSupportedException(_localizationService["Visualizer_NoVideoEncoder"]);
                    return VisualizerVideoExporter.Export(projectSnapshot, request, encoder, usesGraphicsCard, progress, ResolveAudioPath, exportCancellation.Token);
                },
                exportCancellation.Token,
                TaskCreationOptions.LongRunning,
                TaskScheduler.Default).ConfigureAwait(true);
            IsExporting = false;
            StatusText = string.Format(_localizationService.CurrentCulture, _localizationService["Status_VideoExported"], Path.GetFileName(outputFilePath), duration.ToString(@"m\:ss", _localizationService.CurrentCulture));
            _fileDialogService.ShowInFileExplorer(outputFilePath);
        }
        catch (OperationCanceledException)
        {
            IsExporting = false;
            StatusText = _localizationService["Status_ExportCancelled"];
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidDataException or NotSupportedException)
        {
            IsExporting = false;
            StatusText = _localizationService["Status_ExportFailed"] + " " + exception.Message;
            _dialogService.ShowMessage(_localizationService["Visualizer_ExportVideo"], _localizationService["Status_ExportFailed"] + Environment.NewLine + exception.Message);
        }
        finally
        {
            _exportCancellation = null;
            IsExporting = false;
        }
    }

    private async Task exportVideoAsync()
    {
        if (IsExporting)
        {
            return;
        }

        string folder = Projects.ProjectFolders.ExportFolder(_project, _projectFilePath) ?? Environment.GetFolderPath(Environment.SpecialFolder.MyVideos);
        if (_fileDialogService.ShowSaveVideoFileDialog(_project.Name, folder) is string outputFilePath)
        {
            await RunVideoExportAsync(outputFilePath, new VideoFormat(VideoWidth, VideoHeight, VideoFramesPerSecond)).ConfigureAwait(true);
        }
    }

    private void showVideoProgress(VideoExportProgress progress)
    {
        // Nachzügler nach dem Ende nicht mehr anzeigen.
        if (!IsExporting)
        {
            return;
        }

        ExportProgress = progress.Share;
        CultureInfo culture = _localizationService.CurrentCulture;
        string percent = (progress.Share * 100.0).ToString("0", culture);
        StatusText = progress.Remaining is TimeSpan remaining
            ? string.Format(culture, _localizationService["Status_VideoRemaining"], percent, remaining.TotalMinutes >= 1.0 ? Math.Ceiling(remaining.TotalMinutes).ToString("0", culture) + " min" : Math.Ceiling(remaining.TotalSeconds).ToString("0", culture) + " s")
            : string.Format(culture, _localizationService["Status_VideoProgress"], percent);
    }
}

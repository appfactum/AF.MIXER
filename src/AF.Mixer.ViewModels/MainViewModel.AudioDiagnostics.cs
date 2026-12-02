using System.Diagnostics;
using System.Globalization;
using System.Windows.Input;
using AF.Mixer.Engine.Playback;
using CommunityToolkit.Mvvm.Input;

namespace AF.Mixer.ViewModels;

/// <summary>
/// Audio-Diagnose (Einstellungen › Audio): zeigt, wie knapp die Audioberechnung ist und woran es liegt – Rechenlast mit
/// Spitzen, Aussetzer, Pünktlichkeit des Audio-Threads, Speicherbereinigung und die teuersten Spuren.
/// </summary>
public sealed partial class MainViewModel
{
    private const int CostlyTrackCount = 4;

    private string _audioDiagnosticsText = string.Empty;
    private int _diagnosticsCollectionBaseline = GC.CollectionCount(0);
    private int _diagnosticsFullCollectionBaseline = GC.CollectionCount(2);
    private TimeSpan _diagnosticsPauseBaseline = GC.GetTotalPauseDuration();
    private ICommand? _resetAudioDiagnosticsCommand;
    private int _announcedDuckCount;

    /// <summary>Mehrzeiliger Text der Audio-Diagnose.</summary>
    public string AudioDiagnosticsText
    {
        get => _audioDiagnosticsText;
        private set => SetProperty(ref _audioDiagnosticsText, value);
    }

    /// <summary>Setzt Zähler und Höchstwerte der Audio-Diagnose zurück.</summary>
    public ICommand ResetAudioDiagnosticsCommand => _resetAudioDiagnosticsCommand ??= new RelayCommand(ResetAudioDiagnostics);

    private void ResetAudioDiagnostics()
    {
        _playbackEngine?.Performance.ResetStatistics();
        _playbackEngine?.MonitorProtection.ResetCounts();
        _announcedDuckCount = 0;
        _doctorDropoutBaseline = -1;
        _diagnosticsCollectionBaseline = GC.CollectionCount(0);
        _diagnosticsFullCollectionBaseline = GC.CollectionCount(2);
        _diagnosticsPauseBaseline = GC.GetTotalPauseDuration();
        RefreshAudioDiagnostics();
    }

    // Im Takt der Leistungsanzeige (rund zweimal je Sekunde).
    private void RefreshAudioDiagnostics()
    {
        if (_playbackEngine is not { } engine)
        {
            return;
        }

        CultureInfo culture = _localizationService.CurrentCulture;
        PerformanceMonitor performance = engine.Performance;

        // Abhörschutz: Einstellung übernehmen und melden, wenn er wegen extremem Pegel gedämpft hat.
        MonitorProtector protection = engine.MonitorProtection;
        engine.IsMonitorProtectionEnabled = _settings.IsMonitorProtectionEnabled;
        int duckCount = protection.DuckCount;
        if (duckCount > _announcedDuckCount)
        {
            StatusText = _localizationService["Status_MonitorProtectionDucked"];
        }

        _announcedDuckCount = duckCount;
        int bufferSize = _audioOutputService.ActiveBufferSize;
        double bufferMilliseconds = bufferSize > 0 && engine.SampleRate > 0 ? bufferSize * 1_000.0 / engine.SampleRate : 0.0;
        List<string> lines =
        [
            string.Format(culture, _localizationService["Diagnostics_Load"], performance.AverageLoad * 100.0, performance.HighestLoad * 100.0, bufferMilliseconds),
            string.Format(culture, _localizationService["Diagnostics_Dropouts"], performance.OverloadCount, performance.LateCallbackCount, performance.HighestLatenessSeconds * 1_000.0),
            string.Format(
                culture,
                _localizationService["Diagnostics_Memory"],
                GC.CollectionCount(0) - _diagnosticsCollectionBaseline,
                GC.CollectionCount(2) - _diagnosticsFullCollectionBaseline,
                (GC.GetTotalPauseDuration() - _diagnosticsPauseBaseline).TotalMilliseconds),
        ];

        lines.Add(_settings.IsMonitorProtectionEnabled
            ? string.Format(culture, _localizationService["Diagnostics_Protection"], protection.LimitCount, duckCount, protection.InvalidCount)
            : _localizationService["Diagnostics_ProtectionOff"]);

        // Teuerste Spuren: längste Rechenzeit eines Blocks seit der letzten Anzeige (Instrument, Audio und Kanalzug zusammen).
        List<(string Name, double Milliseconds)> costs = [];
        foreach (TrackRuntime track in engine.Tracks)
        {
            long ticks = track.InstrumentNode.TakePeakProcessingTicks() + track.ChannelStrip.TakePeakProcessingTicks() + (track.AudioNode?.TakePeakProcessingTicks() ?? 0);
            costs.Add((track.Definition.Name, ticks * 1_000.0 / Stopwatch.Frequency));
        }

        costs.Sort((first, second) => second.Milliseconds.CompareTo(first.Milliseconds));
        string costly = string.Join(" · ", costs.Take(CostlyTrackCount).Where(cost => cost.Milliseconds >= 0.005)
            .Select(cost => string.Format(culture, _localizationService["Diagnostics_TrackCost"], cost.Name, cost.Milliseconds)));
        if (costly.Length > 0)
        {
            lines.Add(_localizationService["Diagnostics_CostlyTracks"] + " " + costly);
        }

        AudioDiagnosticsText = string.Join(Environment.NewLine, lines);
    }
}

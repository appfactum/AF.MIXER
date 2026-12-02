using AF.Mixer.Engine.Audio;
using AF.Mixer.Engine.Playback;
using AF.Mixer.ViewModels.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AF.Mixer.ViewModels.Recording;

/// <summary>
/// „Latenz messen“ (Ersteinrichtung und Einstellungen): Kabel vom Ausgang zum Eingang, fünf Pulse, Ergebnis in ms. Das
/// Ergebnis wird als Aufnahme-Feinabgleich übernommen, damit Aufnahmen genau auf dem Takt liegen.
/// </summary>
public sealed class LatencyMeasurementViewModel : ObservableObject
{
    private readonly Func<PlaybackEngine?> _engine;
    private readonly Func<double> _currentOffsetMilliseconds;
    private readonly Action<double> _applyOffsetMilliseconds;
    private readonly ILocalizationService _localizationService;
    private LatencyProbe? _probe;
    private string _resultText = string.Empty;
    private bool _isRunning;
    private double _progress;

    /// <summary>Erzeugt die Messung.</summary>
    public LatencyMeasurementViewModel(Func<PlaybackEngine?> engine, Func<double> currentOffsetMilliseconds, Action<double> applyOffsetMilliseconds, ILocalizationService localizationService)
    {
        _engine = engine;
        _currentOffsetMilliseconds = currentOffsetMilliseconds;
        _applyOffsetMilliseconds = applyOffsetMilliseconds;
        _localizationService = localizationService;
        StartCommand = new RelayCommand(Start, () => !_isRunning);
    }

    /// <summary>Messung starten.</summary>
    public IRelayCommand StartCommand { get; }

    /// <summary>True während der Messung.</summary>
    public bool IsRunning
    {
        get => _isRunning;
        private set
        {
            if (SetProperty(ref _isRunning, value))
            {
                StartCommand.NotifyCanExecuteChanged();
            }
        }
    }

    /// <summary>Fortschritt 0 … 1.</summary>
    public double Progress
    {
        get => _progress;
        private set => SetProperty(ref _progress, value);
    }

    /// <summary>Ergebnis oder Hinweis.</summary>
    public string ResultText
    {
        get => _resultText;
        private set => SetProperty(ref _resultText, value);
    }

    /// <summary>Pro Bild: Fortschritt und Ergebnis übernehmen.</summary>
    public void Refresh()
    {
        if (_probe is not LatencyProbe probe || !_isRunning)
        {
            return;
        }

        Progress = probe.Progress;
        if (!probe.IsFinished)
        {
            return;
        }

        IsRunning = false;
        PlaybackEngine? engine = _engine();
        engine?.StopLatencyMeasurement();
        if (probe.State == LatencyProbeState.Succeeded && engine is not null)
        {
            // Der Ausgleich ohne Feinabgleich, dann der Unterschied zur Messung als neuer Feinabgleich.
            double assumedMilliseconds = (engine.RecordingLatencyFrames * 1000.0 / engine.SampleRate) - _currentOffsetMilliseconds();
            double offset = Math.Clamp(Math.Round(probe.RoundTripMilliseconds - assumedMilliseconds), -200.0, 200.0);
            _applyOffsetMilliseconds(offset);
            ResultText = string.Format(
                _localizationService.CurrentCulture,
                _localizationService["Latency_Result"],
                probe.RoundTripMilliseconds.ToString("0.0", _localizationService.CurrentCulture),
                (offset > 0 ? "+" : string.Empty) + offset.ToString("0", _localizationService.CurrentCulture));
        }
        else
        {
            ResultText = _localizationService["Latency_Failed"];
        }
    }

    private void Start()
    {
        if (_engine() is not PlaybackEngine engine)
        {
            return;
        }

        if (engine.LiveInput.ChannelCount == 0)
        {
            ResultText = _localizationService["Latency_NoInput"];
            return;
        }

        if (engine.IsPlaying)
        {
            engine.Stop();
        }

        _probe = engine.StartLatencyMeasurement();
        Progress = 0;
        ResultText = _localizationService["Latency_Running"];
        IsRunning = true;
    }
}

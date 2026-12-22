using AF.Mixer.Engine.Playback;
using AF.Mixer.ViewModels.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AF.Mixer.ViewModels;

/// <summary>Master-Kanal: Gesamtlautstärke, Stereo-Pegel und Übersteuerungsanzeige.</summary>
public sealed class MasterChannelViewModel : ObservableObject, IDisposable
{
    private readonly PlaybackEngine _playbackEngine;
    private readonly ILocalizationService _localizationService;
    private readonly EventHandler _cultureChangedHandler;
    private double _meterLeftPosition;
    private double _meterRightPosition;
    private bool _hasClipped;
    private double _shortTermLufs = -70.0;
    private double _integratedLufs = -70.0;
    private double _momentaryLufs = -70.0;
    private double _truePeakDecibels = -120.0;
    private double _correlation;
    private double _stereoWidth;
    private double _loudnessTargetLufs = -14.0;

    /// <summary>Erzeugt den Master-Kanal.</summary>
    public MasterChannelViewModel(PlaybackEngine playbackEngine, ILocalizationService localizationService)
    {
        _playbackEngine = playbackEngine;
        _localizationService = localizationService;
        ResetClipIndicatorCommand = new RelayCommand(() =>
        {
            _playbackEngine.Master.Meter.ResetClipIndicator();
            HasClipped = false;
        });
        ResetLoudnessCommand = new RelayCommand(() => _playbackEngine.Master.Loudness.RequestReset());
        _cultureChangedHandler = (_, _) =>
        {
            OnPropertyChanged(nameof(VolumeText));
            RaiseLoudnessTexts();
        };
        _localizationService.CultureChanged += _cultureChangedHandler;
    }

    /// <summary>Meldet sich von der Sprachumschaltung ab.</summary>
    public void Dispose() => _localizationService.CultureChanged -= _cultureChangedHandler;

    /// <summary>Setzt die Übersteuerungsanzeige zurück.</summary>
    public IRelayCommand ResetClipIndicatorCommand { get; }

    /// <summary>Automation (vom Hauptfenster gesetzt).</summary>
    public Automation.AutomationHub? Automation { get; set; }

    /// <summary>Master-Lautstärke in dB.</summary>
    public double VolumeDecibels
    {
        get => Automation?.AutomatedValue(Model.RoutingKeys.Master, Model.RoutingKeys.Volume) ?? _playbackEngine.Master.VolumeDecibels;
        set
        {
            if (Math.Abs(_playbackEngine.Master.VolumeDecibels - value) < 0.001)
            {
                return;
            }

            if (Automation?.HandleControlChange(Model.RoutingKeys.Master, Model.RoutingKeys.Volume, value) is ViewModels.Automation.AutomationControlResult.Locked or ViewModels.Automation.AutomationControlResult.Trimmed)
            {
                OnPropertyChanged();
                OnPropertyChanged(nameof(VolumeText));
                return;
            }

            _playbackEngine.Master.VolumeDecibels = value;
            _playbackEngine.Project.MasterVolumeDecibels = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(VolumeText));
        }
    }

    /// <summary>Lautstärke als Text.</summary>
    public string VolumeText => DisplayFormat.Decibels(VolumeDecibels, _localizationService.CurrentCulture);

    /// <summary>Pegel links 0 bis 1.</summary>
    public double MeterLeftPosition
    {
        get => _meterLeftPosition;
        private set => SetProperty(ref _meterLeftPosition, value);
    }

    /// <summary>Pegel rechts 0 bis 1.</summary>
    public double MeterRightPosition
    {
        get => _meterRightPosition;
        private set => SetProperty(ref _meterRightPosition, value);
    }

    /// <summary>True, wenn seit dem letzten Zurücksetzen 0 dBFS überschritten wurde.</summary>
    public bool HasClipped
    {
        get => _hasClipped;
        private set => SetProperty(ref _hasClipped, value);
    }

    /// <summary>Übernimmt die Pegel aus der Engine.</summary>
    /// <summary>Setzt die Lautheitsmessung (integriert, True Peak) zurück.</summary>
    public IRelayCommand ResetLoudnessCommand { get; }

    /// <summary>Kurzzeit-Lautheit (3 s) in LUFS.</summary>
    public double ShortTermLufs => _shortTermLufs;

    /// <summary>Momentan-Lautheit (400 ms) in LUFS.</summary>
    public double MomentaryLufs => _momentaryLufs;

    /// <summary>Integrierte Lautheit seit dem Start der Messung in LUFS.</summary>
    public double IntegratedLufs => _integratedLufs;

    /// <summary>Höchster True Peak in dBTP.</summary>
    public double TruePeakDecibels => _truePeakDecibels;

    /// <summary>Phasenkorrelation −1 … +1.</summary>
    public double Correlation => _correlation;

    /// <summary>Stereobreite 0 … 1.</summary>
    public double StereoWidth => _stereoWidth;

    /// <summary>Lautheitsziel (Einstellungen, Standard −14 LUFS).</summary>
    public double LoudnessTargetLufs
    {
        get => _loudnessTargetLufs;
        set
        {
            if (SetProperty(ref _loudnessTargetLufs, value))
            {
                RaiseLoudnessTexts();
            }
        }
    }

    /// <summary>Kurzzeit-Lautheit als Text („−14,2 LUFS“).</summary>
    public string ShortTermLufsText => FormatLufs(_shortTermLufs);

    /// <summary>Integrierte Lautheit als Text.</summary>
    public string IntegratedLufsText => FormatLufs(_integratedLufs);

    /// <summary>Momentan-Lautheit als Text.</summary>
    public string MomentaryLufsText => FormatLufs(_momentaryLufs);

    /// <summary>True Peak als Text („−0,8 dBTP“).</summary>
    public string TruePeakText => _truePeakDecibels <= -119.0
        ? "−∞ dBTP"
        : _truePeakDecibels.ToString("+0.0;−0.0;0.0", _localizationService.CurrentCulture) + " dBTP";

    /// <summary>Lautheitsziel als Text („Ziel −14 LUFS“).</summary>
    public string LoudnessTargetText => _localizationService["Loudness_Target"] + " " + FormatLufs(_loudnessTargetLufs);

    /// <summary>Position der Kurzzeit-Lautheit auf der Skala −40 … 0 LUFS (0 … 1).</summary>
    public double ShortTermLufsPosition => Math.Clamp((_shortTermLufs + 40.0) / 40.0, 0.0, 1.0);

    /// <summary>Position des Ziels auf derselben Skala.</summary>
    public double LoudnessTargetPosition => Math.Clamp((_loudnessTargetLufs + 40.0) / 40.0, 0.0, 1.0);

    /// <summary>True, wenn der True Peak über −1 dBTP liegt (Streaming-Empfehlung).</summary>
    public bool IsTruePeakTooHigh => _truePeakDecibels > -1.0;

    /// <summary>Formatiert einen LUFS-Wert.</summary>
    public string FormatLufs(double lufs) => lufs <= -69.9
        ? "−∞ LUFS"
        : lufs.ToString("0.0;−0.0;0.0", _localizationService.CurrentCulture) + " LUFS";

    /// <summary>Übernimmt die Lautheitswerte aus der Engine.</summary>
    public void RefreshLoudness()
    {
        Dsp.Analysis.LoudnessMeter loudness = _playbackEngine.Master.Loudness;
        bool hasChanged = UpdateValue(ref _shortTermLufs, loudness.ShortTermLufs, 0.05)
            | UpdateValue(ref _integratedLufs, loudness.IntegratedLufs, 0.05)
            | UpdateValue(ref _momentaryLufs, loudness.MomentaryLufs, 0.05)
            | UpdateValue(ref _truePeakDecibels, loudness.MaximumTruePeakDecibels, 0.05)
            | UpdateValue(ref _correlation, loudness.Correlation, 0.01)
            | UpdateValue(ref _stereoWidth, loudness.StereoWidth, 0.01);
        if (hasChanged)
        {
            RaiseLoudnessTexts();
        }
    }

    private static bool UpdateValue(ref double field, double newValue, double tolerance)
    {
        if (Math.Abs(field - newValue) < tolerance)
        {
            return false;
        }

        field = newValue;
        return true;
    }

    private void RaiseLoudnessTexts()
    {
        OnPropertyChanged(nameof(ShortTermLufs));
        OnPropertyChanged(nameof(MomentaryLufs));
        OnPropertyChanged(nameof(IntegratedLufs));
        OnPropertyChanged(nameof(TruePeakDecibels));
        OnPropertyChanged(nameof(Correlation));
        OnPropertyChanged(nameof(StereoWidth));
        OnPropertyChanged(nameof(ShortTermLufsText));
        OnPropertyChanged(nameof(IntegratedLufsText));
        OnPropertyChanged(nameof(MomentaryLufsText));
        OnPropertyChanged(nameof(TruePeakText));
        OnPropertyChanged(nameof(LoudnessTargetText));
        OnPropertyChanged(nameof(ShortTermLufsPosition));
        OnPropertyChanged(nameof(LoudnessTargetPosition));
        OnPropertyChanged(nameof(IsTruePeakTooHigh));
    }

    /// <summary>Spitzenpegel seit dem Zurücksetzen (Zahl im Kanalzug, Marke in der Pegelanzeige, Übersteuerung).</summary>
    public ChannelPeakHold Peak => _peakHold ??= new ChannelPeakHold(_playbackEngine.Master.Meter, () => _localizationService.CurrentCulture);
    private ChannelPeakHold? _peakHold;

    public void RefreshMeter()
    {
        Peak.Refresh(global::AF.Mixer.ViewModels.Film.FilmClock.Now);
        if (Automation?.AutomatedValue(Model.RoutingKeys.Master, Model.RoutingKeys.Volume) is not null)
        {
            OnPropertyChanged(nameof(VolumeDecibels));
            OnPropertyChanged(nameof(VolumeText));
        }

        MeterLeftPosition = MeterScale.ToDisplayPosition(_playbackEngine.Master.Meter.LeftPeak);
        MeterRightPosition = MeterScale.ToDisplayPosition(_playbackEngine.Master.Meter.RightPeak);
        HasClipped = _playbackEngine.Master.Meter.HasClipped;
        RefreshLoudness();
    }
}

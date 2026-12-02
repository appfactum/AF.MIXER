using AF.Mixer.Engine.Audio;
using AF.Mixer.Engine.Playback;
using AF.Mixer.Model;
using AF.Mixer.ViewModels.Services;
using CommunityToolkit.Mvvm.Input;

namespace AF.Mixer.ViewModels.Recording;

/// <summary>Pegelleiste unten (großer Pegel, Spitze, Urteil in Worten) und „Probe 5 s“.</summary>
public sealed partial class RecordingWindowViewModel
{
    /// <summary>Länge der Probe in Sekunden.</summary>
    public const double ProbeSeconds = 5.0;

    private const double RecentHoldSeconds = 3.0;
    private const double SessionPeakInterval = 0.1;
    private const double DetailRefreshInterval = 0.5;

    private readonly RecordingMeterBallistics _leftMeter = new();
    private readonly RecordingMeterBallistics _rightMeter = new();
    private IReadOnlyDictionary<int, float> _sessionPeaks = new Dictionary<int, float>();
    private double _sessionPeakAge = SessionPeakInterval;
    private double _detailAge;
    private double _heldPeakDecibels = RecordingMeterScale.FloorDecibels - 1;
    private double _recentPeakDecibels = RecordingMeterScale.FloorDecibels - 1;
    private double _recentAge;
    private double _silentSeconds;
    private double _listenedSeconds;
    private ProbeTap? _probe;
    private ProbeState _probeState;
    private double _probePlaybackSeconds;
    private string _lastStatusSignature = string.Empty;

    private enum ProbeState
    {
        Idle,
        Recording,
        Playing,
    }

    /// <summary>Angezeigter Pegel links (0 … 1).</summary>
    public double MeterLeft => _leftMeter.Position;

    /// <summary>Angezeigter Pegel rechts (0 … 1).</summary>
    public double MeterRight => _rightMeter.Position;

    /// <summary>Gehaltene Spitze links (0 … 1).</summary>
    public double MeterHoldLeft => _leftMeter.HoldPosition;

    /// <summary>Gehaltene Spitze rechts (0 … 1).</summary>
    public double MeterHoldRight => _rightMeter.HoldPosition;

    /// <summary>Linker Rand des Zielbereichs (0 … 1).</summary>
    public static double TargetStart => RecordingMeterScale.ToPosition(RecordingMeterScale.TargetLowDecibels);

    /// <summary>Breite des Zielbereichs (0 … 1).</summary>
    public static double TargetWidth => RecordingMeterScale.ToPosition(RecordingMeterScale.TargetHighDecibels) - TargetStart;

    /// <summary>Spitze seit dem Öffnen oder dem letzten Zurücksetzen („−9,4 dB“).</summary>
    public string PeakText => RecordingMeterScale.FormatDecibels(_heldPeakDecibels, _localization.CurrentCulture);

    /// <summary>Die Spitze hat übersteuert (bleibt rot, bis man sie zurücksetzt).</summary>
    public bool IsPeakClipped => _heldPeakDecibels >= -0.1;

    /// <summary>Setzt die Spitze zurück.</summary>
    public IRelayCommand ResetPeakCommand { get; }

    /// <summary>Urteil in Worten („Gut: Die lauten Stellen liegen im Ziel.“).</summary>
    public string VerdictText { get; private set; } = string.Empty;

    /// <summary>Ton des Urteils.</summary>
    public RecordingTone VerdictTone { get; private set; } = RecordingTone.Neutral;

    /// <summary>Startet oder beendet die Probe.</summary>
    public IRelayCommand ProbeCommand { get; }

    /// <summary>Beschriftung des Probe-Knopfs.</summary>
    public string ProbeText => _probeState switch
    {
        ProbeState.Recording => string.Format(_localization.CurrentCulture, _localization["Rec_Probe_Recording"], Math.Max(1, (int)Math.Ceiling(ProbeSeconds * (1 - (_probe?.Progress ?? 0))))),
        ProbeState.Playing => _localization["Rec_Probe_Playing"],
        _ => _localization["Rec_Probe"],
    };

    /// <summary>Probe läuft (Aufnahme oder Wiedergabe).</summary>
    public bool IsProbeBusy => _probeState != ProbeState.Idle;

    /// <summary>Fortschritt der Probe (0 … 1).</summary>
    public double ProbeProgress => _probeState switch
    {
        ProbeState.Recording => _probe?.Progress ?? 0,
        ProbeState.Playing => Math.Clamp(_probePlaybackSeconds / ProbeSeconds, 0, 1),
        _ => 0,
    };

    /// <summary>Ein Anzeige-Takt: Pegel, Urteil, kleine Pegel der Liste, Probe.</summary>
    public void Tick(double elapsedSeconds)
    {
        if (_isDisposed)
        {
            return;
        }

        double elapsed = Math.Clamp(elapsedSeconds, 0, 1);
        UpdateTrackMeter(elapsed);
        UpdateRowMeters(elapsed);
        UpdateProbe(elapsed);
        _detailAge += elapsed;
        if (_detailAge >= DetailRefreshInterval)
        {
            _detailAge = 0;
            RefreshLiveDetail();
        }
    }

    private void UpdateTrackMeter(double elapsed)
    {
        TrackDefinition definition = Track.Runtime.Definition;
        RecordingSourceDefinition source = definition.RecordingSource;
        LiveInputBuffer? buffer = _context.Sources.BufferOf(source);
        int channel = definition.AudioInputChannel;
        bool usesPair = definition.IsAudioInputStereo || source.SumsToMono;
        float gain = (float)Math.Pow(10, Math.Clamp(source.GainDecibels, -60, 40) / 20.0);
        float left = channel >= 0 ? _context.Peaks.PeakOf(buffer, channel) * gain : 0f;
        float right = channel >= 0 && usesPair ? _context.Peaks.PeakOf(buffer, channel + 1) * gain : left;
        if (source.SumsToMono)
        {
            float sum = Math.Max(left, right);
            left = sum;
            right = sum;
        }

        _leftMeter.Update(RecordingMeterScale.AmplitudeToPosition(left), elapsed);
        _rightMeter.Update(RecordingMeterScale.AmplitudeToPosition(right), elapsed);
        double peakDecibels = RecordingMeterScale.ToDecibels(Math.Max(left, right));
        bool isLive = buffer is not null && channel >= 0 && _context.IsAudioRunning();
        if (isLive)
        {
            _listenedSeconds += elapsed;
            _heldPeakDecibels = Math.Max(_heldPeakDecibels, peakDecibels);
            if (peakDecibels >= _recentPeakDecibels)
            {
                _recentPeakDecibels = peakDecibels;
                _recentAge = 0;
            }
            else
            {
                _recentAge += elapsed;
                if (_recentAge > RecentHoldSeconds)
                {
                    _recentPeakDecibels = Math.Max(peakDecibels, _recentPeakDecibels - (6 * elapsed));
                }
            }

            _silentSeconds = peakDecibels < RecordingMeterScale.FloorDecibels ? _silentSeconds + elapsed : 0;
        }

        UpdateVerdict(isLive, source, channel);
        OnPropertyChanged(nameof(MeterLeft));
        OnPropertyChanged(nameof(MeterRight));
        OnPropertyChanged(nameof(MeterHoldLeft));
        OnPropertyChanged(nameof(MeterHoldRight));
        OnPropertyChanged(nameof(PeakText));
        OnPropertyChanged(nameof(IsPeakClipped));
    }

    private void UpdateVerdict(bool isLive, RecordingSourceDefinition source, int channel)
    {
        (string text, RecordingTone tone) = Verdict(isLive, source, channel);
        if (text != VerdictText || tone != VerdictTone)
        {
            VerdictText = text;
            VerdictTone = tone;
            OnPropertyChanged(nameof(VerdictText));
            OnPropertyChanged(nameof(VerdictTone));
        }
    }

    private (string Text, RecordingTone Tone) Verdict(bool isLive, RecordingSourceDefinition source, int channel)
    {
        if (channel < 0)
        {
            return (_localization["Rec_Verdict_NoSource"], RecordingTone.Neutral);
        }

        if (!_context.IsAudioRunning())
        {
            return (_localization["Rec_Verdict_AudioOff"], RecordingTone.Neutral);
        }

        RecordingSourceProblem problem = source.Kind == RecordingSourceKind.Interface ? RecordingSourceProblem.None : _context.Sources.ProblemOf(source);
        if (problem == RecordingSourceProblem.Silent)
        {
            return (_localization["Rec_Verdict_AppSilent"], RecordingTone.Warn);
        }

        if (source.Kind == RecordingSourceKind.AudioCd && problem == RecordingSourceProblem.None && _context.Sources.StreamOf(source) is CdRealtimeFeed { IsPlaying: false })
        {
            return (_localization["Rec_Verdict_CdWaiting"], RecordingTone.Neutral);
        }

        if (problem != RecordingSourceProblem.None || !isLive)
        {
            return problem == RecordingSourceProblem.None ? (_localization["Rec_Verdict_Opening"], RecordingTone.Neutral) : (_localization["Rec_Verdict_Problem"], RecordingTone.Error);
        }

        bool isApplication = IsApplicationLike(source.Kind);
        if (_silentSeconds >= 1.0)
        {
            return (_localization[isApplication ? "Rec_Verdict_AppSilent" : "Rec_Verdict_Silent"], RecordingTone.Warn);
        }

        if (_listenedSeconds < 0.6)
        {
            return (_localization["Rec_Verdict_Listening"], RecordingTone.Neutral);
        }

        double peak = _recentPeakDecibels;
        System.Globalization.CultureInfo culture = _localization.CurrentCulture;
        if (peak >= -0.5)
        {
            int amount = Math.Max(3, (int)Math.Ceiling(peak + 10));
            return (string.Format(culture, _localization["Rec_Verdict_Clipping"], amount), RecordingTone.Error);
        }

        if (peak >= -3)
        {
            return (_localization["Rec_Verdict_Loud"], RecordingTone.Warn);
        }

        if (peak >= -8)
        {
            return (_localization["Rec_Verdict_NearTop"], RecordingTone.Ok);
        }

        if (peak >= RecordingMeterScale.TargetLowDecibels)
        {
            return (_localization["Rec_Verdict_Good"], RecordingTone.Ok);
        }

        int raise = Math.Max(1, (int)Math.Round(-12 - peak));
        bool isMicrophone = source.Kind == RecordingSourceKind.Device;
        return (string.Format(culture, _localization[isMicrophone ? "Rec_Verdict_QuietMicrophone" : "Rec_Verdict_Quiet"], raise), RecordingTone.Warn);
    }

    private void UpdateRowMeters(double elapsed)
    {
        if (_page == RecordingPage.Applications)
        {
            _sessionPeakAge += elapsed;
            if (_sessionPeakAge >= SessionPeakInterval)
            {
                _sessionPeakAge = 0;
                _sessionPeaks = _context.Sources.Service.GetSessionPeaks();
            }
        }

        double fall = 1.2 * elapsed;
        foreach (RecordingSourceItem item in Rows.OfType<RecordingSourceItem>())
        {
            if (item.PeakSource is not Func<float> peakSource || !item.IsAvailable)
            {
                continue;
            }

            double position = RecordingMeterScale.AmplitudeToPosition(peakSource());
            item.MeterPosition = Math.Max(position, item.MeterPosition - fall);
        }
    }

    private float PeakOfSource(RecordingSourceDefinition source)
    {
        LiveInputBuffer? buffer = _context.Sources.BufferOf(source);
        if (buffer is null)
        {
            return 0f;
        }

        float peak = 0f;
        for (int channel = 0; channel < buffer.ChannelCount; channel++)
        {
            peak = Math.Max(peak, _context.Peaks.PeakOf(buffer, channel));
        }

        return peak;
    }

    private float SessionPeak(bool excludeOwn)
    {
        int own = Environment.ProcessId;
        float peak = 0f;
        foreach ((int processId, float value) in _sessionPeaks)
        {
            if (!excludeOwn || processId != own)
            {
                peak = Math.Max(peak, value);
            }
        }

        return peak;
    }

    // Zustand, Format und Puffer ändern sich auch ohne Zutun (Gerät abgezogen, Takt geregelt).
    private void RefreshLiveDetail()
    {
        if (_selectedItem is null)
        {
            return;
        }

        RefreshRowProblems();
        RecordingSourceProblem problem = _selectedItem.Source.Kind == RecordingSourceKind.Interface ? RecordingSourceProblem.None : _context.Sources.ProblemOf(_selectedItem.Source);
        bool hasFeed = _selectedItem.Source.Kind == RecordingSourceKind.Interface || _context.Sources.StreamOf(_selectedItem.Source) is not null;
        string signature = $"{problem}|{hasFeed}|{_context.IsAudioRunning()}|{_context.Engine()?.LiveInput.IsReceiving}";
        if (signature != _lastStatusSignature)
        {
            _lastStatusSignature = signature;
            RefreshDetail();
            return;
        }

        if (Level.IsExpert)
        {
            RefreshBufferText();
            OnPropertyChanged(nameof(BufferText));
        }
    }

    // Programme: „Bleibt stumm“ bei geschützten Inhalten, „Stumm“ bei Stummschaltung im Windows-Mixer (aus dem Strom).
    private void RefreshRowProblems()
    {
        if (_page != RecordingPage.Applications)
        {
            return;
        }

        foreach (RecordingSourceItem item in Rows.OfType<RecordingSourceItem>())
        {
            if (!item.IsAvailable || item.Source.Kind is not (RecordingSourceKind.Application or RecordingSourceKind.SystemPlayback))
            {
                continue;
            }

            switch (_context.Sources.ProblemOf(item.Source))
            {
                case RecordingSourceProblem.Protected:
                    item.ChipText = _localization["Rec_Chip_Protected"];
                    item.ChipTone = RecordingTone.Error;
                    break;
                case RecordingSourceProblem.MutedInMixer:
                    item.ChipText = _localization["Rec_Chip_Muted"];
                    item.ChipTone = RecordingTone.Warn;
                    break;
                default:
                    if (item.ChipText == _localization["Rec_Chip_Protected"])
                    {
                        item.ChipText = string.Empty;
                        item.ChipTone = RecordingTone.Neutral;
                    }

                    break;
            }
        }
    }

    private void ResetMeter()
    {
        _leftMeter.Reset();
        _rightMeter.Reset();
        _heldPeakDecibels = RecordingMeterScale.FloorDecibels - 1;
        _recentPeakDecibels = RecordingMeterScale.FloorDecibels - 1;
        _recentAge = 0;
        _silentSeconds = 0;
        _listenedSeconds = 0;
    }

    private void ResetPeak()
    {
        _heldPeakDecibels = RecordingMeterScale.FloorDecibels - 1;
        _recentPeakDecibels = RecordingMeterScale.FloorDecibels - 1;
        OnPropertyChanged(nameof(PeakText));
        OnPropertyChanged(nameof(IsPeakClipped));
    }

    // ===== Probe =====

    private void ToggleProbe()
    {
        if (_probeState != ProbeState.Idle)
        {
            CancelProbe();
            return;
        }

        PlaybackEngine? engine = _context.Engine();
        if (engine is null || !_context.IsAudioRunning())
        {
            VerdictText = _localization["Rec_Verdict_AudioOff"];
            OnPropertyChanged(nameof(VerdictText));
            return;
        }

        ProbeTap? probe = engine.StartInputProbe(Track.Runtime, ProbeSeconds);
        if (probe is null)
        {
            VerdictText = _localization["Rec_Probe_NoSource"];
            VerdictTone = RecordingTone.Warn;
            OnPropertyChanged(nameof(VerdictText));
            OnPropertyChanged(nameof(VerdictTone));
            return;
        }

        engine.Preview.StopAudio();
        _probe = probe;
        _probeState = ProbeState.Recording;
        RaiseProbeChanged();
    }

    private void UpdateProbe(double elapsed)
    {
        PlaybackEngine? engine = _context.Engine();
        switch (_probeState)
        {
            case ProbeState.Recording when _probe is not null && engine is not null:
                if (_probe.IsComplete)
                {
                    PlaybackEngine.StopInputProbe(Track.Runtime);
                    engine.Preview.StartAudio(_probe.ToAudioSource(engine.SampleRate), 0, false);
                    _probeState = ProbeState.Playing;
                    _probePlaybackSeconds = 0;
                }

                RaiseProbeChanged();
                break;
            case ProbeState.Playing:
                _probePlaybackSeconds += elapsed;
                if (_probePlaybackSeconds >= ProbeSeconds + 0.2)
                {
                    _probeState = ProbeState.Idle;
                    _probe = null;
                }

                RaiseProbeChanged();
                break;
            case ProbeState.Recording:
                CancelProbe();
                break;
            default:
                break;
        }
    }

    private void CancelProbe()
    {
        if (_probeState == ProbeState.Idle)
        {
            return;
        }

        PlaybackEngine? engine = _context.Engine();
        if (_probeState == ProbeState.Recording)
        {
            PlaybackEngine.StopInputProbe(Track.Runtime);
        }
        else
        {
            engine?.Preview.StopAudio();
        }

        _probe = null;
        _probeState = ProbeState.Idle;
        RaiseProbeChanged();
    }

    private void RaiseProbeChanged()
    {
        OnPropertyChanged(nameof(ProbeText));
        OnPropertyChanged(nameof(IsProbeBusy));
        OnPropertyChanged(nameof(ProbeProgress));
    }
}

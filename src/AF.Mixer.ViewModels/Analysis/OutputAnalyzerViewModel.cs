using System.Globalization;
using AF.Mixer.Dsp.Analysis;
using AF.Mixer.Engine.Nodes;
using AF.Mixer.ViewModels.Services;
using AF.Mixer.ViewModels.Settings;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AF.Mixer.ViewModels.Analysis;

/// <summary>Ansichten der Ausgangs-Analyse.</summary>
public enum OutputAnalyzerMode
{
    /// <summary>Spektrum als Kurve (20 Hz … 20 kHz, logarithmisch) mit Spitzenhaltung.</summary>
    Spectrum,

    /// <summary>Terzbänder als Balken mit Spitzenhaltung.</summary>
    Bands,

    /// <summary>Spektrogramm: Spektrum über die Zeit (neueste Spalte rechts).</summary>
    Spectrogram,

    /// <summary>Oszilloskop: Wellenform links und rechts, am Nulldurchgang gehalten.</summary>
    Scope,

    /// <summary>Stereobild (Goniometer) mit Korrelation und Balance.</summary>
    Stereo,

    /// <summary>Lautheit über die Zeit (Momentan-Lautheit der letzten 30 Sekunden) mit Ziel-Lautheit.</summary>
    Loudness,
}

/// <summary>
/// Grafische Anzeige des Ausgangssignals im Mixer (hinter den Master-Effekten), umschaltbar zwischen sechs Ansichten.
/// Gerechnet wird nur, solange die Anzeige sichtbar und ausgeklappt ist, etwa 25-mal je Sekunde aus den Ringpuffern
/// des Master-Ausgangs (kein Eingriff in den Audio-Thread).
/// </summary>
public sealed class OutputAnalyzerViewModel : ObservableObject
{
    /// <summary>Punkte der Spektrum-Kurve.</summary>
    public const int SpectrumPointCount = 120;

    /// <summary>Terzbänder (25 Hz … 20 kHz).</summary>
    public const int BandCount = 30;

    /// <summary>Bänder je Spalte des Spektrogramms.</summary>
    public const int SpectrogramBandCount = 40;

    /// <summary>Spalten des Spektrogramms (Zeit).</summary>
    public const int SpectrogramColumnCount = 72;

    /// <summary>Samples des Oszilloskops.</summary>
    public const int ScopeSampleCount = 600;

    /// <summary>Punkte des Stereobilds.</summary>
    public const int StereoPointCount = 400;

    /// <summary>Werte des Lautheits-Verlaufs (etwa 30 Sekunden).</summary>
    public const int LoudnessHistoryCount = 300;

    /// <summary>Unterste Frequenz der Anzeigen.</summary>
    public const double LowestFrequency = 20.0;

    /// <summary>Oberste Frequenz der Anzeigen.</summary>
    public const double HighestFrequency = 20_000.0;

    private const double FloorDecibels = -90.0;
    private const long RefreshIntervalMilliseconds = 40;
    private const long LoudnessIntervalMilliseconds = 100;
    private const int AnalysisSize = 4_096;

    private readonly ILocalizationService _localizationService;
    private readonly AppSettings _settings;
    private readonly Action _saveSettings;
    private readonly SpectrumAnalyzer _spectrumAnalyzer = new(AnalysisSize);
    private readonly float[] _mono = new float[AnalysisSize];
    private readonly float[] _left = new float[AnalysisSize];
    private readonly float[] _right = new float[AnalysisSize];
    private readonly double[] _spectrumEdges = LogFrequencies(SpectrumPointCount + 1, LowestFrequency, HighestFrequency);
    private readonly double[] _bandEdges = [.. Enumerable.Range(0, BandCount + 1).Select(band => BandCenter(band) / Math.Pow(2.0, 1.0 / 6.0))];
    private readonly double[] _spectrogramEdges = LogFrequencies(SpectrogramBandCount + 1, 30.0, 16_000.0);
    private readonly double[] _rawDecibels = new double[SpectrumPointCount];
    private readonly double[] _spectrum = new double[SpectrumPointCount];
    private readonly double[] _spectrumPeaks = new double[SpectrumPointCount];
    private readonly double[] _bands = new double[BandCount];
    private readonly double[] _bandPeaks = new double[BandCount];
    private readonly double[][] _spectrogram = [.. Enumerable.Range(0, SpectrogramColumnCount).Select(_ => new double[SpectrogramBandCount])];
    private readonly double[] _scopeLeft = new double[ScopeSampleCount];
    private readonly double[] _scopeRight = new double[ScopeSampleCount];
    private readonly double[] _stereoSide = new double[StereoPointCount];
    private readonly double[] _stereoMid = new double[StereoPointCount];
    private readonly double[] _loudnessHistory = new double[LoudnessHistoryCount];
    private int _spectrogramHead;
    private int _loudnessHead;
    private long _lastRefresh = long.MinValue / 2;
    private long _lastLoudness = long.MinValue / 2;
    private OutputAnalyzerMode _mode;
    private bool _isActive;
    private long _frame;
    private double _correlation;
    private double _balance;
    private double _dominantFrequency;
    private double _peakDecibels = -120.0;
    private string _readoutText = string.Empty;

    /// <summary>Erzeugt die Analyse; Ansicht und „eingeklappt“ kommen aus den Einstellungen und werden dort gespeichert.</summary>
    public OutputAnalyzerViewModel(ILocalizationService localizationService, AppSettings settings, Action saveSettings)
    {
        _localizationService = localizationService;
        _settings = settings;
        _saveSettings = saveSettings;
        _mode = (OutputAnalyzerMode)Math.Clamp(settings.OutputAnalyzerMode, 0, Enum.GetValues<OutputAnalyzerMode>().Length - 1);
        Array.Fill(_loudnessHistory, double.NaN);
        ToggleExpandedCommand = new RelayCommand(() => IsExpanded = !IsExpanded);
        _localizationService.CultureChanged += (_, _) =>
        {
            OnPropertyChanged(nameof(ModeNames));
            OnPropertyChanged(nameof(ModeIndex));
        };
    }

    /// <summary>Mittenfrequenz eines Terzbands (Band 0 = 25 Hz, Band 16 = 1 kHz).</summary>
    public static double BandCenter(int band) => 1_000.0 * Math.Pow(2.0, (band - 16) / 3.0);

    /// <summary>Gewählte Ansicht.</summary>
    public OutputAnalyzerMode Mode
    {
        get => _mode;
        set
        {
            if (SetProperty(ref _mode, value))
            {
                _settings.OutputAnalyzerMode = (int)value;
                _saveSettings();
                OnPropertyChanged(nameof(ModeIndex));
                UpdateReadout();
                RaiseFrame();
            }
        }
    }

    /// <summary>Gewählte Ansicht als Index (Auswahlfeld; −1 und Unverändertes werden ignoriert).</summary>
    public int ModeIndex
    {
        get => (int)_mode;
        set
        {
            if (value >= 0 && value < Enum.GetValues<OutputAnalyzerMode>().Length && value != (int)_mode)
            {
                Mode = (OutputAnalyzerMode)value;
            }
        }
    }

    /// <summary>Namen der Ansichten (dieselbe Liste, solange die Sprache gleich bleibt – ein Auswahlfeld setzt sonst seinen Index zurück).</summary>
    public IReadOnlyList<string> ModeNames
    {
        get
        {
            if (_modeNames is null || !Equals(_modeNamesCulture, _localizationService.CurrentCulture))
            {
                _modeNamesCulture = _localizationService.CurrentCulture;
                _modeNames = [.. Enum.GetValues<OutputAnalyzerMode>().Select(mode => _localizationService["Analyzer_Mode_" + mode])];
            }

            return _modeNames;
        }
    }

    private IReadOnlyList<string>? _modeNames;
    private CultureInfo? _modeNamesCulture;

    /// <summary>Ausgeklappt (eingeklappt bleibt nur die Kopfzeile; dann wird nichts gerechnet).</summary>
    public bool IsExpanded
    {
        get => !_settings.IsOutputAnalyzerCollapsed;
        set
        {
            if (value != IsExpanded)
            {
                _settings.IsOutputAnalyzerCollapsed = !value;
                _saveSettings();
                OnPropertyChanged();
            }
        }
    }

    /// <summary>Ein- und ausklappen.</summary>
    public IRelayCommand ToggleExpandedCommand { get; }

    /// <summary>Die Anzeige ist sichtbar (setzt die Ansicht); nur dann wird gerechnet.</summary>
    public bool IsActive
    {
        get => _isActive;
        set => SetProperty(ref _isActive, value);
    }

    private readonly HashSet<object> _visibleViews = [];

    /// <summary>
    /// Eine Anzeige meldet, ob sie sichtbar ist (der Mixer steht im Dock und im Vollbild): Gerechnet wird, solange
    /// mindestens eine sichtbar ist.
    /// </summary>
    public void SetViewVisible(object view, bool isVisible)
    {
        ArgumentNullException.ThrowIfNull(view);
        if (isVisible)
        {
            _visibleViews.Add(view);
        }
        else
        {
            _visibleViews.Remove(view);
        }

        IsActive = _visibleViews.Count > 0;
    }

    /// <summary>Zählt jede neue Messung – die Ansicht zeichnet daraufhin neu.</summary>
    public long Frame => _frame;

    /// <summary>Spektrum-Kurve 0 … 1 (−90 … 0 dB), geglättet.</summary>
    public IReadOnlyList<double> Spectrum => _spectrum;

    /// <summary>Spitzenhaltung der Kurve.</summary>
    public IReadOnlyList<double> SpectrumPeaks => _spectrumPeaks;

    /// <summary>Terzbänder 0 … 1.</summary>
    public IReadOnlyList<double> Bands => _bands;

    /// <summary>Spitzenhaltung der Terzbänder.</summary>
    public IReadOnlyList<double> BandPeaks => _bandPeaks;

    /// <summary>Oszilloskop links (−1 … 1).</summary>
    public IReadOnlyList<double> ScopeLeft => _scopeLeft;

    /// <summary>Oszilloskop rechts.</summary>
    public IReadOnlyList<double> ScopeRight => _scopeRight;

    /// <summary>Stereobild: Seite (waagerecht, links = links lauter).</summary>
    public IReadOnlyList<double> StereoSide => _stereoSide;

    /// <summary>Stereobild: Mitte (senkrecht).</summary>
    public IReadOnlyList<double> StereoMid => _stereoMid;

    /// <summary>Korrelation −1 (gegenphasig) … +1 (mono).</summary>
    public double Correlation => _correlation;

    /// <summary>Balance −1 (links) … +1 (rechts).</summary>
    public double Balance => _balance;

    /// <summary>Lauteste Frequenz in Hz (0 = Stille).</summary>
    public double DominantFrequency => _dominantFrequency;

    /// <summary>Ziel-Lautheit als Stellung 0 … 1 im Lautheits-Verlauf.</summary>
    public double LoudnessTargetPosition { get; private set; } = LoudnessPosition(-14.0);

    /// <summary>Messwerte der gewählten Ansicht in Worten.</summary>
    public string ReadoutText
    {
        get => _readoutText;
        private set => SetProperty(ref _readoutText, value);
    }

    /// <summary>Eine Spalte des Spektrogramms (0 = älteste, letzte = neueste), Werte 0 … 1 je Band.</summary>
    public IReadOnlyList<double> SpectrogramColumn(int column)
        => _spectrogram[(_spectrogramHead + Math.Clamp(column, 0, SpectrogramColumnCount - 1)) % SpectrogramColumnCount];

    /// <summary>Wert des Lautheits-Verlaufs (0 = ältester), 0 … 1 für −50 … 0 LUFS; NaN = noch keine Messung.</summary>
    public double LoudnessAt(int index) => _loudnessHistory[(_loudnessHead + Math.Clamp(index, 0, LoudnessHistoryCount - 1)) % LoudnessHistoryCount];

    /// <summary>Lautheit in LUFS → Stellung 0 … 1 (−50 … 0).</summary>
    public static double LoudnessPosition(double lufs) => Math.Clamp((lufs + 50.0) / 50.0, 0.0, 1.0);

    /// <summary>Frequenz → Stellung 0 … 1 auf der logarithmischen Achse.</summary>
    public static double FrequencyPosition(double frequency)
        => Math.Clamp(Math.Log(Math.Max(frequency, LowestFrequency) / LowestFrequency) / Math.Log(HighestFrequency / LowestFrequency), 0.0, 1.0);

    /// <summary>
    /// Misst das Ausgangssignal neu, wenn die Anzeige sichtbar ist (höchstens alle 40 ms). Aufruf im Bild-Takt der
    /// Oberfläche; <paramref name="milliseconds"/> ist eine stetige Uhr.
    /// </summary>
    public void Refresh(MasterOutputNode master, double sampleRate, long milliseconds, double loudnessTargetLufs = -14.0)
    {
        ArgumentNullException.ThrowIfNull(master);
        if (!_isActive || !IsExpanded || milliseconds - _lastRefresh < RefreshIntervalMilliseconds || sampleRate <= 0)
        {
            return;
        }

        _lastRefresh = milliseconds;
        master.OutputTap.CopyLatest(_mono);
        master.StereoTap.CopyLatest(_left, _right);
        Measure(_mono, _left, _right, sampleRate);
        if (milliseconds - _lastLoudness >= LoudnessIntervalMilliseconds)
        {
            _lastLoudness = milliseconds;
            double momentary = master.Loudness.MomentaryLufs;
            _loudnessHistory[_loudnessHead] = momentary <= -69.9 ? double.NaN : LoudnessPosition(momentary);
            _loudnessHead = (_loudnessHead + 1) % LoudnessHistoryCount;
            _momentaryLufs = momentary;
            _shortTermLufs = master.Loudness.ShortTermLufs;
            _integratedLufs = master.Loudness.IntegratedLufs;
            LoudnessTargetPosition = LoudnessPosition(loudnessTargetLufs);
        }

        UpdateReadout();
        RaiseFrame();
    }

    private double _momentaryLufs = -70.0;
    private double _shortTermLufs = -70.0;
    private double _integratedLufs = -70.0;

    /// <summary>Rechnet alle Ansichten aus einem Ausschnitt (Mono-Summe und beide Kanäle, älteste Samples zuerst).</summary>
    internal void Measure(ReadOnlySpan<float> mono, ReadOnlySpan<float> left, ReadOnlySpan<float> right, double sampleRate)
    {
        // Eine Transformation für Kurve, Spektrogramm und Terzbänder; je Band zählt das lauteste FFT-Fach.
        _spectrumAnalyzer.Transform(mono);

        // Spektrum-Kurve: schnell steigen, langsam fallen; Spitzen fallen noch langsamer.
        _spectrumAnalyzer.ReadBands(sampleRate, _spectrumEdges, _rawDecibels);
        int loudest = 0;
        for (int index = 0; index < SpectrumPointCount; index++)
        {
            double level = Position(_rawDecibels[index]);
            _spectrum[index] = Math.Max(level, _spectrum[index] - 0.035);
            _spectrumPeaks[index] = Math.Max(_spectrum[index], _spectrumPeaks[index] - 0.004);
            if (_rawDecibels[index] > _rawDecibels[loudest])
            {
                loudest = index;
            }
        }

        _dominantFrequency = _rawDecibels[loudest] > -70.0 ? Math.Sqrt(_spectrumEdges[loudest] * _spectrumEdges[loudest + 1]) : 0.0;

        // Spektrogramm: eine neue Spalte.
        double[] column = _spectrogram[_spectrogramHead];
        _spectrogramHead = (_spectrogramHead + 1) % SpectrogramColumnCount;
        Span<double> bandDecibels = stackalloc double[Math.Max(SpectrogramBandCount, BandCount)];
        _spectrumAnalyzer.ReadBands(sampleRate, _spectrogramEdges, bandDecibels[..SpectrogramBandCount]);
        for (int band = 0; band < SpectrogramBandCount; band++)
        {
            column[band] = Position(bandDecibels[band]);
        }

        // Terzbänder.
        _spectrumAnalyzer.ReadBands(sampleRate, _bandEdges, bandDecibels[..BandCount]);
        for (int band = 0; band < BandCount; band++)
        {
            double level = Position(bandDecibels[band]);
            _bands[band] = Math.Max(level, _bands[band] - 0.04);
            _bandPeaks[band] = Math.Max(_bands[band], _bandPeaks[band] - 0.004);
        }

        // Oszilloskop: am ersten steigenden Nulldurchgang der Mono-Summe gehalten, damit das Bild steht.
        int available = Math.Min(left.Length, right.Length);
        int start = Math.Max(0, available - (2 * ScopeSampleCount));
        int trigger = start;
        for (int index = start + 1; index < available - ScopeSampleCount; index++)
        {
            if (left[index - 1] + right[index - 1] <= 0f && left[index] + right[index] > 0f)
            {
                trigger = index;
                break;
            }
        }

        float peak = 0f;
        for (int index = 0; index < ScopeSampleCount; index++)
        {
            int source = trigger + index;
            _scopeLeft[index] = source < available ? left[source] : 0.0;
            _scopeRight[index] = source < available ? right[source] : 0.0;
        }

        // Stereobild, Korrelation und Balance aus den jüngsten Samples.
        (_correlation, _balance) = StereoMeasures(left, right);
        int step = Math.Max(1, Math.Min(2_048, available) / StereoPointCount);
        int first = Math.Max(0, available - (step * StereoPointCount));
        for (int index = 0; index < StereoPointCount; index++)
        {
            int source = first + (index * step);
            float leftSample = source < available ? left[source] : 0f;
            float rightSample = source < available ? right[source] : 0f;
            _stereoSide[index] = (rightSample - leftSample) * 0.7071;
            _stereoMid[index] = (leftSample + rightSample) * 0.7071;
        }

        for (int index = Math.Max(0, available - 2_048); index < available; index++)
        {
            peak = MathF.Max(peak, MathF.Max(MathF.Abs(left[index]), MathF.Abs(right[index])));
        }

        _peakDecibels = peak > 1e-6f ? 20.0 * Math.Log10(peak) : -120.0;
    }

    /// <summary>
    /// Korrelation (−1 … +1; Stille = 0) und Balance (−1 links … +1 rechts, aus den Energien) zweier Kanäle.
    /// </summary>
    public static (double Correlation, double Balance) StereoMeasures(ReadOnlySpan<float> left, ReadOnlySpan<float> right)
    {
        double sumLeft = 0.0;
        double sumRight = 0.0;
        double sumProduct = 0.0;
        int count = Math.Min(left.Length, right.Length);
        for (int index = 0; index < count; index++)
        {
            sumLeft += left[index] * (double)left[index];
            sumRight += right[index] * (double)right[index];
            sumProduct += left[index] * (double)right[index];
        }

        double denominator = Math.Sqrt(sumLeft * sumRight);
        double correlation = denominator > 1e-12 ? Math.Clamp(sumProduct / denominator, -1.0, 1.0) : 0.0;
        double total = sumLeft + sumRight;
        double balance = total > 1e-12 ? (sumRight - sumLeft) / total : 0.0;
        return (correlation, balance);
    }

    private static double Position(double decibels) => Math.Clamp((decibels - FloorDecibels) / -FloorDecibels, 0.0, 1.0);

    private static double[] LogFrequencies(int count, double lowest, double highest)
        => [.. Enumerable.Range(0, count).Select(index => lowest * Math.Pow(highest / lowest, index / (double)(count - 1)))];

    private void RaiseFrame()
    {
        _frame++;
        OnPropertyChanged(nameof(Frame));
    }

    private void UpdateReadout()
    {
        CultureInfo culture = _localizationService.CurrentCulture;
        ReadoutText = _mode switch
        {
            OutputAnalyzerMode.Scope => string.Format(culture, _localizationService["Analyzer_ReadoutPeak"], FormatDecibels(_peakDecibels, culture)),
            OutputAnalyzerMode.Stereo => string.Format(culture, _localizationService["Analyzer_ReadoutStereo"], _correlation.ToString("+0.00;−0.00;0.00", culture), BalanceText(culture)),
            OutputAnalyzerMode.Loudness => string.Format(culture, _localizationService["Analyzer_ReadoutLoudness"], FormatLufs(_momentaryLufs, culture), FormatLufs(_shortTermLufs, culture), FormatLufs(_integratedLufs, culture)),
            _ => _dominantFrequency > 0
                ? string.Format(culture, _localizationService["Analyzer_ReadoutFrequency"], FormatFrequency(_dominantFrequency, culture))
                : _localizationService["Analyzer_ReadoutSilence"],
        };
    }

    private string BalanceText(CultureInfo culture)
    {
        int percent = (int)Math.Round(Math.Abs(_balance) * 100.0);
        return percent < 3
            ? _localizationService["Analyzer_BalanceCenter"]
            : string.Format(culture, _localizationService[_balance < 0 ? "Analyzer_BalanceLeft" : "Analyzer_BalanceRight"], percent);
    }

    /// <summary>Frequenz als Text („440 Hz“, „1,2 kHz“).</summary>
    public static string FormatFrequency(double frequency, CultureInfo culture)
        => frequency >= 1_000.0 ? (frequency / 1_000.0).ToString(frequency >= 10_000.0 ? "0" : "0.0", culture) + " kHz" : frequency.ToString("0", culture) + " Hz";

    private static string FormatDecibels(double decibels, CultureInfo culture) => decibels <= -119.0 ? "−∞ dBFS" : decibels.ToString("0.0", culture).Replace('-', '−') + " dBFS";

    private static string FormatLufs(double lufs, CultureInfo culture) => lufs <= -69.9 ? "–" : lufs.ToString("0.0", culture).Replace('-', '−');
}

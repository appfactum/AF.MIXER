using System.Collections.ObjectModel;
using AF.Mixer.Dsp.Effects;
using AF.Mixer.Engine.Audio;
using AF.Mixer.Engine.Export;
using AF.Mixer.Model;
using AF.Mixer.ViewModels.Services;
using AF.Mixer.ViewModels.Settings;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AF.Mixer.ViewModels.Assist;

/// <summary>Schritt des Master-Assistenten.</summary>
public enum MasterAssistantStep
{
    /// <summary>Ziel: Plattform oder Referenztrack.</summary>
    Target,

    /// <summary>Charakter.</summary>
    Character,

    /// <summary>Analyse läuft.</summary>
    Analysis,

    /// <summary>Vorschlag mit Vergleich.</summary>
    Suggestion,
}

/// <summary>Was beim Vergleich zu hören ist.</summary>
public enum MasterCompareMode
{
    /// <summary>Der Mix ohne Vorschlag.</summary>
    Original,

    /// <summary>Der Mix mit Vorschlag.</summary>
    Mastered,

    /// <summary>Der Referenztrack (lauteste Stelle, in Schleife).</summary>
    Reference,
}

/// <summary>Eine Kachel „Ziel“.</summary>
/// <param name="Key">Kennung („spotify“; „reference“ für den Referenztrack).</param>
/// <param name="Title">Name.</param>
/// <param name="Detail">„−14 LUFS · −1 dBTP“.</param>
public sealed record MasterTargetChoice(string Key, string Title, string Detail);

/// <summary>Eine Kachel „Charakter“.</summary>
/// <param name="Character">Charakter.</param>
/// <param name="Title">Name.</param>
/// <param name="Description">Wofür er passt.</param>
public sealed record MasterCharacterChoice(MasterCharacter Character, string Title, string Description);

/// <summary>Ein Gerät des Vorschlags mit Begründung.</summary>
/// <param name="Title">Gerätename.</param>
/// <param name="Reason">Begründung in einem Satz.</param>
public sealed record MasterDeviceRow(string Title, string Reason);

/// <summary>Eine Zeile der Messwerte (Experte).</summary>
/// <param name="Label">Messgröße.</param>
/// <param name="Before">Mix vorher.</param>
/// <param name="After">Mit Vorschlag.</param>
/// <param name="Target">Ziel bzw. Referenz.</param>
public sealed record MasterMetricRow(string Label, string Before, string After, string Target);

/// <summary>
/// Master-Assistent in vier Schritten: Ziel (Plattform oder Referenztrack), Charakter, Analyse der lautesten 30 Sekunden
/// ohne die bisherige Summen-Kette, Vorschlag als normale Geräte mit Begründung, Stärke und Vergleich bei gleicher
/// Lautheit. „Übernehmen“ legt die Geräte als ein Rückgängig-Schritt an den Anfang der Summe.
/// </summary>
public sealed class MasterAssistantViewModel : ObservableObject, IDisposable
{
    /// <summary>Kennung der Kachel „Referenztrack“.</summary>
    public const string ReferenceKey = "reference";

    private const int AnalysisSampleRate = 48_000;

    private readonly MainViewModel _main;
    private readonly ILocalizationService _localizationService;
    private readonly CancellationTokenSource _cancellation = new();
    private MasterAssistantStep _step;
    private string _selectedTargetKey;
    private string _referencePath;
    private MasterCharacter _character;
    private double _intensity;
    private bool _bypassesExisting;
    private double _progress;
    private string _progressText = string.Empty;
    private string _errorText = string.Empty;
    private MasterCompareMode _compareMode = MasterCompareMode.Mastered;
    private bool _isLoudnessCompensated = true;
    private MasterAnalysis? _mixAnalysis;
    private MasterAnalysis? _referenceAnalysis;
    private AudioSource? _referenceWindow;
    private (float[] Left, float[] Right)? _mixWindow;
    private MasterSuggestion? _suggestion;
    private double _originalLufs = double.NaN;
    private double _masteredLufs = double.NaN;
    private Func<IReadOnlyList<EffectDefinition>, CancellationToken, double>? _measureWithChain;
    private bool _isPreviewActive;
    private bool _isClosed;
    private int _recalculationVersion;

    internal MasterAssistantViewModel(MainViewModel main, ILocalizationService localizationService, MasterAssistantSettings? previous)
    {
        _main = main;
        _localizationService = localizationService;
        MasterAssistantSettings settings = previous ?? new MasterAssistantSettings();
        _referencePath = settings.ReferencePath;
        _selectedTargetKey = settings.ReferencePath.Length > 0 && File.Exists(settings.ReferencePath) ? ReferenceKey : MasterAssistant.TargetOf(settings.TargetKey).Key;
        _character = MasterAssistant.CharacterOf(settings.Character);
        _intensity = Math.Clamp(settings.Intensity, 0.0, 1.0);
        _bypassesExisting = settings.BypassesExisting;
        CultureInfo culture = localizationService.CurrentCulture;
        Targets =
        [
            .. MasterAssistant.Targets.Select(target => new MasterTargetChoice(target.Key, localizationService["Master_Target_" + target.Key],
                string.Format(culture, localizationService["Master_TargetDetail"], target.IntegratedLufs.ToString("0.#", culture), target.TruePeakDecibels.ToString("0.#", culture)))),
        ];
        Characters =
        [
            .. Enum.GetValues<MasterCharacter>().Select(character => new MasterCharacterChoice(character,
                localizationService["Master_Character_" + MasterAssistant.KeyOf(character)], localizationService["Master_CharacterDetail_" + MasterAssistant.KeyOf(character)])),
        ];
        SelectTargetCommand = new RelayCommand<string>(key => SelectedTargetKey = key ?? Targets[0].Key);
        ChooseReferenceCommand = new RelayCommand(ChooseReference);
        SelectCharacterCommand = new RelayCommand<MasterCharacter>(character => Character = character);
        NextCommand = new RelayCommand(Next, () => CanGoNext);
        BackCommand = new RelayCommand(Back, () => _step is MasterAssistantStep.Character or MasterAssistantStep.Suggestion);
        CancelCommand = new RelayCommand(() => Close(applied: false));
        ApplyCommand = new RelayCommand(Apply, () => _suggestion is not null && _step == MasterAssistantStep.Suggestion);
        SetCompareModeCommand = new RelayCommand<MasterCompareMode>(mode => CompareMode = mode);
        TogglePlaybackCommand = new RelayCommand(() => _main.TogglePlaybackCommand.Execute(null));
    }

    /// <summary>Schließen: true = übernommen.</summary>
    public event EventHandler<bool>? CloseRequested;

    /// <summary>Aktueller Schritt.</summary>
    public MasterAssistantStep Step
    {
        get => _step;
        private set
        {
            if (SetProperty(ref _step, value))
            {
                OnPropertyChanged(nameof(IsTargetStep));
                OnPropertyChanged(nameof(IsCharacterStep));
                OnPropertyChanged(nameof(IsAnalysisStep));
                OnPropertyChanged(nameof(IsSuggestionStep));
                OnPropertyChanged(nameof(StepText));
                RefreshCommands();
            }
        }
    }

    /// <summary>True im Schritt „Ziel“.</summary>
    public bool IsTargetStep => _step == MasterAssistantStep.Target;

    /// <summary>True im Schritt „Charakter“.</summary>
    public bool IsCharacterStep => _step == MasterAssistantStep.Character;

    /// <summary>True während der Analyse.</summary>
    public bool IsAnalysisStep => _step == MasterAssistantStep.Analysis;

    /// <summary>True im Schritt „Vorschlag“.</summary>
    public bool IsSuggestionStep => _step == MasterAssistantStep.Suggestion;

    /// <summary>„Schritt 2 von 4“.</summary>
    public string StepText => string.Format(_localizationService.CurrentCulture, _localizationService["Master_StepCounter"], (int)_step + 1, 4);

    /// <summary>Bedienstufe (Mixer).</summary>
    public AreaLevel Level => _main.Complexity.Mixer;

    /// <summary>Plattform-Ziele.</summary>
    public IReadOnlyList<MasterTargetChoice> Targets { get; }

    /// <summary>Gewähltes Ziel („spotify“ … oder <see cref="ReferenceKey"/>).</summary>
    public string SelectedTargetKey
    {
        get => _selectedTargetKey;
        set
        {
            if (SetProperty(ref _selectedTargetKey, value))
            {
                OnPropertyChanged(nameof(IsReferenceTarget));
                RefreshCommands();
                RecalculateIfReady();
            }
        }
    }

    /// <summary>True, wenn der Referenztrack das Ziel ist.</summary>
    public bool IsReferenceTarget => _selectedTargetKey == ReferenceKey;

    /// <summary>Pfad des Referenztracks; leer ohne.</summary>
    public string ReferencePath
    {
        get => _referencePath;
        set
        {
            if (SetProperty(ref _referencePath, value ?? string.Empty))
            {
                _referenceAnalysis = null;
                _referenceWindow = null;
                OnPropertyChanged(nameof(ReferenceName));
                OnPropertyChanged(nameof(HasReference));
                RefreshCommands();
            }
        }
    }

    /// <summary>Dateiname des Referenztracks.</summary>
    public string ReferenceName => _referencePath.Length == 0 ? _localizationService["Master_NoReference"] : Path.GetFileName(_referencePath);

    /// <summary>True mit Referenztrack.</summary>
    public bool HasReference => _referencePath.Length > 0;

    /// <summary>Charaktere.</summary>
    public IReadOnlyList<MasterCharacterChoice> Characters { get; }

    /// <summary>Gewählter Charakter.</summary>
    public MasterCharacter Character
    {
        get => _character;
        set
        {
            if (SetProperty(ref _character, value))
            {
                RecalculateIfReady();
            }
        }
    }

    /// <summary>Stärke 0 … 1 (EQ-Korrekturen und Kompression; die Lautheit bleibt am Ziel).</summary>
    public double Intensity
    {
        get => _intensity;
        set
        {
            if (SetProperty(ref _intensity, Math.Clamp(value, 0.0, 1.0)))
            {
                OnPropertyChanged(nameof(IntensityText));
                RecalculateIfReady();
            }
        }
    }

    /// <summary>„75 %“.</summary>
    public string IntensityText => ((int)Math.Round(_intensity * 100)).ToString(_localizationService.CurrentCulture) + " %";

    /// <summary>Vorhandene Summen-Geräte beim Übernehmen umgehen.</summary>
    public bool BypassesExisting
    {
        get => _bypassesExisting;
        set
        {
            if (SetProperty(ref _bypassesExisting, value))
            {
                RecalculateIfReady();
            }
        }
    }

    /// <summary>True, wenn die Summe schon Geräte hat (dann ist <see cref="BypassesExisting"/> wählbar).</summary>
    public bool HasExistingDevices => _main.ExistingMasterDevices.Count > 0;

    /// <summary>Fortschritt der Analyse 0 … 1.</summary>
    public double Progress
    {
        get => _progress;
        private set => SetProperty(ref _progress, value);
    }

    /// <summary>Was gerade gemessen wird.</summary>
    public string ProgressText
    {
        get => _progressText;
        private set => SetProperty(ref _progressText, value);
    }

    /// <summary>Fehler der Analyse; leer ohne.</summary>
    public string ErrorText
    {
        get => _errorText;
        private set
        {
            if (SetProperty(ref _errorText, value))
            {
                OnPropertyChanged(nameof(HasError));
            }
        }
    }

    /// <summary>True mit Fehler.</summary>
    public bool HasError => _errorText.Length > 0;

    /// <summary>Die laufende Analyse bzw. Neuberechnung (für Tests).</summary>
    public Task WorkTask { get; private set; } = Task.CompletedTask;

    /// <summary>Geräte des Vorschlags mit Begründung.</summary>
    public ObservableCollection<MasterDeviceRow> Devices { get; } = [];

    /// <summary>Warnungen in Worten.</summary>
    public ObservableCollection<string> Warnings { get; } = [];

    /// <summary>True mit Warnungen.</summary>
    public bool HasWarnings => Warnings.Count > 0;

    /// <summary>Messwerte vorher, nachher und Ziel (Experte).</summary>
    public ObservableCollection<MasterMetricRow> Metrics { get; } = [];

    /// <summary>„−19,8 LUFS → −14,0 LUFS“.</summary>
    public string LoudnessText { get; private set; } = string.Empty;

    /// <summary>Ergebnis in Worten („Lautheit erreicht, Spitzen sicher“).</summary>
    public string ResultText { get; private set; } = string.Empty;

    /// <summary>Klangbalance des Mixes (32 Bänder).</summary>
    public IReadOnlyList<double> MixCurve { get; private set; } = [];

    /// <summary>Klangbalance des Ziels.</summary>
    public IReadOnlyList<double> TargetCurve { get; private set; } = [];

    /// <summary>Klangbalance mit Vorschlag.</summary>
    public IReadOnlyList<double> ResultCurve { get; private set; } = [];

    /// <summary>Der aktuelle Vorschlag (null vor der Analyse).</summary>
    public MasterSuggestion? Suggestion => _suggestion;

    /// <summary>Was zu hören ist.</summary>
    public MasterCompareMode CompareMode
    {
        get => _compareMode;
        set
        {
            if (value == MasterCompareMode.Reference && _referenceWindow is null)
            {
                return;
            }

            if (SetProperty(ref _compareMode, value))
            {
                ApplyCompareMode();
            }
        }
    }

    /// <summary>True, wenn ein Referenztrack zum Vergleich da ist.</summary>
    public bool CanCompareReference => _referenceWindow is not null;

    /// <summary>Alle Varianten gleich laut abhören.</summary>
    public bool IsLoudnessCompensated
    {
        get => _isLoudnessCompensated;
        set
        {
            if (SetProperty(ref _isLoudnessCompensated, value))
            {
                ApplyCompareMode();
            }
        }
    }

    /// <summary>True, solange der Song läuft.</summary>
    public bool IsPlaying => _main.IsPlaying;

    /// <summary>True, wenn „Weiter“ möglich ist.</summary>
    public bool CanGoNext => _step switch
    {
        MasterAssistantStep.Target => !IsReferenceTarget || HasReference,
        MasterAssistantStep.Character => true,
        _ => false,
    };

    /// <summary>Ziel wählen (Parameter: Kennung).</summary>
    public IRelayCommand<string> SelectTargetCommand { get; }

    /// <summary>Referenztrack wählen.</summary>
    public IRelayCommand ChooseReferenceCommand { get; }

    /// <summary>Charakter wählen.</summary>
    public IRelayCommand<MasterCharacter> SelectCharacterCommand { get; }

    /// <summary>Weiter.</summary>
    public IRelayCommand NextCommand { get; }

    /// <summary>Zurück.</summary>
    public IRelayCommand BackCommand { get; }

    /// <summary>Abbrechen (nichts ändert sich).</summary>
    public IRelayCommand CancelCommand { get; }

    /// <summary>Vorschlag übernehmen.</summary>
    public IRelayCommand ApplyCommand { get; }

    /// <summary>Vergleich umschalten (Parameter: Variante).</summary>
    public IRelayCommand<MasterCompareMode> SetCompareModeCommand { get; }

    /// <summary>Abspielen / Anhalten.</summary>
    public IRelayCommand TogglePlaybackCommand { get; }

    /// <summary>Startet die Analyse (auch für Tests; sonst über „Weiter“ im Schritt Charakter).</summary>
    public Task AnalyzeAsync()
    {
        Step = MasterAssistantStep.Analysis;
        ErrorText = string.Empty;
        Progress = 0.0;
        WorkTask = RunAnalysisAsync();
        return WorkTask;
    }

    /// <summary>Beendet den Assistenten; ohne Übernehmen bleibt die Summe, wie sie war.</summary>
    public void Close(bool applied)
    {
        if (_isClosed)
        {
            return;
        }

        _isClosed = true;
        _cancellation.Cancel();
        if (_isPreviewActive)
        {
            _main.EndMasterPreview();
            _isPreviewActive = false;
        }

        CloseRequested?.Invoke(this, applied);
        _cancellation.Dispose();
    }

    /// <summary>Wie Abbrechen.</summary>
    public void Dispose() => Close(applied: false);

    /// <summary>Nach einer Änderung der Abspielposition (Anzeige des Knopfs).</summary>
    internal void RefreshPlaybackState() => OnPropertyChanged(nameof(IsPlaying));

    private void Next()
    {
        switch (_step)
        {
            case MasterAssistantStep.Target:
                Step = MasterAssistantStep.Character;
                break;
            case MasterAssistantStep.Character:
                _ = AnalyzeAsync();
                break;
        }
    }

    private void Back()
    {
        if (_step == MasterAssistantStep.Suggestion)
        {
            if (_isPreviewActive)
            {
                _main.EndMasterPreview();
                _isPreviewActive = false;
            }

            Step = MasterAssistantStep.Character;
        }
        else if (_step == MasterAssistantStep.Character)
        {
            Step = MasterAssistantStep.Target;
        }
    }

    private void ChooseReference()
    {
        if (_main.ChooseAudioFile(_localizationService["Master_ChooseReference"]) is string path)
        {
            ReferencePath = path;
            SelectedTargetKey = ReferenceKey;
        }
    }

    private async Task RunAnalysisAsync()
    {
        CancellationToken token = _cancellation.Token;
        ProjectDocument copy = _main.CreateMasterAnalysisCopy();
        IReadOnlyList<EffectDefinition> originalChain = _main.OriginalMasterDevices;
        Func<string, string> resolver = _main.ResolveAudioPath;
        string referencePath = IsReferenceTarget ? _referencePath : string.Empty;
        Progress<double> songProgress = new(value =>
        {
            Progress = value * 0.7;
            ProgressText = _localizationService["Master_Progress_Song"];
        });
        try
        {
            ProgressText = _localizationService["Master_Progress_Song"];
            (MasterAnalysis mix, (float[], float[]) window, Func<IReadOnlyList<EffectDefinition>, CancellationToken, double> measureWithChain, double originalLufs, MasterAnalysis? reference, AudioSource? referenceWindow) = await Task.Run(() =>
            {
                (double start, double length, _) = MasterRendering.FindLoudestWindow(copy, resolver, AnalysisSampleRate, songProgress, token);
                (float[] left, float[] right) = MasterRendering.RenderWindow(copy, start, length, resolver, AnalysisSampleRate, token);
                MasterAnalysis mixAnalysis = MasterAnalysis.Measure(left, right, AnalysisSampleRate);
                double Measure(IReadOnlyList<EffectDefinition> chain, CancellationToken cancellation)
                    => MasterRendering.MeasureWithChain(copy, chain, left, right, start, length, resolver, AnalysisSampleRate, cancellation);
                double heardLufs = Measure(originalChain, token);
                (MasterAnalysis? referenceAnalysis, AudioSource? referenceSlice) = referencePath.Length > 0 ? AnalyzeReference(referencePath, token) : (null, null);
                return (mixAnalysis, (left, right), (Func<IReadOnlyList<EffectDefinition>, CancellationToken, double>)Measure, heardLufs, referenceAnalysis, referenceSlice);
            }, token).ConfigureAwait(true);
            _mixAnalysis = mix;
            _mixWindow = window;
            _measureWithChain = measureWithChain;
            _originalLufs = originalLufs;
            _referenceAnalysis = reference;
            _referenceWindow = referenceWindow;
            OnPropertyChanged(nameof(CanCompareReference));
            Progress = 0.85;
            ProgressText = _localizationService["Master_Progress_Calibrate"];
            await RecalculateAsync(token).ConfigureAwait(true);
            Progress = 1.0;
            if (!_isClosed && _suggestion is not null)
            {
                Step = MasterAssistantStep.Suggestion;
                _compareMode = MasterCompareMode.Mastered;
                OnPropertyChanged(nameof(CompareMode));
                StartPreview();
            }
        }
        catch (OperationCanceledException)
        {
            if (!_isClosed)
            {
                Step = MasterAssistantStep.Character;
            }
        }
        catch (Exception exception) when (exception is IOException or InvalidDataException or UnauthorizedAccessException or NotSupportedException or InvalidOperationException)
        {
            ErrorText = string.Format(_localizationService.CurrentCulture, _localizationService["Master_AnalysisFailed"], exception.Message);
            Step = MasterAssistantStep.Character;
        }
    }

    private static (MasterAnalysis Analysis, AudioSource Window) AnalyzeReference(string path, CancellationToken token)
    {
        AudioSource source = AudioSourceCache.Shared.Load(path);
        token.ThrowIfCancellationRequested();
        LoudestWindowFinder finder = new(source.SampleRate);
        float[] interleaved = new float[4_096 * 2];
        for (int start = 0; start < source.FrameCount; start += 4_096)
        {
            int count = Math.Min(4_096, source.FrameCount - start);
            for (int index = 0; index < count; index++)
            {
                interleaved[index * 2] = source.Left[start + index];
                interleaved[(index * 2) + 1] = source.Right[start + index];
            }

            finder.Add(interleaved.AsSpan(0, count * 2));
        }

        (double startSeconds, double lengthSeconds) = finder.Loudest(MasterRendering.WindowSeconds);
        int startFrame = Math.Clamp((int)(startSeconds * source.SampleRate), 0, Math.Max(0, source.FrameCount - 1));
        int frameCount = Math.Clamp((int)(lengthSeconds * source.SampleRate), 1, source.FrameCount - startFrame);
        AudioSource window = source.Slice(startFrame, frameCount);
        return (MasterAnalysis.Measure(window.Left, window.Right, window.SampleRate), window);
    }

    private void RecalculateIfReady()
    {
        if (_mixAnalysis is null || _step != MasterAssistantStep.Suggestion || _isClosed)
        {
            return;
        }

        WorkTask = RecalculateAndPreviewAsync();
    }

    private async Task RecalculateAndPreviewAsync()
    {
        int version = ++_recalculationVersion;

        // Kurz warten: beim Ziehen am Regler wird nur der letzte Wert gerechnet.
        await Task.Delay(150).ConfigureAwait(true);
        if (version != _recalculationVersion || _isClosed)
        {
            return;
        }

        try
        {
            await RecalculateAsync(_cancellation.Token).ConfigureAwait(true);
        }
        catch (OperationCanceledException)
        {
            return;
        }

        if (version == _recalculationVersion && !_isClosed)
        {
            StartPreview();
        }
    }

    // Ziel bestimmen, Vorschlag bauen und auf dem Ausschnitt einmessen (im Hintergrund).
    private async Task RecalculateAsync(CancellationToken token)
    {
        if (_mixAnalysis is not { } mix || _mixWindow is not { } window)
        {
            return;
        }

        MasterTarget target = IsReferenceTarget && _referenceAnalysis is { } reference
            ? MasterTarget.FromReference(reference)
            : MasterTarget.ForPlatform(MasterAssistant.TargetOf(IsReferenceTarget ? Targets[0].Key : _selectedTargetKey));
        MasterCharacter character = _character;
        double intensity = _intensity;
        IReadOnlyList<EffectDefinition> following = _bypassesExisting ? [] : _main.ExistingMasterDevices;
        MasterSuggestion? previous = _suggestion;
        Func<IReadOnlyList<EffectDefinition>, CancellationToken, double>? measureWithChain = _measureWithChain;
        (MasterSuggestion suggestion, double masteredLufs) = await Task.Run(() =>
        {
            MasterSuggestion rebuilt = MasterAssistant.Rebuild(mix, target, character, intensity, previous);
            MasterAssistant.Calibrate(rebuilt, target, window.Left, window.Right, AnalysisSampleRate, following, token);

            // Bleiben Plugins hinter dem Vorschlag aktiv, zählt für den Vergleich der Klang mit ihnen.
            double heardLufs = measureWithChain is not null && MasterRendering.HasPlugins(following)
                ? measureWithChain([.. rebuilt.Effects, .. following], token)
                : rebuilt.ResultLufs;
            return (rebuilt, heardLufs);
        }, token).ConfigureAwait(true);
        _suggestion = suggestion;
        _masteredLufs = masteredLufs;
        PublishSuggestion(mix, target, suggestion);
    }

    private void PublishSuggestion(MasterAnalysis mix, MasterTarget target, MasterSuggestion suggestion)
    {
        CultureInfo culture = _localizationService.CurrentCulture;
        Devices.Clear();
        foreach (EffectDefinition effect in suggestion.Effects)
        {
            MasterReason? reason = suggestion.Reasons.FirstOrDefault(candidate => candidate.EffectKind == effect.Kind);
            string title = EffectCatalog.Find(effect.Kind)?.Name.ForCulture(culture) ?? effect.Kind;
            Devices.Add(new MasterDeviceRow(title, reason is null ? string.Empty : DescribeReason(reason, effect, suggestion, culture)));
        }

        Warnings.Clear();
        foreach (string warning in suggestion.Warnings)
        {
            Warnings.Add(_localizationService[warning]);
        }

        LoudnessText = string.Format(culture, _localizationService["Master_LoudnessChange"], Lufs(mix.IntegratedLufs, culture), Lufs(suggestion.ResultLufs, culture));
        bool isReached = Math.Abs(suggestion.ResultLufs - target.Lufs) <= 0.5;
        bool isSafe = suggestion.ResultTruePeak <= target.TruePeakDecibels + 0.1;
        ResultText = _localizationService[isReached && isSafe ? "Master_Result_Ok" : isSafe ? "Master_Result_NotReached" : "Master_Result_Peaks"];
        MixCurve = mix.Balance.BandDecibels;
        TargetCurve = target.Balance.BandDecibels;
        ResultCurve = suggestion.ResultBalance?.BandDecibels ?? [];
        Metrics.Clear();
        Metrics.Add(new MasterMetricRow(_localizationService["Master_Metric_Loudness"], Lufs(mix.IntegratedLufs, culture), Lufs(suggestion.ResultLufs, culture), Lufs(target.Lufs, culture)));
        Metrics.Add(new MasterMetricRow(_localizationService["Master_Metric_TruePeak"], Decibels(mix.TruePeakDecibels, culture, "dBTP"), Decibels(suggestion.ResultTruePeak, culture, "dBTP"), Decibels(target.TruePeakDecibels, culture, "dBTP")));
        Metrics.Add(new MasterMetricRow(_localizationService["Master_Metric_Dynamics"], Decibels(mix.PeakToLoudnessRatio, culture, "dB"), Decibels(suggestion.ResultTruePeak - suggestion.ResultLufs, culture, "dB"), "–"));
        Metrics.Add(new MasterMetricRow(_localizationService["Master_Metric_Width"], Percent(mix.StereoWidth, culture), Percent(mix.StereoWidth, culture), double.IsNaN(target.ReferenceWidth) ? "–" : Percent(target.ReferenceWidth, culture)));
        OnPropertyChanged(nameof(Suggestion));
        OnPropertyChanged(nameof(LoudnessText));
        OnPropertyChanged(nameof(ResultText));
        OnPropertyChanged(nameof(MixCurve));
        OnPropertyChanged(nameof(TargetCurve));
        OnPropertyChanged(nameof(ResultCurve));
        OnPropertyChanged(nameof(HasWarnings));
        RefreshCommands();
    }

    private string DescribeReason(MasterReason reason, EffectDefinition effect, MasterSuggestion suggestion, CultureInfo culture)
    {
        string Signed(double value) => value.ToString("+0.0;−0.0;0.0", culture);
        return reason.TextKey switch
        {
            "Master_Reason_Eq" => string.Format(culture, _localizationService["Master_Reason_Eq"], Signed((double)reason.Arguments[0]), Signed((double)reason.Arguments[1]),
                ((double)reason.Arguments[2]).ToString("0", culture), Signed((double)reason.Arguments[3])),
            "Master_Reason_Compressor" => string.Format(culture, _localizationService["Master_Reason_Compressor"], effect.Parameters["ratio"].ToString("0.0", culture), effect.Parameters["attack"].ToString("0", culture)),
            "Master_Reason_Multiband" => string.Format(culture, _localizationService["Master_Reason_Multiband"], ((double)reason.Arguments[0]).ToString("0.0", culture)),
            "Master_Reason_Limiter" => string.Format(culture, _localizationService["Master_Reason_Limiter"], Signed(effect.Parameters["inputGain"]), Lufs(suggestion.ResultLufs, culture),
                effect.Parameters["ceiling"].ToString("0.0", culture)),
            _ => string.Format(culture, _localizationService[reason.TextKey], ((double)reason.Arguments[0]).ToString("0.0", culture)),
        };
    }

    private static string Lufs(double value, CultureInfo culture) => double.IsNaN(value) ? "–" : value.ToString("0.0", culture) + " LUFS";

    private static string Decibels(double value, CultureInfo culture, string unit) => double.IsNaN(value) ? "–" : value.ToString("0.0", culture) + " " + unit;

    private static string Percent(double value, CultureInfo culture) => double.IsNaN(value) ? "–" : ((int)Math.Round(value * 100)).ToString(culture) + " %";

    private void StartPreview()
    {
        if (_suggestion is null || _isClosed)
        {
            return;
        }

        _main.ShowMasterPreview(_suggestion.Effects, _bypassesExisting);
        _isPreviewActive = true;
        ApplyCompareMode();
    }

    // Original: Vorschlag umgangen; Gemastert: mit Vorschlag; Referenz: Song stumm, Referenz in Schleife – auf Wunsch alle gleich laut.
    // Maßstab ist die leiseste Variante: So wird nie angehoben, und nichts übersteuert beim Abhören.
    private void ApplyCompareMode()
    {
        if (!_isPreviewActive || _suggestion is null || _mixAnalysis is null)
        {
            return;
        }

        double commonLufs = Math.Min(_originalLufs, _masteredLufs);
        if (_referenceWindow is not null && _referenceAnalysis is not null)
        {
            commonLufs = Math.Min(commonLufs, _referenceAnalysis.IntegratedLufs);
        }

        double trim = 0.0;
        AudioSource? reference = null;
        switch (_compareMode)
        {
            case MasterCompareMode.Original:
                trim = _isLoudnessCompensated ? commonLufs - _originalLufs : 0.0;
                break;
            case MasterCompareMode.Mastered:
                trim = _isLoudnessCompensated ? commonLufs - _masteredLufs : 0.0;
                break;
            case MasterCompareMode.Reference when _referenceWindow is not null && _referenceAnalysis is not null:
                double gain = _isLoudnessCompensated ? commonLufs - _referenceAnalysis.IntegratedLufs : 0.0;
                reference = Scaled(_referenceWindow, double.IsFinite(gain) ? gain : 0.0);
                break;
        }

        _main.SetMasterPreviewMode(_compareMode, double.IsFinite(trim) ? trim : 0.0, reference);
    }

    private static AudioSource Scaled(AudioSource source, double gainDecibels)
    {
        float gain = (float)Math.Pow(10.0, Math.Clamp(gainDecibels, -40.0, 12.0) / 20.0);
        return new AudioSource([.. source.Left.Select(sample => sample * gain)], [.. source.Right.Select(sample => sample * gain)], source.SampleRate);
    }

    private void Apply()
    {
        if (_suggestion is null)
        {
            return;
        }

        if (_isPreviewActive)
        {
            _main.EndMasterPreview();
            _isPreviewActive = false;
        }

        MasterAssistantSettings settings = new()
        {
            TargetKey = IsReferenceTarget ? Targets[0].Key : _selectedTargetKey,
            ReferencePath = _referencePath,
            Character = MasterAssistant.KeyOf(_character),
            Intensity = _intensity,
            BypassesExisting = _bypassesExisting,
        };
        _main.ApplyMasterAssistant(_suggestion.Effects, settings, _suggestion.ResultLufs);
        Close(applied: true);
    }

    private void RefreshCommands()
    {
        NextCommand.NotifyCanExecuteChanged();
        BackCommand.NotifyCanExecuteChanged();
        ApplyCommand.NotifyCanExecuteChanged();
        OnPropertyChanged(nameof(CanGoNext));
    }
}

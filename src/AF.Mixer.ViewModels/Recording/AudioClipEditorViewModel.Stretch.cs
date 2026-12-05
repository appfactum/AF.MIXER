using AF.Mixer.Dsp.Analysis;
using AF.Mixer.Engine.Audio;
using AF.Mixer.Model;
using CommunityToolkit.Mvvm.Input;

namespace AF.Mixer.ViewModels.Recording;

/// <summary>
/// Inspektor-Abschnitt „Tempo &amp; Dehnung“: Dehnfaktor und Länge in Takten direkt eingeben, Schnellbefehle (ganze Takte,
/// halbe/doppelte Geschwindigkeit, Original), Quelltempo erkennen und Dehn-Art. Jede Änderung ist ein Rückgängig-Schritt.
/// </summary>
public sealed partial class AudioClipEditorViewModel
{
    private static readonly string[] StretchPropertyNames =
        [nameof(StretchPercent), nameof(StretchText), nameof(IsStretched), nameof(StretchLengthText), nameof(SourceTempoText), nameof(HeardTempoText), nameof(IsWarped), nameof(IsStretchExtreme)];

    private IRelayCommand? _fitToBarsCommand;
    private IRelayCommand? _halfSpeedCommand;
    private IRelayCommand? _doubleSpeedCommand;
    private IRelayCommand? _resetStretchCommand;
    private IRelayCommand? _lengthenCommand;
    private IRelayCommand? _shortenCommand;
    private IAsyncRelayCommand? _detectTempoCommand;

    /// <summary>Dehnung in Prozent der Originallänge (100 = Original; 25 … 400).</summary>
    public double StretchPercent
    {
        get => Math.Round(Clip.StretchFactor * 100.0, 1);
        set
        {
            if (double.IsFinite(value) && Math.Abs((value / 100.0) - Clip.StretchFactor) > 1e-4)
            {
                Clip.Track.SetClipStretchFactor(Clip, value / 100.0);
                RefreshStretch();
            }
        }
    }

    /// <summary>Kennzeichen „×1,25“.</summary>
    public string StretchText => Clip.StretchText(_localizationService.CurrentCulture);

    /// <summary>True, wenn der Clip gedehnt oder gestaucht ist.</summary>
    public bool IsStretched => Clip.IsStretched;

    /// <summary>True, wenn die Dehnung außerhalb von ×0,5 … ×2 liegt (Klang leidet hörbar).</summary>
    public bool IsStretchExtreme => Clip.StretchFactor > TrackViewModel.StretchQualityLimit + 1e-6 || Clip.StretchFactor < (1.0 / TrackViewModel.StretchQualityLimit) - 1e-6;

    /// <summary>Länge in Takten („2,5 Takte“).</summary>
    public string StretchLengthText => string.Format(_localizationService.CurrentCulture, _localizationService["Stretch_Bars"],
        (Clip.LengthBeats / Clip.Track.BeatsPerBar).ToString("0.##", _localizationService.CurrentCulture));

    /// <summary>Tempo, in dem das Material zu hören ist („klingt wie 96 BPM“); leer ohne Tempo-Folgen.</summary>
    public string HeardTempoText => Audio.IsWarped && Audio.SourceTempoBeatsPerMinute > 0
        ? string.Format(_localizationService.CurrentCulture, _localizationService["Stretch_HeardTempo"],
            (Clip.Track.ProjectTempoBeatsPerMinute / Clip.StretchFactor).ToString("0.#", _localizationService.CurrentCulture))
        : string.Empty;

    /// <summary>Auf eine sinnvolle Zahl ganzer Takte dehnen.</summary>
    public IRelayCommand FitToBarsCommand => _fitToBarsCommand ??= new RelayCommand(() => stretchAndRefresh(() => Clip.Track.FitClipToBars(Clip)));

    /// <summary>Halbe Geschwindigkeit (doppelte Länge).</summary>
    public IRelayCommand HalfSpeedCommand => _halfSpeedCommand ??= new RelayCommand(
        () => stretchAndRefresh(() => Clip.Track.SetClipStretchFactor(Clip, Clip.StretchFactor * 2.0)),
        () => Clip.StretchFactor * 2.0 <= TrackViewModel.MaximumStretchFactor + 1e-9);

    /// <summary>Doppelte Geschwindigkeit (halbe Länge).</summary>
    public IRelayCommand DoubleSpeedCommand => _doubleSpeedCommand ??= new RelayCommand(
        () => stretchAndRefresh(() => Clip.Track.SetClipStretchFactor(Clip, Clip.StretchFactor / 2.0)),
        () => Clip.StretchFactor / 2.0 >= TrackViewModel.MinimumStretchFactor - 1e-9);

    /// <summary>Originallänge (×1).</summary>
    public IRelayCommand ResetStretchCommand => _resetStretchCommand ??= new RelayCommand(
        () => stretchAndRefresh(() => Clip.Track.SetClipStretchFactor(Clip, 1.0)), () => Clip.IsStretched);

    /// <summary>Einen Schlag länger dehnen.</summary>
    public IRelayCommand LengthenCommand => _lengthenCommand ??= new RelayCommand(() => stretchAndRefresh(() => Clip.Track.StretchClipTo(Clip, Clip.LengthBeats + 1.0)));

    /// <summary>Einen Schlag kürzer stauchen.</summary>
    public IRelayCommand ShortenCommand => _shortenCommand ??= new RelayCommand(
        () => stretchAndRefresh(() => Clip.Track.StretchClipTo(Clip, Clip.LengthBeats - 1.0)), () => Clip.LengthBeats > 1.0 + 1e-9);

    /// <summary>Tempo der Aufnahme erkennen und als Quelltempo übernehmen (der Clip folgt danach dem Projekttempo).</summary>
    public IAsyncRelayCommand DetectTempoCommand => _detectTempoCommand ??= new AsyncRelayCommand(detectTempoAsync);

    /// <summary>Meldet alle Werte der Dehnung neu (nach Ziehen im Arranger, Rückgängig, Menübefehlen).</summary>
    public void RefreshStretch()
    {
        foreach (string propertyName in StretchPropertyNames)
        {
            OnPropertyChanged(propertyName);
        }

        HalfSpeedCommand.NotifyCanExecuteChanged();
        DoubleSpeedCommand.NotifyCanExecuteChanged();
        ResetStretchCommand.NotifyCanExecuteChanged();
        ShortenCommand.NotifyCanExecuteChanged();
    }

    /// <summary>
    /// Wählt aus einer Tempo-Schätzung die Lesart nahe am Projekttempo: Erkennungen liegen oft um den Faktor 2 daneben.
    /// </summary>
    public static double ChooseTempoNear(double detectedBeatsPerMinute, double projectBeatsPerMinute)
    {
        double[] candidates = [detectedBeatsPerMinute / 2.0, detectedBeatsPerMinute, detectedBeatsPerMinute * 2.0];
        return candidates.Where(candidate => candidate is >= 40.0 and <= 260.0)
            .DefaultIfEmpty(detectedBeatsPerMinute)
            .MinBy(candidate => Math.Abs(Math.Log2(candidate / Math.Max(1.0, projectBeatsPerMinute))));
    }

    private void stretchAndRefresh(Action stretch)
    {
        stretch();
        RefreshStretch();
    }

    private async Task detectTempoAsync()
    {
        if (Audio.ActiveTake is not AudioTakeDefinition take || take.FilePath.Length == 0)
        {
            return;
        }

        double projectTempo = Clip.Track.ProjectTempoBeatsPerMinute;
        double startSeconds = take.FileOffsetSeconds + Audio.SourceOffsetSeconds;
        double lengthSeconds = Math.Max(4.0, Clip.LengthBeats * 60.0 / Math.Max(1.0, projectTempo) / Audio.WarpLengthFactor(projectTempo));
        TempoEstimate? estimate;
        try
        {
            estimate = await Task.Run(() =>
            {
                AudioSource source = AudioSourceCache.Shared.Load(take.FilePath);
                int first = Math.Clamp((int)(startSeconds * source.SampleRate), 0, source.FrameCount);
                int count = Math.Clamp((int)(lengthSeconds * source.SampleRate), 0, source.FrameCount - first);
                float[] mono = AudioFeatures.Mono(source.Left.AsSpan(first, count).ToArray(), source.Right.AsSpan(first, count).ToArray());
                return TempoDetector.Detect(mono, (int)source.SampleRate);
            }).ConfigureAwait(true);
        }
        catch (Exception exception) when (exception is IOException or InvalidDataException or UnauthorizedAccessException or NotSupportedException or ArgumentException)
        {
            estimate = null;
        }

        if (estimate is not { BeatsPerMinute: > 0 } found)
        {
            return;
        }

        double tempo = Math.Round(ChooseTempoNear(found.BeatsPerMinute, projectTempo), 1);
        EditAudio(audio =>
        {
            audio.IsWarped = true;
            audio.SourceTempoBeatsPerMinute = tempo;
        }, "Edit_DetectTempo");
        RefreshStretch();
    }
}

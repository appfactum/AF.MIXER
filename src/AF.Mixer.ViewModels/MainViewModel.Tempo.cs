using AF.Mixer.Model;
using AF.Mixer.ViewModels.Menus;
using AF.Mixer.ViewModels.Tempo;
using CommunityToolkit.Mvvm.Input;

namespace AF.Mixer.ViewModels;

/// <summary>Tempospur und Taktartwechsel: Engine nachziehen, Anzeigen in der Kopfzeile, Menü des Lineals.</summary>
public sealed partial class MainViewModel
{
    private string _shownTempoText = string.Empty;
    private string _shownTimeSignatureText = string.Empty;

    /// <summary>
    /// Nach jeder Änderung der Tempospur oder der Taktarten (auch Rückgängig): Tempokarte der Engine tauschen (die
    /// Wiedergabe bleibt auf ihrem Schlag), Audio neu dehnen, Automation, Songende und Raster aktualisieren.
    /// </summary>
    private void OnTempoMapChanged()
    {
        double positionBeats = _playbackEngine?.PositionBeats ?? 0.0;
        if (_playbackEngine is not null)
        {
            _playbackEngine.RefreshTempoMap();
            foreach (TrackViewModel track in Tracks.Where(track => track.IsAudioTrack))
            {
                _ = _playbackEngine.RefreshAudioClipsAsync(track.Runtime);
            }

            _playbackEngine.RefreshAutomation();
            _playbackEngine.RefreshSongEnd();
        }

        Arrangement.SetMeter(TempoTrack.MeterMap, TempoTrack.MeterMap.StartBeatsPerBar);
        _automationView?.NotifyMeterChanged();
        PianoRoll.RefreshProjectKey(_project);
        OnPropertyChanged(nameof(TempoMenu));
        OnPropertyChanged(nameof(TimeSignatureMenu));
        RefreshTempoAndMeterTexts(positionBeats, force: true);
        RefreshTimeAndPerformance(positionBeats);
        RaiseLoopChanged();
        MarkProjectChanged();
    }

    // Tempo und Taktart in der Kopfzeile folgen der Wiedergabeposition (nur melden, wenn sich der Text ändert).
    private void RefreshTempoAndMeterTexts(double positionBeats, bool force = false)
    {
        string tempoText = TempoTrack.TempoMap.TempoAt(positionBeats).ToString("0.##", _localizationService.CurrentCulture);
        if (force || !string.Equals(tempoText, _shownTempoText, StringComparison.Ordinal))
        {
            _shownTempoText = tempoText;
            OnPropertyChanged(nameof(TempoText));
            OnPropertyChanged(nameof(CurrentTempo));
        }

        MeterSegment meter = TempoTrack.MeterMap.SegmentAtBeat(positionBeats);
        string signatureText = TempoTrackViewModel.FormatSignature(meter.Numerator, meter.Denominator);
        if (force || !string.Equals(signatureText, _shownTimeSignatureText, StringComparison.Ordinal))
        {
            _shownTimeSignatureText = signatureText;
            OnPropertyChanged(nameof(TimeSignatureText));
        }
    }

    /// <summary>Einträge für Tempo und Taktart im Menü des Lineals an einer Stelle.</summary>
    private List<MenuEntryViewModel> BuildTempoMenuEntries(double beat)
    {
        CultureInfo culture = _localizationService.CurrentCulture;
        MeterMap meter = TempoTrack.MeterMap;
        int bar = meter.BarAtBeat(Math.Max(0.0, beat));
        MeterSegment current = meter.SegmentAtBar(bar);
        List<MenuEntryViewModel> signatures = [.. TempoTrackViewModel.CommonTimeSignatures.Select(signature => MenuEntryViewModel.Item(
            TempoTrackViewModel.FormatSignature(signature.Numerator, signature.Denominator),
            new RelayCommand(() => TempoTrack.SetTimeSignature(bar, signature.Numerator, signature.Denominator)),
            current.StartBar == bar && current.Numerator == signature.Numerator && current.Denominator == signature.Denominator))];
        if (TempoTrack.HasTimeSignatureChangeAt(bar))
        {
            signatures.Add(MenuEntryViewModel.Separator());
            signatures.Add(MenuEntryViewModel.Item(_localizationService["Tempo_RemoveTimeSignature"], new RelayCommand(() => TempoTrack.RemoveTimeSignature(bar))));
        }

        List<MenuEntryViewModel> entries =
        [
            MenuEntryViewModel.Submenu(string.Format(culture, _localizationService["Tempo_TimeSignatureFromBar"], bar + 1), signatures),
        ];
        if (bar > 0)
        {
            entries.Add(MenuEntryViewModel.Item(
                string.Format(culture, _localizationService["Tempo_AddChangeAtBar"], bar + 1),
                new RelayCommand(() => TempoTrack.AddPointAtBar(bar))));
        }

        entries.Add(MenuEntryViewModel.Item(_localizationService["Tempo_ShowTrack"], TempoTrack.ToggleVisibilityCommand, TempoTrack.IsVisible));
        entries.Add(MenuEntryViewModel.Separator());
        entries.AddRange(BuildPunchMenuEntries(beat));
        List<MenuEntryViewModel> buildUp = BuildBuildUpMenuEntries(beat);
        if (buildUp.Count > 0)
        {
            entries.Add(MenuEntryViewModel.Separator());
            entries.AddRange(buildUp);
        }

        return entries;
    }
}

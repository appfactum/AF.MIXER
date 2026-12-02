using AF.Mixer.Model;
using AF.Mixer.ViewModels.Instruments;

namespace AF.Mixer.ViewModels;

/// <summary>Klangbank des AF GMSynth: eine Bank für das ganze Projekt, zuletzt geladene Bänke, Lieblingsklänge.</summary>
public sealed partial class MainViewModel
{
    private const int MaximumRecentGmBanks = 8;

    /// <summary>Einstellungen des AF GMSynth im Projekt (Kopie; ändern mit <see cref="ApplyGeneralMidi"/>).</summary>
    public GeneralMidiSettings GeneralMidi => _project.GeneralMidi.Clone();

    /// <summary>
    /// Übernimmt Klangbank, Betriebsart, Stimmenzahl und Lesart der Bankwahl für alle AF-GMSynth-Spuren des Projekts.
    /// Die Instrumente werden neu gebaut; offene Editoren zeigen danach die neue Bank.
    /// </summary>
    public void ApplyGeneralMidi(GeneralMidiSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        settings.VoiceLimit = Math.Clamp(settings.VoiceLimit, 32, 512);
        _project.GeneralMidi = settings.Clone();
        _playbackEngine?.RefreshGeneralMidi(force: true);
        foreach (TrackViewModel track in Tracks.Where(track => track.InstrumentKind == InstrumentKind.GmSynth))
        {
            track.RefreshAfterInstrumentRebuild(track.Runtime.InstrumentLoadProblem);
        }

        MarkProjectChanged();
        foreach (InstrumentEditorViewModel editor in InstrumentEditors)
        {
            editor.GmEditor?.ReloadBank();
        }
    }

    /// <summary>
    /// Macht eine Bank-Datei (.sf2, .sf3, .dls) zur Klangbank des Projekts; die Spur wird, falls nötig, ein AF GMSynth.
    /// Ist die Datei keine lesbare Bank, bleibt alles, wie es ist, und die Statuszeile sagt es.
    /// </summary>
    public async Task LoadGmBankFromPathAsync(TrackViewModel track, string bankPath)
    {
        ArgumentNullException.ThrowIfNull(track);
        try
        {
            Engine.Playback.GmBankLocator.EnsureDecoder();
            await Task.Run(() => Dsp.Instruments.General.GmBankHost.Load(bankPath)).ConfigureAwait(true);
        }
        catch (Exception exception) when (exception is InvalidDataException or IOException or UnauthorizedAccessException or ArgumentException)
        {
            StatusText = string.Format(_localizationService.CurrentCulture, _localizationService["Gm_BankUnreadable"], Path.GetFileName(bankPath));
            return;
        }

        RememberGmBank(bankPath);
        GeneralMidiSettings settings = _project.GeneralMidi.Clone();
        settings.BankPaths = [bankPath];
        ApplyGeneralMidi(settings);
        if (track.InstrumentKind != InstrumentKind.GmSynth)
        {
            string identifier = Engine.Playback.InstrumentCatalog.Info(InstrumentKind.GmSynth).DefaultPresetIdentifier;
            await track.ApplySoundAsync(new Editing.TrackSoundState(InstrumentKind.GmSynth, identifier, string.Empty, string.Empty, 0), "Edit_ChangeInstrument").ConfigureAwait(true);
        }

        StatusText = string.Format(_localizationService.CurrentCulture, _localizationService["Gm_BankLoaded"], Path.GetFileName(bankPath));
    }

    private GmEditorServices CreateGmServices() => new(
        _fileDialogService,
        text => StatusText = text,
        () => _project.GeneralMidi,
        ApplyGeneralMidi,
        () => _settings.RecentGmBanks,
        RememberGmBank,
        () => _settings.GmFavorites,
        SetGmFavorite);

    private void RememberGmBank(string path)
    {
        _settings.RecentGmBanks.RemoveAll(known => string.Equals(known, path, StringComparison.OrdinalIgnoreCase));
        _settings.RecentGmBanks.Insert(0, path);
        if (_settings.RecentGmBanks.Count > MaximumRecentGmBanks)
        {
            _settings.RecentGmBanks.RemoveRange(MaximumRecentGmBanks, _settings.RecentGmBanks.Count - MaximumRecentGmBanks);
        }

        SaveSettings();
    }

    private void SetGmFavorite(string identifier, bool isFavorite)
    {
        _settings.GmFavorites.Remove(identifier);
        if (isFavorite)
        {
            _settings.GmFavorites.Add(identifier);
        }

        SaveSettings();
    }
}

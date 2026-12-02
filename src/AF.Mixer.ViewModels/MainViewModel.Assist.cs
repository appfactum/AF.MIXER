using AF.Mixer.Model;
using AF.Mixer.ViewModels.Assist;
using AF.Mixer.ViewModels.Editing;
using CommunityToolkit.Mvvm.Input;

namespace AF.Mixer.ViewModels;

/// <summary>Etappe 8: Assistenz – Begleitmusiker, Mix-Analyse, Smart Doctor, Coach-Lernpfade.</summary>
public sealed partial class MainViewModel
{
    /// <summary>Begleitmusiker.</summary>
    public AccompanistViewModel Accompanist { get; private set; } = null!;

    /// <summary>Begleitmusiker öffnen.</summary>
    public IRelayCommand OpenAccompanistCommand { get; private set; } = null!;

    /// <summary>
    /// Ersetzt die bisherige Begleitung (Spuren mit <see cref="TrackDefinition.AccompanistPart"/>) durch neue Spuren
    /// – ein Rückgängig-Schritt; das Projekt wird dafür neu aufgebaut.
    /// </summary>
    public void ApplyAccompaniment(IReadOnlyList<TrackDefinition> newTracks, string descriptionKey)
    {
        ArgumentNullException.ThrowIfNull(newTracks);
        int selectedIndex = Math.Max(0, Tracks.IndexOf(_selectedTrack ?? Tracks.FirstOrDefault()!));
        ChangeStructure(descriptionKey, () =>
        {
            List<TrackDefinition> after = [.. _project.Tracks.Where(track => track.AccompanistPart.Length == 0), .. newTracks];
            _project.Tracks.Clear();
            _project.Tracks.AddRange(after);
        }, () => Math.Min(selectedIndex, _project.Tracks.Count - 1));
        StatusText = newTracks.Count > 0
            ? string.Format(_localizationService.CurrentCulture, _localizationService["Status_AccompanimentAdded"], newTracks.Count)
            : _localizationService["Status_AccompanimentRemoved"];
    }

    private void InitializeAssist()
    {
        Accompanist = new AccompanistViewModel(this, _localizationService);
        InitializeMixAssist();
        InitializeDoctor();
        InitializeCoach();
        OpenAccompanistCommand = new RelayCommand(() => Accompanist.Open());
    }
}

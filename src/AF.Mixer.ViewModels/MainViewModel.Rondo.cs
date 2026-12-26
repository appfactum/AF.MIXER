using AF.Mixer.Model;
using AF.Mixer.ViewModels.Launcher;
using AF.Mixer.ViewModels.Menus;
using AF.Mixer.ViewModels.Rondo;
using AF.Mixer.ViewModels.Settings;
using CommunityToolkit.Mvvm.Input;

namespace AF.Mixer.ViewModels;

/// <summary>AF Rondo: Ring-Sequenzer als eigene Clip-Art, mit einem Fenster, das dem geöffneten Clip folgt.</summary>
public sealed partial class MainViewModel
{
    private const int NewRondoClipBars = 8;

    private RondoConductor? _rondoConductor;
    private RondoViewModel? _rondo;
    private RelayCommand? _openRondoCommand;
    private (Guid TrackIdentifier, int ClipIndex, int SceneIndex)? _rondoClipToRestore;

    /// <summary>Hält die Noten aller Rondo-Clips aktuell.</summary>
    public RondoConductor RondoConductor => _rondoConductor ??= new RondoConductor(() => _project, () => _playbackEngine, () => Tracks);

    /// <summary>Fenster-Modell von AF Rondo.</summary>
    public RondoViewModel Rondo => _rondo ??= new RondoViewModel(new RondoServices(
        _localizationService,
        RondoConductor,
        () => _project,
        () => _playbackEngine,
        () => ClipLauncher,
        TogglePlaybackCommand,
        ShowStatus,
        (track, targetKey) => _devices?.TargetFor(track) is { } target ? _devices.BuildParameterMenu(target, targetKey) : [],
        MarkProjectChanged));

    /// <summary>Das Rondo-Fenster ist offen.</summary>
    public bool IsRondoWindowOpen
    {
        get;
        private set => SetProperty(ref field, value);
    }

    /// <summary>Das Rondo-Fenster soll erscheinen oder nach vorn kommen.</summary>
    public event EventHandler? RondoWindowActivationRequested;

    /// <summary>Zuletzt benutzte Lage des Rondo-Fensters; null, wenn es noch nie offen war.</summary>
    public MixerWindowPlacement? RondoWindowPlacement => _settings.RondoWindowPlacement;

    /// <summary>Weniger Bewegung in der Oberfläche.</summary>
    public bool ReducesMotion => _settings.ReduceMotion;

    /// <summary>
    /// Öffnet AF Rondo: für den gewählten Rondo-Clip, sonst für einen der gewählten Spur, sonst mit einem neuen Clip an
    /// der Abspielposition.
    /// </summary>
    public IRelayCommand OpenRondoCommand => _openRondoCommand ??= new RelayCommand(openRondoForSelection, () => _selectedTrack is { IsAudioTrack: false });

    /// <summary>Öffnet einen Rondo-Clip im Rondo-Fenster.</summary>
    public void OpenRondo(ClipViewModel clip)
    {
        ArgumentNullException.ThrowIfNull(clip);
        if (!clip.IsRondo)
        {
            return;
        }

        Arrangement.SelectClip(clip);
        SelectTrack(clip.Track);
        RondoConductor.UpdateIfNeeded();
        Rondo.Open(clip);
        showRondoWindow();
    }

    /// <summary>Öffnet den Rondo-Clip eines Launcher-Platzes.</summary>
    public void OpenLauncherRondo(TrackViewModel track, int sceneIndex)
    {
        ArgumentNullException.ThrowIfNull(track);
        SelectTrack(track);
        RondoConductor.UpdateIfNeeded();
        Rondo.OpenLauncherClip(track, sceneIndex);
        showRondoWindow();
    }

    /// <summary>
    /// Legt einen Rondo-Clip mit passendem Startmuster an und öffnet ihn. Liegt an der Stelle schon ein Clip, rückt der
    /// neue in die nächste Lücke; seine Länge richtet sich nach dem freien Platz (höchstens acht Takte).
    /// </summary>
    /// <returns>Der neue Clip oder null bei Audiospuren.</returns>
    public ClipViewModel? CreateRondoClip(TrackViewModel track, double atBeat)
    {
        ArgumentNullException.ThrowIfNull(track);
        if (track.IsAudioTrack)
        {
            return null;
        }

        MeterMap meterMap = MeterMap.FromProject(_project);
        double startBeat = meterMap.BarStartBeat(meterMap.BarAtBeat(Math.Max(0.0, atBeat)));
        double barBeats = meterMap.BarLengthAt(startBeat);
        double endBeat = startBeat + (NewRondoClipBars * barBeats);
        foreach (MidiClipDefinition clip in track.Runtime.Definition.Clips.OrderBy(clip => clip.StartBeat))
        {
            double clipEnd = clip.StartBeat + clip.LengthBeats;
            if (clip.StartBeat <= startBeat + 1e-6 && clipEnd > startBeat + 1e-6)
            {
                startBeat = Math.Ceiling((clipEnd / barBeats) - 1e-6) * barBeats;
                endBeat = startBeat + (NewRondoClipBars * barBeats);
            }
            else if (clip.StartBeat > startBeat + 1e-6 && clip.StartBeat < endBeat)
            {
                endBeat = clip.StartBeat;
            }
        }

        ClipViewModel created = track.AddClip(
            RondoFactory.CreateClip(_project, track.Runtime.Definition, _localizationService["Rondo_ClipName"], startBeat, Math.Max(barBeats, endBeat - startBeat)),
            "Edit_RondoCreate");
        OpenRondo(created);
        return created;
    }

    /// <summary>Rechtsklick auf eine leere Stelle einer Spur: Clip einfügen, auf Instrumentenspuren auch neue Clips anlegen.</summary>
    public IReadOnlyList<MenuEntryViewModel> BuildLaneMenu(TrackViewModel track, double beat)
    {
        ArgumentNullException.ThrowIfNull(track);
        MenuEntryViewModel pasteEntry = MenuEntryViewModel.Action(
            _localizationService["LaneMenu_Paste"],
            new RelayCommand(() => Arrangement.PasteClip(track, beat), () => Arrangement.CanPasteClip(track)),
            string.Empty,
            "Help_LaneMenuPaste");
        if (track.IsAudioTrack)
        {
            return [pasteEntry];
        }

        MeterMap meterMap = MeterMap.FromProject(_project);
        double barStart = meterMap.BarStartBeat(meterMap.BarAtBeat(Math.Max(0.0, beat)));
        return
        [
            pasteEntry,
            MenuEntryViewModel.Separator(),
            MenuEntryViewModel.Action(_localizationService["LaneMenu_NewRondo"], new RelayCommand(() => CreateRondoClip(track, beat)), string.Empty, "Help_LaneMenuNewRondo"),
            MenuEntryViewModel.Action(
                _localizationService["LaneMenu_NewClip"],
                new RelayCommand(() => OpenClipInEditor(track.CreateClip(barStart, meterMap.BarLengthAt(barStart)))),
                string.Empty,
                "Help_LaneMenuNewClip"),
        ];
    }

    /// <summary>Das Rondo-Fenster wurde geschlossen.</summary>
    public void OnRondoWindowClosed()
    {
        Rondo.CommitPendingEdit();
        IsRondoWindowOpen = false;
    }

    /// <summary>Merkt sich die Lage des Rondo-Fensters für das nächste Öffnen.</summary>
    public void RememberRondoWindowPlacement(MixerWindowPlacement placement)
    {
        ArgumentNullException.ThrowIfNull(placement);
        if (_settings.RondoWindowPlacement != placement)
        {
            _settings.RondoWindowPlacement = placement;
            SaveSettings();
        }
    }

    // Einmal beim Programmstart: Änderungen am Song an den Rechner melden.
    private void connectRondo()
    {
        UndoHistory.HistoryChanged += (_, _) => RondoConductor.Invalidate();
        RondoConductor.ClipComposed += (_, clip) =>
        {
            // Steht der Clip auch in der Piano-Roll, zeigt sie die neuen Noten.
            if (ReferenceEquals(PianoRoll.Clip?.Definition, clip) && PianoRoll.Track is { IsEditInProgress: false })
            {
                PianoRoll.RefreshNotes();
            }
        };
        ClipLauncher.ClipPreparer = RondoConductor.PrepareForLauncher;
        ClipLauncher.NewRondoRequested = createLauncherRondo;
        ClipLauncher.SlotsRestored += (_, _) =>
        {
            RondoConductor.Invalidate();
            _rondo?.RefreshLauncherClip();
        };
        ClipLauncher.ScenesRestructured += (_, _) =>
        {
            if (_rondo is { IsLauncherClip: true })
            {
                _rondo.Close();
            }
        };
    }

    private void createLauncherRondo(LauncherSlotViewModel slot)
    {
        MidiClipDefinition clip = RondoFactory.CreateClip(_project, slot.Track.Runtime.Definition, _localizationService["Rondo_ClipName"], 0.0, 4.0 * MeterMap.FromProject(_project).StartBeatsPerBar);
        ClipLauncher.SetSlot(slot, clip, "Edit_RondoCreate");
        RondoConductor.Update();
        OpenLauncherRondo(slot.Track, slot.SceneIndex);
    }

    private void openRondoForSelection()
    {
        if (Arrangement.SelectedClip is { IsRondo: true } selectedClip)
        {
            OpenRondo(selectedClip);
            return;
        }

        if (_selectedTrack is not { IsAudioTrack: false } track)
        {
            return;
        }

        double playheadBeat = _playbackEngine?.PositionBeats ?? 0.0;
        ClipViewModel? existingClip = track.Clips.Where(clip => clip.IsRondo)
            .OrderBy(clip => clip.StartBeat <= playheadBeat && playheadBeat < clip.EndBeat ? 0.0 : 1.0 + Math.Abs(clip.StartBeat - playheadBeat))
            .FirstOrDefault();
        if (existingClip is not null)
        {
            OpenRondo(existingClip);
        }
        else
        {
            CreateRondoClip(track, playheadBeat);
        }
    }

    private void showRondoWindow()
    {
        IsRondoWindowOpen = true;
        RondoWindowActivationRequested?.Invoke(this, EventArgs.Empty);
    }

    // Beim Neuaufbau des Projekts (Spur hinzugefügt …) bleibt das Fenster beim selben Clip.
    private (Guid TrackIdentifier, int ClipIndex, int SceneIndex)? rememberRondoClip()
        => _rondo is { HasClip: true, Track: TrackViewModel track, Clip: MidiClipDefinition clip }
            ? (track.Runtime.Definition.Identifier, track.Runtime.Definition.Clips.IndexOf(clip), track.Runtime.Definition.LauncherSlots.Find(slot => ReferenceEquals(slot.Clip, clip))?.SceneIndex ?? -1)
            : null;

    private void restoreRondoClip((Guid TrackIdentifier, int ClipIndex, int SceneIndex)? remembered)
    {
        RondoConductor.Update();
        if (_rondo is null)
        {
            return;
        }

        if (remembered is not (Guid trackIdentifier, int clipIndex, int sceneIndex)
            || Tracks.FirstOrDefault(track => track.Runtime.Definition.Identifier == trackIdentifier) is not TrackViewModel rememberedTrack)
        {
            _rondo.Close();
        }
        else if (sceneIndex >= 0)
        {
            _rondo.OpenLauncherClip(rememberedTrack, sceneIndex);
        }
        else if ((uint)clipIndex < (uint)rememberedTrack.Clips.Count)
        {
            _rondo.Open(rememberedTrack.Clips[clipIndex]);
        }
        else
        {
            _rondo.Close();
        }
    }
}

using AF.Mixer.Dsp.Instruments.Pads;
using AF.Mixer.Engine.Playback;
using AF.Mixer.Model;
using AF.Mixer.ViewModels.Devices;
using AF.Mixer.ViewModels.Editing;
using AF.Mixer.ViewModels.Services;
using AF.Mixer.ViewModels.Settings;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AF.Mixer.ViewModels.Instruments;

/// <summary>Seiten des Editors von AF Pads.</summary>
public enum PadsEditorPage
{
    /// <summary>16 Pads der Bank und das gewählte Pad mit Wellenform und Reglern.</summary>
    Pads,

    /// <summary>Loops zerlegen.</summary>
    Slice,

    /// <summary>Kanalzüge der Pads, Busse und Summe.</summary>
    Mix,

    /// <summary>Klangkarte.</summary>
    SoundMap,

    /// <summary>Kits.</summary>
    Kits,
}

/// <summary>Dienste für den Editor von AF Pads.</summary>
/// <param name="Library">Eigene Kits (Presets\Pads).</param>
/// <param name="Dialogs">Dialoge (Namen eingeben, Fragen).</param>
/// <param name="Files">Datei- und Ordner-Dialoge.</param>
/// <param name="ReportStatus">Meldung in der Statuszeile.</param>
/// <param name="SampleFolder">Ordner für aufgenommene und gerechnete Klänge des Projekts.</param>
/// <param name="ProjectKey">Tonart des Projekts (Grundton 0–11, Moll).</param>
/// <param name="ProjectTempo">Tempo des Projekts in BPM.</param>
/// <param name="SetBusChannel">Bus als eigenen Mixer-Kanal ein- oder ausschalten (baut das Projekt neu auf).</param>
/// <param name="PreviewSample">Klang über das Vorhören abspielen (null = nicht möglich).</param>
/// <param name="Capture">Aufnahme der Engine (Eingang, Summe, Rückblick); null = keine Aufnahme möglich.</param>
public sealed record PadsEditorServices(
    PadsPresetLibrary Library,
    IDialogService Dialogs,
    IFileDialogService Files,
    Action<string> ReportStatus,
    Func<string> SampleFolder,
    Func<(int Root, bool IsMinor)> ProjectKey,
    Func<double> ProjectTempo,
    Action<TrackViewModel, int, bool>? SetBusChannel = null,
    Action<PadSample>? PreviewSample = null,
    Func<Engine.Audio.PadsCapture?>? Capture = null);

/// <summary>
/// Editor von AF Pads im Instrument-Fenster. Einsteiger sehen die 16 Pads der Bank A und vier große Regler für das
/// gewählte Pad (Tonhöhe, Länge, Helligkeit, Pegel) sowie die Kits; ab Standard gibt es die vier Bänke und die Seiten
/// Pads, Zerlegen, Mischen, Klangkarte und Kits; Experte zeigt dazu alle Ebenen mit Anschlagzonen, die Notennummern
/// und die übrigen Regler. Ein Klick oben auf ein Pad klingt lauter als unten. Jede Änderung ist sofort zu hören,
/// landet als eigenes Kit in der Spur und lässt sich rückgängig machen.
/// </summary>
public sealed partial class PadsEditorViewModel : ObservableObject, ISoundPresetHost
{
    private readonly TrackViewModel _track;
    private readonly InstrumentCardViewModel _card;
    private readonly ILocalizationService _localizationService;
    private readonly UndoHistory _undoHistory;
    private readonly PadsEditorServices? _services;
    private readonly PadEditor _padEditor;
    private PadsParameters _kit;
    private string _kitData;
    private PadsParameters _referenceKit;
    private PadsEditorPage _page;
    private int _selectedBank;
    private int _selectedPad;
    private int _selectedLayer;
    private IReadOnlyList<double> _waveform = [];
    private string _waveformKey = string.Empty;
    private int _heldPadNote = -1;

    /// <summary>Erzeugt den Editor für eine Spur mit AF Pads.</summary>
    public PadsEditorViewModel(TrackViewModel track, InstrumentCardViewModel card, ILocalizationService localizationService, UndoHistory undoHistory, AreaLevel level, PadsEditorServices? services = null)
    {
        _track = track;
        _card = card;
        _localizationService = localizationService;
        _undoHistory = undoHistory;
        _services = services;
        Level = level;
        _padEditor = new PadEditor(this);
        _kit = LoadStoredKit();
        _kitData = PadsSerializer.Encode(_kit);
        _referenceKit = LoadReferenceKit();
        _selectedPad = FirstPadWithSound();
        _selectedBank = _selectedPad / PadsParameters.PadsPerBank;
        Pads = [.. Enumerable.Range(0, PadsParameters.PadCount).Select(index => new PadCellViewModel(this, index))];
        Banks = [.. Enumerable.Range(0, PadsParameters.BankCount).Select(bank => new PadsBankViewModel(this, bank))];
        LayerChips = [.. Enumerable.Range(0, PadsParameters.MaximumLayers).Select(index => new PadLayerChipViewModel(this, index))];
        BeginnerKnobs = BuildBeginnerKnobs();
        Channels = BuildChannels();
        Buses = BuildBuses();
        MasterEffect = new PadsEffectSlotViewModel(this, "master.fx", kit => kit.MasterEffects, 0, PadsMixing.BusEffectKinds);
        RevertToPresetCommand = new RelayCommand(RevertToPreset, () => IsEdited);
        AddLayerCommand = new RelayCommand(AddLayer, () => SelectedPad.Layers.Count < VisibleLayerLimit);
        RemoveLayerCommand = new RelayCommand(RemoveLayer, () => _selectedLayer < SelectedPad.Layers.Count);
        LoadFileCommand = new RelayCommand(LoadFileIntoSelectedPad);
        LoadFolderCommand = new RelayCommand(LoadFolderIntoBank);
        SimilarSoundCommand = new RelayCommand(UseSimilarSound, () => _selectedLayer < SelectedPad.Layers.Count);
        TuneToKeyCommand = new RelayCommand(TuneSelectedPadToKey, () => SelectedPad.HasSound);
        NewKitCommand = new RelayCommand(ClearKit);
        InsertDemoPatternCommand = new RelayCommand(InsertDemoPattern);
        Presets = new SoundPresetBrowserViewModel(this, services?.Library, services?.Dialogs, services?.ReportStatus);
        InitializeSlicing();
        InitializeSoundMap();
        InitializeRecording();
        BuildModules();
        level.PropertyChanged += (_, _) =>
        {
            if (level.IsBeginner && _page is not (PadsEditorPage.Pads or PadsEditorPage.Kits))
            {
                _page = PadsEditorPage.Pads;
            }

            if (level.IsBeginner)
            {
                SelectedBank = 0;
            }

            OnPropertyChanged(nameof(IsBeginner));
            OnPropertyChanged(nameof(IsExpert));
            OnPropertyChanged(nameof(ShowsBanks));
            OnPropertyChanged(nameof(ShowsAllPages));
            RaisePageChanged();
            RefreshAll();
        };
        card.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName is nameof(InstrumentCardViewModel.IsEditedPreset) or nameof(InstrumentCardViewModel.CanCompareWithPreset))
            {
                RevertToPresetCommand.NotifyCanExecuteChanged();
            }
        };
        track.SoundChanged += (_, _) => Reload();
    }

    /// <summary>Komplexitätsstufe des Bereichs „Editor“.</summary>
    public AreaLevel Level { get; }

    /// <summary>Einsteiger: Bank A, vier große Regler, Seiten Pads und Kits.</summary>
    public bool IsBeginner => Level.IsBeginner;

    /// <summary>Experte: alle Ebenen, Notennummern, übrige Regler.</summary>
    public bool IsExpert => Level.IsExpert;

    /// <summary>Bänke A–D zu sehen (ab Standard).</summary>
    public bool ShowsBanks => !Level.IsBeginner;

    /// <summary>Seiten Zerlegen, Mischen und Klangkarte zu sehen (ab Standard).</summary>
    public bool ShowsAllPages => !Level.IsBeginner;

    /// <summary>Aktuelle Sprache.</summary>
    public CultureInfo Culture => _localizationService.CurrentCulture;

    /// <summary>Bearbeitetes Kit (ohne Schnellregler). Nur lesen; ändern über die Bedienelemente.</summary>
    public PadsParameters Kit => _kit;

    /// <summary>Alle 64 Pads.</summary>
    public IReadOnlyList<PadCellViewModel> Pads { get; }

    /// <summary>Die 16 Pads der gewählten Bank (in Reihen zu vier, unten links beginnend wie an Hardware).</summary>
    public IReadOnlyList<PadCellViewModel> BankPads
    {
        get
        {
            int first = _selectedBank * PadsParameters.PadsPerBank;
            return [.. Enumerable.Range(0, 4).Reverse().SelectMany(row => Enumerable.Range(0, 4).Select(column => Pads[first + (row * 4) + column]))];
        }
    }

    /// <summary>Die vier Bänke.</summary>
    public IReadOnlyList<PadsBankViewModel> Banks { get; }

    /// <summary>Gewählte Bank 0 … 3.</summary>
    public int SelectedBank
    {
        get => _selectedBank;
        set
        {
            int bank = Math.Clamp(value, 0, Level.IsBeginner ? 0 : PadsParameters.BankCount - 1);
            if (SetProperty(ref _selectedBank, bank))
            {
                foreach (PadsBankViewModel item in Banks)
                {
                    item.Refresh();
                }

                OnPropertyChanged(nameof(BankPads));
                OnPropertyChanged(nameof(BankChannels));
                if (_selectedPad / PadsParameters.PadsPerBank != bank)
                {
                    SelectedPadIndex = bank * PadsParameters.PadsPerBank;
                }
            }
        }
    }

    /// <summary>Gewähltes Pad 0 … 63.</summary>
    public int SelectedPadIndex
    {
        get => _selectedPad;
        set
        {
            int pad = Math.Clamp(value, 0, PadsParameters.PadCount - 1);
            if (SetProperty(ref _selectedPad, pad))
            {
                _selectedLayer = 0;
                if (pad / PadsParameters.PadsPerBank != _selectedBank)
                {
                    SelectedBank = pad / PadsParameters.PadsPerBank;
                }

                RefreshSelection();
            }
        }
    }

    /// <summary>Das gewählte Pad.</summary>
    public PadSettings SelectedPad => _kit.Pads[_selectedPad];

    /// <summary>Name des gewählten Pads (änderbar).</summary>
    public string SelectedPadName
    {
        get => SelectedPad.Name;
        set => ChangePad("name", pad => pad.Name = (value ?? string.Empty).Trim());
    }

    /// <summary>Kopfzeile des gewählten Pads („Snare · D1 · C1“).</summary>
    public string SelectedPadTitle => string.Join(" · ", new[] { Pads[_selectedPad].Name, NoteName(SelectedPad.NoteNumber), Pads[_selectedPad].ChokeText }.Where(part => part.Length > 0));

    /// <summary>Gewählte Ebene 0 … 7.</summary>
    public int SelectedLayerIndex
    {
        get => _selectedLayer;
        set
        {
            int layer = Math.Clamp(value, 0, PadsParameters.MaximumLayers - 1);
            if (SetProperty(ref _selectedLayer, layer))
            {
                RefreshSelection();
            }
        }
    }

    /// <summary>Gewählte Ebene oder null (leere Ebene).</summary>
    public PadLayerSettings? SelectedLayer => _selectedLayer < SelectedPad.Layers.Count ? SelectedPad.Layers[_selectedLayer] : null;

    /// <summary>Ebenen-Ziffern (Standard: bis 3, Experte: bis 8; gezeigt sind die belegten plus eine zum Anlegen).</summary>
    public IReadOnlyList<PadLayerChipViewModel> LayerChips { get; }

    /// <summary>Sichtbare Ebenen-Ziffern.</summary>
    public IReadOnlyList<PadLayerChipViewModel> VisibleLayerChips => _visibleLayerChips.Get(LayerChips.Take(Math.Min(VisibleLayerLimit, Math.Max(1, SelectedPad.Layers.Count))));

    private readonly StableList<PadLayerChipViewModel> _visibleLayerChips = new();

    /// <summary>Wellenform der gewählten Ebene: Paare aus Minimum und Maximum (−1 … +1) über die ganze Quelle.</summary>
    public IReadOnlyList<double> Waveform => _waveform;

    /// <summary>Beginn des Ausschnitts der gewählten Ebene 0 … 1 (rastet beim Setzen im Nulldurchgang ein).</summary>
    public double LayerStart
    {
        get => SelectedLayer?.StartFraction ?? 0.0;
        set => SetLayerEdge(value, isStart: true);
    }

    /// <summary>Ende des Ausschnitts der gewählten Ebene 0 … 1 (rastet beim Setzen im Nulldurchgang ein).</summary>
    public double LayerEnd
    {
        get => SelectedLayer?.EndFraction ?? 1.0;
        set => SetLayerEdge(value, isStart: false);
    }

    /// <summary>Die vier großen Regler der Einsteiger-Ansicht für das gewählte Pad.</summary>
    public IReadOnlyList<MonoKnobViewModel> BeginnerKnobs { get; }

    /// <summary>Seite „Kits“.</summary>
    public SoundPresetBrowserViewModel Presets { get; }

    /// <summary>Gezeigte Seite.</summary>
    public PadsEditorPage Page
    {
        get => _page;
        set
        {
            PadsEditorPage page = Level.IsBeginner && value is not (PadsEditorPage.Pads or PadsEditorPage.Kits) ? PadsEditorPage.Pads : value;
            if (SetProperty(ref _page, page))
            {
                RaisePageChanged();
                if (page == PadsEditorPage.SoundMap)
                {
                    EnsureSoundMap();
                }
                else if (page == PadsEditorPage.Slice)
                {
                    RefreshSliceSource();
                }
            }
        }
    }

    /// <summary>Seite „Pads“.</summary>
    public bool IsPadsPage
    {
        get => _page == PadsEditorPage.Pads;
        set => SelectPage(value, PadsEditorPage.Pads);
    }

    /// <summary>Seite Pads für Einsteiger: die 16 Pads, Wellenform und vier große Regler.</summary>
    public bool ShowsBeginnerPads => _page == PadsEditorPage.Pads && Level.IsBeginner;

    /// <summary>Seite Pads ab Standard: die kompakte Oberfläche (Signalweg, Detail, Pads, Leiste).</summary>
    public bool ShowsCompactPads => _page == PadsEditorPage.Pads && !Level.IsBeginner;

    /// <summary>Seite „Zerlegen“.</summary>
    public bool IsSlicePage
    {
        get => _page == PadsEditorPage.Slice;
        set => SelectPage(value, PadsEditorPage.Slice);
    }

    /// <summary>Seite „Mischen“.</summary>
    public bool IsMixPage
    {
        get => _page == PadsEditorPage.Mix;
        set => SelectPage(value, PadsEditorPage.Mix);
    }

    /// <summary>Seite „Klangkarte“.</summary>
    public bool IsSoundMapPage
    {
        get => _page == PadsEditorPage.SoundMap;
        set => SelectPage(value, PadsEditorPage.SoundMap);
    }

    /// <summary>Seite „Kits“.</summary>
    public bool IsKitsPage
    {
        get => _page == PadsEditorPage.Kits;
        set => SelectPage(value, PadsEditorPage.Kits);
    }

    /// <summary>Name des Kits.</summary>
    public string SoundName
    {
        get => _kit.Name;
        set => ChangeKit("name", kit => kit.Name = (value ?? string.Empty).Trim());
    }

    /// <summary>Das Kit weicht vom Werks-Kit bzw. vom eigenen Kit ab.</summary>
    public bool IsEdited => _card.IsEditedPreset
        || (_services?.Library.Find(Definition.PresetIdentifier) is UserPreset own && !string.Equals(own.Data, Definition.InstrumentData, StringComparison.Ordinal));

    /// <summary>Zurück zum unveränderten Kit (rückgängig zu machen).</summary>
    public IRelayCommand RevertToPresetCommand { get; }

    /// <summary>Ebene hinzufügen (Kopie der gewählten bzw. ein Synth-Klang).</summary>
    public IRelayCommand AddLayerCommand { get; }

    /// <summary>Gewählte Ebene entfernen.</summary>
    public IRelayCommand RemoveLayerCommand { get; }

    /// <summary>WAV, SFZ oder einen Ordner auf das gewählte Pad laden.</summary>
    public IRelayCommand LoadFileCommand { get; }

    /// <summary>Einen Ordner auf die Bank verteilen.</summary>
    public IRelayCommand LoadFolderCommand { get; }

    /// <summary>„Ähnlicher Klang“: tauscht die Ebene gegen den nächsten Nachbarn auf der Klangkarte.</summary>
    public IRelayCommand SimilarSoundCommand { get; }

    /// <summary>„Auf Tonart stimmen“.</summary>
    public IRelayCommand TuneToKeyCommand { get; }

    /// <summary>Leeres Kit (rückgängig zu machen).</summary>
    public IRelayCommand NewKitCommand { get; }

    /// <summary>Fügt das Beispiel-Muster des Kits als Clip ein (Kick, Snare, Hi-Hats … im Stil der Kategorie).</summary>
    public IRelayCommand InsertDemoPatternCommand { get; }

    /// <summary>Kennung des gespielten Kits.</summary>
    public string CurrentPresetIdentifier => Definition.PresetIdentifier;

    InstrumentKind ISoundPresetHost.Kind => InstrumentKind.Pads;

    ILocalizationService ISoundPresetHost.Localization => _localizationService;

    /// <summary>Das Instrument in der Engine (für das Aufleuchten der Pads; nur lesen).</summary>
    internal PadsInstrument? Instrument => _track.Runtime.InstrumentNode.Instrument as PadsInstrument;

    private int VisibleLayerLimit => Level.IsExpert ? PadsParameters.MaximumLayers : Level.IsBeginner ? 1 : 3;

    private TrackDefinition Definition => _track.Runtime.Definition;

    /// <summary>Text zu einem Schlüssel.</summary>
    public string Text(string key) => _localizationService[key];

    /// <summary>Notenname („C1“).</summary>
    public static string NoteName(int note)
    {
        string[] names = ["C", "C♯", "D", "D♯", "E", "F", "F♯", "G", "G♯", "A", "A♯", "B"];
        return names[((note % 12) + 12) % 12] + ((note / 12) - 1).ToString(CultureInfo.InvariantCulture);
    }

    /// <summary>Farbschlüssel einer Klangart (Spurfarben des Design-Systems).</summary>
    public static string CategoryColorKey(PadsSoundCategory category) => category switch
    {
        PadsSoundCategory.Kick => "Brush.Track.Red",
        PadsSoundCategory.Snare => "Brush.Track.Orange",
        PadsSoundCategory.Clap => "Brush.Track.Amber",
        PadsSoundCategory.HiHat => "Brush.Track.Teal",
        PadsSoundCategory.Cymbal => "Brush.Track.Blue",
        PadsSoundCategory.Tom => "Brush.Track.Violet",
        PadsSoundCategory.Percussion => "Brush.Track.Green",
        _ => "Brush.Track.Grey",
    };

    void ISoundPresetHost.LoadSound(TrackSoundState sound, string descriptionKey) => _ = _track.ApplySoundAsync(sound, descriptionKey);

    string ISoundPresetHost.EncodeSoundForSaving(string name) => PadsSerializer.Encode(KitWithCardMacros(name.Trim()));

    void ISoundPresetHost.UseUserPreset(UserPreset preset)
    {
        Definition.InstrumentData = preset.Data;
        Definition.PresetIdentifier = preset.Identifier;
        Definition.InstrumentMacros.Clear();
        _card.RefreshEngine();
        Reload();
    }

    /// <summary>Name des Klangs einer Ebene des gewählten Pads („—“ für leer).</summary>
    public string LayerName(int index)
    {
        if (index >= SelectedPad.Layers.Count)
        {
            return "—";
        }

        PadLayerSettings layer = SelectedPad.Layers[index];
        return layer.Source switch
        {
            PadLayerSource.File => Path.GetFileNameWithoutExtension(layer.FilePath),
            PadLayerSource.Factory => PadsContent.NameOf(layer.FactoryKey) ?? layer.FactoryKey,
            _ => Dsp.Instruments.Drums.DrumKitPresets.SoundName(layer.SynthKind).ForCulture(Culture),
        };
    }

    /// <summary>
    /// Spielt ein Pad über die Spur (Klick): je weiter oben geklickt (0), desto lauter; unten (1) leise.
    /// </summary>
    public void PlayPad(int padIndex, double relativeY)
    {
        if ((uint)padIndex >= PadsParameters.PadCount)
        {
            return;
        }

        // Steht noch eine aufgeschobene Klang-Änderung aus (Synth-Regler gerade losgelassen), gilt sie für diesen Schlag.
        if (_isEngineRefreshPending)
        {
            CancelPendingEngineRefresh();
            _card.RefreshEngine();
            RefreshWaveform();
        }

        ReleaseHeldPad();
        SelectedPadIndex = padIndex;
        double velocity = Math.Clamp(1.0 - (0.85 * Math.Clamp(relativeY, 0.0, 1.0)), 0.15, 1.0);
        int note = _kit.Pads[padIndex].NoteNumber;
        _track.SendLiveNote(true, note, velocity);
        _heldPadNote = note;
    }

    /// <summary>Pad losgelassen (Gate und Schleife klingen aus).</summary>
    public void ReleasePad(int padIndex)
    {
        _ = padIndex;
        ReleaseHeldPad();
    }

    /// <summary>Fenster geschlossen: ein gehaltenes Pad beenden.</summary>
    public void EndAudition() => ReleaseHeldPad();

    /// <summary>Lässt angeschlagene Pads aufleuchten (etwa 30-mal je Sekunde aus der Ansicht).</summary>
    public void RefreshLive()
    {
        RefreshRecording();
        if (Instrument is not { } instrument)
        {
            return;
        }

        foreach (PadCellViewModel cell in BankPads)
        {
            cell.UpdateFlash(instrument.HitCount(cell.PadIndex));
        }

        RefreshLiveModulation();
    }

    /// <summary>
    /// Dateien auf ein Pad gezogen: eine Audiodatei (WAV, AIFF, FLAC, MP3 …) legt sich auf das Pad, mehrere verteilen sich
    /// ab dem Pad, ein Ordner auf die Bank (ab dem Pad), eine SFZ-Datei wird als Kit gelesen, die Samples einer SF2
    /// verteilen sich ab dem Pad (als WAV im Klang-Ordner).
    /// </summary>
    public void DropFiles(IReadOnlyList<string> paths, int padIndex)
    {
        ArgumentNullException.ThrowIfNull(paths);
        if (paths.Count == 0 || (uint)padIndex >= PadsParameters.PadCount)
        {
            return;
        }

        if (paths.Count == 1 && Path.GetExtension(paths[0]).Equals(".sf2", StringComparison.OrdinalIgnoreCase))
        {
            DropSoundFont(paths[0], padIndex);
            return;
        }

        if (!paths.Any(path => Directory.Exists(path) || PadsImport.IsSampleFile(path) || Path.GetExtension(path).Equals(".sfz", StringComparison.OrdinalIgnoreCase)))
        {
            _services?.ReportStatus(string.Format(Culture, Text("Pads_FileUnsupported"), Path.GetFileName(paths[0])));
            return;
        }

        int skipped = 0;
        ChangeKit("drop", kit =>
        {
            if (paths.Count == 1 && Directory.Exists(paths[0]))
            {
                skipped = PadsImport.ImportFolder(kit, paths[0], padIndex).SkippedFiles;
                return;
            }

            if (paths.Count == 1 && Path.GetExtension(paths[0]).Equals(".sfz", StringComparison.OrdinalIgnoreCase))
            {
                skipped = PadsImport.ImportSfz(kit, paths[0]).SkippedFiles;
                return;
            }

            int target = padIndex;
            foreach (string path in paths.Where(PadsImport.IsSampleFile))
            {
                if (target >= PadsParameters.PadCount || !PadsImport.ImportFile(kit, target, path))
                {
                    skipped++;
                    continue;
                }

                target++;
            }
        });
        SelectedPadIndex = padIndex;
        if (skipped > 0)
        {
            _services?.ReportStatus(string.Format(Culture, Text("Pads_FilesSkipped"), skipped));
        }
    }

    // SF2 auf ein Pad: die Samples des ersten Presets ab dem Pad (überschreibt), je eins als WAV im Klang-Ordner.
    private void DropSoundFont(string path, int padIndex)
    {
        IReadOnlyList<PadsLibraryPiece> pieces;
        try
        {
            pieces = PadsLibrarySlices.FromLibrary(Dsp.Sampling.SampleLibraryCache.Get(path));
        }
        catch (Exception exception) when (exception is IOException or InvalidDataException or UnauthorizedAccessException or NotSupportedException or ArgumentException or EndOfStreamException)
        {
            _services?.ReportStatus(string.Format(Culture, Text("Pads_SliceUnreadableFile"), Path.GetFileName(path)));
            return;
        }

        if (pieces.Count == 0 || _services?.SampleFolder() is not { Length: > 0 } folder)
        {
            _services?.ReportStatus(string.Format(Culture, Text("Pads_SliceLibraryEmpty"), Path.GetFileName(path)));
            return;
        }

        int placed = 0;
        ChangeKit("drop", kit =>
        {
            for (int index = 0; index < pieces.Count && padIndex + index < PadsParameters.PadCount; index++)
            {
                Engine.Audio.PadsSampleStore.SaveToPad(kit, padIndex + index, pieces[index].Sample, folder, pieces[index].Name);
                kit.Pads[padIndex + index].Name = pieces[index].Name;
                placed++;
            }
        });
        SelectedPadIndex = padIndex;
        _services?.ReportStatus(string.Format(Culture, Text("Pads_SoundFontPlaced"), placed, Path.GetFileNameWithoutExtension(path)));
    }

    /// <summary>Tauscht zwei Pads (Ziehen eines Pads auf ein anderes).</summary>
    public void SwapPads(int first, int second) => MovePad(first, second, isCopy: false);

    /// <summary>Kopiert ein Pad auf ein anderes (Ziehen mit Strg).</summary>
    public void CopyPad(int source, int target) => MovePad(source, target, isCopy: true);

    /// <summary>Liest das Kit neu aus der Spur (anderes Kit, Rückgängig).</summary>
    public void Reload()
    {
        _kit = LoadStoredKit();
        _kitData = PadsSerializer.Encode(_kit);
        _referenceKit = LoadReferenceKit();
        RefreshAll();
    }

    // ---- Ändern ----

    /// <summary>Ändert das Kit (ein Rückgängig-Schritt; schnelle Folgeänderungen desselben Werts verschmelzen).</summary>
    internal void ChangeKit(string mergeKey, Action<PadsParameters> apply)
    {
        PadsParameters changed = _kit.CloneUnprepared();
        apply(changed);
        changed.Normalize();
        string newData = PadsSerializer.Encode(changed);
        string previousData = Definition.InstrumentData;
        if (newData == _kitData)
        {
            return;
        }

        // Regler, die den Klang neu rechnen lassen (Synth-Ebene, Dehnen): Die Anzeige folgt sofort, das Instrument erst,
        // wenn der Regler kurz ruht – sonst rechnet jede Mausbewegung den Klang neu und der Regler hinkt der Maus hinterher.
        bool rendersSound = mergeKey.Contains("Pads_Synth", StringComparison.Ordinal) || mergeKey.Contains("Pads_Stretch", StringComparison.Ordinal);
        StoreData(newData, defersEngine: rendersSound);
        _undoHistory.Record(new InstrumentDataEdit(Definition, "pads." + mergeKey, previousData, newData, StoreData, "Edit_PadsKit"));
    }

    /// <summary>Ändert das gewählte Pad.</summary>
    internal void ChangePad(string mergeKey, Action<PadSettings> apply)
    {
        int pad = _selectedPad;
        ChangeKit("pad" + pad.ToString(CultureInfo.InvariantCulture) + "." + mergeKey, kit => apply(kit.Pads[pad]));
    }

    /// <summary>Ändert die gewählte Ebene (legt sie bei Bedarf als Synth-Ebene an).</summary>
    internal void ChangeLayer(string mergeKey, Action<PadLayerSettings> apply)
    {
        int layer = _selectedLayer;
        ChangePad("layer" + layer.ToString(CultureInfo.InvariantCulture) + "." + mergeKey, pad =>
        {
            if (layer < pad.Layers.Count)
            {
                apply(pad.Layers[layer]);
            }
        });
    }

    internal void ToggleMute(int padIndex) => ChangeKit("mute" + padIndex.ToString(CultureInfo.InvariantCulture), kit => kit.Pads[padIndex].IsMuted = !kit.Pads[padIndex].IsMuted);

    internal void ToggleSolo(int padIndex) => ChangeKit("solo" + padIndex.ToString(CultureInfo.InvariantCulture), kit => kit.Pads[padIndex].IsSoloed = !kit.Pads[padIndex].IsSoloed);

    internal void SetChokeGroup(int padIndex, int group) => ChangeKit("choke" + padIndex.ToString(CultureInfo.InvariantCulture), kit => kit.Pads[padIndex].ChokeGroup = group);

    internal void RouteToBus(int padIndex, int bus) => ChangeKit("bus" + padIndex.ToString(CultureInfo.InvariantCulture), kit => kit.Pads[padIndex].OutputBus = bus);

    internal void ClearPad(int padIndex) => ChangeKit("clear" + padIndex.ToString(CultureInfo.InvariantCulture), kit =>
    {
        int note = kit.Pads[padIndex].NoteNumber;
        kit.Pads[padIndex] = new PadSettings { NoteNumber = note };
    });

    internal void RenamePad(int padIndex)
    {
        if (_services?.Dialogs.PromptText(Text("Pads_Rename"), Text("Pads_PadName"), _kit.Pads[padIndex].Name) is string name)
        {
            ChangeKit("rename" + padIndex.ToString(CultureInfo.InvariantCulture), kit => kit.Pads[padIndex].Name = name.Trim());
        }
    }

    /// <summary>Bus als eigenen Mixer-Kanal ein- oder ausschalten.</summary>
    internal void SetBusChannel(int bus, bool isSeparate)
    {
        if (_services?.SetBusChannel is { } setBusChannel)
        {
            setBusChannel(_track, bus, isSeparate);
            Reload();
        }
        else
        {
            ChangeKit("separate" + bus.ToString(CultureInfo.InvariantCulture), kit => kit.Buses[bus].IsSeparateOutput = isSeparate);
        }
    }

    /// <summary>Rechnet ein Pad als WAV in den Klang-Ordner des Projekts.</summary>
    internal void ExportPad(int padIndex)
    {
        if (_services is null || !_kit.Pads[padIndex].HasSound)
        {
            return;
        }

        PadsParameters kit = PadsInstrument.PrepareForPlaying(_kit.Clone());
        string name = Pads[padIndex].Name;
        PadSample rendered = PadsAudioTools.Resample(kit, [padIndex], name: name);
        string path = Engine.Audio.PadsSampleStore.Save(rendered, _services.SampleFolder(), name);
        _services.ReportStatus(string.Format(Culture, Text("Pads_Exported"), path));
    }

    // ---- intern ----

    private void ReleaseHeldPad()
    {
        if (_heldPadNote >= 0)
        {
            _track.SendLiveNote(false, _heldPadNote, 0.0);
            _heldPadNote = -1;
        }
    }

    private void MovePad(int source, int target, bool isCopy)
    {
        if (source == target || (uint)source >= PadsParameters.PadCount || (uint)target >= PadsParameters.PadCount)
        {
            return;
        }

        ChangeKit(isCopy ? "copy" : "swap", kit =>
        {
            PadSettings from = kit.Pads[source].Clone();
            PadSettings to = kit.Pads[target].Clone();
            int sourceNote = kit.Pads[source].NoteNumber;
            int targetNote = kit.Pads[target].NoteNumber;
            from.NoteNumber = targetNote;
            kit.Pads[target] = from;
            if (!isCopy)
            {
                to.NoteNumber = sourceNote;
                kit.Pads[source] = to;
            }
        });
        SelectedPadIndex = target;
    }

    private void SetLayerEdge(double fraction, bool isStart)
    {
        if (SelectedLayer is not { } layer || PadSamples.Load(WithoutStretch(layer)) is not { } sample)
        {
            return;
        }

        // Ziehen rastet im Nulldurchgang ein (±2 ms).
        int position = (int)Math.Round(Math.Clamp(fraction, 0.0, 1.0) * sample.Length);
        if (position > 0 && position < sample.Length && PadSamples.NearestZeroCrossing(sample.Left, position, PadSamples.SnapWindow(sample.SampleRate)) is >= 0 and var crossing)
        {
            position = crossing;
        }

        double snapped = position / (double)sample.Length;
        ChangeLayer(isStart ? "start" : "end", target =>
        {
            if (isStart)
            {
                target.StartFraction = Math.Min(snapped, target.EndFraction - 0.001);
            }
            else
            {
                target.EndFraction = Math.Max(snapped, target.StartFraction + 0.001);
            }
        });
    }

    private static PadLayerSettings WithoutStretch(PadLayerSettings layer)
    {
        PadLayerSettings copy = layer.Clone();
        copy.StretchFactor = 1.0;
        return copy;
    }

    private void AddLayer()
    {
        int count = SelectedPad.Layers.Count;
        ChangePad("addLayer", pad =>
        {
            PadLayerSettings layer = pad.Layers.Count > 0
                ? pad.Layers[^1].Clone()
                : PadsKits.Synth(Dsp.Instruments.Drums.DrumSoundKind.Kick, Dsp.Instruments.Drums.DrumCircuitStyle.ClassicAnalog);
            pad.Layers.Add(layer);
        });
        SelectedLayerIndex = count;
    }

    private void RemoveLayer()
    {
        int layer = _selectedLayer;
        ChangePad("removeLayer", pad =>
        {
            if (layer < pad.Layers.Count)
            {
                pad.Layers.RemoveAt(layer);
            }
        });
        SelectedLayerIndex = Math.Max(0, Math.Min(layer, SelectedPad.Layers.Count - 1));
    }

    private void LoadFileIntoSelectedPad()
    {
        if (_services?.Files.ShowOpenSampleFilesDialog(Text("Pads_LoadFile")) is { Count: > 0 } paths)
        {
            DropFiles(paths, _selectedPad);
        }
    }

    private void LoadFolderIntoBank()
    {
        if (_services?.Files.ShowFolderDialog(Text("Pads_LoadFolder"), null) is string folder)
        {
            DropFiles([folder], _selectedBank * PadsParameters.PadsPerBank);
        }
    }

    private void TuneSelectedPadToKey()
    {
        (int root, bool isMinor) = _services?.ProjectKey() ?? (0, false);
        PadsParameters probe = _kit.Clone();
        if (PadsSlicing.TuneToKey(probe, _selectedPad, root, isMinor) is not double detected)
        {
            _services?.ReportStatus(Text("Pads_NoPitch"));
            return;
        }

        PadSettings tuned = probe.Pads[_selectedPad];
        ChangePad("tuneToKey", pad =>
        {
            pad.TuneSemitones = tuned.TuneSemitones;
            pad.FineCents = tuned.FineCents;
        });
        _services?.ReportStatus(string.Format(Culture, Text("Pads_TunedToKey"), NoteName((int)Math.Round(detected + tuned.TuneSemitones + (tuned.FineCents / 100.0)))));
    }

    private void ClearKit() => ChangeKit("newKit", kit =>
    {
        PadsParameters empty = new();
        kit.Pads = empty.Pads;
        kit.Buses = empty.Buses;
        kit.MasterEffects = [];
        kit.Name = string.Empty;
    });

    /// <summary>
    /// Das Kit so, wie es gerade klingt: mit den Reglern der Karte (Lautstärke, Tonhöhe, Länge, Helligkeit).
    /// </summary>
    internal PadsParameters KitWithCardMacros(string name)
    {
        PadsParameters named = _kit.CloneUnprepared();
        named.Name = name;
        Dictionary<string, double> macros = Definition.InstrumentMacros;
        PadsMacros.Apply(named, (identifier, fallback) => macros.TryGetValue(identifier, out double value) ? value : fallback);
        return named.Normalize();
    }

    private int FirstPadWithSound()
    {
        int index = Array.FindIndex(_kit.Pads, pad => pad.HasSound);
        return index < 0 ? 0 : index;
    }

    private void SelectPage(bool isSelected, PadsEditorPage page)
    {
        if (isSelected)
        {
            Page = page;
        }
    }

    private void RaisePageChanged()
    {
        OnPropertyChanged(nameof(IsPadsPage));
        OnPropertyChanged(nameof(ShowsBeginnerPads));
        OnPropertyChanged(nameof(ShowsCompactPads));
        OnPropertyChanged(nameof(IsSlicePage));
        OnPropertyChanged(nameof(IsMixPage));
        OnPropertyChanged(nameof(IsSoundMapPage));
        OnPropertyChanged(nameof(IsKitsPage));
    }

    private PadsParameters LoadStoredKit()
    {
        TrackDefinition definition = Definition;
        if (PadsSerializer.TryDecode(definition.InstrumentData) is { } stored)
        {
            return stored;
        }

        // Werks-Kit: der Pegelabgleich der Spur wandert ins Kit, damit es beim Bearbeiten gleich laut bleibt.
        PadsParameters preset = (PadsKits.FindByIdentifier(definition.PresetIdentifier) ?? PadsKits.Default).CreateParameters();
        preset.OutputGainDecibels += InstrumentLevelCalibration.TrimDecibels(definition);
        return preset.Normalize();
    }

    private PadsParameters LoadReferenceKit()
    {
        if (_services?.Library.Find(Definition.PresetIdentifier) is UserPreset own && PadsSerializer.TryDecode(own.Data) is { } ownKit)
        {
            return ownKit;
        }

        return (PadsKits.FindByIdentifier(Definition.PresetIdentifier) ?? PadsKits.Default).CreateParameters().Normalize();
    }

    private void StoreData(string instrumentData) => StoreData(instrumentData, defersEngine: false);

    private void StoreData(string instrumentData, bool defersEngine)
    {
        Definition.InstrumentData = instrumentData;
        _kit = LoadStoredKit();
        _kitData = PadsSerializer.Encode(_kit);
        if (defersEngine && SynchronizationContext.Current is { } context)
        {
            RefreshEngineSoon(context);
        }
        else
        {
            CancelPendingEngineRefresh();
            _card.RefreshEngine();
        }

        RefreshAll();
    }

    private const int EngineRefreshDelayMilliseconds = 90;
    private int _engineRefreshVersion;
    private bool _isEngineRefreshPending;

    // Instrument nach kurzer Ruhe aktualisieren (im Oberflächen-Thread); jede weitere Änderung startet die Frist neu.
    private void RefreshEngineSoon(SynchronizationContext context)
    {
        int version = ++_engineRefreshVersion;
        _isEngineRefreshPending = true;
        _ = Task.Delay(EngineRefreshDelayMilliseconds).ContinueWith(
            _ => context.Post(_ =>
            {
                if (version == _engineRefreshVersion && _isEngineRefreshPending)
                {
                    _isEngineRefreshPending = false;
                    _card.RefreshEngine();
                    RefreshWaveform();
                }
            }, null),
            TaskScheduler.Default);
    }

    private void CancelPendingEngineRefresh()
    {
        _engineRefreshVersion++;
        _isEngineRefreshPending = false;
    }

    private void RevertToPreset()
    {
        if (!IsEdited)
        {
            return;
        }

        string previousData = Definition.InstrumentData;
        string presetData = _services?.Library.Find(Definition.PresetIdentifier)?.Data ?? string.Empty;
        StoreData(presetData);
        _undoHistory.Record(new InstrumentDataEdit(Definition, "pads.revert", previousData, presetData, StoreData, "Edit_PadsKit"));
    }

    private void RefreshSelection()
    {
        foreach (PadCellViewModel cell in Pads)
        {
            cell.Refresh();
        }

        foreach (PadLayerChipViewModel chip in LayerChips)
        {
            chip.Refresh();
        }

        foreach (MonoKnobViewModel knob in BeginnerKnobs)
        {
            knob.Refresh();
        }

        RefreshWaveform();
        RefreshModules();
        OnPropertyChanged(nameof(SelectedPad));
        OnPropertyChanged(nameof(SelectedPadName));
        OnPropertyChanged(nameof(SelectedPadTitle));
        OnPropertyChanged(nameof(SelectedLayer));
        OnPropertyChanged(nameof(VisibleLayerChips));
        OnPropertyChanged(nameof(LayerStart));
        OnPropertyChanged(nameof(LayerEnd));
        AddLayerCommand.NotifyCanExecuteChanged();
        RemoveLayerCommand.NotifyCanExecuteChanged();
        SimilarSoundCommand.NotifyCanExecuteChanged();
        TuneToKeyCommand.NotifyCanExecuteChanged();
        ResampleCommand.NotifyCanExecuteChanged();
    }

    internal void RefreshAll()
    {
        RefreshSelection();

        foreach (PadsChannelViewModel channel in Channels)
        {
            channel.Refresh();
        }

        foreach (PadsBusViewModel bus in Buses)
        {
            bus.Refresh();
        }

        MasterEffect.Refresh();
        Presets?.Refresh();
        if (_sliceSample is not null)
        {
            // Stücke zeigen, auf welchem Pad sie liegen (nach Ablegen, Tauschen, Rückgängig).
            RaiseSlicesChanged();
        }

        OnPropertyChanged(nameof(SoundName));
        OnPropertyChanged(nameof(IsEdited));
        OnPropertyChanged(nameof(BankPads));
        RevertToPresetCommand.NotifyCanExecuteChanged();
    }

    // Wellenform der gewählten Ebene: 400 Spalten aus Minimum und Maximum.
    private void RefreshWaveform()
    {
        // Während ein Synth-Regler gezogen wird, wartet auch die Wellenform (sie müsste den Klang neu rechnen).
        if (_isEngineRefreshPending)
        {
            return;
        }

        string key = SelectedLayer?.SoundKey ?? string.Empty;
        if (key == _waveformKey)
        {
            return;
        }

        _waveformKey = key;
        _waveform = SelectedLayer is { } layer && PadSamples.Load(layer) is { } sample ? Peaks(sample.Left, 400) : [];
        OnPropertyChanged(nameof(Waveform));
    }

    internal static IReadOnlyList<double> Peaks(float[] samples, int columns)
    {
        if (samples.Length == 0)
        {
            return [];
        }

        double[] peaks = new double[columns * 2];
        for (int column = 0; column < columns; column++)
        {
            int start = (int)((long)column * samples.Length / columns);
            int end = Math.Max(start + 1, (int)((long)(column + 1) * samples.Length / columns));
            float minimum = 0f;
            float maximum = 0f;
            for (int index = start; index < Math.Min(end, samples.Length); index++)
            {
                minimum = Math.Min(minimum, samples[index]);
                maximum = Math.Max(maximum, samples[index]);
            }

            peaks[2 * column] = minimum;
            peaks[(2 * column) + 1] = maximum;
        }

        return peaks;
    }

    // Bearbeiter des gewählten Pads (Regler der Module, der Quellen und der Matrix): gesperrt statt ausgeblendet, mit
    // Modulation und dem wandernden Punkt beim Spielen.
    private sealed class PadEditor(PadsEditorViewModel owner) : ISoundEditor
    {
        public object EditedSound => owner.SelectedPad;

        public object ReferenceEditedSound => owner._referenceKit.Pads[owner._selectedPad];

        public bool IsExpert => owner.IsExpert;

        public bool KeepsInactiveControls => true;

        public ISoundModulationHost? ModulationHost => owner;

        public object? LiveSound => owner.Instrument is null ? null : owner.SelectedPad;

        public object? StaticSound => owner.Instrument is null ? null : owner.SelectedPad;

        public string Text(string key) => owner.Text(key);

        public void ChangeSound(string mergeKey, Action<object> apply)
        {
            owner.ChangePad(mergeKey, pad => apply(pad));
            owner.ApplyPendingLayerSelection();
        }
    }
}

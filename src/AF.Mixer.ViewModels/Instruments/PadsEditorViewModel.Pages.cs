using AF.Mixer.Dsp.Instruments.Pads;
using AF.Mixer.Dsp.Sampling;
using AF.Mixer.Engine.Audio;
using AF.Mixer.Engine.Playback;
using AF.Mixer.Model;
using CommunityToolkit.Mvvm.Input;

namespace AF.Mixer.ViewModels.Instruments;

/// <summary>Seiten „Zerlegen“ und „Klangkarte“ des Editors von AF Pads.</summary>
public sealed partial class PadsEditorViewModel
{
    private PadsSliceMode _sliceMode;
    private double _sensitivity = 0.5;
    private int _gridDivisionIndex = 2;
    private int _equalParts = 16;
    private bool _createsPattern = true;
    private bool _chokesSlices = true;
    private PadLayerSettings? _sliceSource;
    private PadSample? _sliceSample;
    private IReadOnlyList<int> _slicePositions = [];
    private IReadOnlyList<PadsRegion> _suggestions = [];
    private IReadOnlyList<double> _sliceWaveform = [];
    private double _sourceTempo = 120.0;
    private IReadOnlyList<PadsMapEntry> _map = [];
    private IReadOnlyList<PadsMapPointViewModel> _mapPoints = [];
    private Task? _mapTask;
    private bool _isMapReady;
    private PadsMapPointViewModel? _hoveredPoint;
    private readonly List<string> _mapFolders = [];
    private int _factoryLoopIndex = -1;
    private IReadOnlyList<PadsLibraryPiece>? _sliceLibrary;
    private IReadOnlyList<int> _libraryStarts = [];
    private IReadOnlyList<string> _libraryPresets = [];
    private int _libraryPresetIndex;
    private readonly Dictionary<int, string> _savedLibraryPieces = [];
    private int _sliceDropCounter;

    /// <summary>Rastergrößen des Zerlegens (1/4 … 1/32).</summary>
    public static IReadOnlyList<int> GridDivisions { get; } = [4, 8, 16, 32];

    /// <summary>Namen der Arten zu zerlegen.</summary>
    public IReadOnlyList<string> SliceModeNames => [.. Enum.GetValues<PadsSliceMode>().Select(mode => Text("Pads_PadsSliceMode_" + mode))];

    /// <summary>Namen der Rastergrößen („1/16“).</summary>
    public static IReadOnlyList<string> GridDivisionNames => [.. GridDivisions.Select(division => "1/" + division.ToString(CultureInfo.InvariantCulture))];

    /// <summary>Art zu zerlegen (Index).</summary>
    public int SliceModeIndex
    {
        get => (int)_sliceMode;
        set
        {
            PadsSliceMode mode = (PadsSliceMode)Math.Clamp(value, 0, Enum.GetValues<PadsSliceMode>().Length - 1);
            if (value >= 0 && mode != _sliceMode)
            {
                _sliceMode = mode;
                OnPropertyChanged();
                OnPropertyChanged(nameof(IsTransientMode));
                OnPropertyChanged(nameof(IsGridMode));
                OnPropertyChanged(nameof(IsEqualMode));
                OnPropertyChanged(nameof(IsManualMode));
                UpdateSlices();
            }
        }
    }

    /// <summary>Transienten gewählt (Empfindlichkeit zeigen).</summary>
    public bool IsTransientMode => _sliceMode == PadsSliceMode.Transients;

    /// <summary>Raster gewählt.</summary>
    public bool IsGridMode => _sliceMode == PadsSliceMode.Grid;

    /// <summary>Gleiche Teile gewählt.</summary>
    public bool IsEqualMode => _sliceMode == PadsSliceMode.Equal;

    /// <summary>Manuell gewählt (Klick in die Wellenform setzt eine Grenze).</summary>
    public bool IsManualMode => _sliceMode == PadsSliceMode.Manual;

    /// <summary>Empfindlichkeit der Transienten-Erkennung 0 … 1.</summary>
    public double Sensitivity
    {
        get => _sensitivity;
        set
        {
            if (SetProperty(ref _sensitivity, Math.Clamp(value, 0.0, 1.0)))
            {
                UpdateSlices();
            }
        }
    }

    /// <summary>Rastergröße (Index in <see cref="GridDivisions"/>).</summary>
    public int GridDivisionIndex
    {
        get => _gridDivisionIndex;
        set
        {
            if (value >= 0 && SetProperty(ref _gridDivisionIndex, Math.Clamp(value, 0, GridDivisions.Count - 1)))
            {
                UpdateSlices();
            }
        }
    }

    /// <summary>Zahl der gleichen Teile 2 … 64.</summary>
    public int EqualParts
    {
        get => _equalParts;
        set
        {
            if (SetProperty(ref _equalParts, Math.Clamp(value, 2, PadsSlicer.MaximumSlices)))
            {
                UpdateSlices();
            }
        }
    }

    /// <summary>Tempo der Quelle (geschätzt aus der Länge, änderbar).</summary>
    public double SourceTempo
    {
        get => _sourceTempo;
        set
        {
            if (SetProperty(ref _sourceTempo, Math.Clamp(value, 40.0, 300.0)))
            {
                UpdateSlices();
            }
        }
    }

    /// <summary>Muster im Drum-Editor anlegen (Experte: abschaltbar).</summary>
    public bool CreatesPattern
    {
        get => _createsPattern;
        set => SetProperty(ref _createsPattern, value);
    }

    /// <summary>Stücke schneiden sich gegenseitig ab (gemeinsame Choke-Gruppe).</summary>
    public bool ChokesSlices
    {
        get => _chokesSlices;
        set => SetProperty(ref _chokesSlices, value);
    }

    /// <summary>Quelle des Zerlegens (Name).</summary>
    public string SliceSourceName => _sliceSample?.Name ?? Text("Pads_SliceNoSource");

    /// <summary>Eine Quelle ist geladen.</summary>
    public bool HasSliceSource => _sliceSample is not null;

    /// <summary>Wellenform der Quelle (Minimum/Maximum-Paare).</summary>
    public IReadOnlyList<double> SliceWaveform => _sliceWaveform;

    /// <summary>Grenzen der Stücke als Anteil 0 … 1.</summary>
    public IReadOnlyList<double> SliceMarkers => _sliceSample is { } sample ? [.. _slicePositions.Select(position => position / (double)sample.Length)] : [];

    /// <summary>Die Stücke (zum Vorhören).</summary>
    public IReadOnlyList<PadsSlicePieceViewModel> SlicePieces { get; private set; } = [];

    /// <summary>Vorgeschlagene Ausschnitte als (Beginn, Ende) 0 … 1.</summary>
    public IReadOnlyList<(double Start, double End)> SuggestedRegions => _sliceSample is { } sample
        ? [.. _suggestions.Select(region => (region.Start / (double)sample.Length, region.End / (double)sample.Length))]
        : [];

    /// <summary>„3 Stücke · 92 BPM“ bzw. „24 Samples der Bibliothek“.</summary>
    public string SliceSummary => IsLibrarySource
        ? string.Format(Culture, Text("Pads_SliceLibrarySummary"), _slicePositions.Count)
        : string.Format(Culture, Text("Pads_SliceSummary"), _slicePositions.Count, _sourceTempo);

    /// <summary>Die Quelle ist eine SF2-/SFZ-Bibliothek (je Sample ein Stück; Art, Tempo und Vorschläge entfallen).</summary>
    public bool IsLibrarySource => _sliceLibrary is not null;

    /// <summary>Art, Empfindlichkeit, Raster und Tempo zeigen (nicht bei einer Bibliothek).</summary>
    public bool ShowsSliceSettings => !IsLibrarySource;

    /// <summary>Presets der geladenen SF2 (leer bei SFZ und Loops).</summary>
    public IReadOnlyList<string> SliceLibraryPresets => _libraryPresets;

    /// <summary>Die SF2 hat mehrere Presets (Auswahl zeigen).</summary>
    public bool HasSliceLibraryPresets => IsLibrarySource && _libraryPresets.Count > 1;

    /// <summary>Gewähltes Preset der SF2; die Wahl lädt dessen Samples.</summary>
    public int SliceLibraryPresetIndex
    {
        get => _libraryPresetIndex;
        set
        {
            if (value == _libraryPresetIndex || value < 0 || value >= _libraryPresets.Count || _sliceSource is not { } source)
            {
                return;
            }

            LoadSliceLibrary(source.FilePath, value);
        }
    }

    /// <summary>Quelle laden (WAV).</summary>
    public IRelayCommand LoadSliceSourceCommand { get; private set; } = null!;

    /// <summary>Das gewählte Pad als Quelle nehmen.</summary>
    public IRelayCommand UseSelectedPadAsSourceCommand { get; private set; } = null!;

    /// <summary>Ausschnitte vorschlagen.</summary>
    public IRelayCommand SuggestRegionsCommand { get; private set; } = null!;

    /// <summary>Stücke auf Pads legen (und das Muster anlegen).</summary>
    public IRelayCommand ApplySlicesCommand { get; private set; } = null!;

    /// <summary>Vorschläge auf Pads legen (je ein Pad).</summary>
    public IRelayCommand ApplySuggestionsCommand { get; private set; } = null!;

    /// <summary>Gewähltes Pad ans Projekttempo dehnen.</summary>
    public IRelayCommand MatchTempoCommand { get; private set; } = null!;

    /// <summary>
    /// Grenze <paramref name="markerIndex"/> (wie in <see cref="SliceMarkers"/>) an eine neue Stelle (0 … 1) ziehen – höchstens
    /// bis kurz vor die Nachbargrenzen. Die Art wird dabei „Manuell“ (die übrigen Grenzen bleiben, wo sie waren). Die
    /// Grenze am Anfang (0) bleibt fest.
    /// </summary>
    public void MoveSliceMarker(int markerIndex, double fraction)
    {
        if (_sliceSample is not { } sample || IsLibrarySource || (uint)markerIndex >= _slicePositions.Count || _slicePositions[markerIndex] <= 0)
        {
            return;
        }

        int minimumLength = Math.Max(1, (int)(0.005 * sample.SampleRate)) + 1;
        int lower = markerIndex > 0 ? _slicePositions[markerIndex - 1] + minimumLength : minimumLength;
        int upper = (markerIndex + 1 < _slicePositions.Count ? _slicePositions[markerIndex + 1] : sample.Length) - minimumLength;
        if (upper < lower)
        {
            return;
        }

        int position = Math.Clamp((int)Math.Round(Math.Clamp(fraction, 0.0, 1.0) * sample.Length), lower, upper);
        List<int> markers = [.. _slicePositions];
        markers[markerIndex] = position;
        if (_sliceMode != PadsSliceMode.Manual)
        {
            _sliceMode = PadsSliceMode.Manual;
            OnPropertyChanged(nameof(SliceModeIndex));
            OnPropertyChanged(nameof(IsTransientMode));
            OnPropertyChanged(nameof(IsGridMode));
            OnPropertyChanged(nameof(IsEqualMode));
            OnPropertyChanged(nameof(IsManualMode));
        }

        _slicePositions = PadsSlicer.Slice(PadsSlicer.MonoSum(sample.Left, sample.Right), sample.SampleRate, PadsSliceMode.Manual, manualPositions: markers);
        RaiseSlicesChanged();
    }

    /// <summary>Manuell: Grenze an einer Stelle (0 … 1) setzen oder, wenn dort schon eine liegt, entfernen.</summary>
    public void ToggleManualMarker(double fraction)
    {
        if (_sliceSample is not { } sample || IsLibrarySource)
        {
            return;
        }

        int position = (int)Math.Round(Math.Clamp(fraction, 0.0, 1.0) * sample.Length);
        int tolerance = sample.SampleRate / 100;
        List<int> markers = [.. _slicePositions];
        int existing = markers.FindIndex(marker => marker > 0 && Math.Abs(marker - position) <= tolerance);
        if (existing >= 0)
        {
            markers.RemoveAt(existing);
        }
        else
        {
            markers.Add(position);
        }

        _sliceMode = PadsSliceMode.Manual;
        OnPropertyChanged(nameof(SliceModeIndex));
        OnPropertyChanged(nameof(IsTransientMode));
        OnPropertyChanged(nameof(IsGridMode));
        OnPropertyChanged(nameof(IsEqualMode));
        OnPropertyChanged(nameof(IsManualMode));
        _slicePositions = PadsSlicer.Slice(PadsSlicer.MonoSum(sample.Left, sample.Right), sample.SampleRate, PadsSliceMode.Manual, manualPositions: markers);
        RaiseSlicesChanged();
    }

    /// <summary>
    /// Ein Stück wurde auf ein Pad gezogen (bzw. „Auf gewähltes Pad legen“): es ersetzt den Klang des Pads (ein
    /// Rückgängig-Schritt), das Pad wird gewählt.
    /// </summary>
    public void DropSlice(int pieceIndex, int padIndex)
    {
        if ((uint)pieceIndex >= _slicePositions.Count || (uint)padIndex >= PadsParameters.PadCount)
        {
            return;
        }

        bool placed = false;
        ChangeKit("sliceDrop" + padIndex.ToString(CultureInfo.InvariantCulture) + "#" + (++_sliceDropCounter).ToString(CultureInfo.InvariantCulture),
            kit => placed = PlaceSlice(kit, pieceIndex, padIndex));
        if (!placed)
        {
            return;
        }

        SelectedPadIndex = padIndex;
        _services?.ReportStatus(string.Format(Culture, Text("Pads_SliceDropped"), pieceIndex + 1, PadLabel(padIndex)));
    }

    /// <summary>Bezeichnung eines Pads mit Bank („A3“, „C16“).</summary>
    public string PadLabel(int padIndex) => (uint)padIndex < PadsParameters.PadCount
        ? Banks[padIndex / PadsParameters.PadsPerBank].Name + ((padIndex % PadsParameters.PadsPerBank) + 1).ToString(CultureInfo.InvariantCulture)
        : string.Empty;

    /// <summary>Das Pad, auf dem ein Stück liegt (−1: keins).</summary>
    internal int PadOfSlice(int pieceIndex)
    {
        if (_sliceSource is not { } source || _sliceSample is not { } sample || (uint)pieceIndex >= _slicePositions.Count)
        {
            return -1;
        }

        if (_sliceLibrary is not null)
        {
            return _savedLibraryPieces.TryGetValue(pieceIndex, out string? saved)
                ? Array.FindIndex(_kit.Pads, pad => pad.Layers.Count > 0 && string.Equals(pad.Layers[0].FilePath, saved, StringComparison.OrdinalIgnoreCase))
                : -1;
        }

        double tolerance = (PadSamples.SnapWindow(sample.SampleRate) * 2.0 + 2.0) / Math.Max(1, sample.Length);
        double start = _slicePositions[pieceIndex] / (double)sample.Length;
        double end = pieceIndex + 1 < _slicePositions.Count ? _slicePositions[pieceIndex + 1] / (double)sample.Length : 1.0;
        return Array.FindIndex(_kit.Pads, pad => pad.Layers.Count == 1 && pad.Layers[0] is { } layer
            && layer.Source == source.Source
            && string.Equals(layer.FilePath, source.FilePath, StringComparison.OrdinalIgnoreCase)
            && layer.FactoryKey == source.FactoryKey
            && Math.Abs(layer.StartFraction - start) <= tolerance
            && Math.Abs(layer.EndFraction - end) <= tolerance);
    }

    /// <summary>Spielt ein Stück über das Vorhören.</summary>
    public void PreviewSlice(int index)
    {
        if (_sliceSample is not { } sample || (uint)index >= _slicePositions.Count)
        {
            return;
        }

        int start = _slicePositions[index];
        int end = index + 1 < _slicePositions.Count ? _slicePositions[index + 1] : sample.Length;
        _services?.PreviewSample?.Invoke(PadsAudioTools.Fade(PadsAudioTools.Slice(sample, start, end), 1.0, 3.0));
    }

    /// <summary>Nimmt eine Datei als Quelle des Zerlegens (Ziehen auf die Wellenform).</summary>
    /// <summary>Namen der Werks-Loops (Kategorie · Name mit Tempo).</summary>
    public static IReadOnlyList<string> FactoryLoopNames => [.. PadsContent.Loops.Select(loop => loop.Category + " · " + loop.Name)];

    /// <summary>Gewählter Werks-Loop (−1: keiner); die Wahl lädt ihn mit seinem Tempo zum Zerlegen.</summary>
    public int FactoryLoopIndex
    {
        get => _factoryLoopIndex;
        set
        {
            if (value == _factoryLoopIndex || value < -1 || value >= PadsContent.Loops.Count)
            {
                return;
            }

            _factoryLoopIndex = value;
            OnPropertyChanged();
            if (value >= 0)
            {
                PadsLoop loop = PadsContent.Loops[value];
                PadLayerSettings layer = PadsContent.Layer(loop.Key);
                if (PadSamples.Load(layer) is { } sample)
                {
                    ClearSliceLibrary();
                    SetSliceSource(layer, sample, loop.BeatsPerMinute);
                }
            }
        }
    }

    /// <summary>
    /// Lädt eine Datei zum Zerlegen: einen Loop (WAV, AIFF, FLAC, MP3 …) oder eine SF2-/SFZ-Bibliothek (je Sample ein
    /// Stück); false (mit Meldung), wenn sie sich nicht lesen lässt.
    /// </summary>
    public bool LoadSliceSource(string path)
    {
        if (PadsLibrarySlices.IsLibraryFile(path))
        {
            return LoadSliceLibrary(path, 0);
        }

        if (PadSamples.LoadFile(path) is not { } sample)
        {
            _services?.ReportStatus(string.Format(Culture, Text("Pads_SliceUnreadableFile"), Path.GetFileName(path)));
            return false;
        }

        ClearSliceLibrary();
        SetSliceSource(new PadLayerSettings { Source = PadLayerSource.File, FilePath = path }, sample);
        _factoryLoopIndex = -1;
        OnPropertyChanged(nameof(FactoryLoopIndex));
        return true;
    }

    // Bibliothek: die Samples eines Presets hintereinander als Quelle, ihre Anfänge als feste Grenzen.
    private bool LoadSliceLibrary(string path, int presetIndex)
    {
        SampleLibrary library;
        try
        {
            library = SampleLibraryCache.Get(path);
        }
        catch (Exception exception) when (exception is IOException or InvalidDataException or UnauthorizedAccessException or NotSupportedException or ArgumentException or EndOfStreamException)
        {
            _services?.ReportStatus(string.Format(Culture, Text("Pads_SliceUnreadableFile"), Path.GetFileName(path)));
            return false;
        }

        IReadOnlyList<PadsLibraryPiece> pieces = PadsLibrarySlices.FromLibrary(library, presetIndex);
        if (pieces.Count == 0)
        {
            _services?.ReportStatus(string.Format(Culture, Text("Pads_SliceLibraryEmpty"), Path.GetFileName(path)));
            return false;
        }

        (PadSample combined, IReadOnlyList<int> starts) = PadsLibrarySlices.Concatenate(pieces, library.Name);
        _sliceLibrary = pieces;
        _libraryStarts = starts;
        _libraryPresets = Path.GetExtension(path).Equals(".sf2", StringComparison.OrdinalIgnoreCase) ? [.. library.Presets.Select(preset => preset.ToString())] : [];
        _libraryPresetIndex = Math.Clamp(presetIndex, 0, Math.Max(0, _libraryPresets.Count - 1));
        _savedLibraryPieces.Clear();
        _factoryLoopIndex = -1;
        OnPropertyChanged(nameof(FactoryLoopIndex));
        SetSliceSource(new PadLayerSettings { Source = PadLayerSource.File, FilePath = path }, combined, 120.0);
        RaiseLibraryChanged();
        return true;
    }

    private void ClearSliceLibrary()
    {
        if (_sliceLibrary is null)
        {
            return;
        }

        _sliceLibrary = null;
        _libraryStarts = [];
        _libraryPresets = [];
        _libraryPresetIndex = 0;
        _savedLibraryPieces.Clear();
        RaiseLibraryChanged();
    }

    private void RaiseLibraryChanged()
    {
        OnPropertyChanged(nameof(IsLibrarySource));
        OnPropertyChanged(nameof(ShowsSliceSettings));
        OnPropertyChanged(nameof(SliceLibraryPresets));
        OnPropertyChanged(nameof(HasSliceLibraryPresets));
        OnPropertyChanged(nameof(SliceLibraryPresetIndex));
        SuggestRegionsCommand?.NotifyCanExecuteChanged();
    }

    /// <summary>
    /// Legt ein Stück als einzige Ebene auf ein Pad (im übergebenen Kit): bei einem Loop als Ausschnitt der Datei (auf den
    /// Nulldurchgang gesetzt), bei einer Bibliothek als WAV im Klang-Ordner (einmal je Stück gespeichert).
    /// </summary>
    private bool PlaceSlice(PadsParameters kit, int pieceIndex, int padIndex)
    {
        if (_sliceSource is not { } source || _sliceSample is not { } sample || (uint)pieceIndex >= _slicePositions.Count || (uint)padIndex >= PadsParameters.PadCount)
        {
            return false;
        }

        PadSettings pad = kit.Pads[padIndex];
        if (_sliceLibrary is { } library)
        {
            if (_services?.SampleFolder() is not { Length: > 0 } folder || pieceIndex >= library.Count)
            {
                return false;
            }

            PadsLibraryPiece piece = library[pieceIndex];
            if (_savedLibraryPieces.TryGetValue(pieceIndex, out string? saved) && File.Exists(saved))
            {
                pad.Name = piece.Name;
                pad.Layers = [new PadLayerSettings { Source = PadLayerSource.File, FilePath = saved }];
                pad.LayerMode = PadLayerMode.Velocity;
            }
            else
            {
                _savedLibraryPieces[pieceIndex] = PadsSampleStore.SaveToPad(kit, padIndex, piece.Sample, folder, piece.Name);
                pad.Name = piece.Name;
            }

            PadsSlicing.PrepareSlicePad(pad, pad.Layers[0]);

            return true;
        }

        int snap = PadSamples.SnapWindow(sample.SampleRate);
        int Snapped(int position) => position <= 0 || position >= sample.Length ? Math.Clamp(position, 0, sample.Length)
            : PadSamples.NearestZeroCrossing(sample.Left, position, snap) is >= 0 and var crossing ? crossing : position;
        int start = Snapped(_slicePositions[pieceIndex]);
        int end = pieceIndex + 1 < _slicePositions.Count ? Snapped(_slicePositions[pieceIndex + 1]) : sample.Length;
        PadLayerSettings layer = source.Clone();
        layer.StartFraction = start / (double)sample.Length;
        layer.EndFraction = Math.Max(start + 1, end) / (double)sample.Length;
        layer.VelocityLow = 1;
        layer.VelocityHigh = 127;
        PadsSlicing.PrepareSlicePad(pad, layer);
        pad.Name = string.Create(CultureInfo.InvariantCulture, $"{sample.Name} {pieceIndex + 1:00}");
        pad.Layers = [layer];
        pad.LayerMode = PadLayerMode.Velocity;
        pad.PlayMode = PadPlayMode.OneShot;
        pad.EnvelopeMode = PadEnvelopeMode.Off;
        pad.IsReversed = false;
        return true;
    }

    private void InitializeSlicing()
    {
        LoadSliceSourceCommand = new RelayCommand(() =>
        {
            DiagnosticsLog.Write("load: slice dialog opens");
            if (_services?.Files.ShowOpenSampleFilesDialog(Text("Pads_SliceLoad")) is { Count: > 0 } paths)
            {
                DiagnosticsLog.Write("load: slice dialog closed: " + paths[0]);
                LoadSliceSource(paths[0]);
                DiagnosticsLog.Write("load: slice source loaded");
            }
        });
        UseSelectedPadAsSourceCommand = new RelayCommand(RefreshSliceSourceFromPad, () => SelectedPad.HasSound);
        SuggestRegionsCommand = new RelayCommand(SuggestRegions, () => HasSliceSource && !IsLibrarySource);
        ApplySlicesCommand = new RelayCommand(ApplySlices, () => HasSliceSource && _slicePositions.Count > 0);
        ApplySuggestionsCommand = new RelayCommand(ApplySuggestions, () => _suggestions.Count > 0);
        MatchTempoCommand = new RelayCommand(MatchSelectedPadTempo, () => SelectedPad.HasSound);
    }

    private void RefreshSliceSource()
    {
        if (_sliceSample is null)
        {
            RefreshSliceSourceFromPad();
        }
    }

    private void RefreshSliceSourceFromPad()
    {
        if (SelectedPad.Layers.Count > 0 && SelectedPad.Layers[0] is { Source: PadLayerSource.File or PadLayerSource.Factory } layer)
        {
            PadLayerSettings whole = layer.Clone();
            whole.StartFraction = 0.0;
            whole.EndFraction = 1.0;
            whole.StretchFactor = 1.0;
            if (PadSamples.Load(whole) is { } sample)
            {
                ClearSliceLibrary();
                SetSliceSource(whole, sample);
            }
        }
    }

    private void SetSliceSource(PadLayerSettings layer, PadSample sample, double? knownTempo = null)
    {
        _sliceSource = layer;
        _sliceSample = sample;
        _sliceWaveform = Peaks(sample.Left, 800);
        _suggestions = [];
        _sourceTempo = knownTempo ?? Math.Round(PadsSlicer.EstimateTempo(sample.Length, sample.SampleRate), 1);
        OnPropertyChanged(nameof(SourceTempo));
        OnPropertyChanged(nameof(SliceWaveform));
        OnPropertyChanged(nameof(SliceSourceName));
        OnPropertyChanged(nameof(HasSliceSource));
        OnPropertyChanged(nameof(SuggestedRegions));
        UpdateSlices();
    }

    private void UpdateSlices()
    {
        if (IsLibrarySource)
        {
            _slicePositions = _libraryStarts;
            RaiseSlicesChanged();
            return;
        }

        if (_sliceSample is not { } sample || _sliceMode == PadsSliceMode.Manual)
        {
            RaiseSlicesChanged();
            return;
        }

        _slicePositions = PadsSlicer.Slice(PadsSlicer.MonoSum(sample.Left, sample.Right), sample.SampleRate, _sliceMode, _sensitivity, _sourceTempo,
            GridDivisions[_gridDivisionIndex], _equalParts);
        RaiseSlicesChanged();
    }

    private void RaiseSlicesChanged()
    {
        SlicePieces = _sliceSample is { } sample
            ? [.. _slicePositions.Select((position, index) => new PadsSlicePieceViewModel(this, index, position / (double)sample.Length,
                (index + 1 < _slicePositions.Count ? _slicePositions[index + 1] : sample.Length) / (double)sample.Length,
                _sliceLibrary is { } library && index < library.Count ? library[index].Name : string.Empty, PadOfSlice(index)))]
            : [];
        OnPropertyChanged(nameof(SlicePieces));
        OnPropertyChanged(nameof(SliceMarkers));
        OnPropertyChanged(nameof(SliceSummary));
        ApplySlicesCommand?.NotifyCanExecuteChanged();
        SuggestRegionsCommand?.NotifyCanExecuteChanged();
    }

    private void SuggestRegions()
    {
        if (_sliceSample is { } sample)
        {
            _suggestions = PadsSlicer.SuggestRegions(PadsSlicer.MonoSum(sample.Left, sample.Right), sample.SampleRate, 8);
            OnPropertyChanged(nameof(SuggestedRegions));
            ApplySuggestionsCommand.NotifyCanExecuteChanged();
        }
    }

    // Stücke auf freie Pads der Bank (und folgende), dazu das Muster als Clip auf der Spur.
    private void ApplySlices()
    {
        if (_sliceSource is not { } source || _sliceSample is not { } sample)
        {
            return;
        }

        if (IsLibrarySource)
        {
            ApplyLibrarySlices();
            return;
        }

        PadsSliceResult? result = null;
        int firstPad = _selectedBank * PadsParameters.PadsPerBank;
        ChangeKit("slice", kit => result = PadsSlicing.ToPads(kit, source, sample, _slicePositions, _sourceTempo, firstPad, _chokesSlices));
        if (result is null || result.Pads.Count == 0)
        {
            _services?.ReportStatus(Text("Pads_SliceNoFreePads"));
            return;
        }

        if (_createsPattern)
        {
            MidiClipDefinition clip = PadsPatternClip.Create(result, sample.Name, _track.Runtime.Definition.Clips.Count == 0 ? 0.0 : _track.Runtime.Definition.Clips.Max(existing => existing.StartBeat + existing.LengthBeats));
            _track.AddClip(clip, "Edit_PadsSlicePattern");
        }

        SelectedPadIndex = result.Pads[0];
        _services?.ReportStatus(string.Format(Culture, Text("Pads_SlicedToPads"), result.Pads.Count));
    }

    // Bibliothek: jedes Sample auf ein freies Pad ab der Bank (kein Muster, kein Choke).
    private void ApplyLibrarySlices()
    {
        int firstPad = _selectedBank * PadsParameters.PadsPerBank;
        List<int> placed = [];
        ChangeKit("slice", kit =>
        {
            int pad = firstPad;
            for (int piece = 0; piece < _slicePositions.Count; piece++)
            {
                pad = Array.FindIndex(kit.Pads, pad, candidate => !candidate.HasSound);
                if (pad < 0)
                {
                    break;
                }

                if (PlaceSlice(kit, piece, pad))
                {
                    placed.Add(pad);
                }

                pad++;
                if (pad >= PadsParameters.PadCount)
                {
                    break;
                }
            }
        });
        if (placed.Count == 0)
        {
            _services?.ReportStatus(Text("Pads_SliceNoFreePads"));
            return;
        }

        SelectedPadIndex = placed[0];
        _services?.ReportStatus(string.Format(Culture, Text("Pads_SlicedToPads"), placed.Count));
    }

    private void ApplySuggestions()
    {
        if (_sliceSource is not { } source || _sliceSample is not { } sample)
        {
            return;
        }

        int firstPad = _selectedBank * PadsParameters.PadsPerBank;
        int placed = 0;
        ChangeKit("suggestions", kit =>
        {
            foreach (PadsRegion region in _suggestions)
            {
                int pad = Array.FindIndex(kit.Pads, firstPad, candidate => !candidate.HasSound);
                if (pad < 0)
                {
                    break;
                }

                PadLayerSettings layer = source.Clone();
                layer.StartFraction = region.Start / (double)sample.Length;
                layer.EndFraction = region.End / (double)sample.Length;
                PadsSlicing.PrepareSlicePad(kit.Pads[pad], layer);
                kit.Pads[pad].Layers = [layer];
                kit.Pads[pad].Name = string.Create(CultureInfo.InvariantCulture, $"{sample.Name} {++placed:00}");
            }
        });
        _services?.ReportStatus(string.Format(Culture, Text("Pads_SlicedToPads"), placed));
    }

    // Beispiel-Muster: der Loop der Kategorie des Kits als Clip hinter den vorhandenen Clips.
    private void InsertDemoPattern()
    {
        string identifier = PadsKits.FindByIdentifier(Definition.PresetIdentifier) is not null
            ? Definition.PresetIdentifier
            : PadsKits.All.FirstOrDefault(kit => PadsKits.CategoryOf(kit.Identifier) == _kit.Category)?.Identifier ?? PadsKits.DefaultIdentifier;
        PadsLoop demo = PadsContent.DemoPatternFor(identifier);
        double start = _track.Runtime.Definition.Clips.Count == 0 ? 0.0 : _track.Runtime.Definition.Clips.Max(existing => existing.StartBeat + existing.LengthBeats);
        MidiClipDefinition clip = new()
        {
            Name = demo.Name,
            StartBeat = start,
            LengthBeats = PadsLoop.LengthBeats,
            Notes = [.. demo.Hits.Select(hit => new NoteDefinition { StartBeat = hit.Step / 4.0, LengthBeats = 0.25, NoteNumber = hit.NoteNumber, Velocity = hit.Velocity })],
        };
        _track.AddClip(clip, "Edit_PadsDemoPattern");
        _services?.ReportStatus(string.Format(Culture, Text("Pads_DemoInserted"), demo.Name, demo.BeatsPerMinute));
    }

    private void MatchSelectedPadTempo()
    {
        double projectTempo = _services?.ProjectTempo() ?? 120.0;
        ChangePad("matchTempo", pad => PadsSlicing.MatchTempo(pad, projectTempo));
    }

    // ---- Klangkarte ----

    /// <summary>Die Punkte der Klangkarte.</summary>
    public IReadOnlyList<PadsMapPointViewModel> MapPoints => _mapPoints;

    /// <summary>Filter nach Art.</summary>
    public IReadOnlyList<PadsCategoryFilterViewModel> CategoryFilters { get; private set; } = [];

    /// <summary>Die Karte wird noch berechnet.</summary>
    public bool IsMapLoading => _mapTask is { IsCompleted: false };

    /// <summary>Überstrichener Punkt (spielt ihn an).</summary>
    public PadsMapPointViewModel? HoveredPoint
    {
        get => _hoveredPoint;
        set
        {
            if (SetProperty(ref _hoveredPoint, value) && value is not null)
            {
                AuditionMapEntry(value.Entry);
            }
        }
    }

    /// <summary>Eigenen Ordner zur Karte hinzufügen.</summary>
    public IRelayCommand AddMapFolderCommand { get; private set; } = null!;

    /// <summary>Wartet, bis die Karte berechnet ist (Tests).</summary>
    public Task WhenMapReady() => _mapTask ?? Task.CompletedTask;

    /// <summary>Spielt einen Klang der Karte über das Vorhören.</summary>
    internal void AuditionMapEntry(PadsMapEntry entry)
    {
        if (_services?.PreviewSample is { } preview && PadSamples.Load(entry.Layer) is { } sample)
        {
            preview(sample);
        }
    }

    /// <summary>Legt einen Klang der Karte als einzige Ebene auf ein Pad.</summary>
    internal void AssignMapEntry(PadsMapEntry entry, int padIndex)
    {
        ChangeKit("map" + padIndex.ToString(CultureInfo.InvariantCulture), kit =>
        {
            kit.Pads[padIndex].Layers = [entry.Layer.Clone()];
            kit.Pads[padIndex].Name = entry.Name;
        });
        SelectedPadIndex = padIndex;
    }

    /// <summary>Ein Klang wurde aus der Karte auf ein Pad gezogen.</summary>
    public void DropMapPoint(PadsMapPointViewModel point, int padIndex)
    {
        ArgumentNullException.ThrowIfNull(point);
        AssignMapEntry(point.Entry, padIndex);
    }

    private void InitializeSoundMap()
    {
        CategoryFilters = [.. Enum.GetValues<PadsSoundCategory>().Select(category => new PadsCategoryFilterViewModel(category, Text("Pads_Category_" + category), ApplyMapFilter))];
        AddMapFolderCommand = new RelayCommand(() =>
        {
            if (_services?.Files.ShowFolderDialog(Text("Pads_AddMapFolder"), null) is string folder && !_mapFolders.Contains(folder))
            {
                _mapFolders.Add(folder);
                _isMapReady = false;
                EnsureSoundMap();
            }
        });
    }

    // Berechnet die Karte im Hintergrund (Werks-Klänge und eigene Ordner).
    private void EnsureSoundMap()
    {
        if (_isMapReady || _mapTask is { IsCompleted: false })
        {
            return;
        }

        List<string> folders = [.. _mapFolders];
        SynchronizationContext? context = SynchronizationContext.Current;
        _mapTask = Task.Run(() => PadsSoundMap.Build(PadsSoundMap.FactorySounds().Concat(folders.SelectMany(folder => PadsSoundMap.FolderSounds(folder)))))
            .ContinueWith(task =>
            {
                void Adopt()
                {
                    _map = task.Status == TaskStatus.RanToCompletion ? task.Result : [];
                    _mapPoints = [.. _map.Select(entry => new PadsMapPointViewModel(this, entry))];
                    _isMapReady = true;
                    ApplyMapFilter();
                    OnPropertyChanged(nameof(MapPoints));
                    OnPropertyChanged(nameof(IsMapLoading));
                }

                if (context is not null)
                {
                    context.Send(_ => Adopt(), null);
                }
                else
                {
                    Adopt();
                }
            }, TaskScheduler.Default);
        OnPropertyChanged(nameof(IsMapLoading));
    }

    private void ApplyMapFilter()
    {
        HashSet<PadsSoundCategory> shown = [.. CategoryFilters.Where(filter => filter.IsShown).Select(filter => filter.Category)];
        foreach (PadsMapPointViewModel point in _mapPoints)
        {
            point.IsVisible = shown.Contains(point.Category);
        }
    }

    // „Ähnlicher Klang“: nächster Nachbar der gewählten Ebene auf der Karte (aus den Werks-Klängen, falls die Karte fehlt).
    private void UseSimilarSound()
    {
        if (SelectedLayer is not { } layer || PadSamples.Load(layer) is not { } sample)
        {
            return;
        }

        IReadOnlyList<PadsMapEntry> map = _isMapReady && _map.Count > 0 ? _map : PadsSoundMap.Build(PadsSoundMap.FactorySounds());
        int start = (int)(layer.StartFraction * sample.Length);
        int end = (int)(layer.EndFraction * sample.Length);
        PadsSoundFeatures features = PadsSoundMap.Analyze(sample, start, end);
        if (PadsSoundMap.Nearest(map, features, layer.SoundKey) is not { } nearest)
        {
            return;
        }

        ChangeLayer("similar", target =>
        {
            PadLayerSettings replacement = nearest.Layer;
            target.Source = replacement.Source;
            target.FilePath = replacement.FilePath;
            target.SynthKind = replacement.SynthKind;
            target.SynthStyle = replacement.SynthStyle;
            target.SynthTune = replacement.SynthTune;
            target.SynthDecay = replacement.SynthDecay;
            target.SynthTone = replacement.SynthTone;
            target.StartFraction = replacement.StartFraction;
            target.EndFraction = replacement.EndFraction;
            target.StretchFactor = 1.0;
        });
        _services?.ReportStatus(string.Format(Culture, Text("Pads_SimilarSoundStatus"), nearest.Name));
    }
}

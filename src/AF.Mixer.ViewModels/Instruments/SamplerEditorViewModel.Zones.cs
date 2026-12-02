using AF.Mixer.Dsp.Analysis;
using AF.Mixer.Dsp.Instruments.Sampler;
using AF.Mixer.Dsp.Sampling;
using AF.Mixer.Engine.Export;
using AF.Mixer.Engine.Playback;
using AF.Mixer.ViewModels.Menus;
using CommunityToolkit.Mvvm.Input;

namespace AF.Mixer.ViewModels.Instruments;

/// <summary>Wohin Dateien beim Hineinziehen gelegt werden (die vier Ablageflächen).</summary>
public enum SamplerDropKind
{
    /// <summary>Alle Dateien auf eine Taste, als Anschlagsschichten nach Lautheit.</summary>
    OnKey,

    /// <summary>Grundton je Datei erkennen und die Zonen bis zum Nachbarn füllen.</summary>
    Spread,

    /// <summary>Eine Datei je Taste ab einer Taste, ohne Analyse.</summary>
    Chromatic,

    /// <summary>Taste und Anschlag aus dem Dateinamen.</summary>
    FromFileNames,
}

/// <summary>Kante einer Zone im Raster (Ziehen ändert den Bereich).</summary>
public enum SamplerZoneEdge
{
    /// <summary>Tiefste Taste.</summary>
    LowKey,

    /// <summary>Höchste Taste.</summary>
    HighKey,

    /// <summary>Kleinster Anschlag.</summary>
    LowVelocity,

    /// <summary>Größter Anschlag.</summary>
    HighVelocity,
}

/// <summary>Art Zonen: Raster, gewählte Zone, Ablageflächen, Bibliothek.</summary>
public sealed partial class SamplerEditorViewModel
{
    private static readonly string[] AudioExtensions = [".wav", ".aif", ".aiff", ".flac", ".mp3", ".ogg", ".m4a", ".wma"];
    private static readonly string[] CueColors = ["Brush.Track.Red", "Brush.Track.Orange", "Brush.Track.Amber", "Brush.Track.Green", "Brush.Track.Teal", "Brush.Track.Blue", "Brush.Track.Violet"];
    private int _selectedZone = -1;
    private IReadOnlyList<SamplerZoneCellViewModel> _zones = [];
    private IReadOnlyList<SampleZone> _libraryZones = [];
    private string _libraryZonesKey = string.Empty;
    private IReadOnlyList<double> _waveform = [];
    private string _waveformKey = string.Empty;
    private SampleData? _waveData;
    private bool _isDragActive;
    private int _dragFileCount;
    private string _dragFileText = string.Empty;
    private int _dropKey = -1;
    private ZoneFillMode _fillMode = ZoneFillMode.Centered;

    /// <summary>Zonen im Raster (eigene oder die der Bibliothek, dann nur zum Ansehen).</summary>
    public IReadOnlyList<SamplerZoneCellViewModel> Zones => _zones;

    /// <summary>Es gibt eigene Zonen.</summary>
    public bool HasOwnZones => _sound.Zones.Count > 0;

    /// <summary>Spielt eine SF2- oder SFZ-Bibliothek (keine eigenen Zonen).</summary>
    public bool IsLibrary => _sound.Zones.Count == 0 && _sound.LibraryPath.Length > 0;

    /// <summary>Noch keine Samples: nur die Ablageflächen.</summary>
    public bool IsEmpty => _sound.Zones.Count == 0 && _sound.LibraryPath.Length == 0;

    /// <summary>Ladeproblem zeigen (nicht beim leeren Klang).</summary>
    public bool ShowsProblem => !IsEmpty && ProblemText.Length > 0;

    /// <summary>Name der Bibliothek.</summary>
    public string LibraryName => IsLibrary ? Path.GetFileName(_sound.LibraryPath) : string.Empty;

    private SampleLibrary? _libraryPresetsSource;
    private IReadOnlyList<string> _libraryPresetNames = [];

    /// <summary>Klänge der Bibliothek (SF2 hat oft viele, SFZ einen).</summary>
    public IReadOnlyList<string> LibraryPresets
    {
        get
        {
            if (!IsLibrary || Library() is not { } library)
            {
                return [];
            }

            // Dieselbe Liste, solange die Bibliothek bleibt: eine neue Liste setzt die Auswahl (SelectedIndex) auf −1 zurück,
            // was über die Bindung wieder den Klang änderte – eine Endlosschleife (Stapelüberlauf beim Laden).
            if (!ReferenceEquals(_libraryPresetsSource, library))
            {
                _libraryPresetsSource = library;
                _libraryPresetNames = [.. library.Presets.Select(preset => preset.ToString())];
            }

            return _libraryPresetNames;
        }
    }

    /// <summary>Die Bibliothek hat mehrere Klänge.</summary>
    public bool HasLibraryPresets => LibraryPresets.Count > 1;

    /// <summary>Gewählter Klang der Bibliothek.</summary>
    public int LibraryPresetIndex
    {
        get => _sound.LibraryPresetIndex;
        set
        {
            // −1 kommt von der Auswahl, wenn sich ihre Liste ändert – keine Wahl des Nutzers.
            if (value < 0 || value == _sound.LibraryPresetIndex)
            {
                return;
            }

            ChangeSound("library.preset", sound => sound.LibraryPresetIndex = value);
        }
    }

    /// <summary>Tiefste Taste des Rasters (ein C; mindestens eine Oktave unter dem tiefsten Grundton, höchstens C2).</summary>
    public int MapLowKey
    {
        get
        {
            int low = _zones.Count == 0 ? 36 : Math.Min(36, _zones.Min(zone => zone.RootKey) - 12);
            low = Math.Max(0, low);
            return low - (low % 12);
        }
    }

    /// <summary>Höchste Taste des Rasters (ein H; mindestens eine Oktave über dem höchsten Grundton, wenigstens H5).</summary>
    public int MapHighKey
    {
        get
        {
            int high = _zones.Count == 0 ? 83 : Math.Max(83, _zones.Max(zone => zone.RootKey) + 12);
            high = Math.Min(127, high);
            return Math.Min(127, high + (11 - (high % 12)));
        }
    }

    /// <summary>Gewählte Zone (−1 = keine).</summary>
    public int SelectedZoneIndex
    {
        get => _selectedZone;
        set
        {
            int index = _zones.Count == 0 ? -1 : Math.Clamp(value, -1, _zones.Count - 1);
            if (SetProperty(ref _selectedZone, index))
            {
                RefreshSelection();
            }
        }
    }

    /// <summary>Eine Zone ist gewählt.</summary>
    public bool HasSelectedZone => _selectedZone >= 0 && _selectedZone < _zones.Count;

    /// <summary>Die gewählte Zone ist eine eigene (bearbeitbar).</summary>
    public bool IsSelectedZoneEditable => HasSelectedZone && HasOwnZones;

    /// <summary>Die gewählte eigene Zone; null bei Bibliothek oder ohne Auswahl.</summary>
    public SamplerZoneSettings? SelectedZone => IsSelectedZoneEditable ? _sound.Zones[_selectedZone] : null;

    /// <summary>Dateiname der gewählten Zone („Klavier_C3_mf.wav“).</summary>
    public string ZoneFileText => SelectedZone is { } zone ? Path.GetFileName(zone.FilePath)
        : HasSelectedZone ? _zones[_selectedZone].Name : string.Empty;

    /// <summary>„4,2 s · 48 kHz · Stereo“.</summary>
    public string ZoneFileInfo
    {
        get
        {
            if (_waveData is not { } data || data.SampleRate <= 0)
            {
                return SelectedZone is not null ? Text("Sampler_FileMissing") : string.Empty;
            }

            double seconds = data.Samples.Length / (double)data.SampleRate;
            string channels = Text(data.RightSamples is null ? "Sampler_Mono" : "Sampler_Stereo");
            return string.Format(Culture, "{0:0.0} s · {1:0.#} kHz · {2}", seconds, data.SampleRate / 1000.0, channels);
        }
    }

    /// <summary>„Grundton C3 · +4 ct“.</summary>
    public string ZoneRootText
    {
        get
        {
            if (!HasSelectedZone)
            {
                return string.Empty;
            }

            SamplerZoneCellViewModel cell = _zones[_selectedZone];
            double cents = SelectedZone?.TuneCents ?? 0.0;
            string root = string.Format(Culture, Text("Sampler_RootValue"), NoteName(cell.RootKey));
            return Math.Abs(cents) >= 0.5 ? root + " · " + string.Format(Culture, "{0:+0;−0} ct", cents) : root;
        }
    }

    /// <summary>Wellenform der gewählten Zone: Paare aus Minimum und Maximum über die ganze Datei.</summary>
    public IReadOnlyList<double> ZoneWaveform => _waveform;

    /// <summary>Beginn des Ausschnitts 0 … 1 (bezogen auf die Datei).</summary>
    public double ZoneStart
    {
        get => SelectedZone is { } zone ? Fraction(zone.Start) : 0.0;
        set => SetZonePosition("start", value, (zone, position) => zone.Start = Math.Min(position, EndOf(zone) - 1));
    }

    /// <summary>Ende des Ausschnitts 0 … 1.</summary>
    public double ZoneEnd
    {
        get => SelectedZone is { } zone ? Fraction(EndOf(zone)) : 1.0;
        set => SetZonePosition("end", value, (zone, position) => zone.End = position >= FrameCount ? 0 : Math.Max(position, zone.Start + 1));
    }

    /// <summary>Schleifenanfang 0 … 1 (rastet im Nulldurchgang ein).</summary>
    public double ZoneLoopStart
    {
        get => SelectedZone is { } zone ? Fraction(Math.Max(zone.LoopStart, zone.Start)) : 0.0;
        set => SetZonePosition("loop.start", value, (zone, position) => zone.LoopStart = Math.Min(SnapToZeroCrossing(position), LoopEndOf(zone) - 16), snaps: true);
    }

    /// <summary>Schleifenende 0 … 1 (rastet im Nulldurchgang ein).</summary>
    public double ZoneLoopEnd
    {
        get => SelectedZone is { } zone ? Fraction(LoopEndOf(zone)) : 1.0;
        set => SetZonePosition("loop.end", value, (zone, position) => zone.LoopEnd = Math.Max(SnapToZeroCrossing(position), Math.Max(zone.LoopStart, zone.Start) + 16), snaps: true);
    }

    /// <summary>Länge der Überblendung am Schleifenende als Anteil der Datei (für die Anzeige).</summary>
    public double ZoneCrossfade => SelectedZone is { } zone && _waveData is { SampleRate: > 0 } data && FrameCount > 0
        ? zone.LoopCrossfadeMilliseconds / 1000.0 * data.SampleRate / FrameCount
        : 0.0;

    /// <summary>Die Schleife ist an (Beim Halten oder Dauernd).</summary>
    public bool ShowsLoop => SelectedZone is { LoopMode: SampleLoopMode.Sustain or SampleLoopMode.Continuous };

    /// <summary>„A2 bis D3“.</summary>
    public string KeyRangeText => HasSelectedZone
        ? _zones[_selectedZone].LowKey == _zones[_selectedZone].HighKey
            ? NoteName(_zones[_selectedZone].LowKey)
            : string.Format(Culture, Text("Sampler_RangeValue"), NoteName(_zones[_selectedZone].LowKey), NoteName(_zones[_selectedZone].HighKey))
        : string.Empty;

    /// <summary>Tiefste Taste als Text („A2“ oder „45“).</summary>
    public string LowKeyText
    {
        get => SelectedZone is { } zone ? NoteName(zone.LowKey) : string.Empty;
        set => SetKey(value, (zone, key) => zone.LowKey = Math.Min(key, zone.HighKey), "low");
    }

    /// <summary>Höchste Taste als Text.</summary>
    public string HighKeyText
    {
        get => SelectedZone is { } zone ? NoteName(zone.HighKey) : string.Empty;
        set => SetKey(value, (zone, key) => zone.HighKey = Math.Max(key, zone.LowKey), "high");
    }

    /// <summary>Grundton als Text.</summary>
    public string RootKeyText
    {
        get => SelectedZone is { } zone ? NoteName(zone.RootKey) : string.Empty;
        set => SetKey(value, (zone, key) => zone.RootKey = key, "root");
    }

    /// <summary>„61 bis 100“.</summary>
    public string VelocityRangeText => HasSelectedZone
        ? string.Format(Culture, Text("Sampler_RangeValue"), _zones[_selectedZone].LowVelocity, _zones[_selectedZone].HighVelocity)
        : string.Empty;

    /// <summary>Kleinster Anschlag der gewählten Zone.</summary>
    public int LowVelocity
    {
        get => SelectedZone?.LowVelocity ?? 1;
        set => ChangeZone("vel.low", zone => zone.LowVelocity = Math.Clamp(Math.Min(value, zone.HighVelocity), 1, 127));
    }

    /// <summary>Größter Anschlag der gewählten Zone.</summary>
    public int HighVelocity
    {
        get => SelectedZone?.HighVelocity ?? 127;
        set => ChangeZone("vel.high", zone => zone.HighVelocity = Math.Clamp(Math.Max(value, zone.LowVelocity), 1, 127));
    }

    /// <summary>„mittlere Schicht“, „alle Anschläge“.</summary>
    public string LayerText
    {
        get
        {
            if (!HasSelectedZone)
            {
                return string.Empty;
            }

            SamplerZoneCellViewModel selected = _zones[_selectedZone];
            List<SamplerZoneCellViewModel> layers = [.. _zones
                .Where(zone => zone.LowKey <= selected.HighKey && zone.HighKey >= selected.LowKey && zone.Trigger == selected.Trigger)
                .Select(zone => (zone.LowVelocity, zone.HighVelocity, Zone: zone))
                .DistinctBy(item => (item.LowVelocity, item.HighVelocity))
                .OrderBy(item => item.LowVelocity)
                .Select(item => item.Zone)];
            int position = layers.FindIndex(zone => zone.LowVelocity == selected.LowVelocity && zone.HighVelocity == selected.HighVelocity);
            return layers.Count <= 1 ? Text("Sampler_LayerAll")
                : layers.Count > 3 ? string.Format(Culture, Text("Sampler_LayerOf"), position + 1, layers.Count)
                : position == 0 ? Text("Sampler_LayerSoft")
                : position == layers.Count - 1 ? Text("Sampler_LayerLoud")
                : Text("Sampler_LayerMiddle");
        }
    }

    /// <summary>Spielweise: Repitch, Tempo halten, Projekttempo.</summary>
    public IReadOnlyList<SamplerChoiceViewModel> PitchModeChoices { get; private set; } = [];

    /// <summary>Schleife: Aus, Beim Halten, Dauernd.</summary>
    public IReadOnlyList<SamplerChoiceViewModel> LoopChoices { get; private set; } = [];

    /// <summary>Füllen beim Verteilen: mittig, nach oben, nach unten.</summary>
    public IReadOnlyList<SamplerChoiceViewModel> FillChoices { get; private set; } = [];

    /// <summary>„1 von 1“.</summary>
    public string SequenceText => SelectedZone is { } zone ? string.Format(Culture, Text("Sampler_SequenceValue"), zone.SequencePosition, zone.SequenceLength) : string.Empty;

    /// <summary>„nur eine Aufnahme dieser Note“ bzw. „3 Aufnahmen wechseln sich ab“.</summary>
    public string SequenceNote => SelectedZone is { } zone
        ? zone.SequenceLength <= 1 ? Text("Sampler_SequenceSingle") : string.Format(Culture, Text("Sampler_SequenceMany"), zone.SequenceLength)
        : string.Empty;

    /// <summary>Pegel der gewählten Zone in dB (−24 … +12).</summary>
    public double ZoneVolume
    {
        get => SelectedZone?.VolumeDecibels ?? 0.0;
        set => ChangeZone("volume", zone => zone.VolumeDecibels = Math.Clamp(value, -24.0, 12.0));
    }

    /// <summary>Panorama der gewählten Zone −1 … +1.</summary>
    public double ZonePan
    {
        get => SelectedZone?.Pan ?? 0.0;
        set => ChangeZone("pan", zone => zone.Pan = Math.Abs(value) < 0.02 ? 0.0 : value);
    }

    /// <summary>„−1,5 dB · Mitte“.</summary>
    public string LevelPanText => SelectedZone is { } zone
        ? string.Format(Culture, "{0} · {1}", DecibelText(zone.VolumeDecibels), PanText(zone.Pan))
        : string.Empty;

    /// <summary>Feinstimmung der gewählten Zone in Cent (−100 … +100).</summary>
    public double ZoneTune
    {
        get => SelectedZone?.TuneCents ?? 0.0;
        set => ChangeZone("tune", zone => zone.TuneCents = Math.Round(Math.Clamp(value, -100.0, 100.0)));
    }

    /// <summary>„+4 ct“.</summary>
    public string ZoneTuneText => string.Format(Culture, "{0:+0;−0;0} ct", ZoneTune);

    /// <summary>Einblenden in Millisekunden.</summary>
    public double ZoneFadeIn
    {
        get => SelectedZone?.FadeInMilliseconds ?? 0.0;
        set => ChangeZone("fade.in", zone => zone.FadeInMilliseconds = Math.Round(Math.Max(0.0, value)));
    }

    /// <summary>Ausblenden in Millisekunden.</summary>
    public double ZoneFadeOut
    {
        get => SelectedZone?.FadeOutMilliseconds ?? 0.0;
        set => ChangeZone("fade.out", zone => zone.FadeOutMilliseconds = Math.Round(Math.Max(0.0, value)));
    }

    /// <summary>Überblendung am Schleifenende in Millisekunden.</summary>
    public double ZoneLoopCrossfade
    {
        get => SelectedZone?.LoopCrossfadeMilliseconds ?? 0.0;
        set => ChangeZone("loop.crossfade", zone => zone.LoopCrossfadeMilliseconds = Math.Round(Math.Max(0.0, value)));
    }

    /// <summary>„12 ms“-Texte der Blenden.</summary>
    public string ZoneFadeText => string.Format(Culture, Text("Sampler_FadeValue"), ZoneFadeIn, ZoneFadeOut, ZoneLoopCrossfade);

    /// <summary>Die Zone erklingt beim Loslassen der Taste.</summary>
    public bool IsReleaseZone
    {
        get => SelectedZone?.Trigger == SampleTrigger.Release;
        set => ChangeZone("trigger", zone => zone.Trigger = value ? SampleTrigger.Release : SampleTrigger.Attack);
    }

    /// <summary>Rückwärts.</summary>
    public bool IsZoneReversed
    {
        get => SelectedZone?.IsReverse == true;
        set => ChangeZone("reverse", zone => zone.IsReverse = value);
    }

    /// <summary>Gruppe zum Abwürgen (0 = keine).</summary>
    public int ZoneGroup
    {
        get => SelectedZone?.Group ?? 0;
        set => ChangeZone("group", zone => zone.Group = Math.Clamp(value, 0, 16));
    }

    /// <summary>Verstummt, wenn eine Zone dieser Gruppe startet (0 = nie).</summary>
    public int ZoneOffByGroup
    {
        get => SelectedZone?.OffByGroup ?? 0;
        set => ChangeZone("offby", zone => zone.OffByGroup = Math.Clamp(value, 0, 16));
    }

    /// <summary>Gerade werden Dateien über das Fenster gezogen (die Ablageflächen sind zu sehen).</summary>
    public bool IsDragActive
    {
        get => _isDragActive;
        private set
        {
            if (SetProperty(ref _isDragActive, value))
            {
                OnPropertyChanged(nameof(ShowsDropAreas));
            }
        }
    }

    /// <summary>Ablageflächen zeigen (beim Ziehen oder solange noch keine Samples da sind).</summary>
    public bool ShowsDropAreas => _isDragActive || IsEmpty;

    /// <summary>„12 Dateien · Klavier_*.wav“.</summary>
    public string DragFilesText => _dragFileText;

    /// <summary>Die vier Ablageflächen.</summary>
    public IReadOnlyList<SamplerDropAreaViewModel> DropAreas { get; private set; } = [];

    /// <summary>Taste für „Auf diese Taste“ und „Chromatisch ab hier“ (Taste unter der Maus, sonst Grundton der Zone, sonst C3).</summary>
    public int DropKey
    {
        get => _dropKey >= 0 ? _dropKey : _zones.ElementAtOrDefault(_selectedZone)?.RootKey ?? 60;
        set
        {
            int key = value is >= 0 and <= 127 ? value : -1;
            if (SetProperty(ref _dropKey, key))
            {
                foreach (SamplerDropAreaViewModel area in DropAreas)
                {
                    area.Refresh();
                }
            }
        }
    }

    /// <summary>Samples hinzufügen (Dateidialog; verteilt über die Tasten).</summary>
    public IRelayCommand LoadFilesCommand { get; private set; } = null!;

    /// <summary>Gewählte Zone löschen.</summary>
    public IRelayCommand DeleteZoneCommand { get; private set; } = null!;

    /// <summary>Gewählte Zone verdoppeln (eine Taste höher).</summary>
    public IRelayCommand DuplicateZoneCommand { get; private set; } = null!;

    /// <summary>Schleife suchen (Nulldurchgänge mit ähnlichster Umgebung, mit Überblendung).</summary>
    public IRelayCommand FindLoopCommand { get; private set; } = null!;

    /// <summary>Grundton erkennen.</summary>
    public IRelayCommand DetectRootCommand { get; private set; } = null!;

    /// <summary>Andere Datei für die Zone wählen.</summary>
    public IRelayCommand ReplaceFileCommand { get; private set; } = null!;

    /// <summary>Datei der Zone im Explorer zeigen.</summary>
    public IRelayCommand ShowFileCommand { get; private set; } = null!;

    /// <summary>Zonen mit gleichem Bereich wechseln sich ab (Wechselfolge).</summary>
    public IRelayCommand MakeSequenceCommand { get; private set; } = null!;

    /// <summary>Alle Zonen entfernen.</summary>
    public IRelayCommand ClearZonesCommand { get; private set; } = null!;

    /// <summary>Als SFZ mit WAV-Ordner speichern.</summary>
    public IRelayCommand ExportSfzCommand { get; private set; } = null!;

    /// <summary>SF2- oder SFZ-Bibliothek laden.</summary>
    public IRelayCommand LoadLibraryCommand { get; private set; } = null!;

    /// <summary>Menü „Bearbeiten ▾“ der gewählten Zone.</summary>
    public IReadOnlyList<MenuEntryViewModel> ZoneMenu { get; private set; } = [];

    private long FrameCount => _waveData?.Samples.LongLength ?? 0;

    /// <summary>Die Ansicht meldet, dass Dateien hereingezogen werden.</summary>
    public void BeginDrag(IReadOnlyList<string> paths)
    {
        ArgumentNullException.ThrowIfNull(paths);
        List<string> files = ExpandFiles(paths);
        _dragFileCount = files.Count;
        _dragFileText = DescribeFiles(files);
        OnPropertyChanged(nameof(DragFilesText));
        IsDragActive = true;
    }

    /// <summary>Das Ziehen ist zu Ende oder hat das Fenster verlassen.</summary>
    public void EndDrag()
    {
        IsDragActive = false;
        _dropKey = -1;
        _dragFileCount = 0;
    }

    /// <summary>
    /// Dateien auf eine Ablagefläche gezogen. Eine SF2- oder SFZ-Datei wird als Bibliothek geladen, ein Ordner liefert
    /// seine Audiodateien. „Über Tasten verteilen“ und „Aus Dateinamen“ ersetzen die Zonen (rückgängig zu machen),
    /// „Auf diese Taste“ und „Chromatisch ab hier“ legen sie dazu.
    /// </summary>
    public Task DropFilesAsync(IReadOnlyList<string> paths, SamplerDropKind kind)
    {
        ArgumentNullException.ThrowIfNull(paths);
        int key = DropKey;
        EndDrag();
        if (paths.FirstOrDefault(IsLibraryFile) is { } libraryPath && !paths.Any(IsAudioFile))
        {
            LoadLibrary(libraryPath);
            return Task.CompletedTask;
        }

        List<string> files = ExpandFiles(paths);
        if (files.Count == 0)
        {
            ReportStatus(Text("Sampler_NoAudioFiles"));
            return Task.CompletedTask;
        }

        if (_sound.Mode == SamplerMode.Chops)
        {
            return LoadSongAsync(files[0]);
        }

        ZoneFillMode fill = _fillMode;
        return RunBusyAsync(string.Format(Culture, Text("Sampler_Analyzing"), files.Count), async () =>
        {
            List<SamplerZoneSettings> zones = await Task.Run(() => MapFiles(files, kind, key, fill)).ConfigureAwait(true);
            if (zones.Count == 0)
            {
                ReportStatus(Text("Sampler_NoAudioFiles"));
                return;
            }

            bool replaces = kind is SamplerDropKind.Spread or SamplerDropKind.FromFileNames;
            int firstNew = replaces ? 0 : _sound.Zones.Count;
            ChangeSoundStep("drop", sound =>
            {
                if (replaces)
                {
                    sound.Zones.Clear();
                }

                sound.Zones.AddRange(zones);
                sound.LibraryPath = string.Empty;
                sound.Mode = SamplerMode.Zones;
            });
            SelectedZoneIndex = Math.Min(firstNew, _zones.Count - 1);
            int skipped = files.Count - zones.Select(zone => zone.FilePath).Distinct(StringComparer.OrdinalIgnoreCase).Count();
            ReportStatus(skipped > 0
                ? string.Format(Culture, Text("Sampler_FilesSkipped"), skipped)
                : string.Format(Culture, Text("Sampler_ZonesAdded"), zones.Count));
        });
    }

    /// <summary>Wählt die Zone unter einer Stelle des Rasters (bei Schichten die passende); −1, wenn dort keine liegt.</summary>
    public int ZoneAt(int key, int velocity)
    {
        int found = -1;
        for (int index = 0; index < _zones.Count; index++)
        {
            SamplerZoneCellViewModel zone = _zones[index];
            if (key >= zone.LowKey && key <= zone.HighKey && velocity >= zone.LowVelocity && velocity <= zone.HighVelocity)
            {
                // Die schmalere gewinnt (eine einzelne Taste über einem breiten Bereich).
                if (found < 0 || (zone.HighKey - zone.LowKey) < (_zones[found].HighKey - _zones[found].LowKey))
                {
                    found = index;
                }
            }
        }

        return found;
    }

    /// <summary>Verschiebt eine Kante einer Zone (Ziehen im Raster; ein Rückgängig-Schritt je Ziehen).</summary>
    public void MoveZoneEdge(int index, SamplerZoneEdge edge, int value)
    {
        if (!HasOwnZones || (uint)index >= (uint)_sound.Zones.Count)
        {
            return;
        }

        ChangeSound("edge" + index.ToString(CultureInfo.InvariantCulture) + edge, sound =>
        {
            SamplerZoneSettings zone = sound.Zones[index];
            switch (edge)
            {
                case SamplerZoneEdge.LowKey:
                    zone.LowKey = Math.Clamp(value, 0, zone.HighKey);
                    break;
                case SamplerZoneEdge.HighKey:
                    zone.HighKey = Math.Clamp(value, zone.LowKey, 127);
                    break;
                case SamplerZoneEdge.LowVelocity:
                    zone.LowVelocity = Math.Clamp(value, 1, zone.HighVelocity);
                    break;
                case SamplerZoneEdge.HighVelocity:
                    zone.HighVelocity = Math.Clamp(value, zone.LowVelocity, 127);
                    break;
            }
        });
    }

    /// <summary>Verschiebt eine Zone um Tasten (Ziehen der ganzen Zone; der Grundton wandert mit).</summary>
    public void MoveZone(int index, int keyDelta)
    {
        if (!HasOwnZones || (uint)index >= (uint)_sound.Zones.Count || keyDelta == 0)
        {
            return;
        }

        SamplerZoneSettings current = _sound.Zones[index];
        int delta = Math.Clamp(keyDelta, -current.LowKey, 127 - current.HighKey);
        ChangeSound("move" + index.ToString(CultureInfo.InvariantCulture), sound =>
        {
            SamplerZoneSettings zone = sound.Zones[index];
            zone.LowKey += delta;
            zone.HighKey += delta;
            zone.RootKey = Math.Clamp(zone.RootKey + delta, 0, 127);
        });
    }

    internal void SelectFillMode(ZoneFillMode mode)
    {
        _fillMode = mode;
        foreach (SamplerChoiceViewModel choice in FillChoices)
        {
            choice.Refresh();
        }

        foreach (SamplerDropAreaViewModel area in DropAreas)
        {
            area.Refresh();
        }
    }

    internal string DropAreaText(SamplerDropKind kind) => kind switch
    {
        SamplerDropKind.OnKey => string.Format(Culture, Text("Sampler_DropOnKeyText"), NoteName(DropKey)),
        SamplerDropKind.Spread => string.Format(Culture, Text("Sampler_DropSpreadText"), FillChoices.FirstOrDefault(choice => choice.IsSelected)?.Name ?? string.Empty),
        SamplerDropKind.Chromatic => string.Format(Culture, Text("Sampler_DropChromaticText"), NoteName(DropKey)),
        _ => Text("Sampler_DropFileNamesText"),
    };

    private void InitializeZones()
    {
        PitchModeChoices =
        [
            new SamplerChoiceViewModel(this, "Sampler_PitchRepitch", () => SelectedZone?.PitchMode == SamplerPitchMode.Repitch, () => ChangeZone("pitchmode", zone => zone.PitchMode = SamplerPitchMode.Repitch), "Help_Sampler_PitchMode"),
            new SamplerChoiceViewModel(this, "Sampler_PitchKeepTempo", () => SelectedZone?.PitchMode == SamplerPitchMode.KeepTempo, () => ChangeZone("pitchmode", zone => zone.PitchMode = SamplerPitchMode.KeepTempo), "Help_Sampler_PitchMode"),
            new SamplerChoiceViewModel(this, "Sampler_PitchProjectTempo", () => SelectedZone?.PitchMode == SamplerPitchMode.ProjectTempo, () => ChangeZone("pitchmode", zone => zone.PitchMode = SamplerPitchMode.ProjectTempo), "Help_Sampler_PitchMode"),
        ];
        LoopChoices =
        [
            new SamplerChoiceViewModel(this, "Sampler_LoopOff", () => SelectedZone is { LoopMode: SampleLoopMode.NoLoop or SampleLoopMode.OneShot }, () => SetLoopMode(SampleLoopMode.NoLoop), "Help_Sampler_Loop"),
            new SamplerChoiceViewModel(this, "Sampler_LoopSustain", () => SelectedZone?.LoopMode == SampleLoopMode.Sustain, () => SetLoopMode(SampleLoopMode.Sustain), "Help_Sampler_Loop"),
            new SamplerChoiceViewModel(this, "Sampler_LoopContinuous", () => SelectedZone?.LoopMode == SampleLoopMode.Continuous, () => SetLoopMode(SampleLoopMode.Continuous), "Help_Sampler_Loop"),
        ];
        FillChoices =
        [
            new SamplerChoiceViewModel(this, "Sampler_FillCentered", () => _fillMode == ZoneFillMode.Centered, () => SelectFillMode(ZoneFillMode.Centered)),
            new SamplerChoiceViewModel(this, "Sampler_FillUp", () => _fillMode == ZoneFillMode.Up, () => SelectFillMode(ZoneFillMode.Up)),
            new SamplerChoiceViewModel(this, "Sampler_FillDown", () => _fillMode == ZoneFillMode.Down, () => SelectFillMode(ZoneFillMode.Down)),
        ];
        DropAreas =
        [
            new SamplerDropAreaViewModel(this, SamplerDropKind.OnKey, "Sampler_DropOnKey"),
            new SamplerDropAreaViewModel(this, SamplerDropKind.Spread, "Sampler_DropSpread"),
            new SamplerDropAreaViewModel(this, SamplerDropKind.Chromatic, "Sampler_DropChromatic"),
            new SamplerDropAreaViewModel(this, SamplerDropKind.FromFileNames, "Sampler_DropFileNames"),
        ];
        LoadFilesCommand = new RelayCommand(LoadFiles);
        DeleteZoneCommand = new RelayCommand(DeleteZone, () => IsSelectedZoneEditable);
        DuplicateZoneCommand = new RelayCommand(DuplicateZone, () => IsSelectedZoneEditable);
        FindLoopCommand = new RelayCommand(FindLoop, () => IsSelectedZoneEditable && _waveData is not null);
        DetectRootCommand = new RelayCommand(DetectRoot, () => IsSelectedZoneEditable && _waveData is not null);
        ReplaceFileCommand = new RelayCommand(ReplaceFile, () => IsSelectedZoneEditable);
        ShowFileCommand = new RelayCommand(() => _services?.Files.ShowInFileExplorer(SelectedZone?.FilePath ?? _sound.LibraryPath),
            () => (SelectedZone is { } zone && !SamplerZoneBuilder.IsFactoryPath(zone.FilePath)) || IsLibrary);
        MakeSequenceCommand = new RelayCommand(MakeSequence, () => SequencePartners().Count > 1);
        ClearZonesCommand = new RelayCommand(ClearZones, () => HasOwnZones || IsLibrary);
        ExportSfzCommand = new RelayCommand(ExportSfz, () => HasOwnZones || (_sound.Mode == SamplerMode.Chops && _sound.Chops.Count > 0));
        LoadLibraryCommand = new RelayCommand(ChooseLibrary);
        ZoneMenu =
        [
            MenuEntryViewModel.Item(Text("Sampler_FindLoop"), FindLoopCommand),
            MenuEntryViewModel.Item(Text("Sampler_DetectRoot"), DetectRootCommand),
            MenuEntryViewModel.Item(Text("Sampler_MakeSequence"), MakeSequenceCommand),
            MenuEntryViewModel.Separator(),
            MenuEntryViewModel.Item(Text("Sampler_DuplicateZone"), DuplicateZoneCommand),
            MenuEntryViewModel.Item(Text("Sampler_ReplaceFile"), ReplaceFileCommand),
            MenuEntryViewModel.Item(Text("Sampler_ShowFile"), ShowFileCommand),
            MenuEntryViewModel.Separator(),
            MenuEntryViewModel.Item(Text("Sampler_DeleteZone"), DeleteZoneCommand),
            MenuEntryViewModel.Item(Text("Sampler_ClearZones"), ClearZonesCommand),
            MenuEntryViewModel.Separator(),
            MenuEntryViewModel.Item(Text("Sampler_ExportSfz"), ExportSfzCommand),
        ];
        RebuildZoneCells();
        _selectedZone = _zones.Count > 0 ? 0 : -1;
        RefreshWaveform();
    }

    private string ZonesSummary
    {
        get
        {
            if (IsEmpty)
            {
                return Text("Sampler_SummaryEmpty");
            }

            if (IsLibrary)
            {
                string kind = Path.GetExtension(_sound.LibraryPath).TrimStart('.').ToUpperInvariant();
                IReadOnlyList<string> presets = LibraryPresets;
                string name = presets.Count > 0 ? presets[Math.Clamp(_sound.LibraryPresetIndex, 0, presets.Count - 1)] : Path.GetFileNameWithoutExtension(_sound.LibraryPath);
                return kind + " · " + name;
            }

            int roots = _sound.Zones.Select(zone => zone.RootKey).Distinct().Count();
            int layers = _sound.Zones.GroupBy(zone => (zone.LowKey, zone.HighKey)).Max(group => group.Select(zone => (zone.LowVelocity, zone.HighVelocity)).Distinct().Count());
            return string.Join(" · ",
                Count(_sound.Zones.Count, "Sampler_ZoneOne", "Sampler_ZoneMany"),
                Count(roots, "Sampler_RootOne", "Sampler_RootMany"),
                Count(layers, "Sampler_LayerOne", "Sampler_LayerMany"));
        }
    }

    private string Count(int count, string oneKey, string manyKey) => count == 1 ? Text(oneKey) : string.Format(Culture, Text(manyKey), count);

    private static List<SamplerZoneSettings> MapFiles(List<string> files, SamplerDropKind kind, int key, ZoneFillMode fill)
    {
        switch (kind)
        {
            case SamplerDropKind.Chromatic:
                return SamplerZoneMapper.Chromatic([.. files.Where(file => SamplerZoneBuilder.LoadFile(file) is not null)], key);
            case SamplerDropKind.FromFileNames:
                return SamplerZoneMapper.FromFileNames([.. files.Where(file => SamplerZoneBuilder.LoadFile(file) is not null)], fill);
            default:
                List<ZoneSource> sources = [.. files.Select(SamplerZoneMapper.Analyze).OfType<ZoneSource>()];
                return kind == SamplerDropKind.OnKey ? SamplerZoneMapper.OnKey(sources, key) : SamplerZoneMapper.SpreadOverKeys(sources, fill);
        }
    }

    private static bool IsAudioFile(string path) => AudioExtensions.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase);

    private static bool IsLibraryFile(string path) => Path.GetExtension(path).ToUpperInvariant() is ".SF2" or ".SFZ";

    private static List<string> ExpandFiles(IReadOnlyList<string> paths)
    {
        List<string> files = [];
        foreach (string path in paths)
        {
            if (Directory.Exists(path))
            {
                try
                {
                    files.AddRange(Directory.EnumerateFiles(path, "*", SearchOption.AllDirectories).Where(IsAudioFile).Order(StringComparer.OrdinalIgnoreCase).Take(512));
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
                {
                }
            }
            else if (IsAudioFile(path))
            {
                files.Add(path);
            }
        }

        return [.. files.Distinct(StringComparer.OrdinalIgnoreCase)];
    }

    // „12 Dateien · Klavier_*.wav“: gemeinsamer Anfang der Namen.
    private string DescribeFiles(List<string> files)
    {
        if (files.Count == 0)
        {
            return string.Empty;
        }

        if (files.Count == 1)
        {
            return Path.GetFileName(files[0]);
        }

        string first = Path.GetFileNameWithoutExtension(files[0]);
        int common = first.Length;
        foreach (string file in files.Skip(1))
        {
            string name = Path.GetFileNameWithoutExtension(file);
            common = Math.Min(common, name.Length);
            for (int index = 0; index < common; index++)
            {
                if (char.ToUpperInvariant(name[index]) != char.ToUpperInvariant(first[index]))
                {
                    common = index;
                    break;
                }
            }
        }

        string extension = files.Select(Path.GetExtension).Distinct(StringComparer.OrdinalIgnoreCase).Count() == 1 ? Path.GetExtension(files[0]).ToLowerInvariant() : ".*";
        string pattern = common >= 2 ? first[..common] + "*" + extension : "*" + extension;
        return string.Format(Culture, Text("Sampler_DragFiles"), files.Count, pattern);
    }

    private void LoadFiles()
    {
        IReadOnlyList<string> files = _services?.Files.ShowOpenSampleFilesDialog(Text("Sampler_AddSamples")) ?? [];
        if (files.Count > 0)
        {
            _ = DropFilesAsync(files, files.Count == 1 ? SamplerDropKind.OnKey : SamplerDropKind.Spread);
        }
    }

    private void ChooseLibrary()
    {
        if (_services?.Files.ShowOpenSoundFileDialog(SoundFileKind.SampleLibrary) is { } path)
        {
            LoadLibrary(path);
        }
    }

    private void LoadLibrary(string path)
    {
        if (HasOwnZones && _services?.Dialogs.Confirm(Text("Sampler_ReplaceZonesTitle"), Text("Sampler_ReplaceZonesMessage")) == false)
        {
            return;
        }

        int presetIndex = 0;
        try
        {
            SampleLibrary library = SampleLibraryCache.Get(path);
            if (library.Presets.Count > 1 && _services?.Dialogs.ShowItemPicker(library.Name, [.. library.Presets.Select(preset => preset.ToString())], 0) is int picked)
            {
                presetIndex = picked;
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidDataException or EndOfStreamException)
        {
            ReportStatus(exception.Message);
            return;
        }

        ChangeSoundStep("library", sound =>
        {
            sound.Zones.Clear();
            sound.LibraryPath = path;
            sound.LibraryPresetIndex = presetIndex;
            sound.Mode = SamplerMode.Zones;
        });
        SelectedZoneIndex = _zones.Count > 0 ? 0 : -1;
    }

    private SampleLibrary? Library()
    {
        try
        {
            return File.Exists(_sound.LibraryPath) ? SampleLibraryCache.Get(_sound.LibraryPath) : null;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidDataException or EndOfStreamException)
        {
            return null;
        }
    }

    private void RebuildZoneCells()
    {
        if (HasOwnZones)
        {
            List<int> roots = [.. _sound.Zones.Select(zone => zone.RootKey).Distinct().Order()];
            _zones = [.. _sound.Zones.Select((zone, index) => new SamplerZoneCellViewModel(
                this, index, zone.LowKey, zone.HighKey, zone.LowVelocity, zone.HighVelocity, zone.RootKey,
                zone.Name.Length > 0 ? zone.Name : Path.GetFileNameWithoutExtension(zone.FilePath),
                CueColors[(roots.IndexOf(zone.RootKey) + 3) % CueColors.Length], zone.Trigger, isReadOnly: false))];
        }
        else if (IsLibrary)
        {
            string key = _sound.LibraryPath + "|" + _sound.LibraryPresetIndex.ToString(CultureInfo.InvariantCulture);
            if (key != _libraryZonesKey)
            {
                _libraryZonesKey = key;
                _libraryZones = SamplerZoneBuilder.Build(_sound).Zones;
            }

            List<int> roots = [.. _libraryZones.Select(zone => (int)Math.Round(zone.RootKey)).Distinct().Order()];
            _zones = [.. _libraryZones.Take(512).Select((zone, index) => new SamplerZoneCellViewModel(
                this, index, zone.LowKey, zone.HighKey, Math.Max(1, zone.LowVelocity), zone.HighVelocity, (int)Math.Round(zone.RootKey),
                zone.Sample.Name, CueColors[(roots.IndexOf((int)Math.Round(zone.RootKey)) + 3) % CueColors.Length], zone.Trigger, isReadOnly: true))];
        }
        else
        {
            _zones = [];
        }

        // Anderer Klang geladen: die erste Zone zeigen, damit oben gleich eine Wellenform steht.
        if (_selectedZone >= _zones.Count || (_selectedZone < 0 && _zones.Count > 0))
        {
            _selectedZone = _zones.Count > 0 ? Math.Min(Math.Max(_selectedZone, 0), _zones.Count - 1) : -1;
        }

        foreach (SamplerZoneCellViewModel cell in _zones)
        {
            cell.IsSelected = cell.Index == _selectedZone;
        }
    }

    private void RefreshZones()
    {
        RebuildZoneCells();
        OnPropertyChanged(nameof(Zones));
        OnPropertyChanged(nameof(HasOwnZones));
        OnPropertyChanged(nameof(IsLibrary));
        OnPropertyChanged(nameof(IsEmpty));
        OnPropertyChanged(nameof(ShowsProblem));
        OnPropertyChanged(nameof(ShowsDropAreas));
        OnPropertyChanged(nameof(LibraryName));
        OnPropertyChanged(nameof(LibraryPresets));
        OnPropertyChanged(nameof(HasLibraryPresets));
        OnPropertyChanged(nameof(LibraryPresetIndex));
        OnPropertyChanged(nameof(MapLowKey));
        OnPropertyChanged(nameof(MapHighKey));
        OnPropertyChanged(nameof(SelectedZoneIndex));
        ClearZonesCommand.NotifyCanExecuteChanged();
        ExportSfzCommand.NotifyCanExecuteChanged();
        RefreshSelection();
    }

    private void RefreshSelection()
    {
        foreach (SamplerZoneCellViewModel cell in _zones)
        {
            cell.IsSelected = cell.Index == _selectedZone;
        }

        foreach (SamplerChoiceViewModel choice in PitchModeChoices.Concat(LoopChoices))
        {
            choice.Refresh();
        }

        foreach (SamplerDropAreaViewModel area in DropAreas)
        {
            area.Refresh();
        }

        RefreshWaveform();
        string[] names =
        [
            nameof(HasSelectedZone), nameof(IsSelectedZoneEditable), nameof(SelectedZone), nameof(ZoneFileText), nameof(ZoneFileInfo),
            nameof(ZoneRootText), nameof(ZoneStart), nameof(ZoneEnd), nameof(ZoneLoopStart), nameof(ZoneLoopEnd), nameof(ZoneCrossfade),
            nameof(ShowsLoop), nameof(KeyRangeText), nameof(LowKeyText), nameof(HighKeyText), nameof(RootKeyText), nameof(VelocityRangeText),
            nameof(LowVelocity), nameof(HighVelocity), nameof(LayerText), nameof(SequenceText), nameof(SequenceNote), nameof(ZoneVolume),
            nameof(ZonePan), nameof(LevelPanText), nameof(ZoneTune), nameof(ZoneTuneText), nameof(ZoneFadeIn), nameof(ZoneFadeOut),
            nameof(ZoneLoopCrossfade), nameof(ZoneFadeText), nameof(IsReleaseZone), nameof(IsZoneReversed), nameof(ZoneGroup), nameof(ZoneOffByGroup),
            nameof(DropKey),
        ];
        foreach (string name in names)
        {
            OnPropertyChanged(name);
        }

        foreach (IRelayCommand command in new[] { DeleteZoneCommand, DuplicateZoneCommand, FindLoopCommand, DetectRootCommand, ReplaceFileCommand, ShowFileCommand, MakeSequenceCommand })
        {
            command.NotifyCanExecuteChanged();
        }
    }

    // Wellenform der gewählten Zone: 400 Spalten aus Minimum und Maximum über die ganze Datei.
    private void RefreshWaveform()
    {
        SampleData? data = null;
        string key = string.Empty;
        if (SelectedZone is { } zone)
        {
            data = SamplerZoneBuilder.LoadFile(zone.FilePath);
            key = zone.FilePath;
        }
        else if (HasSelectedZone && IsLibrary && _selectedZone < _libraryZones.Count)
        {
            data = _libraryZones[_selectedZone].Sample;
            key = _libraryZonesKey + "#" + _selectedZone.ToString(CultureInfo.InvariantCulture);
        }

        _waveData = data;
        if (key == _waveformKey)
        {
            return;
        }

        _waveformKey = key;
        _waveform = data is null ? [] : PadsEditorViewModel.Peaks(data.Samples, 400);
        OnPropertyChanged(nameof(ZoneWaveform));
    }

    private double Fraction(long position) => FrameCount <= 0 ? 0.0 : Math.Clamp(position / (double)FrameCount, 0.0, 1.0);

    private long EndOf(SamplerZoneSettings zone) => zone.End <= 0 || zone.End > FrameCount ? FrameCount : zone.End;

    private long LoopEndOf(SamplerZoneSettings zone) => zone.LoopEnd <= 0 || zone.LoopEnd > EndOf(zone) ? EndOf(zone) : zone.LoopEnd;

    private void SetZonePosition(string mergeKey, double fraction, Action<SamplerZoneSettings, long> apply, bool snaps = false)
    {
        _ = snaps;
        if (FrameCount <= 0)
        {
            return;
        }

        long position = (long)Math.Round(Math.Clamp(fraction, 0.0, 1.0) * FrameCount);
        ChangeZone(mergeKey, zone => apply(zone, position));
    }

    // Nächster steigender Nulldurchgang in ±256 Samples (Schleifen ohne Knacken).
    private long SnapToZeroCrossing(long position)
    {
        if (_waveData is not { } data || data.Samples.Length < 2)
        {
            return position;
        }

        float[] left = data.Samples;
        float[]? right = data.RightSamples;
        float Mono(long index) => right is null ? left[index] : 0.5f * (left[index] + right[index]);
        long best = position;
        long bestDistance = long.MaxValue;
        for (long index = Math.Max(1, position - 256); index <= Math.Min(left.Length - 1, position + 256); index++)
        {
            if (Mono(index - 1) <= 0f && Mono(index) > 0f && Math.Abs(index - position) < bestDistance)
            {
                best = index;
                bestDistance = Math.Abs(index - position);
            }
        }

        return best;
    }

    private void SetKey(string? text, Action<SamplerZoneSettings, int> apply, string mergeKey)
    {
        if (ParseNote(text) is int key)
        {
            ChangeZone("key." + mergeKey, zone => apply(zone, key));
        }
        else
        {
            RefreshSelection();
        }
    }

    private void SetLoopMode(SampleLoopMode mode) => ChangeZone("loopmode", zone =>
    {
        zone.LoopMode = mode;
        if (mode != SampleLoopMode.NoLoop && zone.LoopEnd == 0 && zone.LoopStart == 0 && SamplerZoneBuilder.LoadFile(zone.FilePath) is { } data)
        {
            // Erste Schleife: gleich passende Punkte suchen.
            ApplyFoundLoop(zone, data);
        }
    });

    private static void ApplyFoundLoop(SamplerZoneSettings zone, SampleData data)
    {
        float[] mono = AudioFeatures.Mono(data.Samples, data.RightSamples);
        if (LoopFinder.Find(mono, data.SampleRate, zone.Start, zone.End) is { } loop)
        {
            zone.LoopStart = loop.Start;
            zone.LoopEnd = loop.End;
            zone.LoopCrossfadeMilliseconds = Math.Round(loop.CrossfadeLength * 1000.0 / data.SampleRate);
        }
    }

    private void ChangeZone(string mergeKey, Action<SamplerZoneSettings> apply)
    {
        if (!IsSelectedZoneEditable)
        {
            return;
        }

        int index = _selectedZone;
        ChangeSound("zone" + index.ToString(CultureInfo.InvariantCulture) + "." + mergeKey, sound => apply(sound.Zones[index]));
    }

    private void ChangeZoneStep(string mergeKey, Action<SamplerZoneSettings> apply) => ChangeZone(mergeKey + "#" + (++_stepCounter).ToString(CultureInfo.InvariantCulture), apply);

    private void DeleteZone()
    {
        int index = _selectedZone;
        if (!IsSelectedZoneEditable)
        {
            return;
        }

        ChangeSoundStep("delete", sound => sound.Zones.RemoveAt(index));
        SelectedZoneIndex = Math.Min(index, _zones.Count - 1);
    }

    private void DuplicateZone()
    {
        if (SelectedZone is not { } zone)
        {
            return;
        }

        int width = zone.HighKey - zone.LowKey + 1;
        ChangeSoundStep("duplicate", sound =>
        {
            SamplerZoneSettings copy = zone.Clone();
            int shift = Math.Min(width, 127 - zone.HighKey);
            copy.LowKey += shift;
            copy.HighKey += shift;
            copy.RootKey = Math.Clamp(copy.RootKey + shift, 0, 127);
            sound.Zones.Add(copy);
        });
        SelectedZoneIndex = _zones.Count - 1;
    }

    private void FindLoop()
    {
        if (SelectedZone is not { } zone || SamplerZoneBuilder.LoadFile(zone.FilePath) is not { } data)
        {
            return;
        }

        bool isFound = false;
        ChangeZoneStep("findloop", target =>
        {
            long before = target.LoopEnd;
            ApplyFoundLoop(target, data);
            isFound = target.LoopEnd != before || target.LoopEnd > 0;
            if (isFound && target.LoopMode is SampleLoopMode.NoLoop or SampleLoopMode.OneShot)
            {
                target.LoopMode = SampleLoopMode.Sustain;
            }
        });
        ReportStatus(Text(isFound ? "Sampler_LoopFound" : "Sampler_LoopNotFound"));
    }

    private void DetectRoot()
    {
        if (SelectedZone is not { } zone || SamplerZoneBuilder.LoadFile(zone.FilePath) is not { } data)
        {
            return;
        }

        float[] mono = AudioFeatures.Mono(data.Samples, data.RightSamples);
        if (RootKeyDetector.Detect(mono, data.SampleRate) is { IsPitchClassOnly: false } estimate)
        {
            ChangeZoneStep("detectroot", target =>
            {
                target.RootKey = estimate.Note;
                target.TuneCents = Math.Round(-estimate.Cents);
            });
            ReportStatus(string.Format(Culture, Text("Sampler_RootDetected"), NoteName(estimate.Note), -estimate.Cents));
        }
        else
        {
            ReportStatus(Text("Sampler_RootNotDetected"));
        }
    }

    private void ReplaceFile()
    {
        if (SelectedZone is null || _services?.Files.ShowOpenSampleFilesDialog(Text("Sampler_ReplaceFile")) is not { Count: > 0 } files || !IsAudioFile(files[0]))
        {
            return;
        }

        string path = files[0];
        ChangeZoneStep("file", zone =>
        {
            zone.FilePath = path;
            zone.Name = string.Empty;
            zone.Start = 0;
            zone.End = 0;
            zone.LoopStart = 0;
            zone.LoopEnd = 0;
        });
    }

    // Zonen mit demselben Tasten- und Anschlagsbereich wie die gewählte.
    private List<int> SequencePartners()
    {
        if (SelectedZone is not { } zone)
        {
            return [];
        }

        return [.. _sound.Zones.Select((other, index) => (other, index))
            .Where(item => item.other.LowKey == zone.LowKey && item.other.HighKey == zone.HighKey && item.other.LowVelocity == zone.LowVelocity && item.other.HighVelocity == zone.HighVelocity && item.other.Trigger == zone.Trigger)
            .Select(item => item.index)];
    }

    private void MakeSequence()
    {
        List<int> partners = SequencePartners();
        if (partners.Count < 2)
        {
            return;
        }

        ChangeSoundStep("sequence", sound =>
        {
            for (int position = 0; position < partners.Count; position++)
            {
                SamplerZoneSettings zone = sound.Zones[partners[position]];
                zone.SequenceLength = partners.Count;
                zone.SequencePosition = position + 1;
            }
        });
    }

    private void ClearZones()
    {
        if (_services?.Dialogs.Confirm(Text("Sampler_ClearZonesTitle"), Text("Sampler_ClearZonesMessage")) == false)
        {
            return;
        }

        ChangeSoundStep("clear", sound =>
        {
            sound.Zones.Clear();
            sound.LibraryPath = string.Empty;
        });
        SelectedZoneIndex = -1;
    }

    private void ExportSfz()
    {
        if (_services?.Files.ShowFolderDialog(Text("Sampler_ExportSfz"), null) is not { } folder)
        {
            return;
        }

        try
        {
            string name = Projects.ProjectFolders.SafeName(SoundName.Length > 0 ? SoundName : "AF Sampler");
            string path = SamplerExporter.ExportSfz(_sound, folder, name);
            ReportStatus(string.Format(Culture, Text("Sampler_Exported"), path));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException)
        {
            ReportStatus(exception.Message);
        }
    }

    private string DecibelText(double decibels) => Math.Abs(decibels) < 0.05 ? "0 dB" : string.Format(Culture, "{0:+0.0;−0.0} dB", decibels);

    private string PanText(double pan) => Math.Abs(pan) < 0.02 ? Text("Sampler_PanCenter")
        : string.Format(Culture, pan < 0 ? Text("Sampler_PanLeft") : Text("Sampler_PanRight"), Math.Abs(pan) * 100.0);
}

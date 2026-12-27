using System.Collections.ObjectModel;
using AF.Mixer.Dsp.Effects;
using AF.Mixer.Engine.Playback;
using AF.Mixer.Model;
using AF.Mixer.ViewModels.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AF.Mixer.ViewModels.Routing;

/// <summary>Art eines Knotens in der Routing-Ansicht (zugleich die Spalte von links nach rechts).</summary>
public enum RoutingNodeKind
{
    /// <summary>Eingang (MIDI-Gerät, später Audio-Interface).</summary>
    Input,

    /// <summary>Spur.</summary>
    Track,

    /// <summary>Gruppenbus.</summary>
    GroupBus,

    /// <summary>Return-Bus (Effekt-Bus).</summary>
    ReturnBus,

    /// <summary>Master.</summary>
    Master,

    /// <summary>Ausgang des Audiogeräts.</summary>
    Output,
}

/// <summary>Art einer Verbindung.</summary>
public enum RoutingConnectionKind
{
    /// <summary>Hauptweg (durchgezogen, mit Pfeil).</summary>
    Main,

    /// <summary>Send (gestrichelt, Akzentfarbe).</summary>
    Send,

    /// <summary>Sidechain (gepunktet, orange).</summary>
    Sidechain,

    /// <summary>Stimme eines Vocoders (gepunktet, orange).</summary>
    Voice,

    /// <summary>Eingang (Rahmenfarbe).</summary>
    Input,
}

/// <summary>Ein Knoten im Signalfluss.</summary>
public sealed class RoutingNodeViewModel : ObservableObject
{
    /// <summary>Breite eines Knotens.</summary>
    public const double NodeWidth = 176.0;

    /// <summary>Höhe eines Knotens.</summary>
    public const double NodeHeight = 46.0;

    private double _x;
    private double _y;
    private bool _isSelected;
    private string _subtitle = string.Empty;

    internal RoutingNodeViewModel(string key, RoutingNodeKind kind, string title, string colorResourceKey)
    {
        Key = key;
        Kind = kind;
        Title = title;
        ColorResourceKey = colorResourceKey;
    }

    /// <summary>Schlüssel (siehe <see cref="RoutingKeys"/>).</summary>
    public string Key { get; }

    /// <summary>Art.</summary>
    public RoutingNodeKind Kind { get; }

    /// <summary>Name.</summary>
    public string Title { get; }

    /// <summary>Zweite Zeile (Instrument, Effekte, Lautheit).</summary>
    public string Subtitle
    {
        get => _subtitle;
        set => SetProperty(ref _subtitle, value);
    }

    /// <summary>Farbe.</summary>
    public string ColorResourceKey { get; }

    /// <summary>Spur (nur Spuren).</summary>
    public TrackViewModel? Track { get; init; }

    /// <summary>Gruppenbus (nur Gruppenbusse).</summary>
    public GroupBusDefinition? GroupBus { get; init; }

    /// <summary>Index des Return-Busses.</summary>
    public int ReturnBusIndex { get; init; } = -1;

    /// <summary>Gerätename (nur Eingänge).</summary>
    public string DeviceName { get; init; } = string.Empty;

    /// <summary>Audio-Eingangskanal (Knoten „Eingang“ für Audio); −1 bei MIDI.</summary>
    public int AudioInputChannel { get; init; } = -1;

    /// <summary>Links.</summary>
    public double X
    {
        get => _x;
        set => SetProperty(ref _x, value);
    }

    /// <summary>Oben.</summary>
    public double Y
    {
        get => _y;
        set => SetProperty(ref _y, value);
    }

    /// <summary>Gewählt.</summary>
    public bool IsSelected
    {
        get => _isSelected;
        set => SetProperty(ref _isSelected, value);
    }

    /// <summary>True, wenn von hier aus gezogen werden kann (rechter Rand).</summary>
    public bool CanStartConnection => Kind is RoutingNodeKind.Input or RoutingNodeKind.Track or RoutingNodeKind.GroupBus;
}

/// <summary>Eine Verbindung zwischen zwei Knoten.</summary>
public sealed class RoutingConnectionViewModel : ObservableObject
{
    private bool _isSelected;

    internal RoutingConnectionViewModel(RoutingConnectionKind kind, RoutingNodeViewModel source, RoutingNodeViewModel destination, string label)
    {
        Kind = kind;
        Source = source;
        Destination = destination;
        Label = label;
    }

    /// <summary>Art.</summary>
    public RoutingConnectionKind Kind { get; }

    /// <summary>Quelle.</summary>
    public RoutingNodeViewModel Source { get; }

    /// <summary>Ziel.</summary>
    public RoutingNodeViewModel Destination { get; }

    /// <summary>Beschriftung an der Linie („35 %“, „Kompressor“).</summary>
    public string Label { get; }

    /// <summary>Stimme einer Vocoder-Verbindung.</summary>
    public VoiceSourceDefinition? Voice { get; init; }

    /// <summary>Kompressor einer Sidechain-Verbindung.</summary>
    public EffectDefinition? Compressor { get; init; }

    /// <summary>Index des Return-Busses bei Sends.</summary>
    public int SendIndex { get; init; } = -1;

    /// <summary>Gewählt.</summary>
    public bool IsSelected
    {
        get => _isSelected;
        set => SetProperty(ref _isSelected, value);
    }
}

/// <summary>
/// Routing-Ansicht: Signalfluss von links nach rechts (Eingänge, Spuren, Busse und Effekte, Master, Ausgänge).
/// Ziehen verbindet, Entf trennt; rechts Einzelheiten der gewählten Verbindung, Legende und Latenzausgleich.
/// </summary>
public sealed class RoutingViewModel : ObservableObject
{
    private static readonly double[] ColumnX = [24.0, 244.0, 504.0, 504.0, 764.0, 984.0];
    private const double TopMargin = 40.0;
    private const double RowSpacing = 60.0;

    private readonly MainViewModel _main;
    private readonly ILocalizationService _localizationService;
    private RoutingConnectionViewModel? _selectedConnection;
    private RoutingNodeViewModel? _selectedNode;
    private string _latencyText = string.Empty;
    private bool _isLatencyCompensating;
    private string _hintText = string.Empty;
    private readonly Dictionary<string, (double X, double Y)> _arrangedPositions = [];
    private readonly double[] _columnX = [.. ColumnX];
    private double _viewportWidth = 1_200.0;
    private double _viewportHeight = 600.0;

    /// <summary>Erzeugt die Ansicht.</summary>
    public RoutingViewModel(MainViewModel main, ILocalizationService localizationService)
    {
        _main = main;
        _localizationService = localizationService;
        DeleteSelectedCommand = new RelayCommand(DeleteSelected, () => _selectedConnection is not null);
        ListenCommand = new RelayCommand(Listen, () => _selectedConnection is not null);
        CreateBusCommand = new RelayCommand(CreateBus);
        AddSendCommand = new RelayCommand(AddSend);
        ArrangeCommand = new RelayCommand(Arrange);
        _localizationService.CultureChanged += (_, _) => Refresh();
    }

    /// <summary>Knoten.</summary>
    public ObservableCollection<RoutingNodeViewModel> Nodes { get; } = [];

    /// <summary>Verbindungen.</summary>
    public ObservableCollection<RoutingConnectionViewModel> Connections { get; } = [];

    /// <summary>Gewählte Verbindung.</summary>
    public RoutingConnectionViewModel? SelectedConnection
    {
        get => _selectedConnection;
        set
        {
            RoutingConnectionViewModel? previous = _selectedConnection;
            if (SetProperty(ref _selectedConnection, value))
            {
                previous?.IsSelected = false;
                value?.IsSelected = true;
                if (value is not null)
                {
                    SelectedNode = null;
                }

                DeleteSelectedCommand.NotifyCanExecuteChanged();
                ListenCommand.NotifyCanExecuteChanged();
                RaiseDetailsChanged();
            }
        }
    }

    /// <summary>Gewählter Knoten.</summary>
    public RoutingNodeViewModel? SelectedNode
    {
        get => _selectedNode;
        set
        {
            RoutingNodeViewModel? previous = _selectedNode;
            if (SetProperty(ref _selectedNode, value))
            {
                previous?.IsSelected = false;
                value?.IsSelected = true;
                if (value is not null)
                {
                    SelectedConnection = null;
                }

                RaiseDetailsChanged();
            }
        }
    }

    /// <summary>True mit gewählter Verbindung (Einzelheiten rechts).</summary>
    public bool HasSelectedConnection => _selectedConnection is not null;

    /// <summary>Überschrift der gewählten Verbindung („Sidechain: Drums → Bass“).</summary>
    public string SelectionTitle => _selectedConnection is null
        ? _selectedNode?.Title ?? _localizationService["Routing_NothingSelected"]
        : _localizationService["Routing_Kind" + _selectedConnection.Kind] + ": " + _selectedConnection.Source.Title + " → " + _selectedConnection.Destination.Title;

    /// <summary>Quelle der Verbindung im Detail („nur Kick (Pre-Fader)“).</summary>
    public string SelectionSourceText
    {
        get
        {
            if (_selectedConnection is null)
            {
                return _selectedNode?.Subtitle ?? string.Empty;
            }

            return _selectedConnection.Kind switch
            {
                RoutingConnectionKind.Sidechain when _selectedConnection.Compressor is EffectDefinition compressor =>
                    _localizationService["Sidechain_Filter" + compressor.SidechainFilter] + " (" + _localizationService[compressor.IsSidechainPreFader ? "Sidechain_PreFader" : "Sidechain_PostFader"] + ")",
                RoutingConnectionKind.Voice => _localizationService[_selectedConnection.Voice?.IsPreFader == true ? "Sidechain_PreFader" : "Sidechain_PostFader"],
                RoutingConnectionKind.Send => _selectedConnection.Label + " · " + _localizationService["Sidechain_PostFader"],
                RoutingConnectionKind.Input when _selectedConnection.Destination.Key == "output:cue" => _localizationService["Cue_ModeOwn"] + " · " + _selectedConnection.Label,
                RoutingConnectionKind.Input => _localizationService[_selectedConnection.Source.AudioInputChannel >= 0 ? "Routing_InputAudio" : "Routing_InputMidi"],
                _ => _localizationService["Routing_MainOutput"],
            };
        }
    }

    /// <summary>Ziel der Verbindung im Detail („Kompressor“).</summary>
    public string SelectionTargetText => _selectedConnection is null
        ? string.Empty
        : _selectedConnection.Kind == RoutingConnectionKind.Sidechain
            ? EffectCatalog.Find(CompressorEffect.Kind)?.Name.ForCulture(_localizationService.CurrentCulture) ?? string.Empty
            : _selectedConnection.Destination.Title;

    /// <summary>Erklärung der Verbindung (was sie bewirkt).</summary>
    public string SelectionExplanation => _selectedConnection is null
        ? _localizationService["Routing_SelectHint"]
        : string.Format(_localizationService.CurrentCulture, _localizationService["Routing_Explain" + _selectedConnection.Kind], _selectedConnection.Source.Title, _selectedConnection.Destination.Title);

    /// <summary>Latenzausgleich als Text.</summary>
    public string LatencyText
    {
        get => _latencyText;
        private set => SetProperty(ref _latencyText, value);
    }

    /// <summary>True, wenn ausgeglichen wird (grüne Anzeige).</summary>
    public bool IsLatencyCompensating
    {
        get => _isLatencyCompensating;
        private set => SetProperty(ref _isLatencyCompensating, value);
    }

    /// <summary>Kurzer Hinweis nach einer Aktion (z. B. „Diese Verbindung ist nicht möglich“).</summary>
    public string HintText
    {
        get => _hintText;
        private set => SetProperty(ref _hintText, value);
    }

    /// <summary>Fußzeile („16 Knoten · 20 Verbindungen“).</summary>
    public string CountText => string.Format(_localizationService.CurrentCulture, _localizationService["Routing_Count"], Nodes.Count, Connections.Count);

    /// <summary>Spaltenüberschriften (x-Position, Titel) über der Zeichenfläche.</summary>
    public IReadOnlyList<(double X, string Title)> ColumnTitles =>
    [
        (_columnX[(int)RoutingNodeKind.Input], _localizationService["Routing_ColumnInputs"]),
        (_columnX[(int)RoutingNodeKind.Track], _localizationService["Routing_ColumnTracks"]),
        (_columnX[(int)RoutingNodeKind.GroupBus], _localizationService["Routing_ColumnBuses"]),
        (_columnX[(int)RoutingNodeKind.Master], _localizationService["Master_Label"]),
        (_columnX[(int)RoutingNodeKind.Output], _localizationService["Routing_ColumnOutputs"]),
    ];

    /// <summary>Breite der Zeichenfläche.</summary>
    public double CanvasWidth => Nodes.Count == 0 ? 1_200.0 : Nodes.Max(node => node.X) + RoutingNodeViewModel.NodeWidth + 40.0;

    /// <summary>Höhe der Zeichenfläche.</summary>
    public double CanvasHeight => Nodes.Count == 0 ? 600.0 : Nodes.Max(node => node.Y) + RoutingNodeViewModel.NodeHeight + 40.0;

    /// <summary>Löscht die gewählte Verbindung (Entf).</summary>
    public IRelayCommand DeleteSelectedCommand { get; }

    /// <summary>Hört die Wirkung an (Solo des Ziels bzw. der Quelle).</summary>
    public IRelayCommand ListenCommand { get; }

    /// <summary>Legt einen Gruppenbus an (gewählte Spur läuft hinein).</summary>
    public IRelayCommand CreateBusCommand { get; }

    /// <summary>Legt einen Effekt-Bus mit Send an.</summary>
    public IRelayCommand AddSendCommand { get; }

    /// <summary>„Anordnen“: verteilt alle Knoten bestmöglich auf die sichtbare Fläche (auch beim Öffnen der Ansicht).</summary>
    public IRelayCommand ArrangeCommand { get; }

    /// <summary>Sichtbare Breite der Zeichenfläche (von der Ansicht gesetzt).</summary>
    public double ViewportWidth
    {
        get => _viewportWidth;
        set => _viewportWidth = value > 1.0 ? value : _viewportWidth;
    }

    /// <summary>Sichtbare Höhe der Zeichenfläche (von der Ansicht gesetzt).</summary>
    public double ViewportHeight
    {
        get => _viewportHeight;
        set => _viewportHeight = value > 1.0 ? value : _viewportHeight;
    }

    /// <summary>
    /// Ordnet alle Knoten neu an: Spalten von links (Eingänge) nach rechts (Ausgänge) gleichmäßig über die Breite,
    /// in jeder Spalte senkrecht verteilt und mittig. Spuren stehen nach ihrem Ziel-Bus sortiert (weniger Kreuzungen);
    /// passt eine Spalte nicht in die Höhe, wird sie auf mehrere Unterspalten verteilt. Von Hand verschobene Lagen
    /// werden dabei verworfen.
    /// </summary>
    public void Arrange()
    {
        const double SideMargin = 24.0;
        const double BottomMargin = 28.0;
        const double MinimumGap = 36.0;
        const double MaximumGap = 240.0;
        double minimumSpacing = RoutingNodeViewModel.NodeHeight + 14.0;
        double maximumSpacing = RoutingNodeViewModel.NodeHeight + 44.0;

        if (_main.Project.RoutingLayout.Count > 0)
        {
            _main.Project.RoutingLayout.Clear();
            _main.MarkProjectChanged();
        }

        List<List<RoutingNodeViewModel>> columns = [.. Enumerable.Range(0, 5).Select(_ => new List<RoutingNodeViewModel>())];
        foreach (RoutingNodeViewModel node in Nodes)
        {
            columns[ColumnIndexOf(node.Kind)].Add(node);
        }

        // Reihenfolge: Busse wie gehabt; Spuren nach Ziel-Bus; Eingänge nach ihrer ersten Ziel-Spur.
        List<RoutingNodeViewModel> busOrder = columns[2];
        int OrderOfTarget(RoutingNodeViewModel source, List<RoutingNodeViewModel> targets)
        {
            int best = int.MaxValue;
            foreach (RoutingConnectionViewModel connection in Connections.Where(connection => ReferenceEquals(connection.Source, source)))
            {
                int index = targets.IndexOf(connection.Destination);
                if (index >= 0 && index < best)
                {
                    best = index;
                }
            }

            return best;
        }

        List<RoutingNodeViewModel> originalTracks = [.. columns[1]];
        columns[1] = [.. columns[1].OrderBy(node => OrderOfTarget(node, busOrder) == int.MaxValue ? -1 : OrderOfTarget(node, busOrder)).ThenBy(originalTracks.IndexOf)];
        List<RoutingNodeViewModel> trackOrder = columns[1];
        List<RoutingNodeViewModel> originalInputs = [.. columns[0]];
        columns[0] = [.. columns[0].OrderBy(node => OrderOfTarget(node, trackOrder)).ThenBy(originalInputs.IndexOf)];

        List<List<RoutingNodeViewModel>> usedColumns = [.. columns.Where(column => column.Count > 0)];
        double availableHeight = Math.Max(RoutingNodeViewModel.NodeHeight, _viewportHeight - TopMargin - BottomMargin);
        int rowsThatFit = Math.Max(1, (int)Math.Floor((availableHeight - RoutingNodeViewModel.NodeHeight) / minimumSpacing) + 1);
        int[] subColumns = [.. usedColumns.Select(column => (int)Math.Ceiling(column.Count / (double)rowsThatFit))];
        int totalSubColumns = Math.Max(1, subColumns.Sum());
        double availableWidth = Math.Max(0.0, _viewportWidth - (2.0 * SideMargin));
        double gap = totalSubColumns > 1
            ? Math.Clamp((availableWidth - (totalSubColumns * RoutingNodeViewModel.NodeWidth)) / (totalSubColumns - 1), MinimumGap, MaximumGap)
            : 0.0;
        double usedWidth = (totalSubColumns * RoutingNodeViewModel.NodeWidth) + ((totalSubColumns - 1) * gap);
        double x = SideMargin + Math.Max(0.0, (availableWidth - usedWidth) / 2.0);

        _arrangedPositions.Clear();
        for (int columnIndex = 0; columnIndex < usedColumns.Count; columnIndex++)
        {
            List<RoutingNodeViewModel> column = usedColumns[columnIndex];
            int rowsPerSubColumn = (int)Math.Ceiling(column.Count / (double)subColumns[columnIndex]);
            foreach (RoutingNodeKind kind in column.Select(node => node.Kind).Distinct())
            {
                _columnX[(int)kind] = x;
            }

            for (int subColumn = 0; subColumn < subColumns[columnIndex]; subColumn++)
            {
                List<RoutingNodeViewModel> part = [.. column.Skip(subColumn * rowsPerSubColumn).Take(rowsPerSubColumn)];
                double spacing = part.Count > 1
                    ? Math.Clamp((availableHeight - RoutingNodeViewModel.NodeHeight) / (part.Count - 1), minimumSpacing, maximumSpacing)
                    : 0.0;
                double partHeight = RoutingNodeViewModel.NodeHeight + ((part.Count - 1) * spacing);
                double top = TopMargin + Math.Max(0.0, (availableHeight - partHeight) / 2.0);
                for (int row = 0; row < part.Count; row++)
                {
                    RoutingNodeViewModel node = part[row];
                    node.X = Math.Round(x);
                    node.Y = Math.Round(top + (row * spacing));
                    _arrangedPositions[node.Key] = (node.X, node.Y);
                }

                x += RoutingNodeViewModel.NodeWidth + gap;
            }
        }

        HintText = string.Empty;
        OnPropertyChanged(nameof(ColumnTitles));
        OnPropertyChanged(nameof(CanvasWidth));
        OnPropertyChanged(nameof(CanvasHeight));
    }

    private static int ColumnIndexOf(RoutingNodeKind kind) => kind switch
    {
        RoutingNodeKind.Input => 0,
        RoutingNodeKind.Track => 1,
        RoutingNodeKind.GroupBus or RoutingNodeKind.ReturnBus => 2,
        RoutingNodeKind.Master => 3,
        _ => 4,
    };

    /// <summary>Baut Knoten und Verbindungen aus dem Projekt neu auf.</summary>
    public void Refresh()
    {
        string? selectedNodeKey = _selectedNode?.Key;
        (string, string, RoutingConnectionKind)? selectedConnectionKey = _selectedConnection is null ? null : (_selectedConnection.Source.Key, _selectedConnection.Destination.Key, _selectedConnection.Kind);
        _selectedNode = null;
        _selectedConnection = null;
        Nodes.Clear();
        Connections.Clear();
        ProjectDocument project = _main.Project;
        CultureInfo culture = _localizationService.CurrentCulture;
        int[] rowByColumn = new int[6];
        bool hasUnplacedNode = false;

        RoutingNodeViewModel AddNode(RoutingNodeViewModel node)
        {
            int column = (int)node.Kind;
            int row = node.Kind == RoutingNodeKind.ReturnBus ? rowByColumn[(int)RoutingNodeKind.GroupBus]++ : rowByColumn[column]++;
            RoutingNodePosition? stored = project.RoutingLayout.FirstOrDefault(position => position.NodeKey == node.Key);
            bool isArranged = _arrangedPositions.TryGetValue(node.Key, out (double X, double Y) arranged);
            node.X = stored?.X ?? (isArranged ? arranged.X : _columnX[column]);
            node.Y = stored?.Y ?? (isArranged ? arranged.Y : TopMargin + (row * RowSpacing));
            hasUnplacedNode |= stored is null && !isArranged;
            Nodes.Add(node);
            return node;
        }

        List<RoutingNodeViewModel> inputs = [.. _main.MidiDeviceNames.Select(deviceName => AddNode(new RoutingNodeViewModel(RoutingKeys.Input(deviceName), RoutingNodeKind.Input, deviceName, "Brush.Text.Secondary")
        {
            DeviceName = deviceName,
            Subtitle = _localizationService["Routing_InputMidi"],
        }))];
        IReadOnlyList<string> audioChannelNames = _main.AudioInputChannelNames;
        List<RoutingNodeViewModel> audioInputs = [.. audioChannelNames.Select((channelName, channel) => AddNode(new RoutingNodeViewModel(RoutingKeys.Input("audio:" + channel.ToString(CultureInfo.InvariantCulture)), RoutingNodeKind.Input, channelName, "Brush.Text.Secondary")
        {
            AudioInputChannel = channel,
            Subtitle = _localizationService["Routing_InputAudio"],
        }))];

        Dictionary<TrackViewModel, RoutingNodeViewModel> trackNodes = [];
        foreach (TrackViewModel track in _main.Tracks)
        {
            trackNodes[track] = AddNode(new RoutingNodeViewModel(track.ChannelKey, RoutingNodeKind.Track, track.Name, track.ColorResourceKey)
            {
                Track = track,
                Subtitle = track.InstrumentName,
            });
        }

        Dictionary<Guid, RoutingNodeViewModel> busNodes = [];
        foreach (GroupBusChannelViewModel bus in _main.GroupBuses)
        {
            busNodes[bus.Runtime.Definition.Identifier] = AddNode(new RoutingNodeViewModel(bus.ChannelKey, RoutingNodeKind.GroupBus, bus.Name, bus.ColorResourceKey)
            {
                GroupBus = bus.Runtime.Definition,
                Subtitle = bus.EffectsSummary.Length > 0 ? bus.EffectsSummary : _localizationService["Automation_KindGroupBus"],
            });
        }

        List<RoutingNodeViewModel> returnNodes = [];
        foreach (ReturnBusChannelViewModel returnBus in _main.ReturnBuses)
        {
            returnNodes.Add(AddNode(new RoutingNodeViewModel(returnBus.ChannelKey, RoutingNodeKind.ReturnBus, returnBus.Name, "Brush.Text.Secondary")
            {
                ReturnBusIndex = returnBus.BusIndex,
                Subtitle = returnBus.EffectsSummary,
            }));
        }

        RoutingNodeViewModel masterNode = AddNode(new RoutingNodeViewModel(RoutingKeys.Master, RoutingNodeKind.Master, _localizationService["Master_Label"], "Brush.Accent"));
        RoutingNodeViewModel outputNode = AddNode(new RoutingNodeViewModel("output:main", RoutingNodeKind.Output, _localizationService["Routing_OutputMain"], "Brush.Text.Secondary")
        {
            Subtitle = _main.OutputDeviceDescription,
        });

        // Eingänge → aufnahmebereite Spuren (ohne Aufnahmebereitschaft die gewählte Spur).
        List<TrackViewModel> armedTracks = [.. _main.Tracks.Where(track => track.IsRecordArmed && track.IsInstrumentTrack)];
        if (armedTracks.Count == 0 && _main.RecordTargetTrack is { IsInstrumentTrack: true } recordTarget)
        {
            armedTracks.Add(recordTarget);
        }

        // Audio-Eingänge → Audiospuren (fest zugeordnet, Stereo: vom ersten Kanal des Paars).
        foreach (TrackViewModel track in _main.Tracks.Where(track => track.IsAudioTrack))
        {
            int channel = track.Runtime.Definition.AudioInputChannel;
            if (channel >= 0 && channel < audioInputs.Count && trackNodes.TryGetValue(track, out RoutingNodeViewModel? audioTrackNode))
            {
                string label = track.Runtime.Definition.IsAudioInputStereo ? _localizationService["Routing_InputStereo"] : string.Empty;
                Connections.Add(new RoutingConnectionViewModel(RoutingConnectionKind.Input, audioInputs[channel], audioTrackNode, label));
            }
        }

        foreach (RoutingNodeViewModel input in inputs)
        {
            foreach (TrackViewModel track in armedTracks.Where(track => track.AcceptsMidiDevice(input.DeviceName)))
            {
                if (trackNodes.TryGetValue(track, out RoutingNodeViewModel? trackNode))
                {
                    Connections.Add(new RoutingConnectionViewModel(RoutingConnectionKind.Input, input, trackNode, string.Empty));
                }
            }
        }

        foreach ((TrackViewModel track, RoutingNodeViewModel trackNode) in trackNodes)
        {
            Guid outputBus = track.Runtime.Definition.OutputBusIdentifier;
            RoutingNodeViewModel destination = busNodes.GetValueOrDefault(outputBus) ?? masterNode;
            Connections.Add(new RoutingConnectionViewModel(RoutingConnectionKind.Main, trackNode, destination, string.Empty));
            foreach (SendViewModel send in track.Sends.Where(send => send.Level > 0.001 && send.BusIndex < returnNodes.Count))
            {
                Connections.Add(new RoutingConnectionViewModel(RoutingConnectionKind.Send, trackNode, returnNodes[send.BusIndex], send.LevelText) { SendIndex = send.BusIndex });
            }
        }

        foreach (GroupBusChannelViewModel bus in _main.GroupBuses)
        {
            RoutingNodeViewModel source = busNodes[bus.Runtime.Definition.Identifier];
            RoutingNodeViewModel destination = bus.Runtime.OutputTarget is GroupBusRuntime target ? busNodes[target.Definition.Identifier] : masterNode;
            Connections.Add(new RoutingConnectionViewModel(RoutingConnectionKind.Main, source, destination, string.Empty));
        }

        foreach (RoutingNodeViewModel returnNode in returnNodes)
        {
            Connections.Add(new RoutingConnectionViewModel(RoutingConnectionKind.Main, returnNode, masterNode, string.Empty));
        }

        Connections.Add(new RoutingConnectionViewModel(RoutingConnectionKind.Main, masterNode, outputNode, string.Empty));

        // Kopfhörer-Mix: Kopie des Masters oder eigene Mischung (Anteil je Spur vor dem Fader).
        if (_main.IsCueMixEnabled && _main.IsCueOutputAvailable)
        {
            ProjectDocument cueProject = _main.Project;
            RoutingNodeViewModel cueNode = AddNode(new RoutingNodeViewModel("output:cue", RoutingNodeKind.Output, string.Format(_localizationService.CurrentCulture, _localizationService["Cue_RoutingNode"], cueProject.CueMix.FirstOutputChannel + 1, cueProject.CueMix.FirstOutputChannel + 2), "Brush.Text.Secondary")
            {
                Subtitle = _localizationService[cueProject.CueMix.FollowsMaster ? "Cue_ModeMaster" : "Cue_ModeOwn"],
            });
            if (cueProject.CueMix.FollowsMaster)
            {
                Connections.Add(new RoutingConnectionViewModel(RoutingConnectionKind.Main, masterNode, cueNode, string.Empty));
            }
            else
            {
                foreach ((TrackViewModel track, RoutingNodeViewModel trackNode) in trackNodes.Where(entry => entry.Key.CueLevel > 0))
                {
                    Connections.Add(new RoutingConnectionViewModel(RoutingConnectionKind.Input, trackNode, cueNode, track.CueLevelText));
                }
            }
        }

        // Sidechains: Quelle → Kanal mit dem Kompressor.
        string compressorName = EffectCatalog.Find(CompressorEffect.Kind)?.Name.ForCulture(culture) ?? "Compressor";
        foreach (RoutingNodeViewModel node in Nodes.ToList())
        {
            foreach (EffectDefinition effect in EffectsOf(node).Where(effect => effect.Kind == CompressorEffect.Kind && effect.SidechainSourceIdentifier != Guid.Empty))
            {
                if (trackNodes.Values.FirstOrDefault(trackNode => trackNode.Track!.Runtime.Definition.Identifier == effect.SidechainSourceIdentifier) is RoutingNodeViewModel sourceNode)
                {
                    Connections.Add(new RoutingConnectionViewModel(RoutingConnectionKind.Sidechain, sourceNode, node, compressorName) { Compressor = effect });
                }
            }
        }

        // Stimmen: Spur → Vocoder (im Instrument oder als Effekt).
        foreach (RoutingNodeViewModel node in Nodes.ToList())
        {
            foreach (VoiceSourceDefinition voice in EffectsOf(node).Select(effect => effect.VoiceSource).Append(node.Track?.Runtime.Definition.VoiceSource).OfType<VoiceSourceDefinition>()
                .Where(voice => voice.Kind == VoiceSourceKind.Track))
            {
                if (trackNodes.Values.FirstOrDefault(trackNode => trackNode.Track!.Runtime.Definition.Identifier == voice.TrackIdentifier) is RoutingNodeViewModel sourceNode && sourceNode != node)
                {
                    Connections.Add(new RoutingConnectionViewModel(RoutingConnectionKind.Voice, sourceNode, node, _localizationService["Voice_Title"]) { Voice = voice });
                }
            }
        }

        if (selectedNodeKey is not null)
        {
            SelectedNode = Nodes.FirstOrDefault(node => node.Key == selectedNodeKey);
        }

        if (selectedConnectionKey is (string sourceKey, string destinationKey, RoutingConnectionKind kind))
        {
            SelectedConnection = Connections.FirstOrDefault(connection => connection.Source.Key == sourceKey && connection.Destination.Key == destinationKey && connection.Kind == kind);
        }

        // Neue Knoten (z. B. neue Spur) nach einem Anordnen: wieder alles verteilen, solange nichts von Hand liegt.
        if (hasUnplacedNode && _arrangedPositions.Count > 0 && project.RoutingLayout.Count == 0)
        {
            Arrange();
        }

        RefreshLive();
        RaiseDetailsChanged();
        OnPropertyChanged(nameof(CountText));
        OnPropertyChanged(nameof(ColumnTitles));
        OnPropertyChanged(nameof(CanvasWidth));
        OnPropertyChanged(nameof(CanvasHeight));
    }

    /// <summary>Lautheit am Master und Latenzausgleich (einmal pro Bild, wenn sichtbar).</summary>
    public void RefreshLive()
    {
        if (_main.EngineReport is LatencyCompensationReport report)
        {
            IsLatencyCompensating = report.IsCompensating;
            LatencyText = report.IsCompensating
                ? string.Format(_localizationService.CurrentCulture, _localizationService["Routing_LatencyActive"], report.LongestPathName, report.CompensatedMilliseconds.ToString("0.0", _localizationService.CurrentCulture))
                : _localizationService["Routing_LatencyNone"];
        }

        if (Nodes.FirstOrDefault(node => node.Kind == RoutingNodeKind.Master) is RoutingNodeViewModel masterNode && _main.MasterChannel is MasterChannelViewModel master)
        {
            string effects = string.Join(" · ", _main.Project.MasterEffects.Select(effect => EffectCatalog.Find(effect.Kind)?.Name.ForCulture(_localizationService.CurrentCulture)).Where(name => name is not null));
            masterNode.Subtitle = (effects.Length > 0 ? effects + " · " : string.Empty) + master.ShortTermLufsText;
        }
    }

    /// <summary>Verbindet zwei Knoten (Ziehen vom rechten Rand). Spur auf Spur = Sidechain.</summary>
    public void Connect(RoutingNodeViewModel source, RoutingNodeViewModel destination)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(destination);
        HintText = string.Empty;
        if (ReferenceEquals(source, destination))
        {
            return;
        }

        switch (source.Kind, destination.Kind)
        {
            case (RoutingNodeKind.Input, RoutingNodeKind.Track) when source.AudioInputChannel >= 0:
                if (destination.Track!.IsAudioTrack)
                {
                    _main.SetTrackAudioInput(destination.Track, source.AudioInputChannel, isStereo: false);
                    Refresh();
                }
                else
                {
                    HintText = _localizationService["Routing_HintAudioToInstrument"];
                }

                return;

            case (RoutingNodeKind.Input, RoutingNodeKind.Track) when destination.Track!.IsAudioTrack:
                HintText = _localizationService["Routing_HintMidiToAudio"];
                return;

            case (RoutingNodeKind.Input, RoutingNodeKind.Track):
                destination.Track!.MidiInputDevice = source.DeviceName;
                destination.Track.IsRecordArmed = true;
                Refresh();
                return;

            case (RoutingNodeKind.Track, RoutingNodeKind.GroupBus):
                _main.SetTrackOutput(source.Track!, destination.GroupBus!.Identifier);
                return;

            case (RoutingNodeKind.Track, RoutingNodeKind.Master):
                _main.SetTrackOutput(source.Track!, Guid.Empty);
                return;

            case (RoutingNodeKind.Track, RoutingNodeKind.ReturnBus):
                SendViewModel? send = source.Track!.Sends.FirstOrDefault(candidate => candidate.BusIndex == destination.ReturnBusIndex);
                if (send is not null && send.Level < 0.001)
                {
                    send.Level = 0.35;
                }

                Refresh();
                return;

            case (RoutingNodeKind.Track, RoutingNodeKind.Track):
                _main.SetSidechain(source.Track!.Runtime.Definition.Identifier, destination.Track!.Runtime.Definition.Effects);
                return;

            case (RoutingNodeKind.GroupBus, RoutingNodeKind.GroupBus):
                _main.SetGroupBusOutput(source.GroupBus!, destination.GroupBus!.Identifier);
                return;

            case (RoutingNodeKind.GroupBus, RoutingNodeKind.Master):
                _main.SetGroupBusOutput(source.GroupBus!, Guid.Empty);
                return;

            default:
                HintText = _localizationService["Routing_NotPossible"];
                return;
        }
    }

    /// <summary>Verschiebt einen Knoten (während des Ziehens).</summary>
    public void MoveNode(RoutingNodeViewModel node, double x, double y)
    {
        ArgumentNullException.ThrowIfNull(node);
        node.X = Math.Max(0.0, x);
        node.Y = Math.Max(0.0, y);
        HintText = string.Empty;
    }

    /// <summary>Speichert die Lage eines Knotens im Projekt (nach dem Ziehen).</summary>
    public void CommitNodePosition(RoutingNodeViewModel node)
    {
        ArgumentNullException.ThrowIfNull(node);
        List<RoutingNodePosition> layout = _main.Project.RoutingLayout;
        RoutingNodePosition? stored = layout.FirstOrDefault(position => position.NodeKey == node.Key);
        if (stored is null)
        {
            stored = new RoutingNodePosition { NodeKey = node.Key };
            layout.Add(stored);
        }

        stored.X = node.X;
        stored.Y = node.Y;
        _main.MarkProjectChanged();
        OnPropertyChanged(nameof(CanvasWidth));
        OnPropertyChanged(nameof(CanvasHeight));
    }

    /// <summary>Öffnet den Kanal eines Knotens im Mixer (Doppelklick).</summary>
    public void OpenInMixer(RoutingNodeViewModel node)
    {
        ArgumentNullException.ThrowIfNull(node);
        if (node.Track is TrackViewModel track)
        {
            _main.SelectTrack(track);
        }

        _main.ActiveView = WorkspaceView.Mixer;
    }

    private List<EffectDefinition> EffectsOf(RoutingNodeViewModel node) => node.Kind switch
    {
        RoutingNodeKind.Track => node.Track!.Runtime.Definition.Effects,
        RoutingNodeKind.GroupBus => node.GroupBus!.Effects,
        RoutingNodeKind.ReturnBus when node.ReturnBusIndex >= 0 && node.ReturnBusIndex < _main.Project.ReturnBuses.Count => _main.Project.ReturnBuses[node.ReturnBusIndex].Effects,
        _ => [],
    };

    private void DeleteSelected()
    {
        if (_selectedConnection is not RoutingConnectionViewModel connection)
        {
            return;
        }

        HintText = string.Empty;
        switch (connection.Kind)
        {
            case RoutingConnectionKind.Input when connection.Destination.Key == "output:cue":
                connection.Source.Track!.CueLevel = 0;
                Refresh();
                break;

            case RoutingConnectionKind.Input when connection.Source.AudioInputChannel >= 0:
                _main.SetTrackAudioInput(connection.Destination.Track!, -1, isStereo: false);
                Refresh();
                break;

            case RoutingConnectionKind.Input:
                connection.Destination.Track!.IsRecordArmed = false;
                Refresh();
                break;

            case RoutingConnectionKind.Send:
                if (connection.Source.Track?.Sends.FirstOrDefault(send => send.BusIndex == connection.SendIndex) is SendViewModel send)
                {
                    send.Level = 0.0;
                }

                Refresh();
                break;

            case RoutingConnectionKind.Sidechain when connection.Compressor is EffectDefinition compressor:
                _main.ClearSidechain(compressor);
                break;

            case RoutingConnectionKind.Voice when connection.Voice is VoiceSourceDefinition voice:
                _main.ClearVoiceTrack(voice);
                break;

            case RoutingConnectionKind.Main when connection.Source.Kind == RoutingNodeKind.Track && connection.Destination.Kind == RoutingNodeKind.GroupBus:
                _main.SetTrackOutput(connection.Source.Track!, Guid.Empty);
                break;

            case RoutingConnectionKind.Main when connection.Source.Kind == RoutingNodeKind.GroupBus && connection.Destination.Kind == RoutingNodeKind.GroupBus:
                _main.SetGroupBusOutput(connection.Source.GroupBus!, Guid.Empty);
                break;

            default:
                HintText = _localizationService["Routing_CannotRemove"];
                break;
        }
    }

    private void Listen()
    {
        if (_selectedConnection is not RoutingConnectionViewModel connection)
        {
            return;
        }

        TrackViewModel? track = connection.Kind == RoutingConnectionKind.Sidechain ? connection.Destination.Track ?? connection.Source.Track : connection.Source.Track;
        if (track is not null)
        {
            track.IsSoloed = !track.IsSoloed;
        }
    }

    private void CreateBus()
    {
        TrackViewModel? track = _selectedNode?.Track ?? (_selectedNode is null ? _main.SelectedTrack : null);
        _main.CreateGroupBus(track is null ? [] : [track]);
    }

    private void AddSend() => _main.AddReturnBus(_selectedNode?.Track ?? _main.SelectedTrack);

    private void RaiseDetailsChanged()
    {
        OnPropertyChanged(nameof(HasSelectedConnection));
        OnPropertyChanged(nameof(SelectionTitle));
        OnPropertyChanged(nameof(SelectionSourceText));
        OnPropertyChanged(nameof(SelectionTargetText));
        OnPropertyChanged(nameof(SelectionExplanation));
    }
}

using AF.Mixer.Model;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AF.Mixer.ViewModels;

/// <summary>
/// Zeile eines Gruppenbusses im Arrangement: wie ein Ordner mit den Spuren (und Bussen), die in ihn laufen, eingerückt
/// darunter; auf- und zuklappbar. Die Lane zeigt die Clips aller enthaltenen Spuren als Übersicht.
/// </summary>
public sealed class ArrangementBusRowViewModel : ObservableObject
{
    private readonly ArrangementViewModel _arrangement;
    private GroupBusChannelViewModel? _channel;

    internal ArrangementBusRowViewModel(ArrangementViewModel arrangement, GroupBusDefinition definition, int indentLevel, IReadOnlyList<TrackViewModel> memberTracks)
    {
        _arrangement = arrangement;
        Definition = definition;
        IndentLevel = indentLevel;
        MemberTracks = memberTracks;
        ToggleExpandedCommand = new RelayCommand(() => IsExpanded = !IsExpanded);
    }

    /// <summary>Der Bus im Projekt.</summary>
    public GroupBusDefinition Definition { get; }

    /// <summary>Kanal im Mixer (Stumm, Lautstärke, Kontextmenü); kommt nach dem Aufbau der Mixer-Kanäle dazu.</summary>
    public GroupBusChannelViewModel? Channel
    {
        get => _channel;
        internal set
        {
            if (SetProperty(ref _channel, value))
            {
                OnPropertyChanged(nameof(HasChannel));
                OnPropertyChanged(nameof(ContextMenu));
            }
        }
    }

    /// <summary>True, sobald der Mixer-Kanal bekannt ist.</summary>
    public bool HasChannel => _channel is not null;

    /// <summary>Name des Busses.</summary>
    public string Name => Definition.Name;

    /// <summary>Farbe.</summary>
    public string ColorResourceKey => DesignTokenKeys.BrushKeyForToken(Definition.ColorToken);

    /// <summary>Einrückung (0 = Bus läuft in den Master).</summary>
    public int IndentLevel { get; }

    /// <summary>Einrückung in Pixeln.</summary>
    public double IndentPixels => IndentLevel * ArrangementViewModel.IndentStepPixels;

    /// <summary>Alle Spuren, die (auch über weitere Busse) in diesen Bus laufen.</summary>
    public IReadOnlyList<TrackViewModel> MemberTracks { get; }

    /// <summary>Marke beim Ziehen einer Spur: sie fiele vor den Bus, hinter ihn oder in ihn hinein.</summary>
    public TrackDropPlacement MoveDrop
    {
        get => _moveDrop;
        internal set => SetProperty(ref _moveDrop, value);
    }

    private TrackDropPlacement _moveDrop;

    /// <summary>„3 Spuren“.</summary>
    public string MemberText => _arrangement.MemberText(MemberTracks.Count);

    /// <summary>Aufgeklappt (Spuren darunter sichtbar); wird im Projekt gespeichert.</summary>
    public bool IsExpanded
    {
        get => !Definition.IsCollapsedInArrangement;
        set
        {
            if (Definition.IsCollapsedInArrangement == !value)
            {
                return;
            }

            Definition.IsCollapsedInArrangement = !value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(ExpanderGlyph));
            _arrangement.OnBusExpandedChanged();
        }
    }

    /// <summary>▾ bzw. ▸.</summary>
    public string ExpanderGlyph => IsExpanded ? "▾" : "▸";

    /// <summary>Auf- und zuklappen.</summary>
    public IRelayCommand ToggleExpandedCommand { get; }

    /// <summary>Clips aller enthaltenen Spuren (Übersicht in der Lane).</summary>
    public IReadOnlyList<MidiClipDefinition> SummaryClips => [.. MemberTracks.SelectMany(track => track.Runtime.Definition.Clips)];

    /// <summary>Rechtsklick: Bus löschen (aus dem Mixer-Kanal).</summary>
    public IReadOnlyList<Menus.MenuEntryViewModel> ContextMenu => _channel?.ContextMenu ?? [];

    /// <summary>Clips einer enthaltenen Spur haben sich geändert: Übersicht neu zeichnen.</summary>
    internal void RefreshSummary() => OnPropertyChanged(nameof(SummaryClips));
}

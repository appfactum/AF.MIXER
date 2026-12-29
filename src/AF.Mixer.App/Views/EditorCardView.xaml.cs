using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Threading;
using AF.Mixer.App.Services;
using AF.Mixer.ViewModels.Cards;
using AF.Mixer.ViewModels.Menus;

namespace AF.Mixer.App.Views;

/// <summary>
/// Die Bedienkarte: Knöpfe, Schieberegler und Befehle für das, was gerade ausgewählt ist. Sie erscheint an der Maus,
/// bleibt beim Einstellen offen und schließt sich mit Esc oder einem Klick daneben.
/// </summary>
public partial class EditorCardView : UserControl
{
    private const long DismissalMilliseconds = 60;

    private static EditorCardViewModel? s_openCard;
    private static long s_closedTick = long.MinValue / 2;
    private readonly FrameworkElement _owner;

    private EditorCardView(FrameworkElement owner, EditorCardViewModel card)
    {
        _owner = owner;
        DataContext = card;
        InitializeComponent();
    }

    private EditorCardViewModel Card => (EditorCardViewModel)DataContext;

    /// <summary>
    /// True, wenn dieser Klick nur die offene Karte schließt: Er soll daneben nicht zugleich etwas setzen oder verschieben.
    /// </summary>
    public static bool DismissesWithThisClick()
    {
        if (s_openCard is { } openCard)
        {
            openCard.Close();
            return true;
        }

        return Environment.TickCount64 - s_closedTick < DismissalMilliseconds;
    }

    /// <summary>Zeigt eine Karte an der Mausposition.</summary>
    /// <param name="owner">Arbeitsfläche; bekommt nach dem Schließen den Fokus zurück.</param>
    /// <param name="card">Karte oder null (dann geschieht nichts).</param>
    public static void ShowAtMouse(FrameworkElement owner, EditorCardViewModel? card)
    {
        if (card is not null)
        {
            // Erst nach dem Loslassen der Maus öffnen: Vorher gehört die Maus noch der Arbeitsfläche.
            owner.Dispatcher.BeginInvoke(DispatcherPriority.Input, () => open(owner, card, null));
        }
    }

    /// <summary>Zeigt eine Karte an einer Stelle der Arbeitsfläche.</summary>
    /// <param name="owner">Arbeitsfläche.</param>
    /// <param name="card">Karte.</param>
    /// <param name="position">Linke obere Ecke in Koordinaten der Arbeitsfläche.</param>
    public static void ShowAt(FrameworkElement owner, EditorCardViewModel card, Point position) => open(owner, card, position);

    /// <summary>Zeigt ein gewöhnliches Menü an der Mausposition (Rechtsklick auf eine leere Stelle).</summary>
    /// <param name="owner">Arbeitsfläche.</param>
    /// <param name="entries">Einträge.</param>
    public static void ShowMenuAtMouse(FrameworkElement owner, IReadOnlyList<MenuEntryViewModel> entries)
        => owner.Dispatcher.BeginInvoke(DispatcherPriority.Input, () => createMenu(owner, entries, PlacementMode.MousePoint).IsOpen = true);

    /// <summary>Die offene Karte (für den Film).</summary>
    internal static EditorCardView? FilmView { get; private set; }

    private static void open(FrameworkElement owner, EditorCardViewModel card, Point? position)
    {
        EditorCardView view = new(owner, card);
        Popup popup = new()
        {
            Child = view,
            PlacementTarget = owner,
            Placement = position is null ? PlacementMode.MousePoint : PlacementMode.Relative,
            HorizontalOffset = position?.X ?? 4.0,
            VerticalOffset = position?.Y ?? 4.0,
            AllowsTransparency = true,
            StaysOpen = global::AF.Mixer.ViewModels.Film.FilmClock.IsFilming,
        };
        card.CloseRequested += (_, _) => popup.IsOpen = false;
        popup.Closed += (_, _) =>
        {
            card.Close();
            if (ReferenceEquals(s_openCard, card))
            {
                s_openCard = null;
                s_closedTick = Environment.TickCount64;
            }

            // Kein Fokusraub, wenn der Klick daneben etwas anderes getroffen hat.
            if (view.IsKeyboardFocusWithin || Keyboard.FocusedElement is null)
            {
                owner.Focus();
            }
        };
        s_openCard = card;
        FilmView = view;
        popup.IsOpen = true;
        view.Focus();
    }

    private static ContextMenu createMenu(FrameworkElement target, IReadOnlyList<MenuEntryViewModel> entries, PlacementMode placement) => new()
    {
        Style = (Style)target.FindResource("ContextMenu.Bound"),
        ItemsSource = entries,
        PlacementTarget = target,
        Placement = placement,
    };

    private void CardButton_Click(object sender, RoutedEventArgs routedEventArguments)
    {
        // Click kommt vor dem Befehl: Die Karte schließt sich, danach läuft der Befehl.
        if (sender is FrameworkElement { DataContext: CardButtonViewModel { KeepsCardOpen: false } })
        {
            Card.Close();
        }
    }

    private void CardEntry_Click(object sender, RoutedEventArgs routedEventArguments)
    {
        if (sender is not Button { DataContext: MenuEntryViewModel entry } button)
        {
            return;
        }

        if (!entry.HasChildren)
        {
            Card.Close();
            return;
        }

        ContextMenu menu = createMenu(button, entry.Children, PlacementMode.Right);
        menu.Closed += (_, _) => Card.Refresh();
        menu.IsOpen = true;
    }

    private void Card_PreviewKeyDown(object sender, KeyEventArgs keyEventArguments)
    {
        if (keyEventArguments.Key == Key.Escape)
        {
            Card.Close();
            keyEventArguments.Handled = true;
            return;
        }

        // Die Karte ist ein eigenes Fenster: Rückgängig, Kopieren, Entf … gelten trotzdem weiter.
        if (Window.GetWindow(_owner) is { } window && WindowShortcuts.TryExecute(window, keyEventArguments, isSliderFocused: Keyboard.FocusedElement is Slider))
        {
            keyEventArguments.Handled = true;
        }
    }
}

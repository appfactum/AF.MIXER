using System.Windows.Controls;
using System.Windows.Input;

namespace AF.Mixer.App.Views;

/// <summary>Startseite „Was möchtest du machen?“ (Etappe 17).</summary>
public partial class StartPageView : UserControl
{
    /// <summary>Erzeugt die Ansicht.</summary>
    public StartPageView()
    {
        InitializeComponent();
        IsVisibleChanged += (_, eventArguments) =>
        {
            // Sichtbar: Fokus auf die Startseite, damit Tab und Esc dort wirken.
            if (eventArguments.NewValue is true)
            {
                Dispatcher.BeginInvoke(new Action(() => MoveFocus(new TraversalRequest(FocusNavigationDirection.First))), System.Windows.Threading.DispatcherPriority.Input);
            }
        };
    }

    /// <inheritdoc />
    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        if (e.Key == Key.Escape && DataContext is AF.Mixer.ViewModels.Start.StartPageViewModel startPage)
        {
            startPage.Close();
            e.Handled = true;
            return;
        }

        base.OnPreviewKeyDown(e);
    }
}

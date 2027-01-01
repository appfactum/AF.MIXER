using System.Windows.Input;

namespace AF.Mixer.App.Views;

/// <summary>Startseite „Was möchtest du machen?“ (Etappe 17).</summary>
public partial class StartPageView : WpfUserControl
{
    /// <summary>Erzeugt die Ansicht.</summary>
    public StartPageView()
    {
        InitializeComponent();
        this.AddIsVisibleChangedHandler((_, eventArguments) =>
        {
            // Sichtbar: Fokus auf die Startseite, damit Tab und Esc dort wirken.
            if (eventArguments.NewValue is true)
            {
                Dispatcher.BeginInvoke(new Action(() => (Avalonia.Input.FocusManager.FindFirstFocusableElement(this) as Avalonia.Input.InputElement)?.Focus()), DispatcherPriority.Input);
            }
        });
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

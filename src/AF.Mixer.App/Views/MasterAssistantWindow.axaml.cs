using System.ComponentModel;
using AF.Mixer.App.Controls;
using AF.Mixer.ViewModels.Assist;

namespace AF.Mixer.App.Views;

/// <summary>Master-Assistent: Ziel, Charakter, Analyse, Vorschlag mit Vergleich.</summary>
public partial class MasterAssistantWindow : ChromeWindow
{
    private MasterAssistantViewModel? _viewModel;

    /// <summary>Erzeugt das Fenster.</summary>
    public MasterAssistantWindow()
    {
        InitializeComponent();
        this.AddDataContextChangedHandler((_, _) =>
        {
            if (_viewModel is not null)
            {
                _viewModel.CloseRequested -= OnCloseRequested;
            }

            _viewModel = DataContext as MasterAssistantViewModel;
            if (_viewModel is not null)
            {
                _viewModel.CloseRequested += OnCloseRequested;
            }
        });
    }

    /// <inheritdoc />
    protected override void OnClosing(CancelEventArgs e)
    {
        base.OnClosing(e);

        // Schließen über das Kreuz wirkt wie Abbrechen: die Summe bleibt, wie sie war.
        if (!e.Cancel)
        {
            _viewModel?.Close(applied: false);
        }
    }

    private void OnCloseRequested(object? sender, bool applied)
    {
        if (IsLoaded && IsVisibleInTree)
        {
            DialogResult = applied;
        }
    }
}

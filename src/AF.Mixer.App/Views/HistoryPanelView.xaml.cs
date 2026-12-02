using System.Collections.Specialized;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using AF.Mixer.ViewModels.Editing;

namespace AF.Mixer.App.Views;

/// <summary>Panel „Verlauf“: Undo-Zeitleiste und Projekt-Zeitreise.</summary>
public partial class HistoryPanelView : UserControl
{
    private HistoryPanelViewModel? _viewModel;

    /// <summary>Erzeugt das Panel.</summary>
    public HistoryPanelView()
    {
        InitializeComponent();
        DataContextChanged += OnDataContextChanged;
    }

    private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs changeArguments)
    {
        if (_viewModel is not null)
        {
            _viewModel.Steps.CollectionChanged -= OnStepsChanged;
        }

        _viewModel = DataContext as HistoryPanelViewModel;
        if (_viewModel is not null)
        {
            _viewModel.Steps.CollectionChanged += OnStepsChanged;
        }
    }

    // Der neueste Schritt steht unten: nach jeder Änderung dorthin rollen, solange nichts Wiederholbares darunter steht.
    private void OnStepsChanged(object? sender, NotifyCollectionChangedEventArgs changeArguments)
    {
        if (_viewModel is { HasRedoHint: false })
        {
            Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() => StepsScroller.ScrollToEnd()));
        }
    }
}

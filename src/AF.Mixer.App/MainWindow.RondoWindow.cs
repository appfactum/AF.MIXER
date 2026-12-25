using System.Windows;
using AF.Mixer.App.Views;
using AF.Mixer.ViewModels;

namespace AF.Mixer.App;

/// <summary>Fenster von AF Rondo: erscheint, sobald ein Rondo-Clip geöffnet wird, und folgt dem gewählten Clip.</summary>
public partial class MainWindow
{
    private RondoWindow? _rondoWindow;
    private MainViewModel? _rondoWindowSource;

    private void attachRondoWindow(MainViewModel? viewModel)
    {
        if (_rondoWindowSource is not null)
        {
            _rondoWindowSource.RondoWindowActivationRequested -= onRondoWindowActivationRequested;
        }

        closeRondoWindow();
        _rondoWindowSource = viewModel;
        if (viewModel is not null)
        {
            viewModel.RondoWindowActivationRequested += onRondoWindowActivationRequested;
        }
    }

    private void onRondoWindowActivationRequested(object? sender, EventArgs eventArguments)
    {
        if (!IsLoaded || _rondoWindowSource is not MainViewModel viewModel)
        {
            return;
        }

        if (_rondoWindow is not null)
        {
            _rondoWindow.BringToFront();
            return;
        }

        RondoWindow window = new(viewModel) { Owner = this };
        window.Closed += (_, _) =>
        {
            if (ReferenceEquals(_rondoWindow, window))
            {
                _rondoWindow = null;
            }
        };
        _rondoWindow = window;
        window.Show();
    }

    private void closeRondoWindow()
    {
        RondoWindow? window = _rondoWindow;
        _rondoWindow = null;
        window?.CloseSilently();
    }
}

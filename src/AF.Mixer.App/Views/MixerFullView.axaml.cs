using System.ComponentModel;
using System.Windows;
using System.Windows.Input;
using AF.Mixer.ViewModels;

namespace AF.Mixer.App.Views;

/// <summary>Mixer im Vollbild mit Mix-Check; darunter die Geräte-Kette der gewählten Spur.</summary>
public partial class MixerFullView : WpfUserControl
{
    private MainViewModel? _viewModel;

    /// <summary>Erzeugt die Ansicht.</summary>
    public MixerFullView()
    {
        InitializeComponent();
        this.AddDataContextChangedHandler((_, _) => AttachViewModel(DataContext as MainViewModel));
    }

    private void AttachViewModel(MainViewModel? viewModel)
    {
        if (_viewModel is not null)
        {
            _viewModel.PropertyChanged -= OnViewModelPropertyChanged;
        }

        _viewModel = viewModel;
        if (_viewModel is not null)
        {
            _viewModel.PropertyChanged += OnViewModelPropertyChanged;
        }

        ApplyDeviceChainHeight();
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs eventArguments)
    {
        if (eventArguments.PropertyName is nameof(MainViewModel.MixerDeviceChainHeight) or nameof(MainViewModel.IsMixerDeviceChainVisible))
        {
            ApplyDeviceChainHeight();
        }
    }

    // Ohne Geräte-Kette (Einsteiger) bekommt der Mixer die ganze Höhe.
    private void ApplyDeviceChainHeight()
        => this.Named<Avalonia.Controls.RowDefinition>("DeviceChainRow").Height = new GridLength(_viewModel is { IsMixerDeviceChainVisible: true } viewModel ? viewModel.MixerDeviceChainHeight : 0);

    private void DeviceChainSplitter_DragCompleted(object sender, DragCompletedEventArgs dragCompletedEventArguments)
    {
        if (_viewModel is not null)
        {
            _viewModel.MixerDeviceChainHeight = this.Named<Avalonia.Controls.RowDefinition>("DeviceChainRow").ActualHeight;
            ApplyDeviceChainHeight();
        }
    }

    private void Mixer_PreviewMouseDown(object sender, MouseButtonEventArgs mouseButtonEventArguments) => _viewModel?.NotifyEditFocus(EditFocus.Arrangement);

    private void Devices_PreviewMouseDown(object sender, MouseButtonEventArgs mouseButtonEventArguments) => _viewModel?.NotifyEditFocus(EditFocus.DeviceChain);
}

using System.Windows;
using AF.Mixer.App.Controls;
using System.ComponentModel;

namespace AF.Mixer.App.Views;

/// <summary>Mehrfachauswahl mit Kästchen; OK erst, wenn mindestens ein Eintrag gewählt ist.</summary>
public partial class MultiChoiceWindow : ChromeWindow
{
    private readonly List<Choice> _choices;

    /// <summary>Erzeugt den Dialog.</summary>
    public MultiChoiceWindow(string title, string message, IReadOnlyList<string> items, IReadOnlyList<bool> initiallyChecked)
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(initiallyChecked);
        InitializeComponent();
        Title = title;
        MessageText.Text = message;
        _choices = [.. items.Select((text, index) => new Choice(text) { IsChecked = index < initiallyChecked.Count && initiallyChecked[index] })];
        ChoiceList.ItemsSource = _choices;
        UpdateOk();
    }

    /// <summary>Häkchen je Eintrag (nach OK).</summary>
    public IReadOnlyList<bool> CheckedItems => [.. _choices.Select(choice => choice.IsChecked)];

    private void UpdateOk()
    {
        bool hasChoice = _choices.Any(choice => choice.IsChecked);
        OkButton.IsEnabled = hasChoice;
        NoneHint.Visibility = hasChoice ? Visibility.Collapsed : Visibility.Visible;
    }

    private void Choice_Changed(object sender, RoutedEventArgs routedEventArguments) => UpdateOk();

    private void OkButton_Click(object sender, RoutedEventArgs routedEventArguments) => DialogResult = true;

    /// <summary>Ein Eintrag.</summary>
    public sealed class Choice(string text) : INotifyPropertyChanged
    {
        private bool _isChecked;

        /// <inheritdoc />
        public event PropertyChangedEventHandler? PropertyChanged;

        /// <summary>Text.</summary>
        public string Text { get; } = text;

        /// <summary>Angehakt.</summary>
        public bool IsChecked
        {
            get => _isChecked;
            set
            {
                if (_isChecked != value)
                {
                    _isChecked = value;
                    PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsChecked)));
                }
            }
        }
    }
}

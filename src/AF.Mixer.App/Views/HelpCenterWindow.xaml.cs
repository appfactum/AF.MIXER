using System.Windows;
using System.Windows.Input;
using AF.Mixer.App.Controls;

namespace AF.Mixer.App.Views;

/// <summary>Hilfe-Center: Themen, Suche und Erklärungen; bleibt neben dem Arbeitsplatz offen.</summary>
public partial class HelpCenterWindow : ChromeWindow
{
    /// <summary>Erzeugt das Fenster.</summary>
    public HelpCenterWindow()
    {
        InitializeComponent();

        // Strg+F springt in die Suche, Esc schließt das Fenster.
        InputBindings.Add(new KeyBinding(new RelayKeyCommand(() => SearchBox.Focus()), Key.F, ModifierKeys.Control));
        InputBindings.Add(new KeyBinding(new RelayKeyCommand(Close), Key.Escape, ModifierKeys.None));
    }

    private sealed class RelayKeyCommand(Action execute) : ICommand
    {
        public event EventHandler? CanExecuteChanged
        {
            add { }
            remove { }
        }

        public bool CanExecute(object? parameter) => true;

        public void Execute(object? parameter) => execute();
    }
}

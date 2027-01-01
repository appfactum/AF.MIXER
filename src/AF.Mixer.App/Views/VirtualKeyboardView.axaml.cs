using System.Windows;
using System.Windows.Input;
using AF.Mixer.ViewModels.Recording;

namespace AF.Mixer.App.Views;

/// <summary>Virtuelles MIDI-Keyboard (Klaviatur, Räder, Oktave, Anschlag, Pedal); die Logik liegt im ViewModel.</summary>
public partial class VirtualKeyboardView : WpfUserControl
{
    /// <summary>Erstellt die Ansicht.</summary>
    public VirtualKeyboardView()
    {
        InitializeComponent();
    }

    // Akkord-Feld: klingt, solange die Maus es hält; beim Gleiten über die Felder wechselt der Akkord.
    private void ChordPad_MouseDown(object sender, MouseButtonEventArgs mouseButtonEventArguments)
    {
        if (sender is FrameworkElement { DataContext: ChordPadViewModel pad } && DataContext is VirtualKeyboardViewModel keyboard)
        {
            keyboard.PressPad(pad);
            mouseButtonEventArguments.Handled = true;
        }
    }

    private void ChordPad_MouseEnter(object sender, MouseEventArgs mouseEventArguments)
    {
        if (mouseEventArguments.LeftButton == MouseButtonState.Pressed && sender is FrameworkElement { DataContext: ChordPadViewModel pad }
            && DataContext is VirtualKeyboardViewModel keyboard)
        {
            keyboard.PressPad(pad);
        }
    }

    private void ChordPad_MouseRelease(object sender, MouseEventArgs mouseEventArguments)
        => (DataContext as VirtualKeyboardViewModel)?.ReleasePad();

    private void ChordPad_MouseLeftButtonRelease(object sender, MouseButtonEventArgs mouseEventArguments) => ChordPad_MouseRelease(sender, mouseEventArguments);
}

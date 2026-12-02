using System.Windows.Controls;
using System.Windows.Input;

namespace AF.Mixer.App.Views;

/// <summary>Einfacher Mix unter dem Arrangement im Einstieg.</summary>
public partial class SimpleMixView : UserControl
{
    /// <summary>Erzeugt die Ansicht.</summary>
    public SimpleMixView()
    {
        InitializeComponent();
    }

    // Doppelklick auf einen Fader: zurück auf 0 dB (wie im Mixer).
    private void Fader_MouseDoubleClick(object sender, MouseButtonEventArgs mouseButtonEventArguments)
    {
        if (sender is Slider faderSlider)
        {
            faderSlider.Value = 0.0;
            mouseButtonEventArguments.Handled = true;
        }
    }
}

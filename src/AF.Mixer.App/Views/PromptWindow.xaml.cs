using System.Windows;
using System.Windows.Controls;
using AF.Mixer.App.Controls;
using AF.Mixer.ViewModels.Services;

namespace AF.Mixer.App.Views;

/// <summary>Kurze Texteingabe mit OK/Abbrechen; der Text ist beim Öffnen markiert.</summary>
public partial class PromptWindow : ChromeWindow
{
    /// <summary>Erzeugt die Eingabe.</summary>
    public PromptWindow(string title, string label, string initialText)
    {
        InitializeComponent();
        Title = title;
        LabelText.Text = label;
        InputBox.Text = initialText;
        System.Windows.Automation.AutomationProperties.SetName(InputBox, label);
        Loaded += (_, _) =>
        {
            InputBox.Focus();
            InputBox.SelectAll();
        };
    }

    /// <summary>Erzeugt die Eingabe mit Auswahlfeldern unter dem Text (je Feld eine Beschriftung und eine Liste).</summary>
    public PromptWindow(string title, string label, string initialText, IReadOnlyList<PromptChoice> choices)
        : this(title, label, initialText)
    {
        ArgumentNullException.ThrowIfNull(choices);
        foreach (PromptChoice choice in choices)
        {
            TextBlock caption = new() { Text = choice.Label, Margin = new Thickness(0, 12, 0, 4) };
            if (TryFindResource("Text.Caption") is Style captionStyle)
            {
                caption.Style = captionStyle;
            }

            ComboBox box = new() { ItemsSource = choice.Options, SelectedIndex = Math.Clamp(choice.SelectedIndex, 0, Math.Max(0, choice.Options.Count - 1)) };
            System.Windows.Automation.AutomationProperties.SetName(box, choice.Label);
            ChoicesHost.Children.Add(caption);
            ChoicesHost.Children.Add(box);
            _choiceBoxes.Add(box);
        }
    }

    private readonly List<ComboBox> _choiceBoxes = [];

    /// <summary>Gewählter Eintrag je Auswahlfeld.</summary>
    public IReadOnlyList<int> SelectedIndices => [.. _choiceBoxes.Select(box => Math.Max(0, box.SelectedIndex))];

    /// <summary>Eingegebener Text.</summary>
    public string Text => InputBox.Text;

    private void OkButton_Click(object sender, RoutedEventArgs routedEventArguments) => DialogResult = true;
}

using System.Windows.Input;
using AF.Mixer.ViewModels.Menus;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AF.Mixer.ViewModels.Cards;

/// <summary>Ein Knopf in der oberen Reihe der Bedienkarte (Ausschneiden, Kopieren, Stumm …).</summary>
/// <param name="title">Name (Tooltip und Screenreader).</param>
/// <param name="glyph">Symbol aus der Symbolschrift.</param>
/// <param name="command">Befehl.</param>
/// <param name="shortcutText">Tastenkürzel als Text, leer ohne.</param>
/// <param name="keepsCardOpen">True: Die Karte bleibt nach dem Klick offen (Stumm, Anhören).</param>
/// <param name="isActiveProvider">Eingeschaltet (nur Umschalter wie Stumm).</param>
public sealed class CardButtonViewModel(string title, string glyph, ICommand command, string shortcutText = "", bool keepsCardOpen = false, Func<bool>? isActiveProvider = null) : ObservableObject
{
    /// <summary>Name mit Tastenkürzel („Kopieren (Strg+C)“).</summary>
    public string Title { get; } = shortcutText.Length == 0 ? title : title + " (" + shortcutText + ")";

    /// <summary>Symbol.</summary>
    public string Glyph { get; } = glyph;

    /// <summary>True, wenn statt eines Symbols Text steht („2×“).</summary>
    public bool IsTextGlyph => Glyph.Length > 1;

    /// <summary>Befehl.</summary>
    public ICommand Command { get; } = command;

    /// <summary>Die Karte bleibt nach dem Klick offen.</summary>
    public bool KeepsCardOpen { get; } = keepsCardOpen;

    /// <summary>Eingeschaltet (hervorgehoben).</summary>
    public bool IsActive => isActiveProvider?.Invoke() == true;

    /// <summary>Zustand neu lesen.</summary>
    internal void Refresh() => OnPropertyChanged(nameof(IsActive));
}

/// <summary>Worauf ein Schieberegler der Bedienkarte wirkt: lesen, anwenden, Beginn und Ende einer Bewegung.</summary>
/// <param name="Read">Aktueller Wert.</param>
/// <param name="Apply">Neuer Wert (zwischen Beginn und Ende).</param>
/// <param name="Begin">Beginn einer Bewegung.</param>
/// <param name="End">Ende einer Bewegung: ein Rückgängig-Schritt.</param>
/// <param name="Format">Wert als Text.</param>
public sealed record CardSliderBinding(Func<double> Read, Action<double> Apply, Action Begin, Action End, Func<double, string> Format);

/// <summary>
/// Ein Schieberegler der Bedienkarte. Eine ganze Bewegung ist ein Rückgängig-Schritt; ein Klick auf die Bahn und jede
/// Pfeiltaste ist ein eigener.
/// </summary>
public sealed class CardSliderViewModel : ObservableObject
{
    private readonly CardSliderBinding _binding;
    private readonly Func<double> _maximumProvider;
    private bool _isDragging;

    /// <summary>Erzeugt einen Regler.</summary>
    /// <param name="title">Name.</param>
    /// <param name="helpKey">Hilfetext.</param>
    /// <param name="minimum">Kleinster Wert.</param>
    /// <param name="maximum">Größter Wert.</param>
    /// <param name="step">Schrittweite (der Wert rastet darauf ein).</param>
    /// <param name="binding">Wirkung.</param>
    public CardSliderViewModel(string title, string helpKey, double minimum, double maximum, double step, CardSliderBinding binding)
        : this(title, helpKey, minimum, () => maximum, step, binding)
    {
    }

    /// <summary>Erzeugt einen Regler, dessen größter Wert sich ändern kann.</summary>
    /// <param name="title">Name.</param>
    /// <param name="helpKey">Hilfetext.</param>
    /// <param name="minimum">Kleinster Wert.</param>
    /// <param name="maximumProvider">Liest den größten Wert.</param>
    /// <param name="step">Schrittweite (der Wert rastet darauf ein).</param>
    /// <param name="binding">Wirkung.</param>
    public CardSliderViewModel(string title, string helpKey, double minimum, Func<double> maximumProvider, double step, CardSliderBinding binding)
    {
        ArgumentNullException.ThrowIfNull(maximumProvider);
        ArgumentNullException.ThrowIfNull(binding);
        _maximumProvider = maximumProvider;
        Title = title;
        HelpKey = helpKey;
        Minimum = minimum;
        Step = step;
        _binding = binding;
        BeginCommand = new RelayCommand(begin);
        EndCommand = new RelayCommand(end);
    }

    /// <summary>Name.</summary>
    public string Title { get; }

    /// <summary>Hilfetext.</summary>
    public string HelpKey { get; }

    /// <summary>Kleinster Wert.</summary>
    public double Minimum { get; }

    /// <summary>Größter Wert.</summary>
    public double Maximum => _maximumProvider();

    /// <summary>Schrittweite.</summary>
    public double Step { get; }

    /// <summary>Beginn einer Bewegung (Regler gegriffen).</summary>
    public IRelayCommand BeginCommand { get; }

    /// <summary>Ende einer Bewegung (Regler losgelassen).</summary>
    public IRelayCommand EndCommand { get; }

    /// <summary>Wert.</summary>
    public double Value
    {
        get => Math.Clamp(_binding.Read(), Minimum, Maximum);
        set
        {
            if (!double.IsFinite(value))
            {
                return;
            }

            double steppedValue = Math.Clamp(Minimum + (Math.Round((value - Minimum) / Step) * Step), Minimum, Maximum);
            if (Math.Abs(steppedValue - Value) < 1e-9)
            {
                return;
            }

            if (_isDragging)
            {
                _binding.Apply(steppedValue);
            }
            else
            {
                _binding.Begin();
                _binding.Apply(steppedValue);
                _binding.End();
            }

            Refresh();
        }
    }

    /// <summary>Wert als Text.</summary>
    public string ValueText => _binding.Format(Value);

    /// <summary>Wert neu lesen.</summary>
    internal void Refresh()
    {
        // Zuerst die Grenze: Sonst begrenzt der Regler den neuen Wert noch auf die alte.
        OnPropertyChanged(nameof(Maximum));
        OnPropertyChanged(nameof(Value));
        OnPropertyChanged(nameof(ValueText));
    }

    /// <summary>Beendet eine laufende Bewegung (die Karte schließt sich, während der Regler gehalten wird).</summary>
    internal void Complete() => end();

    private void begin()
    {
        if (!_isDragging)
        {
            _isDragging = true;
            _binding.Begin();
        }
    }

    private void end()
    {
        if (_isDragging)
        {
            _isDragging = false;
            _binding.End();
            Refresh();
        }
    }
}

/// <summary>Ein Wert mit − und + in der Bedienkarte (Tonhöhe, Länge).</summary>
/// <param name="title">Name.</param>
/// <param name="helpKey">Hilfetext.</param>
/// <param name="text">Wert als Text.</param>
/// <param name="decrease">Eine Stufe weniger.</param>
/// <param name="increase">Eine Stufe mehr.</param>
public sealed class CardStepperViewModel(string title, string helpKey, Func<string> text, Action decrease, Action increase) : ObservableObject
{
    /// <summary>Name.</summary>
    public string Title { get; } = title;

    /// <summary>Hilfetext.</summary>
    public string HelpKey { get; } = helpKey;

    /// <summary>Wert als Text.</summary>
    public string ValueText => text();

    /// <summary>Eine Stufe weniger.</summary>
    public IRelayCommand DecreaseCommand { get; } = new RelayCommand(decrease);

    /// <summary>Eine Stufe mehr.</summary>
    public IRelayCommand IncreaseCommand { get; } = new RelayCommand(increase);

    /// <summary>Wert neu lesen.</summary>
    internal void Refresh() => OnPropertyChanged(nameof(ValueText));
}

/// <summary>Eine Stufe einer Auswahl in der Bedienkarte.</summary>
/// <param name="label">Beschriftung.</param>
/// <param name="isSelected">Gewählt.</param>
/// <param name="select">Wählt die Stufe.</param>
public sealed class CardOptionViewModel(string label, Func<bool> isSelected, Action select) : ObservableObject
{
    /// <summary>Beschriftung.</summary>
    public string Label { get; } = label;

    /// <summary>Gewählt.</summary>
    public bool IsSelected => isSelected();

    /// <summary>Wählt die Stufe.</summary>
    public IRelayCommand SelectCommand { get; } = new RelayCommand(select);

    /// <summary>Zustand neu lesen.</summary>
    internal void Refresh() => OnPropertyChanged(nameof(IsSelected));
}

/// <summary>Auswahl aus wenigen Stufen (Wirbel aus, 2, 3, 4).</summary>
/// <param name="Title">Name.</param>
/// <param name="HelpKey">Hilfetext.</param>
/// <param name="Options">Stufen.</param>
public sealed record CardChoiceViewModel(string Title, string HelpKey, IReadOnlyList<CardOptionViewModel> Options);

/// <summary>
/// Die Bedienkarte: erscheint in Piano-Roll, Drum-Editor und Audio-Editor beim Klick auf etwas Ausgewähltes (oder kurzem
/// Rechtsklick). Oben Knöpfe, darunter Schieberegler für die Werte, unten weitere Befehle. Sie bleibt beim Einstellen
/// offen und schließt sich, wenn es das Bearbeitete nicht mehr gibt.
/// </summary>
public sealed class EditorCardViewModel : ObservableObject
{
    private readonly Func<string> _titleProvider;
    private readonly Action? _onClosed;
    private bool _isClosed;

    /// <summary>Erzeugt eine Karte.</summary>
    /// <param name="titleProvider">Überschrift: worauf die Karte wirkt.</param>
    /// <param name="onClosed">Wird einmal beim Schließen aufgerufen (Ereignisse abmelden).</param>
    public EditorCardViewModel(Func<string> titleProvider, Action? onClosed = null)
    {
        _titleProvider = titleProvider;
        _onClosed = onClosed;
    }

    /// <summary>Überschrift („5 Noten gewählt“).</summary>
    public string Title => _titleProvider();

    /// <summary>Knöpfe der oberen Reihe.</summary>
    public IReadOnlyList<CardButtonViewModel> Buttons { get; init; } = [];

    /// <summary>Schieberegler.</summary>
    public IReadOnlyList<CardSliderViewModel> Sliders { get; init; } = [];

    /// <summary>Werte mit − und +.</summary>
    public IReadOnlyList<CardStepperViewModel> Steppers { get; init; } = [];

    /// <summary>Auswahlen.</summary>
    public IReadOnlyList<CardChoiceViewModel> Choices { get; init; } = [];

    /// <summary>Weitere Befehle; Einträge mit Untermenü öffnen es daneben.</summary>
    public IReadOnlyList<MenuEntryViewModel> Entries { get; init; } = [];

    /// <summary>Die Karte soll sich schließen.</summary>
    public event EventHandler? CloseRequested;

    /// <summary>Liest alle Werte neu.</summary>
    public void Refresh()
    {
        OnPropertyChanged(nameof(Title));
        foreach (CardButtonViewModel button in Buttons)
        {
            button.Refresh();
        }

        foreach (CardSliderViewModel slider in Sliders)
        {
            slider.Refresh();
        }

        foreach (CardStepperViewModel stepper in Steppers)
        {
            stepper.Refresh();
        }

        foreach (CardChoiceViewModel choice in Choices)
        {
            foreach (CardOptionViewModel option in choice.Options)
            {
                option.Refresh();
            }
        }
    }

    /// <summary>Schließt die Karte: beendet eine laufende Bewegung und meldet sie ab. Mehrfach aufrufbar.</summary>
    public void Close()
    {
        if (_isClosed)
        {
            return;
        }

        _isClosed = true;
        foreach (CardSliderViewModel slider in Sliders)
        {
            slider.Complete();
        }

        _onClosed?.Invoke();
        CloseRequested?.Invoke(this, EventArgs.Empty);
    }
}

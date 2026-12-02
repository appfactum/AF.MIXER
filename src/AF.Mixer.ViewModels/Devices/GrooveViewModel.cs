using AF.Mixer.Dsp.Instruments;
using AF.Mixer.Engine.Playback;
using AF.Mixer.Model;
using AF.Mixer.ViewModels.Editing;
using AF.Mixer.ViewModels.Menus;
using AF.Mixer.ViewModels.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AF.Mixer.ViewModels.Devices;

/// <summary>
/// Groove-Karte einer Spur: rückt die Sechzehntel nach einer Vorlage (Swing, Shuffle …) und betont sie. Wirkt am Raster
/// der Wiedergabe, sofort und auch beim Abspielen; das Bild zeigt den Takt und das laufende Sechzehntel.
/// </summary>
public sealed class GrooveViewModel : ObservableObject
{
    /// <summary>Texte der Vorlagen in der Reihenfolge von <see cref="GrooveTemplate"/>.</summary>
    public static readonly IReadOnlyList<string> TemplateResourceKeys =
    [
        "Groove_TemplateSwing8", "Groove_TemplateSwing16", "Groove_TemplateShuffle", "Groove_TemplateLaidBack", "Groove_TemplateFunk", "Groove_TemplateBackbeat",
    ];

    private readonly TrackRuntime _trackRuntime;
    private readonly PlaybackEngine _playbackEngine;
    private readonly ILocalizationService _localizationService;
    private readonly UndoHistory _undoHistory;
    private IReadOnlyList<MenuEntryViewModel> _templateMenu = [];
    private DisplayScene _displayScene = DisplayScene.Empty;
    private int _shownStep = -2;
    private bool _isDisplayStale = true;

    /// <summary>Erzeugt die Karte für eine Spur.</summary>
    public GrooveViewModel(TrackRuntime trackRuntime, PlaybackEngine playbackEngine, ILocalizationService localizationService, UndoHistory undoHistory)
    {
        _trackRuntime = trackRuntime;
        _playbackEngine = playbackEngine;
        _localizationService = localizationService;
        _undoHistory = undoHistory;
        RebuildMenu();
    }

    /// <summary>Meldet eine Änderung (Projekt geändert, Spurkopf aktualisieren).</summary>
    public event EventHandler? Changed;

    private GrooveDefinition Definition => _trackRuntime.Definition.Groove ??= new GrooveDefinition();

    /// <summary>Ein/Aus.</summary>
    public bool IsEnabled
    {
        get => Definition.IsEnabled;
        set
        {
            if (value != Definition.IsEnabled)
            {
                Change(nameof(IsEnabled), groove => groove.IsEnabled = value);
            }
        }
    }

    /// <summary>Name der gewählten Vorlage.</summary>
    public string TemplateText => _localizationService[TemplateResourceKeys[Math.Clamp(Definition.Template, 0, TemplateResourceKeys.Count - 1)]];

    /// <summary>Menü der Vorlagen.</summary>
    public IReadOnlyList<MenuEntryViewModel> TemplateMenu
    {
        get => _templateMenu;
        private set => SetProperty(ref _templateMenu, value);
    }

    /// <summary>Stärke des Verschiebens in Prozent (0 … 100).</summary>
    public double AmountPercent
    {
        get => Definition.Amount * 100.0;
        set => ChangeDouble(nameof(AmountPercent), Math.Clamp(Math.Round(value) / 100.0, 0.0, 1.0), Definition.Amount, (groove, amount) => groove.Amount = amount);
    }

    /// <summary>Stärke als Text.</summary>
    public string AmountText => AmountPercent.ToString("0", _localizationService.CurrentCulture) + " %";

    /// <summary>Stärke der Betonung in Prozent (0 … 100).</summary>
    public double AccentPercent
    {
        get => Definition.Accent * 100.0;
        set => ChangeDouble(nameof(AccentPercent), Math.Clamp(Math.Round(value) / 100.0, 0.0, 1.0), Definition.Accent, (groove, accent) => groove.Accent = accent);
    }

    /// <summary>Betonung als Text.</summary>
    public string AccentText => AccentPercent.ToString("0", _localizationService.CurrentCulture) + " %";

    /// <summary>Bild der Karte.</summary>
    public DisplayScene DisplayScene
    {
        get => _displayScene;
        private set => SetProperty(ref _displayScene, value);
    }

    /// <summary>Aktualisiert Menü und Texte nach einem Sprachwechsel oder nach Rückgängig.</summary>
    public void Refresh()
    {
        RebuildMenu();
        _isDisplayStale = true;
        OnPropertyChanged(string.Empty);
        RefreshDisplay();
    }

    /// <summary>Zeichnet das Bild neu, wenn das laufende Sechzehntel wechselt oder sich etwas geändert hat (UI-Thread, pro Bild).</summary>
    public void RefreshDisplay()
    {
        int step = -1;
        if (_playbackEngine.IsPlaying)
        {
            double stepPosition = Math.Floor(_playbackEngine.PositionBeats * 4.0);
            step = (int)(((stepPosition % MidiTimingProcessor.StepsPerBar) + MidiTimingProcessor.StepsPerBar) % MidiTimingProcessor.StepsPerBar);
        }

        if (!_isDisplayStale && step == _shownStep)
        {
            return;
        }

        _isDisplayStale = false;
        _shownStep = step;
        DisplayScene = MidiDisplays.Groove(
            (GrooveTemplate)Math.Clamp(Definition.Template, 0, TemplateResourceKeys.Count - 1), Definition.Amount, Definition.Accent, step, Definition.IsEnabled, _localizationService.CurrentCulture);
    }

    private void ChangeDouble(string propertyName, double newValue, double currentValue, Action<GrooveDefinition, double> assign)
    {
        if (Math.Abs(newValue - currentValue) > 1e-6)
        {
            Change(propertyName, groove => assign(groove, newValue));
        }
    }

    private void Change(string propertyName, Action<GrooveDefinition> modify)
    {
        GrooveDefinition valueBefore = Definition.Clone();
        GrooveDefinition valueAfter = Definition.Clone();
        modify(valueAfter);

        // Wer etwas einstellt, will es hören: der erste Eingriff schaltet die Karte ein.
        if (propertyName != nameof(IsEnabled) && !valueBefore.IsEnabled)
        {
            valueAfter.IsEnabled = true;
        }

        Apply(valueAfter);
        _undoHistory.Record(new ValueEdit<GrooveDefinition>(this, propertyName, valueBefore, valueAfter, Apply, "Edit_Groove"));
    }

    private void Apply(GrooveDefinition values)
    {
        _trackRuntime.Definition.Groove = values.Clone();
        _playbackEngine.RefreshMidiEffects();
        Refresh();
        Changed?.Invoke(this, EventArgs.Empty);
    }

    private void RebuildMenu()
        => TemplateMenu = [.. TemplateResourceKeys.Select((resourceKey, templateIndex) => MenuEntryViewModel.Item(
            _localizationService[resourceKey],
            new RelayCommand(() => Change(nameof(TemplateText), groove => groove.Template = templateIndex)),
            templateIndex == Definition.Template))];
}

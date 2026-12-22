using AF.Mixer.ViewModels.Settings;
using CommunityToolkit.Mvvm.Input;

namespace AF.Mixer.ViewModels;

/// <summary>Ausgelagerter Mixer: Mixer und Geräte-Kette in einem eigenen Fenster, z. B. auf einem zweiten Bildschirm.</summary>
public sealed partial class MainViewModel
{
    /// <summary>Das Mixer-Fenster soll nach vorn kommen (Ansicht „Mixer“ gewählt, während der Mixer ausgelagert ist).</summary>
    public event EventHandler? MixerWindowActivationRequested;

    /// <summary>True, wenn der Mixer in einem eigenen Fenster steht (wird gespeichert).</summary>
    public bool IsMixerDetached => _settings.IsMixerDetached;

    /// <summary>True, wenn der große Mixer zu sehen ist – als Ansicht im Hauptfenster oder im eigenen Fenster.</summary>
    public bool IsMixerVisible => IsMixerActive || IsMixerDetached;

    /// <summary>True, solange das Mixer-Fenster das aktive Fenster ist (setzt das Fenster selbst).</summary>
    public bool IsMixerWindowActive { get; set; }

    /// <summary>Zuletzt benutzte Lage des Mixer-Fensters; null, wenn es noch nie offen war.</summary>
    public MixerWindowPlacement? MixerWindowPlacement => _settings.MixerWindowPlacement;

    /// <summary>Löst den Mixer in ein eigenes Fenster oder dockt ihn wieder an (dann als Ansicht im Hauptfenster).</summary>
    public IRelayCommand ToggleMixerWindowCommand { get; private set; } = null!;

    /// <summary>
    /// Tastenkürzel für das Mixer-Fenster: alle bis auf die, die auf Clips und Noten im Hauptfenster wirken – sonst
    /// löschte „Entf“ im Mixer einen Clip, den man dort nicht sieht.
    /// </summary>
    public IReadOnlyList<Menus.KeyboardShortcutBinding> MixerWindowShortcuts =>
        [.. _commandsInOrder.Where(definition => !definition.IsShortcutHandledBySystem && !actsOnClipsOrNotes(definition))
            .SelectMany(definition => definition.Shortcuts.Select(shortcut => new Menus.KeyboardShortcutBinding(shortcut, definition.Command)))];

    /// <summary>Löst den Mixer in ein eigenes Fenster; das Hauptfenster zeigt dann statt des Mixers das Arrangement.</summary>
    public void DetachMixer()
    {
        if (IsMixerDetached)
        {
            return;
        }

        _settings.IsMixerDetached = true;
        if (_activeView == WorkspaceView.Mixer)
        {
            ActiveView = WorkspaceView.Arrangement;
        }

        SaveSettings();
        raiseMixerDetachedChanged();
    }

    /// <summary>Dockt den Mixer wieder am Hauptfenster an.</summary>
    /// <param name="showsMixer">True: das Hauptfenster zeigt danach den Mixer; false: seine Ansicht bleibt (Fenster geschlossen).</param>
    public void DockMixer(bool showsMixer)
    {
        if (!IsMixerDetached)
        {
            return;
        }

        _settings.IsMixerDetached = false;
        IsMixerWindowActive = false;
        SaveSettings();
        raiseMixerDetachedChanged();
        if (showsMixer)
        {
            ActiveView = WorkspaceView.Mixer;
        }
    }

    /// <summary>Merkt sich die Lage des Mixer-Fensters für das nächste Öffnen.</summary>
    public void RememberMixerWindowPlacement(MixerWindowPlacement placement)
    {
        ArgumentNullException.ThrowIfNull(placement);
        if (_settings.MixerWindowPlacement != placement)
        {
            _settings.MixerWindowPlacement = placement;
            SaveSettings();
        }
    }

    private static bool actsOnClipsOrNotes(Menus.AppCommandDefinition definition)
        => definition.GroupKey == "Menu_Notes"
            || definition.Identifier is "edit.selectAll" or "edit.duplicate" or "edit.delete" or "edit.openClip" or "edit.split"
                or "view.zoomIn" or "view.zoomOut" or "view.zoomFit";

    private void toggleMixerWindow()
    {
        if (IsMixerDetached)
        {
            DockMixer(showsMixer: true);
        }
        else
        {
            DetachMixer();
        }
    }

    private void raiseMixerDetachedChanged()
    {
        OnPropertyChanged(nameof(IsMixerDetached));
        OnPropertyChanged(nameof(IsMixerVisible));
        OnPropertyChanged(nameof(IsMixerDeviceChainVisible));
        OnPropertyChanged(nameof(AreDeviceDisplaysVisible));
        RebuildMainMenu();
    }
}

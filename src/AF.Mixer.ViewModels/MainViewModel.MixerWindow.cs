using AF.Mixer.ViewModels.Settings;
using CommunityToolkit.Mvvm.Input;

namespace AF.Mixer.ViewModels;

/// <summary>Ausgelagerter Mixer: Mixer und Geräte-Kette in einem eigenen Fenster, z. B. auf einem zweiten Bildschirm.</summary>
public sealed partial class MainViewModel
{
    private DockTab _dockTabBeforeDetach = DockTab.Mixer;

    /// <summary>Das Mixer-Fenster soll nach vorn kommen (Mixer, Geräte-Kette oder Automation verlangt, während der Mixer ausgelagert ist).</summary>
    public event EventHandler? MixerWindowActivationRequested;

    /// <summary>True, wenn der Mixer in einem eigenen Fenster steht (wird gespeichert).</summary>
    public bool IsMixerDetached => _settings.IsMixerDetached;

    /// <summary>True, wenn der große Mixer zu sehen ist – als Ansicht im Hauptfenster oder im eigenen Fenster.</summary>
    public bool IsMixerVisible => IsMixerActive || IsMixerDetached;

    /// <summary>Reiter „Mixer“ und „Geräte-Kette“ unter dem Arrangement: nur, solange sie nicht im Mixer-Fenster stehen.</summary>
    public bool AreDockMixerTabsVisible => !IsMixerDetached;

    /// <summary>Reiter „Automation“ unter dem Arrangement: für Experten, solange der Mixer nicht ausgelagert ist.</summary>
    public bool IsDockAutomationTabVisible => AreExpertDockTabsVisible && !IsMixerDetached;

    /// <summary>Unter dem Mixer im eigenen Fenster: Geräte-Kette oder Automation des gewählten Kanals.</summary>
    public DockTab MixerWindowTab
    {
        get;
        set
        {
            if (value is DockTab.DeviceChain or DockTab.Automation && SetProperty(ref field, value))
            {
                raiseMixerDetailsChanged();
            }
        }
    } = DockTab.DeviceChain;

    /// <summary>True, wenn unter dem Mixer (Vollbild oder eigenes Fenster) die Geräte-Kette steht.</summary>
    public bool IsMixerDeviceChainShown => IsMixerDeviceChainVisible && !IsMixerWindowAutomationShown;

    /// <summary>True, wenn im Mixer-Fenster statt der Geräte-Kette die Automation steht.</summary>
    public bool IsMixerWindowAutomationShown => IsMixerDetached && MixerWindowTab == DockTab.Automation;

    /// <summary>
    /// True, wenn es Geräte-Kette und Editor gibt – im Dock (ab Standard) oder, bei ausgelagertem Mixer, in jeder Stufe.
    /// Das Dock selbst kann dabei gerade ausgeblendet sein (<see cref="IsDockVisible"/>).
    /// </summary>
    public bool AreTrackDetailsAvailable => Complexity.Arrangement.IsAtLeastStandard || IsMixerDetached;

    /// <summary>True, wenn unter dem Arrangement etwas steht (Dock oder einfacher Mix); sonst bekommt es die ganze Höhe.</summary>
    public bool IsDetailAreaVisible => IsDockVisible || IsSimpleMixVisible;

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

    // Ausgelagert gibt es unter dem Arrangement nur den Editor des gewählten Clips; angedockt kehrt der vorherige Reiter zurück.
    private void syncDockTabWithMixerWindow()
    {
        if (IsMixerDetached)
        {
            if (_activeDockTab != DockTab.PianoRoll)
            {
                _dockTabBeforeDetach = _activeDockTab;
                applyDockTab(DockTab.PianoRoll);
                // Der Editor erscheint von selbst: Löschen, Kopieren usw. gelten weiter dem Arrangement.
                EditFocus = EditFocus.Arrangement;
            }

            if (IsEditorTabVisible)
            {
                ShowSelectedClipInPianoRoll();
            }

            return;
        }

        bool staysInEditor = IsDockVisible && IsEditorTabVisible;
        if (_activeDockTab == DockTab.PianoRoll && !staysInEditor)
        {
            bool isPreviousTabAvailable = IsDockVisible && (_dockTabBeforeDetach != DockTab.Automation || AreExpertDockTabsVisible);
            applyDockTab(isPreviousTabAvailable ? _dockTabBeforeDetach : DockTab.Mixer);
        }
    }

    // Mixer, Geräte-Kette und Automation stehen im Mixer-Fenster: Reiter dort wählen und das Fenster nach vorn holen.
    private void showInMixerWindow(DockTab dockTab)
    {
        MixerWindowTab = dockTab;
        MixerWindowActivationRequested?.Invoke(this, EventArgs.Empty);
    }

    private static bool isMixerWindowTab(DockTab dockTab) => dockTab is DockTab.Mixer or DockTab.DeviceChain or DockTab.Automation;

    // Der Reiter des Editors kommt oder geht mit der Clip-Auswahl – ausgelagert samt dem ganzen Bereich unter dem Arrangement.
    private void raiseEditorTabChanged()
    {
        OnPropertyChanged(nameof(IsEditorTabVisible));
        OnPropertyChanged(nameof(EditorViewTitle));
        if (IsMixerDetached)
        {
            OnPropertyChanged(nameof(IsDockVisible));
            OnPropertyChanged(nameof(IsDetailAreaVisible));
        }
    }

    private void raiseMixerDetailsChanged()
    {
        OnPropertyChanged(nameof(IsMixerDeviceChainShown));
        OnPropertyChanged(nameof(IsMixerWindowAutomationShown));
        OnPropertyChanged(nameof(AreDeviceDisplaysVisible));
        OnPropertyChanged(nameof(IsAutomationVisible));
    }

    private void raiseMixerDetachedChanged()
    {
        syncDockTabWithMixerWindow();
        OnPropertyChanged(nameof(IsMixerDetached));
        OnPropertyChanged(nameof(AreDockMixerTabsVisible));
        OnPropertyChanged(nameof(IsDockAutomationTabVisible));
        OnPropertyChanged(nameof(IsDockVisible));
        OnPropertyChanged(nameof(IsSimpleMixVisible));
        OnPropertyChanged(nameof(IsDetailAreaVisible));
        OnPropertyChanged(nameof(IsMixerVisible));
        OnPropertyChanged(nameof(IsMixerDeviceChainVisible));
        raiseMixerDetailsChanged();
        RebuildMainMenu();
    }
}

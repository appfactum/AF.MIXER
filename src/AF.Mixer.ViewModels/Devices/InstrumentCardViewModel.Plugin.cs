using AF.Mixer.Dsp;
using AF.Mixer.Model;
using AF.Mixer.Plugins;
using CommunityToolkit.Mvvm.Input;

namespace AF.Mixer.ViewModels.Devices;

/// <summary>Treffer der Parametersuche auf einer Plugin-Karte: Name und „Anheften“.</summary>
/// <param name="Name">Name des Parameters.</param>
/// <param name="IsPinned">Steht als Regler auf der Karte.</param>
/// <param name="TogglePinCommand">Anheften bzw. lösen.</param>
public sealed record PluginParameterChoiceViewModel(string Name, bool IsPinned, IRelayCommand TogglePinCommand);

/// <summary>
/// Instrument-Plugins auf der Instrument-Karte: Zustand, eigene Oberfläche und nur wenige Regler – angeheftete,
/// automatisierte bzw. modulierte und die zuletzt in der Plugin-Oberfläche bewegten. Alle anderen über die Suche.
/// </summary>
public sealed partial class InstrumentCardViewModel
{
    /// <summary>Höchstzahl der Regler eines Plugins auf der Karte.</summary>
    public const int MaximumVisiblePluginKnobs = 16;

    /// <summary>Höchstzahl der Treffer der Parametersuche.</summary>
    public const int MaximumPluginSearchResults = 24;

    private const int MaximumRecentPluginParameters = 6;
    private readonly List<string> _recentPluginParameters = [];

    private string _macroFilter = string.Empty;
    private string _pluginStatusText = string.Empty;
    private bool _isPluginCrashed;
    private RelayCommand? _openEditorCommand;

    /// <summary>Instrument ist ein Plugin.</summary>
    public bool IsPlugin => TrackDefinition.InstrumentKind == InstrumentKind.Plugin;

    /// <summary>Das Plugin hat eine eigene Oberfläche.</summary>
    public bool HasPluginEditor => IsPlugin && PluginRuntime.SandboxFor(TrackDefinition.Identifier)?.Plugin.HasEditor == true;

    /// <summary>Öffnet die Oberfläche des Plugins (im Hintergrund; die Oberfläche von AF.MIXER wartet nicht).</summary>
    public IRelayCommand OpenEditorCommand => _openEditorCommand ??= new RelayCommand(
        () => _ = OpenPluginEditorAsync(PluginRuntime.SandboxFor(TrackDefinition.Identifier), InstrumentName + " – " + _track.Name),
        () => IsPlugin);

    /// <summary>Öffnet die Plugin-Oberfläche und wartet, bis sie offen ist (Instrument-Fenster dockt sie danach an).</summary>
    public Task OpenPluginEditorAsync() => IsPlugin
        ? OpenPluginEditorAsync(PluginRuntime.SandboxFor(TrackDefinition.Identifier), InstrumentName + " – " + _track.Name)
        : Task.CompletedTask;

    /// <summary>Fenster der offenen Plugin-Oberfläche (null-Zeiger = keine offen).</summary>
    public IntPtr PluginEditorWindowHandle => IsPlugin ? PluginRuntime.SandboxFor(TrackDefinition.Identifier)?.EditorWindowHandle ?? IntPtr.Zero : IntPtr.Zero;

    /// <summary>Wird bei einem Fehler beim Öffnen gemeldet (Statuszeile).</summary>
    public Action<string>? ReportStatus { get; set; }

    private bool _isOpeningEditor;
    private bool? _lastHasPluginEditor;

    private async Task OpenPluginEditorAsync(PluginSandbox? sandbox, string title)
    {
        if (_isOpeningEditor)
        {
            return;
        }

        string name = InstrumentName;
        if (sandbox is null)
        {
            ReportStatus?.Invoke(string.Format(Culture, _localizationService["Plugins_EditorFailed"], name, _localizationService["Plugins_HostMissing"]));
            return;
        }

        _isOpeningEditor = true;
        ReportStatus?.Invoke(string.Format(Culture, _localizationService["Plugins_EditorOpening"], name));
        try
        {
            bool isOpen = await Task.Run(() => sandbox.OpenEditor(title)).ConfigureAwait(true);
            ReportStatus?.Invoke(PluginEditorResultText(_localizationService, name, isOpen, sandbox.LastEditorError));
        }
        finally
        {
            _isOpeningEditor = false;
        }
    }

    /// <summary>Meldung nach „Editor öffnen“ (geöffnet, wird noch geladen oder Fehler mit Grund).</summary>
    internal static string PluginEditorResultText(AF.Mixer.ViewModels.Services.ILocalizationService localization, string name, bool isOpen, string error)
        => isOpen ? string.Format(localization.CurrentCulture, localization["Plugins_EditorOpened"], name)
            : error == "still loading" ? string.Format(localization.CurrentCulture, localization["Plugins_EditorStillLoading"], name)
            : string.Format(localization.CurrentCulture, localization["Plugins_EditorFailed"], name, error.Length > 0 ? error : "?");

    /// <summary>„CPU 3 % · Latenz 10,7 ms“ bzw. Absturz.</summary>
    public string PluginStatusText
    {
        get => _pluginStatusText;
        private set => SetProperty(ref _pluginStatusText, value);
    }

    /// <summary>Abgestürzt.</summary>
    public bool IsPluginCrashed
    {
        get => _isPluginCrashed;
        private set => SetProperty(ref _isPluginCrashed, value);
    }

    /// <summary>Suche in den Reglern.</summary>
    public string MacroFilter
    {
        get => _macroFilter;
        set
        {
            if (SetProperty(ref _macroFilter, value ?? string.Empty))
            {
                RaisePluginKnobsChanged();
            }
        }
    }

    /// <summary>Suche zeigen (das Plugin hat Parameter).</summary>
    public bool HasManyMacros => IsPlugin && Macros.Count > 0;

    /// <summary>Hinweis unter den Reglern („156 Parameter – im Editor bewegen oder suchen und anheften“).</summary>
    public string HiddenMacroText => IsPlugin
        ? string.Format(Culture, _localizationService[PluginCardMacros.Any() ? "Plugins_CardHintSome" : "Plugins_CardHintEmpty"], Macros.Count)
        : string.Empty;

    /// <summary>Treffer der Parametersuche (Name und „Anheften“).</summary>
    public IReadOnlyList<PluginParameterChoiceViewModel> PluginSearchResults => !IsPlugin || _macroFilter.Trim().Length == 0 ? [] : [.. Macros
        .Where(macro => macro.Name.Contains(_macroFilter.Trim(), StringComparison.CurrentCultureIgnoreCase))
        .Take(MaximumPluginSearchResults)
        .Select(macro => new PluginParameterChoiceViewModel(macro.Name, IsPinnedPluginParameter(macro.Identifier), new RelayCommand(() => TogglePluginPin(macro.Identifier))))];

    /// <summary>True, wenn die Suche Treffer hat.</summary>
    public bool HasPluginSearchResults => PluginSearchResults.Count > 0;

    /// <summary>True, wenn ein Parameter angeheftet ist.</summary>
    public bool IsPinnedPluginParameter(string identifier) => TrackDefinition.PinnedPluginParameters.Contains(identifier);

    /// <summary>Heftet einen Parameter als Regler an die Karte bzw. löst ihn.</summary>
    public void TogglePluginPin(string identifier)
    {
        List<string> pinned = TrackDefinition.PinnedPluginParameters;
        if (!pinned.Remove(identifier))
        {
            pinned.Add(identifier);
        }

        PinsChanged?.Invoke();
        RaisePluginKnobsChanged();
    }

    internal string PinMenuTitle(string identifier) => _localizationService[IsPinnedPluginParameter(identifier) ? "Plugins_Unpin" : "Plugins_Pin"];

    /// <summary>Angeheftete Parameter haben sich geändert (Projekt geändert).</summary>
    public Action? PinsChanged { get; set; }

    /// <summary>Ein Parameter wurde in der Plugin-Oberfläche bewegt: er erscheint vorübergehend als Regler.</summary>
    public void NotePluginParameterTouched(string identifier) => NotePluginParametersTouched([identifier]);

    /// <summary>Parameter wurden in der Plugin-Oberfläche bewegt (neue nach vorn, schon gezeigte behalten ihren Platz).</summary>
    public void NotePluginParametersTouched(IReadOnlyList<string> identifiers)
    {
        ArgumentNullException.ThrowIfNull(identifiers);
        if (NoteTouched(_recentPluginParameters, identifiers, MaximumRecentPluginParameters))
        {
            RaisePluginKnobsChanged();
        }
    }

    /// <summary>
    /// Führt die Liste „zuletzt bewegt“: Unbekannte kommen nach vorn, die ältesten fallen heraus; schon enthaltene
    /// bleiben, wo sie sind. Liefert true, wenn sich die Liste geändert hat.
    /// </summary>
    internal static bool NoteTouched(List<string> recent, IReadOnlyList<string> identifiers, int maximum)
    {
        bool hasChanged = false;
        foreach (string identifier in identifiers)
        {
            if (!recent.Contains(identifier))
            {
                recent.Insert(0, identifier);
                hasChanged = true;
            }
        }

        if (recent.Count > maximum)
        {
            recent.RemoveRange(maximum, recent.Count - maximum);
        }

        return hasChanged;
    }

    /// <summary>
    /// Übernimmt Werte aus der Plugin-Oberfläche (je Parameter der letzte Wert eines Bilds): ins Projekt schreiben, einmal
    /// an die Engine melden und nur die betroffenen Regler auffrischen. Wenige Parameter zählen wie ein Dreh am Regler
    /// (Rückgängig, „zuletzt bewegt“); <paramref name="isBulk"/> = Preset-Wechsel im Plugin: nur übernehmen.
    /// </summary>
    public void ChangeMacrosFromPlugin(IReadOnlyList<KeyValuePair<string, double>> values, bool isBulk)
    {
        ArgumentNullException.ThrowIfNull(values);
        if (values.Count == 0)
        {
            return;
        }

        SetComparingWithPreset(false);
        foreach ((string macroIdentifier, double newValue) in values)
        {
            double? valueBefore = TrackDefinition.InstrumentMacros.TryGetValue(macroIdentifier, out double storedValue) ? storedValue : null;
            TrackDefinition.InstrumentMacros[macroIdentifier] = newValue;
            if (!isBulk)
            {
                _undoHistory.Record(new InstrumentMacroEdit(TrackDefinition, macroIdentifier, valueBefore, newValue, ApplyToEngine));
            }
        }

        _playbackEngine.RefreshInstrumentMacros(_track.Runtime);
        if (_track.Runtime.MacroAutomations.Count > 0)
        {
            _playbackEngine.RefreshAutomation();
        }

        if (isBulk)
        {
            foreach (InstrumentMacroViewModel macro in Macros)
            {
                macro.Refresh();
            }
        }
        else
        {
            Dictionary<string, int> indexByIdentifier = MacroIndexByIdentifier;
            foreach ((string macroIdentifier, _) in values)
            {
                if (indexByIdentifier.TryGetValue(macroIdentifier, out int index))
                {
                    Macros[index].Refresh();
                }
            }

            NotePluginParametersTouched([.. values.Select(change => change.Key)]);
        }

        ResetCommand.NotifyCanExecuteChanged();
        OnPropertyChanged(nameof(CanCompareWithPreset));
        OnPropertyChanged(nameof(IsEditedPreset));
    }

    // Stelle jedes Reglers (ein Plugin hat leicht tausend Parameter); gilt, solange die Regler dieselben sind.
    private Dictionary<string, int> MacroIndexByIdentifier
    {
        get
        {
            if (_macroIndexByIdentifier is null || _macroIndexCount != Macros.Count)
            {
                _macroIndexByIdentifier = new Dictionary<string, int>(Macros.Count, StringComparer.Ordinal);
                for (int index = 0; index < Macros.Count; index++)
                {
                    _macroIndexByIdentifier.TryAdd(Macros[index].Identifier, index);
                }

                _macroIndexCount = Macros.Count;
            }

            return _macroIndexByIdentifier;
        }
    }

    private Dictionary<string, int>? _macroIndexByIdentifier;
    private int _macroIndexCount = -1;
    private readonly Instruments.StableList<InstrumentMacroViewModel> _pluginKnobs = new();

    // Auf der Karte: angeheftete, dann automatisierte/modulierte, dann zuletzt bewegte Parameter.
    private IEnumerable<InstrumentMacroViewModel> PluginCardMacros
    {
        get
        {
            List<string> pinned = TrackDefinition.PinnedPluginParameters;
            return Macros
                .Where(macro => pinned.Contains(macro.Identifier) || macro.IsAutomated || macro.IsModulated || _recentPluginParameters.Contains(macro.Identifier))
                .OrderBy(macro => pinned.Contains(macro.Identifier) ? 0 : macro.IsAutomated || macro.IsModulated ? 1 : 2)
                .ThenBy(macro => pinned.Contains(macro.Identifier) ? pinned.IndexOf(macro.Identifier) : _recentPluginParameters.IndexOf(macro.Identifier))
                .Take(MaximumVisiblePluginKnobs);
        }
    }

    private void RaisePluginKnobsChanged()
    {
        OnPropertyChanged(nameof(KnobMacros));
        OnPropertyChanged(nameof(HiddenMacroText));
        OnPropertyChanged(nameof(PluginSearchResults));
        OnPropertyChanged(nameof(HasPluginSearchResults));
    }

    /// <summary>Zustand der Sandbox übernehmen (pro Bild, wenn sichtbar).</summary>
    public void RefreshPluginStatus()
    {
        if (!IsPlugin)
        {
            return;
        }

        if (PluginRuntime.Registry.Find(TrackDefinition.PresetIdentifier) is null)
        {
            PluginStatusText = _localizationService["Plugins_Missing"];
            return;
        }

        PluginSandbox? sandbox = PluginRuntime.SandboxFor(TrackDefinition.Identifier);
        if (sandbox is null)
        {
            PluginStatusText = _localizationService["Plugins_HostMissing"];
            return;
        }

        IsPluginCrashed = sandbox.IsCrashed;
        PluginStatusText = sandbox.IsCrashed
            ? _localizationService[sandbox.HasGivenUp ? "Plugins_StatusGivenUp" : "Plugins_StatusRestarting"]
            : sandbox.LastError.Length > 0 && !sandbox.IsRunning
                ? string.Format(Culture, _localizationService["Plugins_StatusFailed"], sandbox.LastError)
                : !sandbox.IsRunning
                    ? _localizationService["Plugins_StatusLoading"]
                    : string.Format(Culture, _localizationService["Plugins_StatusRunning"], Math.Round(sandbox.CpuLoad * 100.0), sandbox.LatencySamples * 1_000.0 / Math.Max(1.0, _playbackEngine.SampleRate));
        _openEditorCommand?.NotifyCanExecuteChanged();
        if (_lastHasPluginEditor != HasPluginEditor)
        {
            _lastHasPluginEditor = HasPluginEditor;
            OnPropertyChanged(nameof(HasPluginEditor));
        }
    }

    internal string? PluginValueText(InstrumentMacroViewModel macro)
        => IsPlugin && _track.Runtime.InstrumentNode.Instrument is IParameterTextProvider provider
            ? provider.FormatParameter(MacroIndexByIdentifier.GetValueOrDefault(macro.Identifier, -1), macro.Value)
            : null;
}

using AF.Mixer.Dsp;
using AF.Mixer.Dsp.Effects;
using AF.Mixer.Plugins;
using CommunityToolkit.Mvvm.Input;

namespace AF.Mixer.ViewModels.Devices;

/// <summary>Plugin-Karte: Zustand der Sandbox (CPU, Latenz, Absturz), eigene Oberfläche, Regler-Suche.</summary>
public sealed partial class EffectViewModel
{
    /// <summary>Höchstzahl der Regler eines Plugins auf der Karte (der Rest über die Suche).</summary>
    public const int MaximumVisiblePluginKnobs = 16;

    private const int MaximumRecentPluginParameters = 6;
    private readonly List<string> _recentPluginParameters = [];

    private string _parameterFilter = string.Empty;
    private string _pluginStatusText = string.Empty;
    private bool _isPluginCrashed;
    private RelayCommand? _openEditorCommand;

    /// <summary>Effekt ist ein Plugin (VST3/CLAP).</summary>
    public bool IsPlugin => PluginRuntime.KeyFromKind(KindInfo.Identifier) is not null;

    /// <summary>Plugin ist nicht installiert (Effekt wird übersprungen).</summary>
    public bool IsPluginMissing => IsPlugin && PluginRuntime.Registry.Find(PluginRuntime.KeyFromKind(KindInfo.Identifier)!) is null;

    /// <summary>Hersteller und Format.</summary>
    public string PluginSource => KindInfo.ExternalSource;

    /// <summary>Das Plugin hat eine eigene Oberfläche.</summary>
    public bool HasPluginEditor => PluginRuntime.SandboxFor(Definition.Identifier)?.Plugin.HasEditor == true;

    /// <summary>Öffnet die Oberfläche des Plugins in einem eigenen Fenster.</summary>
    public IRelayCommand OpenEditorCommand => _openEditorCommand ??= new RelayCommand(
        () => _ = OpenPluginEditorAsync(PluginRuntime.SandboxFor(Definition.Identifier), Name + " – " + Target.Name),
        () => IsPlugin);

    private bool _isOpeningEditor;
    private bool? _lastHasPluginEditor;

    private async Task OpenPluginEditorAsync(PluginSandbox? sandbox, string title)
    {
        if (_isOpeningEditor)
        {
            return;
        }

        if (sandbox is null)
        {
            Owner.ReportStatus(string.Format(Culture, Owner.Text("Plugins_EditorFailed"), Name, Owner.Text("Plugins_HostMissing")));
            return;
        }

        _isOpeningEditor = true;
        Owner.ReportStatus(string.Format(Culture, Owner.Text("Plugins_EditorOpening"), Name));
        try
        {
            bool isOpen = await Task.Run(() => sandbox.OpenEditor(title)).ConfigureAwait(true);
            Owner.ReportStatus(InstrumentCardViewModel.PluginEditorResultText(Owner.Localization, Name, isOpen, sandbox.LastEditorError));
        }
        finally
        {
            _isOpeningEditor = false;
        }
    }

    /// <summary>„CPU 3 % · Latenz 10,7 ms“, „Abgestürzt – startet neu …“ oder „Fehlt“.</summary>
    public string PluginStatusText
    {
        get => _pluginStatusText;
        private set => SetProperty(ref _pluginStatusText, value);
    }

    /// <summary>Abgestürzt (Spur stumm).</summary>
    public bool IsPluginCrashed
    {
        get => _isPluginCrashed;
        private set => SetProperty(ref _isPluginCrashed, value);
    }

    /// <summary>Suche in den Reglern des Plugins.</summary>
    public string ParameterFilter
    {
        get => _parameterFilter;
        set
        {
            if (SetProperty(ref _parameterFilter, value ?? string.Empty))
            {
                RaisePluginKnobsChanged();
            }
        }
    }

    /// <summary>Suche zeigen (das Plugin hat Parameter).</summary>
    public bool HasManyParameters => IsPlugin && Parameters.Count > 0;

    /// <summary>Hinweis unter den Reglern („156 Parameter – im Editor bewegen oder suchen und anheften“).</summary>
    public string HiddenParameterText => IsPlugin
        ? string.Format(Culture, Owner.Text(PluginCardParameters.Any() ? "Plugins_CardHintSome" : "Plugins_CardHintEmpty"), Parameters.Count)
        : string.Empty;

    /// <summary>Treffer der Parametersuche (Name und „Anheften“).</summary>
    public IReadOnlyList<PluginParameterChoiceViewModel> PluginSearchResults => !IsPlugin || _parameterFilter.Trim().Length == 0 ? [] : [.. Parameters
        .Where(parameter => parameter.Name.Contains(_parameterFilter.Trim(), StringComparison.CurrentCultureIgnoreCase))
        .Take(InstrumentCardViewModel.MaximumPluginSearchResults)
        .Select(parameter => new PluginParameterChoiceViewModel(parameter.Name, IsPinnedPluginParameter(parameter.Info.Identifier), new RelayCommand(() => TogglePluginPin(parameter.Info.Identifier))))];

    /// <summary>True, wenn die Suche Treffer hat.</summary>
    public bool HasPluginSearchResults => PluginSearchResults.Count > 0;

    /// <summary>True, wenn ein Parameter angeheftet ist.</summary>
    public bool IsPinnedPluginParameter(string identifier) => Definition.PinnedPluginParameters.Contains(identifier);

    /// <summary>Heftet einen Parameter als Regler an die Karte bzw. löst ihn.</summary>
    public void TogglePluginPin(string identifier)
    {
        if (!Definition.PinnedPluginParameters.Remove(identifier))
        {
            Definition.PinnedPluginParameters.Add(identifier);
        }

        Owner.MarkProjectChanged();
        RaisePluginKnobsChanged();
    }

    internal string PinMenuTitle(string identifier) => Owner.Text(IsPinnedPluginParameter(identifier) ? "Plugins_Unpin" : "Plugins_Pin");

    /// <summary>Ein Parameter wurde in der Plugin-Oberfläche bewegt: er erscheint vorübergehend als Regler.</summary>
    public void NotePluginParameterTouched(string identifier) => NotePluginParametersTouched([identifier]);

    /// <summary>
    /// Parameter wurden in der Plugin-Oberfläche bewegt. Neue kommen nach vorn (die ältesten fallen heraus); schon
    /// gezeigte behalten ihren Platz – die Regler der Karte werden nur neu aufgebaut, wenn sich die Auswahl ändert,
    /// nicht bei jeder Bewegung.
    /// </summary>
    public void NotePluginParametersTouched(IReadOnlyList<string> identifiers)
    {
        ArgumentNullException.ThrowIfNull(identifiers);
        if (InstrumentCardViewModel.NoteTouched(_recentPluginParameters, identifiers, MaximumRecentPluginParameters))
        {
            RaisePluginKnobsChanged();
        }
    }

    // Auf der Karte: angeheftete, dann automatisierte/modulierte, dann zuletzt bewegte Parameter.
    private IEnumerable<EffectParameterViewModel> PluginCardParameters
    {
        get
        {
            List<string> pinned = Definition.PinnedPluginParameters;
            return Parameters
                .Where(parameter => pinned.Contains(parameter.Info.Identifier) || _recentPluginParameters.Contains(parameter.Info.Identifier) || parameter.IsAutomated || parameter.IsModulated)
                .OrderBy(parameter => pinned.Contains(parameter.Info.Identifier) ? 0 : parameter.IsAutomated || parameter.IsModulated ? 1 : 2)
                .ThenBy(parameter => pinned.Contains(parameter.Info.Identifier) ? pinned.IndexOf(parameter.Info.Identifier) : _recentPluginParameters.IndexOf(parameter.Info.Identifier))
                .Take(MaximumVisiblePluginKnobs);
        }
    }

    private void RaisePluginKnobsChanged()
    {
        OnPropertyChanged(nameof(KnobParameters));
        OnPropertyChanged(nameof(ChoiceParameters));
        OnPropertyChanged(nameof(HiddenParameterText));
        OnPropertyChanged(nameof(PluginSearchResults));
        OnPropertyChanged(nameof(HasPluginSearchResults));
    }

    /// <summary>Text eines Werts, wie das Plugin ihn anzeigt (null = eigene Formatierung).</summary>
    internal string? PluginValueText(EffectParameterInfo info, double value)
    {
        if (Instance is not IParameterTextProvider provider)
        {
            return null;
        }

        // Stelle des Parameters über ein Verzeichnis (ein Plugin hat leicht tausend Parameter; jede Beschriftung fragt hier).
        _parameterIndexByIdentifier ??= Parameters.Select((parameter, position) => (parameter.Info.Identifier, position))
            .GroupBy(pair => pair.Identifier, StringComparer.Ordinal).ToDictionary(group => group.Key, group => group.First().position, StringComparer.Ordinal);
        int index = _parameterIndexByIdentifier.GetValueOrDefault(info.Identifier, -1);
        return index >= 0 ? provider.FormatParameter(index, value) : null;
    }

    /// <summary>Zustand der Sandbox übernehmen (pro Bild).</summary>
    public void RefreshPluginStatus()
    {
        if (!IsPlugin)
        {
            return;
        }

        if (IsPluginMissing)
        {
            IsPluginCrashed = false;
            PluginStatusText = Owner.Text("Plugins_Missing");
            return;
        }

        PluginSandbox? sandbox = PluginRuntime.SandboxFor(Definition.Identifier);
        if (sandbox is null)
        {
            PluginStatusText = Owner.Text("Plugins_HostMissing");
            return;
        }

        IsPluginCrashed = sandbox.IsCrashed;
        PluginStatusText = sandbox.IsCrashed
            ? Owner.Text(sandbox.HasGivenUp ? "Plugins_StatusGivenUp" : "Plugins_StatusRestarting")
            : sandbox.LastError.Length > 0 && !sandbox.IsRunning
                ? string.Format(Culture, Owner.Text("Plugins_StatusFailed"), sandbox.LastError)
                : !sandbox.IsRunning
                    ? Owner.Text("Plugins_StatusLoading")
                    : string.Format(Culture, Owner.Text("Plugins_StatusRunning"), Math.Round(sandbox.CpuLoad * 100.0), sandbox.LatencySamples * 1_000.0 / Math.Max(1.0, Owner.SampleRate));
        _openEditorCommand?.NotifyCanExecuteChanged();
        if (_lastHasPluginEditor != HasPluginEditor)
        {
            _lastHasPluginEditor = HasPluginEditor;
            OnPropertyChanged(nameof(HasPluginEditor));
        }
    }

    // Plugin: dieselbe Liste, solange sich die Auswahl nicht ändert (sonst baut die Oberfläche alle Regler neu auf).
    private IEnumerable<EffectParameterViewModel> VisibleKnobParameters()
        => IsPlugin ? _pluginKnobs.Get(PluginCardParameters) : Parameters.Where(parameter => parameter.IsKnob);

    private readonly Instruments.StableList<EffectParameterViewModel> _pluginKnobs = new();
    private Dictionary<string, int>? _parameterIndexByIdentifier;
}

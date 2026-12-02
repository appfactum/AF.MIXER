using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AF.Mixer.ViewModels.Assist;

/// <summary>Ein erkanntes Problem für die Smart-Doctor-Leiste.</summary>
/// <param name="Kind">Art („clip“, „masterClip“, „inputClip“, „dropouts“, „missingAudio“, „mix“) – zum Abschalten.</param>
/// <param name="Key">Eindeutiger Schlüssel (Art und Ort).</param>
/// <param name="Message">Satz „„Spur“ Problem bei Zeitpunkt.“</param>
/// <param name="ActionText">Lösung als Verb plus Wert; leer = nur Ignorieren.</param>
/// <param name="Action">Lösung (rückgängig machbar).</param>
/// <param name="Priority">Höher = wichtiger.</param>
public sealed record DoctorIssue(string Kind, string Key, string Message, string ActionText, Action? Action, int Priority);

/// <summary>
/// Smart Doctor in der Statusleiste: zeigt das wichtigste erkannte Problem mit Ursache, Ort und einer Lösung per Klick.
/// „Ignorieren“ blendet es aus; nach dreimal Ignorieren derselben Art fragt AF.MIXER, ob sie abgeschaltet werden soll.
/// </summary>
public sealed class SmartDoctorViewModel : ObservableObject
{
    private const double HoldSeconds = 20.0;

    private readonly Func<string, bool> _askToDisable;
    private readonly Action<string> _disableKind;
    private readonly Dictionary<string, int> _ignoreCounts = [];
    private readonly HashSet<string> _ignoredKeys = [];
    private DoctorIssue? _issue;
    private DateTime _issueSeen;

    /// <summary>Erzeugt den Doctor.</summary>
    /// <param name="askToDisable">Fragt, ob eine Art abgeschaltet werden soll (true = ja).</param>
    /// <param name="disableKind">Schaltet eine Art ab (Einstellungen).</param>
    public SmartDoctorViewModel(Func<string, bool> askToDisable, Action<string> disableKind)
    {
        _askToDisable = askToDisable;
        _disableKind = disableKind;
        FixCommand = new RelayCommand(Fix);
        IgnoreCommand = new RelayCommand(Ignore);
    }

    /// <summary>Aktuelles Problem.</summary>
    public DoctorIssue? Issue => _issue;

    /// <summary>True, wenn die Leiste sichtbar ist.</summary>
    public bool IsVisible => _issue is not null;

    /// <summary>Meldung.</summary>
    public string Message => _issue?.Message ?? string.Empty;

    /// <summary>Text der Lösung.</summary>
    public string ActionText => _issue?.ActionText ?? string.Empty;

    /// <summary>True mit Lösung.</summary>
    public bool HasAction => _issue?.Action is not null;

    /// <summary>Lösung ausführen.</summary>
    public IRelayCommand FixCommand { get; }

    /// <summary>Ignorieren.</summary>
    public IRelayCommand IgnoreCommand { get; }

    /// <summary>
    /// Übernimmt die aktuell erkannten Probleme: das wichtigste neue ersetzt ein weniger wichtiges; ein gezeigtes Problem
    /// bleibt eine Weile stehen, auch wenn es gerade nicht mehr auftritt.
    /// </summary>
    public void Report(IReadOnlyList<DoctorIssue> issues, IReadOnlySet<string> disabledKinds)
    {
        ArgumentNullException.ThrowIfNull(issues);
        ArgumentNullException.ThrowIfNull(disabledKinds);
        DoctorIssue? candidate = issues
            .Where(issue => !disabledKinds.Contains(issue.Kind) && !_ignoredKeys.Contains(issue.Key))
            .OrderByDescending(issue => issue.Priority)
            .FirstOrDefault();
        DateTime now = DateTime.UtcNow;
        if (candidate is not null && (_issue is null || candidate.Key == _issue.Key || candidate.Priority > _issue.Priority))
        {
            Show(candidate);
            _issueSeen = now;
        }
        else if (_issue is not null && (disabledKinds.Contains(_issue.Kind) || (now - _issueSeen).TotalSeconds > HoldSeconds))
        {
            Show(candidate);
            _issueSeen = now;
        }
    }

    /// <summary>Blendet alles aus (Projektwechsel, Smart Doctor aus).</summary>
    public void Clear()
    {
        _ignoredKeys.Clear();
        Show(null);
    }

    private void Show(DoctorIssue? issue)
    {
        if (ReferenceEquals(issue, _issue) || (issue is not null && _issue is not null && issue == _issue))
        {
            return;
        }

        _issue = issue;
        OnPropertyChanged(nameof(Issue));
        OnPropertyChanged(nameof(IsVisible));
        OnPropertyChanged(nameof(Message));
        OnPropertyChanged(nameof(ActionText));
        OnPropertyChanged(nameof(HasAction));
    }

    private void Fix()
    {
        if (_issue?.Action is Action action)
        {
            _ignoredKeys.Add(_issue.Key);
            action();
            Show(null);
        }
    }

    private void Ignore()
    {
        if (_issue is not DoctorIssue issue)
        {
            return;
        }

        _ignoredKeys.Add(issue.Key);
        int count = _ignoreCounts.TryGetValue(issue.Kind, out int previous) ? previous + 1 : 1;
        _ignoreCounts[issue.Kind] = count;
        Show(null);
        if (count >= 3)
        {
            _ignoreCounts[issue.Kind] = 0;
            if (_askToDisable(issue.Kind))
            {
                _disableKind(issue.Kind);
            }
        }
    }
}

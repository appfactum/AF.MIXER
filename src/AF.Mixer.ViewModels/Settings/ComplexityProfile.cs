using CommunityToolkit.Mvvm.ComponentModel;

namespace AF.Mixer.ViewModels.Settings;

/// <summary>
/// Bedienstufe eines Bereichs mit fertigen Abfragen für die Oberfläche (Einstieg größer und mit Hilfen,
/// Standard aufgeräumt, Experte dicht mit allen Werkzeugen und Zahlenwerten).
/// </summary>
public sealed class AreaLevel : ObservableObject
{
    private ComplexityLevel _level = ComplexityLevel.Standard;

    internal AreaLevel(UiArea area) => Area = area;

    /// <summary>Bereich.</summary>
    public UiArea Area { get; }

    /// <summary>Stufe.</summary>
    public ComplexityLevel Level
    {
        get => _level;
        internal set
        {
            if (SetProperty(ref _level, value))
            {
                OnPropertyChanged(nameof(IsBeginner));
                OnPropertyChanged(nameof(IsStandard));
                OnPropertyChanged(nameof(IsExpert));
                OnPropertyChanged(nameof(IsAtLeastStandard));
                OnPropertyChanged(nameof(IsAtMostStandard));
                OnPropertyChanged(nameof(LevelIndex));
            }
        }
    }

    /// <summary>Einstieg.</summary>
    public bool IsBeginner => _level == ComplexityLevel.Beginner;

    /// <summary>Standard.</summary>
    public bool IsStandard => _level == ComplexityLevel.Standard;

    /// <summary>Experte.</summary>
    public bool IsExpert => _level == ComplexityLevel.Expert;

    /// <summary>Standard oder Experte.</summary>
    public bool IsAtLeastStandard => _level != ComplexityLevel.Beginner;

    /// <summary>Einstieg oder Standard.</summary>
    public bool IsAtMostStandard => _level != ComplexityLevel.Expert;

    /// <summary>0 = Einstieg, 1 = Standard, 2 = Experte (für Segmentschalter in den Einstellungen).</summary>
    public int LevelIndex
    {
        get => (int)_level;
        set => Changed?.Invoke(this, (ComplexityLevel)Math.Clamp(value, 0, 2));
    }

    internal event EventHandler<ComplexityLevel>? Changed;
}

/// <summary>
/// Bedienstufen aller Bereiche. Der Schalter in der Kopfzeile setzt alle Bereiche; sind die Bereiche
/// unterschiedlich eingestellt, ist <see cref="UniformLevel"/> null und der Schalter zeigt „Individuell“.
/// </summary>
public sealed class ComplexityProfile : ObservableObject
{
    private readonly Dictionary<UiArea, AreaLevel> _areas;

    /// <summary>Erzeugt das Profil (alle Bereiche Standard).</summary>
    public ComplexityProfile()
    {
        _areas = Enum.GetValues<UiArea>().ToDictionary(area => area, area => new AreaLevel(area));
        foreach (AreaLevel areaLevel in _areas.Values)
        {
            areaLevel.Changed += (_, level) => SetLevel(areaLevel.Area, level);
        }
    }

    /// <summary>Wird nach jeder Änderung ausgelöst (Speichern, Menü, Layout).</summary>
    public event EventHandler? LevelsChanged;

    /// <summary>Spuren, Kopfzeile, linke Seite.</summary>
    public AreaLevel Arrangement => _areas[UiArea.Arrangement];

    /// <summary>Mixer.</summary>
    public AreaLevel Mixer => _areas[UiArea.Mixer];

    /// <summary>Piano-Roll und Geräte-Kette.</summary>
    public AreaLevel Editor => _areas[UiArea.Editor];

    /// <summary>Automation.</summary>
    public AreaLevel Automation => _areas[UiArea.Automation];

    /// <summary>Browser.</summary>
    public AreaLevel Browser => _areas[UiArea.Browser];

    /// <summary>Hinweise.</summary>
    public AreaLevel Hints => _areas[UiArea.Hints];

    /// <summary>Alle Bereiche in fester Reihenfolge.</summary>
    public IReadOnlyList<AreaLevel> Areas => [.. Enum.GetValues<UiArea>().Select(area => _areas[area])];

    /// <summary>Gemeinsame Stufe aller Bereiche; null bei unterschiedlichen Stufen („Individuell“).</summary>
    public ComplexityLevel? UniformLevel
    {
        get
        {
            ComplexityLevel firstLevel = _areas[UiArea.Arrangement].Level;
            return _areas.Values.All(areaLevel => areaLevel.Level == firstLevel) ? firstLevel : null;
        }
    }

    /// <summary>True bei unterschiedlichen Stufen.</summary>
    public bool IsIndividual => UniformLevel is null;

    /// <summary>Stufe eines Bereichs.</summary>
    public ComplexityLevel LevelOf(UiArea area) => _areas[area].Level;

    /// <summary>Setzt die Stufe eines Bereichs.</summary>
    public void SetLevel(UiArea area, ComplexityLevel level)
    {
        if (_areas[area].Level == level)
        {
            return;
        }

        _areas[area].Level = level;
        RaiseChanged();
    }

    /// <summary>Setzt alle Bereiche (Schalter in der Kopfzeile).</summary>
    public void SetAll(ComplexityLevel level)
    {
        bool hasChanged = false;
        foreach (AreaLevel areaLevel in _areas.Values)
        {
            hasChanged |= areaLevel.Level != level;
            areaLevel.Level = level;
        }

        if (hasChanged)
        {
            RaiseChanged();
        }
    }

    /// <summary>Übernimmt die gespeicherten Stufen.</summary>
    public void LoadFrom(AppSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        foreach (AreaLevel areaLevel in _areas.Values)
        {
            areaLevel.Level = settings.LevelFor(areaLevel.Area);
        }

        RaiseChanged();
    }

    /// <summary>Schreibt die Stufen in die Einstellungen.</summary>
    public void SaveTo(AppSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        settings.AreaLevels = _areas.ToDictionary(entry => entry.Key, entry => entry.Value.Level);
    }

    private void RaiseChanged()
    {
        OnPropertyChanged(nameof(UniformLevel));
        OnPropertyChanged(nameof(IsIndividual));
        LevelsChanged?.Invoke(this, EventArgs.Empty);
    }
}

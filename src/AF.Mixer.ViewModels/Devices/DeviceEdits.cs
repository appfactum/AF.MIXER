using AF.Mixer.Model;
using AF.Mixer.ViewModels.Editing;

namespace AF.Mixer.ViewModels.Devices;

/// <summary>
/// Rückgängig machbare Änderung eines Effekt-Parameters. Aufeinanderfolgende Änderungen desselben Parameters
/// innerhalb kurzer Zeit (eine Reglerbewegung) verschmelzen zu einem Schritt.
/// </summary>
public sealed class EffectParameterEdit : IMergeableEdit
{
    private static readonly TimeSpan MergeWindow = TimeSpan.FromSeconds(1.5);

    private readonly EffectDefinition _effectDefinition;
    private readonly string _parameterIdentifier;
    private readonly double _valueBefore;
    private readonly Action<EffectDefinition, string, double> _applyValue;
    private double _valueAfter;
    private DateTime _lastChangeTime;

    /// <summary>Erzeugt den Schritt (die Änderung ist bereits ausgeführt).</summary>
    public EffectParameterEdit(EffectDefinition effectDefinition, string parameterIdentifier, double valueBefore, double valueAfter, Action<EffectDefinition, string, double> applyValue)
    {
        _effectDefinition = effectDefinition;
        _parameterIdentifier = parameterIdentifier;
        _valueBefore = valueBefore;
        _valueAfter = valueAfter;
        _applyValue = applyValue;
        _lastChangeTime = DateTime.UtcNow;
    }

    /// <inheritdoc />
    public string DescriptionKey => "Edit_EffectParameter";

    /// <inheritdoc />
    public void Undo() => _applyValue(_effectDefinition, _parameterIdentifier, _valueBefore);

    /// <inheritdoc />
    public void Redo() => _applyValue(_effectDefinition, _parameterIdentifier, _valueAfter);

    /// <inheritdoc />
    public bool TryMerge(IUndoableEdit followingEdit)
    {
        if (followingEdit is not EffectParameterEdit followingParameterEdit
            || !ReferenceEquals(followingParameterEdit._effectDefinition, _effectDefinition)
            || followingParameterEdit._parameterIdentifier != _parameterIdentifier
            || followingParameterEdit._lastChangeTime - _lastChangeTime > MergeWindow)
        {
            return false;
        }

        _valueAfter = followingParameterEdit._valueAfter;
        _lastChangeTime = followingParameterEdit._lastChangeTime;
        return true;
    }
}

/// <summary>
/// Rückgängig machbare Änderung der Kettenstruktur (Hinzufügen, Entfernen, Verschieben). Die Momentaufnahmen
/// enthalten dieselben Definitionsobjekte, damit Parameter-Schritte im Verlauf gültig bleiben.
/// </summary>
public sealed class EffectChainEdit : IUndoableEdit
{
    private readonly List<EffectDefinition> _chainDefinitions;
    private readonly EffectDefinition[] _chainBefore;
    private readonly EffectDefinition[] _chainAfter;
    private readonly Action<List<EffectDefinition>> _chainChanged;

    /// <summary>Erzeugt den Schritt.</summary>
    /// <param name="chainDefinitions">Die bearbeitete Liste im Projekt.</param>
    /// <param name="chainBefore">Reihenfolge vor der Änderung.</param>
    /// <param name="chainAfter">Reihenfolge nach der Änderung.</param>
    /// <param name="chainChanged">Übernimmt die Kette in Engine und Oberfläche.</param>
    /// <param name="descriptionKey">Beschreibung.</param>
    public EffectChainEdit(List<EffectDefinition> chainDefinitions, EffectDefinition[] chainBefore, EffectDefinition[] chainAfter, Action<List<EffectDefinition>> chainChanged, string descriptionKey)
    {
        _chainDefinitions = chainDefinitions;
        _chainBefore = chainBefore;
        _chainAfter = chainAfter;
        _chainChanged = chainChanged;
        DescriptionKey = descriptionKey;
    }

    /// <inheritdoc />
    public string DescriptionKey { get; }

    /// <inheritdoc />
    public void Undo() => Restore(_chainBefore);

    /// <inheritdoc />
    public void Redo() => Restore(_chainAfter);

    private void Restore(EffectDefinition[] order)
    {
        _chainDefinitions.Clear();
        _chainDefinitions.AddRange(order);
        _chainChanged(_chainDefinitions);
    }
}

/// <summary>Rückgängig machbares Laden eines Effekt-Presets (alle Parameter auf einmal).</summary>
public sealed class EffectPresetEdit : IUndoableEdit
{
    private readonly EffectDefinition _effectDefinition;
    private readonly Dictionary<string, double> _valuesBefore;
    private readonly Dictionary<string, double> _valuesAfter;
    private readonly Action<EffectDefinition, IReadOnlyDictionary<string, double>> _applyValues;

    /// <summary>Erzeugt den Schritt.</summary>
    public EffectPresetEdit(EffectDefinition effectDefinition, Dictionary<string, double> valuesBefore, Dictionary<string, double> valuesAfter, Action<EffectDefinition, IReadOnlyDictionary<string, double>> applyValues)
    {
        _effectDefinition = effectDefinition;
        _valuesBefore = valuesBefore;
        _valuesAfter = valuesAfter;
        _applyValues = applyValues;
    }

    /// <inheritdoc />
    public string DescriptionKey => "Edit_EffectPreset";

    /// <inheritdoc />
    public void Undo() => _applyValues(_effectDefinition, _valuesBefore);

    /// <inheritdoc />
    public void Redo() => _applyValues(_effectDefinition, _valuesAfter);
}

/// <summary>
/// Mehrere Werte eines Effekts zugleich, z. B. Frequenz und Resonanz beim Ziehen eines Griffs im Bild der Karte.
/// Ein Zug mit denselben Parametern verschmilzt zu einem Rückgängig-Schritt.
/// </summary>
public sealed class EffectParametersEdit : IMergeableEdit
{
    private static readonly TimeSpan MergeWindow = TimeSpan.FromSeconds(1.5);

    private readonly EffectDefinition _effectDefinition;
    private readonly Dictionary<string, double> _valuesBefore;
    private readonly Action<EffectDefinition, string, double> _applyValue;
    private Dictionary<string, double> _valuesAfter;
    private DateTime _lastChangeTime;

    /// <summary>Erzeugt den Schritt (die Änderung ist bereits ausgeführt).</summary>
    public EffectParametersEdit(EffectDefinition effectDefinition, Dictionary<string, double> valuesBefore, Dictionary<string, double> valuesAfter,
        Action<EffectDefinition, string, double> applyValue)
    {
        _effectDefinition = effectDefinition;
        _valuesBefore = valuesBefore;
        _valuesAfter = valuesAfter;
        _applyValue = applyValue;
        _lastChangeTime = DateTime.UtcNow;
    }

    /// <inheritdoc />
    public string DescriptionKey => "Edit_EffectParameter";

    /// <inheritdoc />
    public void Undo()
    {
        foreach ((string identifier, double value) in _valuesBefore)
        {
            _applyValue(_effectDefinition, identifier, value);
        }
    }

    /// <inheritdoc />
    public void Redo()
    {
        foreach ((string identifier, double value) in _valuesAfter)
        {
            _applyValue(_effectDefinition, identifier, value);
        }
    }

    /// <inheritdoc />
    public bool TryMerge(IUndoableEdit followingEdit)
    {
        if (followingEdit is not EffectParametersEdit following
            || !ReferenceEquals(following._effectDefinition, _effectDefinition)
            || !following._valuesAfter.Keys.ToHashSet(StringComparer.Ordinal).SetEquals(_valuesAfter.Keys)
            || following._lastChangeTime - _lastChangeTime > MergeWindow)
        {
            return false;
        }

        _valuesAfter = following._valuesAfter;
        _lastChangeTime = following._lastChangeTime;
        return true;
    }
}

/// <summary>Rückgängig machbare Änderung eines Werts (Arpeggiator, Send, Return-Bus); Reglerbewegungen verschmelzen.</summary>
/// <typeparam name="TValue">Art des Werts.</typeparam>
public sealed class ValueEdit<TValue> : IMergeableEdit
{
    private static readonly TimeSpan MergeWindow = TimeSpan.FromSeconds(1.5);

    private readonly object _target;
    private readonly string _propertyIdentifier;
    private readonly TValue _valueBefore;
    private readonly Action<TValue> _applyValue;
    private TValue _valueAfter;
    private DateTime _lastChangeTime;

    /// <summary>Erzeugt den Schritt (die Änderung ist bereits ausgeführt).</summary>
    /// <param name="target">Bearbeitetes Objekt (zum Verschmelzen).</param>
    /// <param name="propertyIdentifier">Bearbeitete Eigenschaft (zum Verschmelzen).</param>
    /// <param name="valueBefore">Wert vorher.</param>
    /// <param name="valueAfter">Wert nachher.</param>
    /// <param name="applyValue">Setzt einen Wert.</param>
    /// <param name="descriptionKey">Beschreibung.</param>
    public ValueEdit(object target, string propertyIdentifier, TValue valueBefore, TValue valueAfter, Action<TValue> applyValue, string descriptionKey)
    {
        _target = target;
        _propertyIdentifier = propertyIdentifier;
        _valueBefore = valueBefore;
        _valueAfter = valueAfter;
        _applyValue = applyValue;
        DescriptionKey = descriptionKey;
        _lastChangeTime = DateTime.UtcNow;
    }

    /// <inheritdoc />
    public string DescriptionKey { get; }

    /// <inheritdoc />
    public void Undo() => _applyValue(_valueBefore);

    /// <inheritdoc />
    public void Redo() => _applyValue(_valueAfter);

    /// <inheritdoc />
    public bool TryMerge(IUndoableEdit followingEdit)
    {
        if (followingEdit is not ValueEdit<TValue> followingValueEdit
            || !ReferenceEquals(followingValueEdit._target, _target)
            || followingValueEdit._propertyIdentifier != _propertyIdentifier
            || followingValueEdit._lastChangeTime - _lastChangeTime > MergeWindow)
        {
            return false;
        }

        _valueAfter = followingValueEdit._valueAfter;
        _lastChangeTime = followingValueEdit._lastChangeTime;
        return true;
    }
}

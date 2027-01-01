using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Diagnostics;
using Avalonia.Markup.Xaml.MarkupExtensions;
using System.Windows.Media;

namespace AF.Mixer.Wpf;

/// <summary>
/// Wertet die Auslöser eines Elements aus. Bei mehreren zutreffenden gewinnt der letzte, wie in WPF; fällt er weg,
/// gilt wieder der Wert davor. Gerechnet wird nur, wenn sich eine Bedingung ändert.
/// </summary>
internal sealed class TriggerEngine : IDisposable
{
    // Eigenschaften, die Auslöser am Element selbst schon gesetzt haben (ihr Wert stammt also nicht aus der umgebenden Vorlage).
    private static readonly ConditionalWeakTable<AvaloniaObject, HashSet<AvaloniaProperty>> s_ownValues = [];

    private readonly StyledElement _root;
    private readonly StyledElement _source;
    private readonly TriggerCollection _collection;
    private readonly TriggerScope _scope;
    private readonly List<TriggerBase> _triggers;
    private readonly bool[] _isActive;
    private readonly List<ConditionWatch> _watches = [];
    private readonly Dictionary<(AvaloniaObject Target, AvaloniaProperty Property), AppliedValue> _applied = [];
    private readonly HashSet<AvaloniaObject> _observed = [];
    private List<RunningPulse>? _pulses;
    private bool _isStarting = true;
    private bool _isEvaluating;
    private bool _isDirty;

    /// <summary>Beginnt mit der Auswertung.</summary>
    /// <param name="root">Element, an dem die Auslöser hängen.</param>
    /// <param name="source">Element, dessen Eigenschaften gelten (bei Vorlagen das Steuerelement).</param>
    /// <param name="collection">Auslöser.</param>
    /// <param name="scope">Herkunft.</param>
    internal TriggerEngine(StyledElement root, StyledElement source, TriggerCollection collection, TriggerScope scope)
    {
        _root = root;
        _source = source;
        _collection = collection;
        _scope = scope;
        _triggers = collection.Flatten();
        _isActive = new bool[_triggers.Count];
        for (int triggerIndex = 0; triggerIndex < _triggers.Count; triggerIndex++)
        {
            foreach (Condition condition in _triggers[triggerIndex].AllConditions)
            {
                _watches.Add(watch(condition, triggerIndex));
            }
        }

        _isStarting = false;
        evaluate();
    }

    /// <summary>Nimmt alle Werte zurück und hört auf zu beobachten.</summary>
    public void Dispose()
    {
        foreach (AvaloniaObject observed in _observed)
        {
            observed.PropertyChanged -= onPropertyChanged;
        }

        foreach (ConditionWatch conditionWatch in _watches)
        {
            conditionWatch.Binding?.Dispose();
        }

        foreach (AppliedValue applied in _applied.Values)
        {
            applied.Handle?.Dispose();
        }

        _applied.Clear();
        _pulses?.ForEach(pulse => pulse.Dispose());
        _pulses = null;
    }

    private ConditionWatch watch(Condition condition, int triggerIndex)
    {
        if (condition.Binding is { } binding)
        {
            AttachedProperty<object?> slot = BindingSlots.Rent(_source);
            observe(_source);
            return new ConditionWatch(triggerIndex, condition, _source, slot, _source.Bind(slot, binding));
        }

        AvaloniaObject element = condition.SourceName is { Length: > 0 } sourceName ? findTarget(sourceName) : _source;
        observe(element);
        return new ConditionWatch(triggerIndex, condition, element, condition.Property as AvaloniaProperty ?? PropertyLookup.Find(element.GetType(), (string)condition.Property!), null);
    }

    private void observe(AvaloniaObject element)
    {
        if (_observed.Add(element))
        {
            element.PropertyChanged += onPropertyChanged;
        }
    }

    private void onPropertyChanged(object? sender, AvaloniaPropertyChangedEventArgs change)
    {
        if (_isStarting)
        {
            return;
        }

        foreach (ConditionWatch conditionWatch in _watches)
        {
            if (conditionWatch.Property == change.Property && ReferenceEquals(conditionWatch.Element, sender))
            {
                evaluate();
                return;
            }
        }
    }

    private void evaluate()
    {
        // Ein gesetzter Wert kann selbst eine Bedingung ändern: dann danach noch einmal, statt ineinander.
        if (_isEvaluating)
        {
            _isDirty = true;
            return;
        }

        _isEvaluating = true;
        try
        {
            int remainingRounds = 8;
            do
            {
                _isDirty = false;
                if (updateActive())
                {
                    applyWinners();
                    updatePulses();
                }
            }
            while (_isDirty && --remainingRounds > 0);
        }
        finally
        {
            _isEvaluating = false;
        }
    }

    private bool updateActive()
    {
        Span<bool> isActive = stackalloc bool[_isActive.Length];
        isActive.Fill(true);
        foreach (ConditionWatch conditionWatch in _watches)
        {
            if (isActive[conditionWatch.TriggerIndex]
                && !ValueText.Matches(conditionWatch.Element.GetValue(conditionWatch.Property), conditionWatch.Condition.Value))
            {
                isActive[conditionWatch.TriggerIndex] = false;
            }
        }

        if (isActive.SequenceEqual(_isActive))
        {
            return false;
        }

        isActive.CopyTo(_isActive);
        return true;
    }

    private void applyWinners()
    {
        Dictionary<(AvaloniaObject, AvaloniaProperty), (Setter Setter, object? Value)> winners = [];
        for (int triggerIndex = 0; triggerIndex < _triggers.Count; triggerIndex++)
        {
            if (!_isActive[triggerIndex])
            {
                continue;
            }

            foreach (Setter setter in _triggers[triggerIndex].Setters)
            {
                AvaloniaObject target = targetOf(setter.TargetName);
                (AvaloniaProperty property, object? value) = setter.Resolve(target);
                winners[(target, property)] = (setter, value);
            }
        }

        List<(AvaloniaObject, AvaloniaProperty)>? obsolete = null;
        foreach ((var slot, AppliedValue applied) in _applied)
        {
            if (!winners.TryGetValue(slot, out var winner) || winner.Setter != applied.Setter)
            {
                (obsolete ??= []).Add(slot);
            }
        }

        // Erst die neuen Werte, dann die alten weg: so gibt es dazwischen keinen dritten.
        List<IDisposable?>? oldHandles = null;
        if (obsolete is not null)
        {
            oldHandles = new List<IDisposable?>(obsolete.Count);
            foreach (var slot in obsolete)
            {
                _applied.Remove(slot, out AppliedValue applied);
                if (winners.ContainsKey(slot))
                {
                    applied.Handle?.Dispose();
                }
                else
                {
                    oldHandles.Add(applied.Handle);
                }
            }
        }

        foreach (((AvaloniaObject target, AvaloniaProperty property) slot, (Setter setter, object? value)) in winners)
        {
            if (!_applied.ContainsKey(slot))
            {
                _applied[slot] = new AppliedValue(setter, apply(slot.target, slot.property, value));
            }
        }

        oldHandles?.ForEach(handle => handle?.Dispose());
    }

    private IDisposable? apply(AvaloniaObject target, AvaloniaProperty property, object? value)
    {
        BindingPriority priority = _scope switch
        {
            TriggerScope.Style => BindingPriority.StyleTrigger,
            TriggerScope.Template => ReferenceEquals(target, _source) ? BindingPriority.Template : BindingPriority.StyleTrigger,
            _ => BindingPriority.Animation,
        };
        if (ReferenceEquals(target, _source) && _scope != TriggerScope.Data && !property.IsDirect)
        {
            // Was die umgebende Vorlage am Element selbst festlegt, geht in WPF vor den Auslösern seines Stils und seiner
            // eigenen Vorlage. In Avalonia hätte beides denselben oder einen niedrigeren Rang.
            HashSet<AvaloniaProperty> own = s_ownValues.GetOrCreateValue(target);
            if (!own.Contains(property) && target.GetDiagnostic(property).Priority == BindingPriority.Template)
            {
                return null;
            }

            own.Add(property);
        }

        switch (value)
        {
            case DynamicResourceExtension dynamicResource:
                StyledElement host = target as StyledElement ?? _root;
                return target.Bind(property, ((IResourceHost)host).GetResourceObservable(dynamicResource.ResourceKey!, null), priority);
            case ReflectionBinding reflectionBinding:
                reflectionBinding.Priority = priority;
                return target.Bind(property, reflectionBinding);
            case MultiBinding multiBinding:
                multiBinding.Priority = priority;
                return target.Bind(property, multiBinding);
            case BindingBase binding:
                return target.Bind(property, binding);
            default:
                IDisposable? handle = target.SetValue(property, value, priority);
                return handle ?? (property.IsDirect ? new DirectValue(target, property) : null);
        }
    }

    private void updatePulses()
    {
        _pulses?.ForEach(pulse => pulse.Dispose());
        _pulses = null;
        for (int triggerIndex = 0; triggerIndex < _triggers.Count; triggerIndex++)
        {
            if (_isActive[triggerIndex])
            {
                foreach (Pulse pulse in _triggers[triggerIndex].Pulses)
                {
                    AvaloniaObject target = targetOf(pulse.TargetName);
                    if (pulse.Property == "RenderTransform.X")
                    {
                        (_pulses ??= []).Add(new RunningPulse(pulse, (AvaloniaObject)((Visual)target).RenderTransform!, Avalonia.Media.TranslateTransform.XProperty, _root));
                        continue;
                    }

                    (_pulses ??= []).Add(new RunningPulse(pulse, target, PropertyLookup.Find(target.GetType(), pulse.Property), _root));
                }
            }
        }
    }

    private AvaloniaObject targetOf(string? targetName) => targetName is { Length: > 0 } ? findTarget(targetName) : _source;

    private AvaloniaObject findTarget(string name)
        => _collection.Names?.Find(name) as AvaloniaObject
            ?? throw new InvalidOperationException($"Das Element „{name}“ gibt es in der Vorlage von {_source.GetType().Name} nicht.");

    private readonly record struct ConditionWatch(int TriggerIndex, Condition Condition, AvaloniaObject Element, AvaloniaProperty Property, IDisposable? Binding);

    private readonly record struct AppliedValue(Setter Setter, IDisposable? Handle);

    private sealed class DirectValue(AvaloniaObject target, AvaloniaProperty property) : IDisposable
    {
        public void Dispose() => target.ClearValue(property);
    }

    /// <summary>Laufende Bewegung; ruht, solange das Element nicht zu sehen ist.</summary>
    private sealed class RunningPulse : IDisposable
    {
        private readonly Pulse _pulse;
        private readonly AvaloniaObject _target;
        private readonly AvaloniaProperty _property;
        private readonly StyledElement _root;
        private readonly long _startTicks = Stopwatch.GetTimestamp();
        private IDisposable? _value;

        internal RunningPulse(Pulse pulse, AvaloniaObject target, AvaloniaProperty property, StyledElement root)
        {
            _pulse = pulse;
            _target = target;
            _property = property;
            _root = root;
            CompositionTarget.Rendering += onRendering;
        }

        public void Dispose()
        {
            CompositionTarget.Rendering -= onRendering;
            _value?.Dispose();
        }

        private void onRendering(object? sender, EventArgs eventArguments)
        {
            if (_root is Visual { IsEffectivelyVisible: false })
            {
                return;
            }

            IDisposable? previous = _value;
            _value = _target.SetValue(_property, _pulse.ValueAt(Stopwatch.GetElapsedTime(_startTicks)), BindingPriority.Animation);
            previous?.Dispose();
        }
    }
}

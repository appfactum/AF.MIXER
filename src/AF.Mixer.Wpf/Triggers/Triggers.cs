using Avalonia;

namespace AF.Mixer.Wpf;

/// <summary>Angehängte Eigenschaften, mit denen Stile und Vorlagen ihre Auslöser an ein Element hängen.</summary>
public static class Triggers
{
    /// <summary>Auslöser eines Stils (<c>Style.Triggers</c>).</summary>
    public static readonly AttachedProperty<TriggerCollection?> StyleProperty = AvaloniaProperty.RegisterAttached<StyledElement, TriggerCollection?>("Style", typeof(Triggers));

    /// <summary>Auslöser einer Steuerelement-Vorlage (<c>ControlTemplate.Triggers</c>), am obersten Element der Vorlage.</summary>
    public static readonly AttachedProperty<TriggerCollection?> TemplateProperty = AvaloniaProperty.RegisterAttached<StyledElement, TriggerCollection?>("Template", typeof(Triggers));

    /// <summary>Auslöser einer Datenvorlage (<c>DataTemplate.Triggers</c>), am obersten Element der Vorlage.</summary>
    public static readonly AttachedProperty<TriggerCollection?> DataProperty = AvaloniaProperty.RegisterAttached<StyledElement, TriggerCollection?>("Data", typeof(Triggers));

    private static readonly AttachedProperty<TriggerEngine?> s_styleEngineProperty = AvaloniaProperty.RegisterAttached<StyledElement, TriggerEngine?>("StyleEngine", typeof(Triggers));

    static Triggers()
    {
        StyleProperty.Changed.AddClassHandler<StyledElement>((element, _) =>
        {
            element.GetValue(s_styleEngineProperty)?.Dispose();
            TriggerCollection? triggers = element.GetValue(StyleProperty);
            element.SetValue(s_styleEngineProperty, triggers is null ? null : new TriggerEngine(element, element, triggers, TriggerScope.Style));
        });
        TemplateProperty.Changed.AddClassHandler<StyledElement>((element, _) => startWhenBuilt(element, TemplateProperty, TriggerScope.Template));
        DataProperty.Changed.AddClassHandler<StyledElement>((element, _) => startWhenBuilt(element, DataProperty, TriggerScope.Data));
    }

    /// <summary>Liest <see cref="StyleProperty"/>.</summary>
    public static TriggerCollection? GetStyle(StyledElement element) => element.GetValue(StyleProperty);

    /// <summary>Setzt <see cref="StyleProperty"/>.</summary>
    public static void SetStyle(StyledElement element, TriggerCollection? value) => element.SetValue(StyleProperty, value);

    /// <summary>Liest <see cref="TemplateProperty"/>.</summary>
    public static TriggerCollection? GetTemplate(StyledElement element) => element.GetValue(TemplateProperty);

    /// <summary>Setzt <see cref="TemplateProperty"/>.</summary>
    public static void SetTemplate(StyledElement element, TriggerCollection? value) => element.SetValue(TemplateProperty, value);

    /// <summary>Liest <see cref="DataProperty"/>.</summary>
    public static TriggerCollection? GetData(StyledElement element) => element.GetValue(DataProperty);

    /// <summary>Setzt <see cref="DataProperty"/>.</summary>
    public static void SetData(StyledElement element, TriggerCollection? value) => element.SetValue(DataProperty, value);

    // Beim Setzen entsteht die Vorlage gerade erst: Ihre Kinder gibt es noch nicht.
    private static void startWhenBuilt(StyledElement root, AttachedProperty<TriggerCollection?> property, TriggerScope scope)
    {
        if (root.GetValue(property) is not { } triggers)
        {
            return;
        }

        bool isStarted = false;
        void Start()
        {
            if (!isStarted)
            {
                isStarted = true;
                StyledElement source = scope == TriggerScope.Template ? root.TemplatedParent as StyledElement ?? root : root;
                _ = new TriggerEngine(root, source, triggers, scope);
            }
        }

        if (root.IsInitialized)
        {
            Start();
        }
        else
        {
            root.Initialized += (_, _) => Start();
        }
    }
}

/// <summary>Herkunft der Auslöser; sie bestimmt den Rang ihrer Werte.</summary>
internal enum TriggerScope
{
    /// <summary>Stil.</summary>
    Style,

    /// <summary>Steuerelement-Vorlage.</summary>
    Template,

    /// <summary>Datenvorlage.</summary>
    Data,
}

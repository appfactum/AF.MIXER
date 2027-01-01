using Avalonia.Controls;
using Avalonia.Styling;

namespace AF.Mixer.Wpf;

/// <summary>
/// Blick auf ein gemeinsames Wörterbuch. In WPF darf dasselbe Wörterbuch in beliebig vielen Elementen liegen, in
/// Avalonia nur in einem; jedes Element bekommt deshalb einen eigenen, leichten Blick darauf.
/// </summary>
/// <param name="source">Gemeinsames Wörterbuch.</param>
public sealed class SharedResources(IResourceProvider source) : ResourceProvider
{
    private static readonly List<WeakReference<SharedResources>> s_views = [];

    /// <summary>Gemeinsames Wörterbuch.</summary>
    public IResourceProvider Source { get; } = source;

    /// <inheritdoc />
    public override bool HasResources => true;

    /// <summary>Meldet allen Elementen, dass sich das gemeinsame Wörterbuch geändert hat.</summary>
    public static void NotifyChanged(IResourceProvider changedSource)
    {
        for (int viewIndex = s_views.Count - 1; viewIndex >= 0; viewIndex--)
        {
            if (!s_views[viewIndex].TryGetTarget(out SharedResources? view))
            {
                s_views.RemoveAt(viewIndex);
            }
            else if (ReferenceEquals(view.Source, changedSource))
            {
                view.RaiseResourcesChanged();
            }
        }
    }

    /// <inheritdoc />
    public override bool TryGetResource(object key, ThemeVariant? theme, out object? value) => Source.TryGetResource(key, theme, out value);

    /// <inheritdoc />
    protected override void OnAddOwner(IResourceHost owner)
    {
        base.OnAddOwner(owner);
        s_views.Add(new WeakReference<SharedResources>(this));
    }
}

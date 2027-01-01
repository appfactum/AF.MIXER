using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace AF.Mixer.Wpf;

/// <summary>
/// Beschneidet Kinder auf den Platz, den sie bekommen haben. WPF tut das bei jedem Element von selbst; in Avalonia
/// ragt ein Kind mit fester Größe über zu kleinen Platz hinaus und liegt dann über seinen Nachbarn.
/// </summary>
internal static class SlotClipping
{
    private const double Tolerance = 0.5;

    private static readonly AttachedProperty<bool> s_hasSlotClipProperty = AvaloniaProperty.RegisterAttached<Control, bool>("HasSlotClip", typeof(SlotClipping));

    /// <summary>Beschneidet alle Kinder, die nicht auf ihren Platz passen.</summary>
    internal static void Apply(Controls children)
    {
        foreach (Control child in children)
        {
            if (child.IsVisible && PreviousArrange(child) is Rect slot)
            {
                apply(child, slot);
            }
        }
    }

    private static void apply(Control child, Rect slot)
    {
        Rect available = slot.Deflate(child.Margin);
        Rect bounds = child.Bounds;
        bool isTooLarge = bounds.Width > Math.Max(0.0, available.Width) + Tolerance || bounds.Height > Math.Max(0.0, available.Height) + Tolerance
            || (!child.ClipToBounds && hasOverflowingContent(child, bounds.Size));
        if (isTooLarge)
        {
            // Ohne Platz ist nichts zu sehen; eine leere Form beschnitte in Avalonia gar nicht.
            child.Clip = slot.Width <= 0.0 || slot.Height <= 0.0
                ? new RectangleGeometry(new Rect(-100_000.0, -100_000.0, 1.0, 1.0))
                : new RectangleGeometry(new Rect(slot.X - bounds.X, slot.Y - bounds.Y, slot.Width, slot.Height));
            child.SetValue(s_hasSlotClipProperty, true);
        }
        else if (child.GetValue(s_hasSlotClipProperty))
        {
            child.ClearValue(Visual.ClipProperty);
            child.ClearValue(s_hasSlotClipProperty);
        }
    }

    // Ein Stapel meldet in Avalonia nur den Platz, den er bekommen hat; was nicht passt, ragt trotzdem heraus.
    private static bool hasOverflowingContent(Control element, Size size)
    {
        if (element is Decorator { Child: Control content })
        {
            return isOverflowing(content, size);
        }

        if (element is Panel and not Canvas)
        {
            foreach (Control child in ((Panel)element).Children)
            {
                if (child.IsVisible && isOverflowing(child, size))
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static bool isOverflowing(Control content, Size size)
    {
        Rect bounds = content.Bounds;
        return bounds.Bottom > size.Height + Tolerance || bounds.Right > size.Width + Tolerance
            || (content is StackPanel or Grid or DockPanel && !content.ClipToBounds && hasOverflowingContent(content, bounds.Size));
    }

    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "get_PreviousArrange")]
    private static extern Rect? PreviousArrange(Layoutable element);
}

/// <summary>Raster, das zu große Kinder auf ihre Zelle beschneidet.</summary>
public class WpfGrid : Grid
{
    /// <inheritdoc />
    protected override Type StyleKeyOverride => typeof(Grid);

    /// <inheritdoc />
    protected override Size ArrangeOverride(Size arrangeSize)
    {
        Size size = base.ArrangeOverride(arrangeSize);
        SlotClipping.Apply(Children);
        return size;
    }
}

/// <summary>Anordnung an den Rändern, die zu große Kinder auf ihren Platz beschneidet.</summary>
public class WpfDockPanel : DockPanel
{
    /// <inheritdoc />
    protected override Type StyleKeyOverride => typeof(DockPanel);

    /// <inheritdoc />
    protected override Size ArrangeOverride(Size arrangeSize)
    {
        Size size = base.ArrangeOverride(arrangeSize);
        SlotClipping.Apply(Children);
        return size;
    }
}

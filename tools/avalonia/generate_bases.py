#!/usr/bin/env python3
"""Erzeugt Elements/WpfElements.g.cs: dieselben WPF-Methoden (OnRender, OnMouse…) an jeder Grundklasse von Avalonia.

C# kennt keine Mehrfachvererbung; der gleiche Rumpf steht deshalb je Grundklasse einmal in der erzeugten Datei.
"""
from pathlib import Path

BASES = {
    "WpfElement": ("Avalonia.Controls.Control", "Selbst gezeichnetes Element (in WPF: FrameworkElement).", ""),
    "WpfControl": ("Avalonia.Controls.Primitives.TemplatedControl", "Element mit Vorlage (in WPF: Control).", ""),
    "WpfRangeBase": ("Avalonia.Controls.Primitives.RangeBase", "Regler mit Wert, Minimum und Maximum (in WPF: RangeBase).", "range"),
    "WpfPanel": ("Avalonia.Controls.Panel", "Anordnung mehrerer Kinder (in WPF: Panel).", "panel"),
    "WpfDecorator": ("Avalonia.Controls.Decorator", "Rahmen um ein Kind (in WPF: Decorator).", ""),
    "WpfUserControl": ("Avalonia.Controls.UserControl", "Ansicht aus XAML (in WPF: UserControl).", ""),
}

MEMBERS = '''
    /// <summary>Breite nach dem Anordnen.</summary>
    public double ActualWidth => Bounds.Width;

    /// <summary>Höhe nach dem Anordnen.</summary>
    public double ActualHeight => Bounds.Height;

    /// <summary>Größe nach dem Anordnen.</summary>
    public Size RenderSize => Bounds.Size;

    /// <summary>True, wenn das Element angezeigt wird, samt seiner übergeordneten Elemente.</summary>
    public bool IsVisibleInTree => ((Visual)this).IsVisibleInTree;

    /// <summary>True, wenn dieses Element die Maus festhält.</summary>
    public bool IsMouseCaptured => ReferenceEquals(Mouse.Captured, this);

    /// <summary>True, wenn der Zeiger über dem Element steht.</summary>
    public bool IsMouseOver => IsPointerOver;

    /// <summary>True, wenn das Element selbst den Tastaturfokus hat.</summary>
    public bool IsKeyboardFocused => IsFocused;

    /// <summary>Kurzhinweis an der Maus.</summary>
    public object? ToolTip
    {
        get => Avalonia.Controls.ToolTip.GetTip(this);
        set => Avalonia.Controls.ToolTip.SetTip(this, value);
    }

    /// <summary>Sichtbarkeit.</summary>
    public Visibility Visibility
    {
        get => ((Visual)this).Visibility;
        set => ((Visual)this).Visibility = value;
    }

    /// <summary>Nimmt Gezogenes an.</summary>
    public bool AllowDrop
    {
        get => DragDrop.GetAllowDrop(this);
        set => DragDrop.SetAllowDrop(this, value);
    }

    /// <summary>Hält die Maus fest.</summary>
    public bool CaptureMouse() => ((Control)this).CaptureMouse();

    /// <summary>Gibt die Maus frei.</summary>
    public void ReleaseMouseCapture() => ((Control)this).ReleaseMouseCapture();

    /// <summary>Sucht eine Ressource; null, wenn es sie nicht gibt.</summary>
    public object? TryFindResource(object resourceKey) => ((StyledElement)this).TryFindResource(resourceKey);

    /// <summary>Sucht eine Ressource, die es geben muss.</summary>
    public object FindResource(object resourceKey) => ((StyledElement)this).FindResource(resourceKey);

    /// <summary>True, wenn das Element über <paramref name="descendant"/> liegt.</summary>
    public bool IsAncestorOf(Visual descendant) => ((Visual)this).IsAncestorOf(descendant);

    /// <summary>Beginnt eine Bewegung; null beendet die laufende.</summary>
    public void BeginAnimation(StyledProperty<double> property, DoubleAnimation? animation) => AnimationExtensions.BeginAnimation(this, property, animation);

    /// <summary>Folgt mit einer Eigenschaft einer Ressource.</summary>
    public void SetResourceReference(AvaloniaProperty property, object resourceKey) => ((Layoutable)this).SetResourceReference(property, resourceKey);
'''

RENDER = '''
    /// <inheritdoc />
    public sealed override void Render(AvaloniaContext context)
    {
        base.Render(context);
        using WpfContext drawingContext = WpfContext.Rent(context, this);
        OnRender(drawingContext);
    }
'''

BODY = '''
/// <summary>%(summary)s</summary>
public abstract class %(name)s : %(base)s, IWpfElement
{
    private bool _wasLeftPressed;
    private bool _wasRightPressed;
%(members)s%(render)s
    /// <summary>Zeichnet das Element.</summary>
    protected virtual void OnRender(WpfContext drawingContext)
    {
    }

    /// <summary>Linke Maustaste gedrückt.</summary>
    protected virtual void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
    }

    /// <summary>Linke Maustaste losgelassen.</summary>
    protected virtual void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
    }

    /// <summary>Rechte Maustaste gedrückt.</summary>
    protected virtual void OnMouseRightButtonDown(MouseButtonEventArgs e)
    {
    }

    /// <summary>Rechte Maustaste losgelassen.</summary>
    protected virtual void OnMouseRightButtonUp(MouseButtonEventArgs e)
    {
    }

    /// <summary>Maus bewegt.</summary>
    protected virtual void OnMouseMove(MouseEventArgs e)
    {
    }

    /// <summary>Mausrad gedreht.</summary>
    protected virtual void OnMouseWheel(MouseWheelEventArgs e)
    {
    }

    /// <summary>Der Zeiger kommt auf das Element.</summary>
    protected virtual void OnMouseEnter(MouseEventArgs e)
    {
    }

    /// <summary>Der Zeiger verlässt das Element.</summary>
    protected virtual void OnMouseLeave(MouseEventArgs e)
    {
    }

    /// <summary>Das Element hält die Maus nicht mehr fest.</summary>
    protected virtual void OnLostMouseCapture(RoutedEventArgs e)
    {
    }

    /// <summary>Das Element erhält den Tastaturfokus.</summary>
    protected virtual void OnGotKeyboardFocus(FocusChangedEventArgs e)
    {
    }

    /// <summary>Das Element verliert den Tastaturfokus.</summary>
    protected virtual void OnLostKeyboardFocus(FocusChangedEventArgs e)
    {
    }

    /// <summary>Gezogenes ist über dem Element.</summary>
    protected virtual void OnDragOver(DragEventArgs e)
    {
    }

    /// <summary>Gezogenes verlässt das Element.</summary>
    protected virtual void OnDragLeave(DragEventArgs e)
    {
    }

    /// <summary>Gezogenes wird abgelegt.</summary>
    protected virtual void OnDrop(DragEventArgs e)
    {
    }

    /// <summary>Taste gedrückt, bevor Elemente darin sie bekommen.</summary>
    protected virtual void OnPreviewKeyDown(KeyEventArgs e)
    {
    }

    /// <summary>Taste losgelassen, bevor Elemente darin sie bekommen.</summary>
    protected virtual void OnPreviewKeyUp(KeyEventArgs e)
    {
    }

    /// <summary>Die Größe hat sich geändert.</summary>
    protected virtual void OnRenderSizeChanged(SizeChangedEventArgs sizeInfo)
    {
    }

    /// <summary>Erzeugt das Element und meldet das Ablegen an.</summary>
    protected %(name)s()
    {
        AddHandler(DragDrop.DragOverEvent, (_, drag) => OnDragOver(drag));
        AddHandler(DragDrop.DragLeaveEvent, (_, drag) => OnDragLeave(drag));
        AddHandler(DragDrop.DropEvent, (_, drag) => OnDrop(drag));
        AddHandler(KeyDownEvent, (_, key) => OnPreviewKeyDown(key), RoutingStrategies.Tunnel);
        AddHandler(KeyUpEvent, (_, key) => OnPreviewKeyUp(key), RoutingStrategies.Tunnel);
    }

    /// <inheritdoc />
    public void RaiseLostMouseCapture() => OnLostMouseCapture(new RoutedEventArgs(PointerCaptureLostEvent, this));

    /// <inheritdoc />
    protected override void OnSizeChanged(SizeChangedEventArgs e)
    {
        base.OnSizeChanged(e);
        OnRenderSizeChanged(e);
    }

    /// <inheritdoc />
    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        _wasLeftPressed = e.Properties.IsLeftButtonPressed;
        _wasRightPressed = e.Properties.IsRightButtonPressed;
        if (e.Handled)
        {
            return;
        }

        MouseButtonEventArgs mouseArguments = MouseButtonEventArgs.FromPressed(e);
        if (mouseArguments.ChangedButton == MouseButton.Left)
        {
            OnMouseLeftButtonDown(mouseArguments);
        }
        else if (mouseArguments.ChangedButton == MouseButton.Right)
        {
            OnMouseRightButtonDown(mouseArguments);
        }
    }

    /// <inheritdoc />
    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        _wasLeftPressed = false;
        _wasRightPressed = false;
        if (!e.Handled)
        {
            MouseButtonEventArgs mouseArguments = MouseButtonEventArgs.FromReleased(e);
            if (mouseArguments.ChangedButton == MouseButton.Left)
            {
                OnMouseLeftButtonUp(mouseArguments);
            }
            else if (mouseArguments.ChangedButton == MouseButton.Right)
            {
                OnMouseRightButtonUp(mouseArguments);
            }
        }

        base.OnPointerReleased(e);
    }

    /// <inheritdoc />
    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        if (e.Handled)
        {
            return;
        }

        reportAdditionalButtons(e);
        OnMouseMove(new MouseEventArgs(e));
    }

    /// <inheritdoc />
    protected override void OnPointerEntered(PointerEventArgs e)
    {
        base.OnPointerEntered(e);
        OnMouseEnter(new MouseEventArgs(e));
    }

    /// <inheritdoc />
    protected override void OnPointerExited(PointerEventArgs e)
    {
        base.OnPointerExited(e);
        OnMouseLeave(new MouseEventArgs(e));
    }

    /// <inheritdoc />
    protected override void OnPointerWheelChanged(PointerWheelEventArgs e)
    {
        base.OnPointerWheelChanged(e);
        if (!e.Handled)
        {
            OnMouseWheel(new MouseWheelEventArgs(e));
        }
    }

    /// <inheritdoc />
    protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e)
    {
        base.OnPointerCaptureLost(e);
        if (ReferenceEquals(Mouse.Captured, this))
        {
            Mouse.Captured = null;
            OnLostMouseCapture(e);
        }
    }

    /// <inheritdoc />
    protected override void OnGotFocus(FocusChangedEventArgs e)
    {
        base.OnGotFocus(e);
        OnGotKeyboardFocus(e);
    }

    /// <inheritdoc />
    protected override void OnLostFocus(FocusChangedEventArgs e)
    {
        base.OnLostFocus(e);
        OnLostKeyboardFocus(e);
    }
%(range)s
    // Wird bei gehaltener Taste eine weitere gedrückt, meldet Avalonia nur eine Bewegung; WPF meldet den Druck.
    private void reportAdditionalButtons(PointerEventArgs e)
    {
        bool isLeftPressed = e.Properties.IsLeftButtonPressed;
        bool isRightPressed = e.Properties.IsRightButtonPressed;
        if (isRightPressed != _wasRightPressed && (isLeftPressed || _wasLeftPressed))
        {
            _wasRightPressed = isRightPressed;
            if (isRightPressed)
            {
                OnMouseRightButtonDown(new MouseButtonEventArgs(e, MouseButton.Right, MouseButtonState.Pressed, 1));
            }
            else
            {
                OnMouseRightButtonUp(new MouseButtonEventArgs(e, MouseButton.Right, MouseButtonState.Released, 1));
            }
        }
    }
}
'''

RANGE = '''
    /// <summary>Der Wert hat sich geändert.</summary>
    protected virtual void OnValueChanged(double oldValue, double newValue)
    {
    }

    /// <summary>Der kleinste Wert hat sich geändert.</summary>
    protected virtual void OnMinimumChanged(double oldMinimum, double newMinimum)
    {
    }

    /// <summary>Der größte Wert hat sich geändert.</summary>
    protected virtual void OnMaximumChanged(double oldMaximum, double newMaximum)
    {
    }

    /// <inheritdoc />
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == ValueProperty)
        {
            OnValueChanged(change.GetOldValue<double>(), change.GetNewValue<double>());
        }
        else if (change.Property == MinimumProperty)
        {
            OnMinimumChanged(change.GetOldValue<double>(), change.GetNewValue<double>());
        }
        else if (change.Property == MaximumProperty)
        {
            OnMaximumChanged(change.GetOldValue<double>(), change.GetNewValue<double>());
        }
    }
'''

HEAD = '''// <auto-generated>Erzeugt von tools/avalonia/generate_bases.py – nicht von Hand ändern.</auto-generated>
#nullable enable
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using System.Windows;
using System.Windows.Input;
using AvaloniaContext = Avalonia.Media.DrawingContext;
using WpfContext = System.Windows.Media.DrawingContext;

namespace AF.Mixer.Wpf;

/// <summary>Element mit den Mausmethoden von WPF.</summary>
public interface IWpfElement
{
    /// <summary>Meldet, dass die Maus nicht mehr festgehalten wird.</summary>
    void RaiseLostMouseCapture();
}
'''

target = Path(__file__).resolve().parents[2] / "src/AF.Mixer.Wpf/Elements/WpfElements.g.cs"
parts = [HEAD]
window = target.parent.parent / "Windows/Window.g.cs"
window.write_text(HEAD.split("namespace")[0] + "namespace System.Windows;\n\n/// <content>Mitglieder, die auch die übrigen Grundklassen haben.</content>\npublic partial class Window\n{" + MEMBERS + "}\n", encoding="utf-8")
for name, (base, summary, kind) in BASES.items():
    parts.append(BODY % {"name": name, "base": base, "summary": summary, "members": MEMBERS, "range": RANGE if kind == "range" else "",
                         "render": "" if kind == "panel" else RENDER})
target.write_text("".join(parts), encoding="utf-8")

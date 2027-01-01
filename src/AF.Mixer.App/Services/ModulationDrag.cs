using System.Windows;
using System.Windows.Input;
using AF.Mixer.ViewModels.Instruments;

namespace AF.Mixer.App.Services;

/// <summary>
/// Modulation per Ziehen und Ablegen (alle eigenen Instrumente): Eine Quelle der Modulationszeile (<see cref="IsSourceProperty"/>)
/// auf ein Bedienelement ziehen, dessen DataContext <see cref="IModulationDropTarget"/> ist (<see cref="IsTargetProperty"/>) –
/// dort wird die Zuweisung angelegt. Ein einfacher Klick auf die Quelle bleibt ein Klick (Ziele hervorheben). Während des
/// Ziehens tritt zurück, was nichts annimmt, und die Ziele zeigen Landeflächen (<see cref="ModulationDragSession"/>).
/// </summary>
public static class ModulationDrag
{
    /// <summary>Datenformat einer gezogenen Quelle.</summary>
    public const string Format = "AF.Mixer.WaveModulationSource";

    /// <summary>Das Element ist eine Quelle (DataContext = <see cref="IModulationDragSource"/>: Chip, LFO, Hüllkurve).</summary>
    public static readonly AttachedProperty<bool> IsSourceProperty = DependencyProperty.RegisterAttached<bool>(
        "IsSource", typeof(ModulationDrag), new PropertyMetadata(false, OnIsSourceChanged));

    /// <summary>Das Element nimmt Quellen an (DataContext = <see cref="IModulationDropTarget"/>).</summary>
    public static readonly AttachedProperty<bool> IsTargetProperty = DependencyProperty.RegisterAttached<bool>(
        "IsTarget", typeof(ModulationDrag), new PropertyMetadata(false, OnIsTargetChanged));

    /// <summary>
    /// Das Element ist eine Gruppe von Zielen (DataContext = <see cref="IModulationDropGroup"/>: Feld der Signalweg-Leiste,
    /// Gruppe im Detailfeld). Beim Ziehen zeigt es die Zahl seiner Ziele und öffnet sich, wenn man darüber verweilt.
    /// </summary>
    public static readonly AttachedProperty<bool> IsDropGroupProperty = DependencyProperty.RegisterAttached<bool>(
        "IsDropGroup", typeof(ModulationDrag), new PropertyMetadata(false));

    private static readonly AttachedProperty<Point?> DragStartProperty = DependencyProperty.RegisterAttached<Point?>(
        "DragStart", typeof(ModulationDrag), new PropertyMetadata(null));

    /// <summary>Liest, ob das Element eine Quelle ist.</summary>
    public static bool GetIsSource(DependencyObject element) => element is not null && (bool)element.GetValue(IsSourceProperty);

    /// <summary>Macht das Element zur Quelle.</summary>
    public static void SetIsSource(DependencyObject element, bool value) => element?.SetValue(IsSourceProperty, value);

    /// <summary>Liest, ob das Element Quellen annimmt.</summary>
    public static bool GetIsTarget(DependencyObject element) => element is not null && (bool)element.GetValue(IsTargetProperty);

    /// <summary>Lässt das Element Quellen annehmen.</summary>
    public static void SetIsTarget(DependencyObject element, bool value) => element?.SetValue(IsTargetProperty, value);

    /// <summary>Liest, ob das Element eine Gruppe von Zielen ist.</summary>
    public static bool GetIsDropGroup(DependencyObject element) => element is not null && (bool)element.GetValue(IsDropGroupProperty);

    /// <summary>Macht das Element zur Gruppe von Zielen.</summary>
    public static void SetIsDropGroup(DependencyObject element, bool value) => element?.SetValue(IsDropGroupProperty, value);

    private static void OnIsSourceChanged(DependencyObject element, DependencyPropertyChangedEventArgs eventArguments)
    {
        if (element is not UIElement source || eventArguments.NewValue is not true)
        {
            return;
        }

        source.AddPreviewMouseLeftButtonDownHandler((_, mouse) => source.SetValue(DragStartProperty, mouse.GetPosition(source)));
        source.AddPreviewMouseLeftButtonUpHandler((_, _) => source.SetValue(DragStartProperty, null));
        source.AddPreviewMouseMoveHandler((_, mouse) =>
        {
            if (mouse.LeftButton != MouseButtonState.Pressed || source.GetValue(DragStartProperty) is not Point start
                || source is not FrameworkElement { DataContext: IModulationDragSource chip })
            {
                return;
            }

            Vector distance = mouse.GetPosition(source) - start;
            if (Math.Abs(distance.X) > SystemParameters.MinimumHorizontalDragDistance || Math.Abs(distance.Y) > SystemParameters.MinimumVerticalDragDistance)
            {
                source.SetValue(DragStartProperty, null);

                // Die Schaltfläche gibt die Maus ab, sonst bliebe sie gedrückt oder löste nach dem Ablegen einen Klick aus.
                source.ReleaseMouseCapture();
                ModulationDragSession? session = source is FrameworkElement element ? ModulationDragSession.Begin(element, chip) : null;
                try
                {
                    DragDrop.DoDragDrop(source, new DataObject(Format, chip), DragDropEffects.Link);
                }
                finally
                {
                    session?.End();
                }
            }
        });
    }

    private static void OnIsTargetChanged(DependencyObject element, DependencyPropertyChangedEventArgs eventArguments)
    {
        if (element is not UIElement target || eventArguments.NewValue is not true)
        {
            return;
        }

        target.AllowDrop = true;
        DragDrop.AddDragOverHandler(target, (_, drag) =>
        {
            drag.Effects = CanDrop(target, drag) ? DragDropEffects.Link : DragDropEffects.None;
            drag.Handled = true;
        });
        DragDrop.AddDropHandler(target, (_, drag) =>
        {
            if (CanDrop(target, drag) && target is FrameworkElement { DataContext: IModulationDropTarget dropTarget })
            {
                dropTarget.AcceptModulation(drag.Data.GetData(Format)!);
                drag.Handled = true;
            }
        });
    }

    // Ein Ziel nimmt die Quelle an, wenn das Ablegen eine Verbindung anlegt (nicht: schon verbunden, unpassende Quelle).
    private static bool CanDrop(UIElement target, DragEventArgs drag)
        => drag.Data.GetDataPresent(Format) && target is FrameworkElement { DataContext: IModulationDropTarget dropTarget }
            && dropTarget.PreviewModulation(drag.Data.GetData(Format)!) is { CanDrop: true };
}

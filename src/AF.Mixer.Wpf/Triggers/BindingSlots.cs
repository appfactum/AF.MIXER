using Avalonia;
using Avalonia.Data;

namespace AF.Mixer.Wpf;

/// <summary>
/// Vorrat an unsichtbaren Eigenschaften, an die Bedingungen und Befehle gebunden werden. Eine Bindung braucht in
/// Avalonia ein Ziel im Baum (wegen DataContext und RelativeSource); das ist immer das Element selbst.
/// </summary>
internal static class BindingSlots
{
    /// <summary>Wert einer Bindung, deren Pfad nichts liefert.</summary>
    internal static readonly object Unset = new();

    private static readonly List<AttachedProperty<object?>> s_slots = [];

    private static readonly AttachedProperty<int> s_usedCountProperty = AvaloniaProperty.RegisterAttached<StyledElement, int>("UsedSlotCount", typeof(BindingSlots));

    /// <summary>Belegt die nächste freie Eigenschaft eines Elements.</summary>
    internal static AttachedProperty<object?> Rent(StyledElement element)
    {
        int slotIndex = element.GetValue(s_usedCountProperty);
        element.SetValue(s_usedCountProperty, slotIndex + 1);
        while (s_slots.Count <= slotIndex)
        {
            s_slots.Add(AvaloniaProperty.RegisterAttached<StyledElement, object?>("Slot" + s_slots.Count, typeof(BindingSlots), Unset));
        }

        return s_slots[slotIndex];
    }
}

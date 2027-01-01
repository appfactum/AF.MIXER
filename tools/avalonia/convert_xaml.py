#!/usr/bin/env python3
"""Wandelt die XAML-Dateien der WPF-Oberfläche in Avalonia-XAML (.axaml) um.

Aufruf: convert_xaml.py <WPF-Ordner> <Ziel-Ordner> [relativer Pfad …]
Der WPF-Ordner ist src/AF.Mixer.App eines Arbeitsbaums mit dem Master; die .axaml-Dateien im Zweig „avalonia“ entstehen
daraus. Nach einer Übernahme aus dem Master genügt ein erneuter Lauf. Von Hand gepflegte Dateien stehen in HAND_WRITTEN.
"""
import math
import re
import sys
from pathlib import Path

from lxml import etree

WPF = "http://schemas.microsoft.com/winfx/2006/xaml/presentation"
XAML = "http://schemas.microsoft.com/winfx/2006/xaml"
AVALONIA = "https://github.com/avaloniaui"
COMPAT = "clr-namespace:AF.Mixer.Wpf;assembly=AF.Mixer.Wpf"
W, X, C = "{%s}" % WPF, "{%s}" % XAML, "{%s}" % COMPAT
HAND_WRITTEN = {"App.xaml"}
# Einzelne Stellen, die keine allgemeine Regel lohnen: Datei → (alt, neu) im fertigen Text.
REPLACEMENTS = {
    "Themes/Controls.xaml": [('Margin="{Binding RingThickness, RelativeSource={RelativeSource TemplatedParent}}"',
                              'Margin="{Binding RingThickness, RelativeSource={RelativeSource TemplatedParent}, Converter={x:Static wpf:UniformThicknessConverter.Instance}}"')],
    "Views/VirtualKeyboardView.xaml": [('InputEvents.MouseLeftButtonUp="ChordPad_MouseRelease"', 'InputEvents.MouseLeftButtonUp="ChordPad_MouseLeftButtonRelease"')],
}
# Stile, die ihr Element samt Platz drehen: Avalonia braucht dafür ein Element darum herum.
ROTATED_THEMES = {"{StaticResource ProgressBar.SimpleMeter}": "-90"}

DROPPED = {"SnapsToDevicePixels", "TextOptions.TextFormattingMode", "HasDropShadow", "AllowsTransparency@Popup", "PopupAnimation", "CanContentScroll",
           "VirtualizingPanel.ScrollUnit", "VirtualizingPanel.IsVirtualizing", "VirtualizingPanel.VirtualizationMode", "PanningMode", "StrokeEndLineCap",
           "KeyboardNavigation.DirectionalNavigation", "IsMoveToPointEnabled", "ScrollViewer.CanContentScroll", "ContentTemplateSelector",
           "StretchDirection@Viewbox"}
RENAMED = {"Style": "Theme", "ItemContainerStyle": "ItemContainerTheme", "ToolTip": "ToolTip.Tip", "FocusVisualStyle": "FocusAdorner", "AllowDrop": "DragDrop.AllowDrop",
           "StrokeStartLineCap": "StrokeLineCap", "StrokeLineJoin": "StrokeJoin", "TextBlock.Foreground": "TextElement.Foreground", "Panel.ZIndex": "ZIndex",
           "Drop": "DragDrop.Drop", "DragOver": "DragDrop.DragOver", "DragEnter": "DragDrop.DragEnter", "DragLeave": "DragDrop.DragLeave",
           "IsSubmenuOpen": "IsSubMenuOpen", "DecreaseRepeatButton": "DecreaseButton", "IncreaseRepeatButton": "IncreaseButton", "Control.Template": "Template"}
COMPAT_NAMES = {"InputGestureText": "MenuText.Gesture", "ContextMenuService.IsEnabled": "MenuOptions.IsEnabled", "FocusManager.FocusedElement": "InitialFocus.Target",
                "CommandTarget": None}
EVENTS = {"PreviewMouseDown", "PreviewMouseLeftButtonDown", "MouseLeftButtonDown", "MouseDown", "PreviewMouseLeftButtonUp", "MouseLeftButtonUp", "MouseRightButtonUp",
          "PreviewMouseMove", "MouseMove", "MouseEnter", "MouseLeave", "PreviewMouseWheel", "MouseWheel", "MouseDoubleClick", "LostMouseCapture", "PreviewKeyDown",
          "PreviewKeyUp", "GotKeyboardFocus", "LostKeyboardFocus", "PreviewDragEnter", "PreviewDragLeave", "IsVisibleChanged", "Checked", "Unchecked", "ContextMenuOpening"}
CURSORS = {"SizeWE": "SizeWestEast", "SizeNS": "SizeNorthSouth", "IBeam": "Ibeam", "Pen": "Cross", "ScrollWE": "SizeWestEast", "SizeNWSE": "TopLeftCorner", "SizeNESW": "TopRightCorner"}
PLACEMENTS = {"Bottom": "BottomEdgeAlignedLeft", "Top": "TopEdgeAlignedLeft", "Right": "RightEdgeAlignedTop", "Left": "LeftEdgeAlignedTop", "Mouse": "Pointer", "MousePoint": "Pointer"}
TRIGGER_PROPERTIES = {"IsMouseOver": "IsPointerOver", "IsKeyboardFocused": "IsFocused", "IsEnabled": "IsEffectivelyEnabled", "IsSubmenuOpen": "IsSubMenuOpen", "IsDragging": "ThumbState.IsDragging"}
PATHS = {"ActualWidth": "Bounds.Width", "ActualHeight": "Bounds.Height", "IsMouseOver": "IsPointerOver", "IsSubmenuOpen": "IsSubMenuOpen", "IsKeyboardFocused": "IsFocused"}
TYPES = {"ButtonBase": "Button", "FrameworkElement": "Control", "AdornerDecorator": "VisualLayerManager"}
TO_VISIBILITY = re.compile(r",\s*Converter=\{StaticResource Boolean(?:ToVisibility|ToVisibilityConverter)\}")
WRAP_AT = 170


def local(node):
    return node.tag.split("}")[1] if isinstance(node.tag, str) else ""


class Converter:
    def __init__(self, root, name):
        self.root, self.name, self.notes = root, name, []
        self.parents = {}

    def note(self, text):
        self.notes.append(f"{self.name}: {text}")

    # ---- Werte ----

    def markup(self, value, type_name="", attribute=""):
        """Bindungen und Verweise in geschweiften Klammern."""
        value = re.sub(r"\{x:Type (\w+)\}", lambda m: "{x:Type %s}" % TYPES.get(m[1], m[1]), value)
        value = re.sub(r"AncestorType=(\w+)(?=[,}])", lambda m: "AncestorType=" + TYPES.get(m[1], m[1]), value)
        value = value.replace("{x:Static MenuItem.SeparatorStyleKey}", "MenuItem.SeparatorStyleKey")
        value = re.sub(r"\{TemplateBinding ((?:\w+:)?\w+\.\w+)\}", r"{TemplateBinding (\1)}", value)
        value = re.sub(r"\{TemplateBinding (\w+)\}", lambda m: "{TemplateBinding %s}" % PATHS.get(m[1], m[1]), value)

        def path(match):
            parts = match[2]
            for old, new in PATHS.items():
                parts = re.sub(rf"(^|\.){old}$", rf"\g<1>{new}", parts)
            return match[1] + parts
        if value.startswith("{"):
            value = re.sub(r"(\{Binding (?:Path=)?)([\w.()\[\]:/]+)(?=[,}])", path, value)
        return value

    def value(self, attribute, value, type_name):
        if value.startswith("{") and not value.startswith("{}"):
            value = self.markup(value, type_name, attribute)
            if attribute == "Visibility":
                value = TO_VISIBILITY.sub("", value)
                value = value.replace("FallbackValue=Visible", "FallbackValue=True").replace("FallbackValue=Collapsed", "FallbackValue=False")
            if attribute == "Text" and type_name == "TextBox" and value.startswith("{Binding") and "UpdateSourceTrigger" not in value:
                value = value[:-1] + ", UpdateSourceTrigger=LostFocus}"
            if attribute == "IsOpen" and type_name == "Popup":
                if value.startswith("{TemplateBinding"):
                    value = value[:-1] + ", Mode=TwoWay}"
                elif "Mode=" not in value:
                    value = value[:-1] + ", Mode=TwoWay}"
            return value
        if attribute == "Cursor":
            return CURSORS.get(value, value)
        if attribute in ("Width", "Height") and value == "Auto" and type_name not in ("ColumnDefinition", "RowDefinition"):
            return "NaN"
        if attribute == "Placement":
            return PLACEMENTS.get(value, value)
        if attribute == "RenderTransformOrigin":
            return ",".join(f"{float(part) * 100:g}%" for part in value.split(","))
        if attribute == "StrokeDashArray":
            return ",".join(re.split(r"[ ,]+", value.strip()))
        if attribute in ("TargetType", "DataType"):
            return TYPES.get(value, value)
        return value

    # ---- Eigenschaften ----

    def attribute(self, node, name, value, type_name):
        """Liefert [(Namensraum, Name, Wert)] für ein Attribut oder einen Setter."""
        if name == "Visibility":
            if value == "Hidden":
                return [(COMPAT, "HiddenState.IsHidden", "True")]
            if value in ("Visible", "Collapsed"):
                return [(None, "IsVisible", str(value == "Visible"))]
            return [(None, "IsVisible", self.value(name, value, type_name))]
        if name in DROPPED or f"{name}@{type_name}" in DROPPED:
            return []
        if name in EVENTS:
            return [(COMPAT, "InputEvents." + name, value)]
        if name in COMPAT_NAMES:
            target = COMPAT_NAMES[name]
            return [(COMPAT, target, self.value(name, value, type_name))] if target else []
        if name == "StaysOpen":
            return [(None, "IsLightDismissEnabled", str(value != "True"))]
        if name == "DisplayMemberPath":
            return [(None, "DisplayMemberBinding", "{Binding %s}" % value)]
        if name == "SelectedValuePath":
            return [(None, "SelectedValueBinding", "{Binding %s}" % value)]
        if name == "Typography.Capitals":
            return [(None, "FontFeatures", "+smcp,+c2sc")]
        if name == "HorizontalContentAlignment" and type_name == "ListBox":
            return []
        if name in ("ViewportUnits", "ViewboxUnits"):
            return []
        if name in ("Viewport", "Viewbox"):
            return [(None, {"Viewport": "DestinationRect", "Viewbox": "SourceRect"}[name], value)]
        if name == "MappingMode":
            return [(None, name, value)]
        if name in ("SelectedIndex", "SelectedItem", "SelectedValue") and type_name in ("ListBox", "ComboBox") and value.startswith("{Binding") \
                and "Converter" not in value and "OneWay" not in value:
            return [(None, name, self.value(name, value[:-1] + ", Converter={x:Static wpf:Selection.Keep}}", type_name))]
        if name == "FontWeight" and value == "Medium":
            # Segoe UI hat keinen mittleren Schnitt: WPF nimmt dann den normalen, Avalonia den halbfetten.
            return [(None, name, "Normal")]
        if name in ("HorizontalScrollBarVisibility", "VerticalScrollBarVisibility") and type_name in ("TextBox", "ListBox"):
            return [(None, "ScrollViewer." + name, value)]
        if name == "BaselineAlignment":
            return [(None, name, value)]
        return [(None, RENAMED.get(name, name), self.value(name, value, type_name))]

    def convert(self, node, parent_type=""):
        for child in list(node):
            self.convert(child, local(node))
        if not isinstance(node.tag, str):
            return
        name, is_wpf = local(node), node.tag.startswith(W)
        handler = getattr(self, "node_" + name, None) if is_wpf else None
        type_name = name.split(".")[0]
        attributes = dict(node.attrib)
        node.attrib.clear()
        for key, value in attributes.items():
            if key.startswith("{"):
                if key == X + "Key":
                    value = value.replace("{x:Static MenuItem.SeparatorStyleKey}", "MenuItem.SeparatorStyleKey")
                node.set(key, self.markup(value) if value.startswith("{") else value)
                continue
            if is_wpf and name in ("Setter", "Trigger", "Condition", "DataTrigger", "Style", "ControlTemplate"):
                node.set(key, value)
                continue
            for namespace, new_name, new_value in self.attribute(node, key, value, type_name):
                node.set(("{%s}" % namespace if namespace else "") + new_name, new_value)
        # Eigenschaften als Elemente („Button.Style“)
        if "." in name:
            owner, property_name = name.rsplit(".", 1)
            renamed = RENAMED.get(property_name, property_name)
            if property_name == "Visibility":
                renamed = "IsVisible"
            if "." in renamed:
                node.tag = W + renamed
            elif renamed != property_name:
                node.tag = node.tag[:node.tag.index("}") + 1] + owner + "." + renamed
            if owner in TYPES:
                node.tag = W + TYPES[owner] + "." + renamed
        elif is_wpf and name in TYPES:
            node.tag = W + TYPES[name]
        if handler:
            handler(node)

    # ---- Stile und Auslöser ----

    def theme_type(self, style):
        return re.sub(r"\{x:Type (.*)\}", r"\1", style.get("TargetType", "Control"))

    def node_Style(self, style):
        style.tag = W + "ControlTheme"
        target = self.theme_type(style)
        target = TYPES.get(target, target)
        style.set("TargetType", target)
        if style.get("BasedOn"):
            style.set("BasedOn", self.markup(style.get("BasedOn")))
        parent = style.getparent()
        if X + "Key" not in style.attrib and (parent is None or local(parent) in ("ResourceDictionary", "") or local(parent).endswith(".Resources") or local(parent) == "Resources"):
            style.set(X + "Key", "{x:Type %s}" % target)
        if style.get(X + "Key", "").startswith("FocusVisual."):
            border = next(style.iter(W + "ControlTemplate"))[0]
            style.tag = W + "FocusAdornerTemplate"
            del style.attrib["TargetType"]
            for child in list(style):
                style.remove(child)
            style.append(border)
            return
        has_template = any(setter.get("Property") == "Template" for setter in style.iter() if isinstance(setter.tag, str))
        if target in ("ItemsControl", "ScrollViewer") and not style.get("BasedOn") and X + "Key" not in style.attrib and not has_template:
            # In WPF bleibt die Standardvorlage auch bei einem eigenen Stil erhalten, in Avalonia ersetzt er sie.
            style.set("BasedOn", "{StaticResource {x:Type %s}}" % target)
        for child in list(style):
            # Einträge der Menüzeile stehen immer ganz oben: Ihre Werte gelten ohne Bedingung.
            if local(child) == "Style.Triggers" and len(child) == 1 and child[0].get("Property") == "Role":
                for setter in list(child[0]):
                    style.append(setter)
                style.remove(child)
        for child in list(style):
            if local(child) == "Style.Triggers":
                collection = self.collection(child, None)
                if style.get("BasedOn") and "{x:Type ItemsControl}" not in style.get("BasedOn") and "{x:Type ScrollViewer}" not in style.get("BasedOn"):
                    collection.set("BasedOn", style.get("BasedOn"))
                setter = etree.Element(W + "Setter", Property="wpf:Triggers.Style")
                setter.tail, setter.text = child.tail, child.text
                setter.append(collection)
                style.replace(child, setter)
            elif local(child) == "Setter":
                self.style_setter(child, target)

    def style_setter(self, setter, target):
        name, value = setter.get("Property"), setter.get("Value")
        element = setter.find(W + "Setter.Value")
        if element is not None and len(element) == 1:
            content = element[0]
            tail = content.tail
            setter.replace(element, content)
            content.tail = element.tail
        if name.startswith("shell:") or name == "LayoutTransform":
            self.remove(setter)
            return
        if value is None:
            pairs = self.attribute(setter, name, "", target.split(":")[-1])
            setter.set("Property", pairs[0][1] if pairs else name)
            return
        pairs = self.attribute(setter, name, value, target.split(":")[-1])
        if not pairs:
            self.remove(setter)
            return
        namespace, new_name, new_value = pairs[0]
        setter.attrib.clear()
        setter.set("Property", ("wpf:" if namespace else "") + new_name)
        setter.set("Value", new_value)

    def remove(self, node):
        parent, previous = node.getparent(), node.getprevious()
        if node.tail and previous is not None and node.getnext() is None:
            previous.tail = node.tail
        parent.remove(node)

    def collection(self, triggers, names):
        collection = etree.Element(C + "TriggerCollection")
        collection.text, collection.tail = triggers.text, "\n"
        if names:
            collection.set("Names", "{wpf:CurrentNames}")
        for trigger in list(triggers):
            collection.append(trigger)
            self.trigger(trigger)
        return collection

    def trigger(self, trigger):
        if not isinstance(trigger.tag, str):
            return
        kind = local(trigger)
        trigger.tag = C + {"MultiDataTrigger": "MultiTrigger"}.get(kind, kind)
        for key in ("Binding", "Value"):
            if trigger.get(key):
                trigger.set(key, self.markup(trigger.get(key)))
        if trigger.get("Property"):
            self.trigger_property(trigger)
        for child in list(trigger):
            name = local(child)
            if name == "Setter":
                self.trigger_setter(child)
            elif name.endswith(".Conditions"):
                child.tag = C + "MultiTrigger.Conditions"
                for condition in child:
                    if not isinstance(condition.tag, str):
                        continue
                    condition.tag = C + "Condition"
                    for key in ("Binding", "Value"):
                        if condition.get(key):
                            condition.set(key, self.markup(condition.get(key)))
                    if condition.get("Property"):
                        self.trigger_property(condition)
            elif name.endswith(".EnterActions"):
                board = child[0][0]
                pulses = etree.Element(C + kind.replace("MultiDataTrigger", "MultiTrigger") + ".Pulses")
                pulses.text, pulses.tail = child.text, child.tail
                for animation in board:
                    pulse = etree.SubElement(pulses, C + "Pulse")
                    if animation.get("Storyboard.TargetName"):
                        pulse.set("TargetName", animation.get("Storyboard.TargetName"))
                    pulse.set("Property", animation.get("Storyboard.TargetProperty"))
                    for key in ("From", "To", "Duration"):
                        pulse.set(key, animation.get(key))
                    if board.get("AutoReverse") == "True":
                        pulse.set("AutoReverse", "True")
                    pulse.tail = child.tail
                trigger.replace(child, pulses)
            elif name.endswith(".ExitActions"):
                self.remove(child)
            elif name == "DataTrigger.Binding":
                child.tag = C + "DataTrigger.Binding"

    def trigger_property(self, node):
        name = node.get("Property")
        key = next((ancestor.get(X + "Key") for ancestor in node.iterancestors() if ancestor.get(X + "Key")), "")
        if name == "IsMouseOver" and key.startswith("ToggleButton.ComboBox"):
            node.set("Property", "{x:Static wpf:HoverSource.IsHoveredProperty}")
            return
        node.set("Property", self.property_reference(TRIGGER_PROPERTIES.get(name, name)))

    def property_reference(self, name):
        """Angehängte Eigenschaften nennt der Auslöser selbst: Über ihren Namen fände er sie erst nach der ersten Verwendung."""
        if "." not in name:
            return name
        if name.startswith(("ThumbState.", "HiddenState.", "MenuText.", "MenuOptions.")):
            name = "wpf:" + name
        return "{x:Static %sProperty}" % name

    def trigger_setter(self, setter):
        target, name, value = setter.get("TargetName"), setter.get("Property"), setter.get("Value")
        setter.tag = C + "Setter"
        element = setter.find(W + "Setter.Value")
        if element is not None:
            content = element[0]
            setter.replace(element, content)
            content.tail = element.tail
        if name.startswith("shell:"):
            self.remove(setter)
            return
        pairs = self.attribute(setter, name, value or "", "")
        if name == "Visibility" and value == "Visible" and target and self.is_hidden(setter, target):
            pairs = [(COMPAT, "HiddenState.IsHidden", "False")]
        if not pairs:
            self.remove(setter)
            return
        namespace, new_name, new_value = pairs[0]
        setter.attrib.clear()
        if target:
            setter.set("TargetName", target)
        setter.set("Property", self.property_reference(new_name))
        if value is not None:
            setter.set("Value", new_value)

    def is_hidden(self, setter, target):
        """True, wenn das Ziel von Haus aus unsichtbar ist, aber Platz behält (Visibility=Hidden)."""
        template = next((node for node in setter.iterancestors() if local(node) in ("ControlTemplate", "DataTemplate")), None)
        template = self.current_template if template is None else template
        return any(node.get(X + "Name") == target and node.get(C + "HiddenState.IsHidden") for node in template.iter() if isinstance(node.tag, str))

    # ---- Vorlagen ----

    def template_triggers(self, template, attached):
        """Hängt die Auslöser an das oberste Element der Vorlage."""
        self.current_template = template
        for child in list(template):
            if local(child) in ("ControlTemplate.Triggers", "DataTemplate.Triggers"):
                content = next(node for node in template if isinstance(node.tag, str) and "." not in local(node))
                holder = etree.Element(C + attached)
                collection = self.collection(child, True)
                holder.append(collection)
                holder.tail = content.text if content.text and not content.text.strip() else "\n"
                content.insert(0, holder)
                self.remove(child)

    def node_ControlTemplate(self, template):
        target = self.theme_type(template)
        target = TYPES.get(target, target)
        template.set("TargetType", target)
        kind = target.split(":")[-1]
        presenters = [node for node in template.iter(W + "ContentPresenter") if "ContentSource" not in node.attrib and "Content" not in node.attrib]
        if presenters and kind not in ("MenuItem", "ComboBox"):
            old_name = presenters[0].get(X + "Name")
            presenters[0].set(X + "Name", "PART_ContentPresenter")
            for setter in template.iter(W + "Setter"):
                if old_name and setter.get("TargetName") == old_name:
                    setter.set("TargetName", "PART_ContentPresenter")
        for node in template.iter(W + "ContentPresenter"):
            source = node.attrib.pop("ContentSource", None)
            if source:
                node.set("Content", "{TemplateBinding %s}" % source)
                node.set("ContentTemplate", "{TemplateBinding %sTemplate}" % source)
                node.set(X + "Name", "PART_HeaderPresenter")
            elif "Content" not in node.attrib and node.find(W + "ContentPresenter.Content") is None:
                node.set("Content", "{TemplateBinding Content}")
                node.set("ContentTemplate", "{TemplateBinding ContentTemplate}")
        for node in template.iter(W + "ItemsPresenter"):
            node.set(X + "Name", "PART_ItemsPresenter")
            node.set("ItemsPanel", "{TemplateBinding ItemsPanel}")
        rule = getattr(self, "template_" + kind, None)
        if rule:
            rule(template)
        self.template_triggers(template, "Triggers.Template")

    def track(self, template, decrease, increase):
        for track in template.iter(W + "Track"):
            for holder in track:
                if not isinstance(holder.tag, str):
                    continue
                button = {"Track.DecreaseButton": decrease, "Track.IncreaseButton": increase}.get(local(holder))
                if button:
                    holder[0].attrib.pop("Command", None)
                    holder[0].set(X + "Name", button)
            track.set("Orientation", "{TemplateBinding Orientation}")
            yield track

    def template_Slider(self, template):
        for track in self.track(template, "PART_DecreaseButton", "PART_IncreaseButton"):
            track.set("IsDirectionReversed", "{TemplateBinding IsDirectionReversed}")
            track.set("Minimum", "{TemplateBinding Minimum}")
            track.set("Maximum", "{TemplateBinding Maximum}")
            track.set("Value", "{TemplateBinding Value, Mode=TwoWay}")

    def template_ScrollBar(self, template):
        for track in self.track(template, "PART_PageUpButton", "PART_PageDownButton"):
            track.set("Minimum", "{TemplateBinding Minimum}")
            track.set("Maximum", "{TemplateBinding Maximum}")
            track.set("ViewportSize", "{TemplateBinding ViewportSize}")
            track.set("Value", "{TemplateBinding Value, Mode=TwoWay}")

    def template_ScrollViewer(self, template):
        for presenter in template.iter(W + "ScrollContentPresenter"):
            margin = presenter.get("Margin")
            presenter.attrib.clear()
            presenter.set(X + "Name", "PART_ContentPresenter")
            presenter.set("Margin", margin)
            presenter.set("Background", "{TemplateBinding Background}")
        for bar in template.iter(W + "ScrollBar"):
            for key in ("Minimum", "Maximum", "ViewportSize", "Value", "IsVisible"):
                bar.attrib.pop(key, None)

    def template_TextBox(self, template):
        for host in template.iter(W + "ScrollViewer"):
            if host.get(X + "Name") != "PART_ContentHost":
                continue
            host.set(X + "Name", "PART_ScrollViewer")
            for name in ("HorizontalScrollBarVisibility", "VerticalScrollBarVisibility"):
                host.set(name, "{TemplateBinding (ScrollViewer.%s)}" % name)
            host.set("Cursor", "Ibeam")
            host.set("Background", "Transparent")
            presenter = etree.SubElement(host, W + "TextPresenter")
            presenter.set(X + "Name", "PART_TextPresenter")
            for name in ("CaretBrush", "CaretIndex", "LineHeight", "PasswordChar", "RevealPassword", "SelectionBrush", "SelectionStart", "SelectionEnd",
                         "SelectionForegroundBrush", "TextAlignment", "TextWrapping"):
                presenter.set(name, "{TemplateBinding %s}" % name)
            presenter.set("Text", "{TemplateBinding Text, Mode=TwoWay}")

    def template_ProgressBar(self, template):
        meter = next((node for node in template if isinstance(node.tag, str) and local(node) == "LedMeter"), None)
        if meter is not None:
            # Die Anzeige zeichnet sich selbst; Avalonia verlangt trotzdem einen Balken.
            panel = etree.Element(W + "Panel")
            panel.tail = meter.tail
            template.replace(meter, panel)
            panel.append(meter)
            indicator = etree.SubElement(panel, W + "Border")
            indicator.set(X + "Name", "PART_Indicator")
            indicator.set("IsVisible", "False")

    def template_ListBox(self, template):
        for viewer in template.iter(W + "ScrollViewer"):
            viewer.set(X + "Name", "PART_ScrollViewer")

    def template_ComboBox(self, template):
        for popup in template.iter(W + "Popup"):
            popup.set(X + "Name", "PART_Popup")
            popup.set("IsLightDismissEnabled", "True")
        for button in template.iter(W + "ToggleButton"):
            # Die Auswahl klappt Avalonia selbst auf; der Knopf zeigt nur noch den Zustand.
            button.set("IsHitTestVisible", "False")
            button.set("IsChecked", "{Binding IsDropDownOpen, Mode=OneWay, RelativeSource={RelativeSource TemplatedParent}}")
            button.set(C + "HoverSource.Of", "{Binding RelativeSource={RelativeSource TemplatedParent}}")
            # Alle Teile lassen die Maus durch; ohne Fläche dahinter bekäme das Auswahlfeld selbst keinen Klick.
            button.getparent().set("Background", "Transparent")

    def template_MenuItem(self, template):
        for text in template.iter(W + "TextBlock"):
            if text.get("Text") == "{TemplateBinding InputGestureText}":
                text.set("Text", "{TemplateBinding (wpf:MenuText.Gesture)}")
        for trigger in template.iter(W + "Trigger"):
            name, value = trigger.get("Property"), trigger.get("Value")
            if name == "IsHighlighted":
                trigger.set("Property", "IsSelected")
            elif name == "Role" and value == "SubmenuHeader":
                trigger.set("Property", "MenuOptions.HasItems")
                trigger.set("Value", "True")

    def template_ComboBoxItem(self, template):
        for trigger in template.iter(W + "Trigger"):
            if trigger.get("Property") == "IsHighlighted":
                trigger.set("Property", "IsMouseOver")

    def template_ChromeWindow(self, template):
        names = {"MinimizeButton": "PART_MinimizeButton", "MaximizeButton": "PART_MaximizeButton", "RestoreButton": "PART_RestoreButton", "CloseButton": "PART_CloseButton", "TitleBar": "PART_TitleBar"}
        for node in template.iter():
            if not isinstance(node.tag, str):
                continue
            for key in (X + "Name", "TargetName"):
                if node.get(key) in names:
                    node.set(key, names[node.get(key)])
            if "SystemCommands" in node.get("Command", ""):
                if node.get(X + "Name") == "PART_CaptionButtons":
                    node.set(X + "Name", "PART_CloseButton")
                    for setter in template.iter(W + "Setter"):
                        if setter.get("TargetName") == "PART_CaptionButtons":
                            setter.set("TargetName", "PART_CloseButton")
                node.attrib.pop("Command")
            if node.tag == W + "Border" and node.get("Height") == "52" and node.get(X + "Name") is None:
                node.set(X + "Name", "PART_TitleBar")

    def node_DataTemplate(self, template):
        self.template_triggers(template, "Triggers.Data")
        for key in ("DataType",):
            if template.get(key):
                template.set(key, self.markup(template.get(key)))

    def node_Binding(self, binding):
        if binding.get("Converter") == "{StaticResource BooleanToVisibility}":
            del binding.attrib["Converter"]
            if binding.get("FallbackValue"):
                binding.set("FallbackValue", str(binding.get("FallbackValue") == "Visible"))
        if binding.get("Path"):
            binding.set("Path", self.markup("{Binding %s}" % binding.get("Path"))[9:-1])

    # ---- Einzelne Elemente ----

    def node_BooleanToVisibilityConverter(self, node):
        self.remove(node)

    def node_PopupAnimation(self, node):
        self.remove(node)

    def node_LinearGradientBrush(self, brush):
        if brush.attrib.pop("MappingMode", None) == "Absolute":
            return
        for key in ("StartPoint", "EndPoint"):
            value = brush.get(key)
            if value and "%" not in value:
                brush.set(key, ",".join(f"{float(part) * 100:g}%" for part in value.split(",")))
        if "StartPoint" not in brush.attrib:
            brush.set("StartPoint", "0%,0%")
        if "EndPoint" not in brush.attrib:
            brush.set("EndPoint", "100%,100%")

    def node_RadialGradientBrush(self, brush):
        for key in ("Center", "GradientOrigin"):
            if brush.get(key):
                brush.set(key, ",".join(f"{float(part) * 100:g}%" for part in brush.get(key).split(",")))
        for key in ("RadiusX", "RadiusY"):
            brush.set(key, f"{float(brush.get(key, '0.5')) * 100:g}%")

    def node_DropShadowEffect(self, effect):
        depth, direction = float(effect.attrib.pop("ShadowDepth", "5")), math.radians(float(effect.attrib.pop("Direction", "315")))
        effect.set("OffsetX", f"{round(depth * math.cos(direction), 2):g}")
        effect.set("OffsetY", f"{round(-depth * math.sin(direction), 2):g}")

    def node_RadioButton(self, button):
        # Gruppennamen gelten in Avalonia im ganzen Fenster: Zwei Browser (Arrangement und Spielplatz) nähmen sich die
        # Auswahl weg. Liegen alle Knöpfe einer Gruppe im selben Bereich, gehören sie auch ohne Namen zusammen.
        name = button.get("GroupName")
        if name and not name.startswith("{"):
            members = [other for other in button.getroottree().iter(W + "RadioButton") if other.get("GroupName") == name]
            siblings = [other for other in button.getparent() if other.get("GroupName") == name]
            if len(siblings) > 1 and len(members) == len(siblings):
                for other in siblings:
                    del other.attrib["GroupName"]

    def node_TextBlock(self, text):
        if text.get("TextWrapping", "NoWrap") != "NoWrap" and text.get("TextTrimming", "None") != "None" and not len(text):
            text.tag = C + "WpfWrappedText"

    def node_Line(self, line):
        line.tag = C + "WpfLine"

    def node_RowDefinition(self, row):
        if X + "Name" in row.attrib:
            row.set(C + "PartName.Is", row.attrib.pop(X + "Name"))

    node_ColumnDefinition = node_RowDefinition

    def node_TranslateTransform(self, transform):
        """Transformationen haben keinen Namen: Die Bewegung nennt stattdessen das Element, zu dem sie gehören."""
        name = transform.attrib.pop(X + "Name", None)
        if name:
            owner = transform.getparent().getparent().get(X + "Name")
            for animation in self.root.iter(W + "DoubleAnimation"):
                if animation.get("Storyboard.TargetName") == name:
                    animation.set("Storyboard.TargetName", owner)
                    animation.set("Storyboard.TargetProperty", "RenderTransform.X")

    def node_ResourceDictionary(self, dictionary):
        source = dictionary.get("Source")
        if source:
            dictionary.tag = W + "ResourceInclude"
            dictionary.set("Source", "avares://AF.Mixer/" + source.lstrip("/").replace(".xaml", ".axaml"))

    def node_Hyperlink(self, link):
        """Ein Verweis im Text: bei Avalonia ein Knopf ohne Fläche."""
        run = link.find(W + "Run")
        block = link.getparent()
        block.tag = W + "HyperlinkButton"
        block.text = None
        block.set("Padding", "0")
        block.set("Click", link.get("RequestNavigate"))
        for key, value in link.attrib.items():
            if key.startswith("{"):
                block.set(key, value)
        block.set("Content", run.get("Text"))
        block.remove(link)

    def node_KeyBinding(self, binding):
        binding.tag = C + "KeyBinding"

    def node_MouseBinding(self, binding):
        binding.tag = C + "MouseBinding"

    def node_MenuItem(self, item):
        command = item.get("Command", "")
        if command.startswith("ApplicationCommands."):
            item.attrib.pop("Command")
            item.set(C + "TextEditing.Command", command.split(".")[1])

    def finish(self):
        """Umbauten, die das ganze Dokument brauchen."""
        if local(self.root) == "ResourceDictionary":
            for node in self.root:
                if local(node) == "DataTemplate" and X + "Key" not in node.attrib:
                    node.set(X + "Key", node.get("DataType"))
        for node in list(self.root.iter()):
            if not isinstance(node.tag, str):
                continue
            name = local(node)
            if node.get("Theme") in ROTATED_THEMES:
                holder = etree.SubElement(node, W + "LayoutTransform.LayoutTransform")
                etree.SubElement(holder, W + "RotateTransform").set("Angle", ROTATED_THEMES[node.get("Theme")])
                self.wrap_layout(holder)
            if name.endswith(".InputBindings"):
                collection = etree.Element(C + "InputBindingCollection")
                collection.text = node.text
                for binding in list(node):
                    collection.append(binding)
                node.tag, node.text = C + "InputBindings.Items", "\n"
                node.append(collection)
            elif name.endswith(".Resources"):
                self.move_templates(node)
            elif name.endswith(".LayoutTransform") and "LayoutTransformControl" not in name:
                self.wrap_layout(node)
            elif name.endswith(".RenderTransform"):
                owner = node.getparent()
                if "RenderTransformOrigin" not in owner.attrib:
                    owner.set("RenderTransformOrigin", "0%,0%")
            elif name in ("Popup", "Border", "TextBlock") and node.get("RenderTransform") and "RenderTransformOrigin" not in node.attrib:
                node.set("RenderTransformOrigin", "0%,0%")

    def move_templates(self, resources):
        """Datenvorlagen ohne Schlüssel gelten über ihren Typ; Avalonia führt sie in einer eigenen Liste."""
        container = resources[0] if len(resources) == 1 and local(resources[0]) == "ResourceDictionary" else resources
        owner = resources.getparent()
        sources = [node.get("Source") for node in container.iter(W + "ResourceInclude")]
        moved = [node for node in container if local(node) == "DataTemplate" and X + "Key" not in node.attrib]
        for source in sources:
            bridge = etree.Element(C + "DictionaryTemplates", Source=source)
            bridge.tail = "\n"
            moved.append(bridge)
        if not moved:
            return
        templates = etree.Element(resources.tag.replace(".Resources", ".DataTemplates"))
        templates.text, templates.tail = container.text, resources.tail
        for node in moved:
            if node.getparent() is not None:
                container.remove(node)
            templates.append(node)
        owner.insert(owner.index(resources) + 1, templates)
        if len(resources) == 0 and not (resources.text or "").strip():
            owner.remove(resources)

    def wrap_layout(self, node):
        element = node.getparent()
        parent, index = element.getparent(), element.getparent().index(element)
        wrapper = etree.Element(W + "LayoutTransformControl")
        wrapper.tail, element.tail = element.tail, "\n"
        for key in ("Grid.Row", "Grid.Column", "Grid.RowSpan", "Grid.ColumnSpan", "DockPanel.Dock", "HorizontalAlignment", "VerticalAlignment", "Margin", "IsVisible"):
            if key in element.attrib:
                wrapper.set(key, element.attrib.pop(key))
        element.remove(node)
        node.tag = W + "LayoutTransformControl.LayoutTransform"
        parent.remove(element)
        wrapper.append(node)
        wrapper.append(element)
        parent.insert(index, wrapper)


def escape(value, attribute):
    value = value.replace("&", "&amp;").replace("<", "&lt;").replace(">", "&gt;")
    if attribute:
        value = value.replace('"', "&quot;").replace("\n", "&#10;")
    return re.sub(r"[\ue000-\uf8ff]", lambda m: "&#x%X;" % ord(m[0]), value)


CLIPPING = {"Grid", "DockPanel"}


def serialize(root, prefixes):
    lines = []

    def name_of(tag, attribute):
        if not tag.startswith("{"):
            return tag
        namespace, name = tag[1:].split("}")
        if namespace == WPF:
            # Nur die Elemente selbst; ihre Eigenschaften („Grid.Row“) bleiben die von Avalonia.
            return "wpf:Wpf" + name if name in CLIPPING and not attribute else name
        return prefixes[namespace] + ":" + name

    def write(node, depth):
        pad = "  " * depth
        if not isinstance(node.tag, str):
            lines.append(pad + "<!--" + re.sub(r"\n\s*", "\n" + pad + "     ", node.text or "") + "-->")
            return
        tag = name_of(node.tag, False)
        attributes = []
        if depth == 0:
            attributes.append(f'xmlns="{AVALONIA}"')
            attributes += [f'xmlns:{prefix}="{namespace}"' for namespace, prefix in prefixes.items() if prefix]
        attributes += [f'{name_of(key, True)}="{escape(value, True)}"' for key, value in node.attrib.items()]
        line, indent = f"{pad}<{tag}", " " * (len(pad) + len(tag) + 2)
        head = []
        for attribute in attributes:
            if len(line) + len(attribute) + 1 > WRAP_AT and not line.isspace() and head + [line] != [f"{pad}<{tag}"]:
                head.append(line)
                line = indent + attribute
            else:
                line += " " + attribute
        head.append(line)
        children = list(node)
        text = (node.text or "").strip()
        inline = tag in ("TextBlock",) and any(local(child) in ("Run", "LineBreak", "Hyperlink") for child in children)
        if not children and not text:
            head[-1] += " />"
            lines.extend(head)
        elif not children:
            head[-1] += f">{escape(text, False)}</{tag}>"
            lines.extend(head)
        else:
            head[-1] += ">" + (escape(text, False) if text else "")
            lines.extend(head)
            if inline and not node.text and not any(child.tail for child in children):
                # Leerraum zwischen den Textstücken wäre sichtbar: ohne Umbruch schreiben, wenn im Original keiner steht.
                start = len(lines)
                for child in children:
                    write(child, 1)
                pieces = lines[start:]
                del lines[start:]
                lines[-1] += "".join(piece.strip() if piece.strip().startswith("<") else " " + piece.strip() for piece in pieces) + f"</{tag}>"
                return
            for child in children:
                write(child, depth + 1)
                if (child.tail or "").strip():
                    lines.append(pad + "  " + escape(child.tail.strip(), False))
            lines.append(f"{pad}</{tag}>")

    previous = root.getprevious()
    comments = []
    while previous is not None:
        comments.insert(0, previous)
        previous = previous.getprevious()
    for comment in comments:
        lines.append("<!--" + comment.text + "-->")
    write(root, 0)
    return "\n".join(lines) + "\n"


def convert_file(source, target, name):
    text = source.read_text(encoding="utf-8-sig")
    root = etree.fromstring(text.encode("utf-8"))
    prefixes = {XAML: "x"}
    replacements = {}
    for prefix, namespace in root.nsmap.items():
        if prefix in (None, "x", "shell"):
            continue
        if namespace.startswith("clr-namespace:System;"):
            continue
        prefixes[namespace] = prefix
    prefixes[COMPAT] = "wpf"
    for node in root.iter():
        if isinstance(node.tag, str) and node.tag.startswith("{clr-namespace:System;"):
            node.tag = X + local(node)
    converter = Converter(root, name)
    converter.convert(root)
    converter.finish()
    result = serialize(root, prefixes)
    result = re.sub(r'xmlns:(\w+)="clr-namespace:(AF\.Mixer\.App[\w.]*)"', r'xmlns:\1="using:\2"', result)
    result = re.sub(r'\bsystem:(Double|String|Boolean|Int32)', r'x:\1', result)
    for old, new in REPLACEMENTS.get(name, []):
        if old not in result:
            converter.note("Ersetzung ohne Treffer: " + old)
        result = result.replace(old, new)
    target.parent.mkdir(parents=True, exist_ok=True)
    target.write_text(result, encoding="utf-8")
    return converter.notes


def main():
    source_root, target_root = Path(sys.argv[1]), Path(sys.argv[2])
    names = sys.argv[3:] or [str(path.relative_to(source_root)) for path in sorted(source_root.rglob("*.xaml")) if not {"obj", "bin"} & set(path.parts)]
    for name in names:
        if name in HAND_WRITTEN:
            continue
        for note in convert_file(source_root / name, (target_root / name).with_suffix(".axaml"), name):
            print(note)


main()

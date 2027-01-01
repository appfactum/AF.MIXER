#!/usr/bin/env python3
"""Wandelt den C#-Quelltext der WPF-Oberfläche in die Schreibweise für Avalonia um (Anmeldung der Eigenschaften, Grundklassen, Ereignisse).

Aufruf: convert_csharp.py <Datei.cs> …   Die Dateien werden an Ort und Stelle geändert; bereits umgewandelte bleiben gleich.
Nach einer Übernahme aus dem Master genügt ein erneuter Lauf über die geänderten Dateien.
"""
import re
import sys


def matching(text, start):
    """Stelle der schließenden Klammer zu der an `start`."""
    depth = 0
    position = start
    while position < len(text):
        character = text[position]
        if character == '"':
            position += 1
            while text[position] != '"':
                position += 2 if text[position] == '\\' else 1
        elif character in '([{':
            depth += 1
        elif character in ')]}':
            depth -= 1
            if depth == 0:
                return position
        position += 1
    raise ValueError("Klammer fehlt")


def arguments(text):
    parts, depth, begin, position = [], 0, 0, 0
    while position < len(text):
        character = text[position]
        if character == '"':
            position += 1
            while text[position] != '"':
                position += 2 if text[position] == '\\' else 1
        elif character in '([{<' and not (character == '<' and text[position + 1] in ' ='):
            depth += 1
        elif character in ')]}' or (character == '>' and text[position - 1] not in ' =' and depth > 0):
            depth -= 1
        elif character == ',' and depth == 0:
            parts.append(text[begin:position])
            begin = position + 1
        position += 1
    parts.append(text[begin:])
    return [part.strip() for part in parts]


def register(text):
    pattern = re.compile(r'(static readonly )(DependencyProperty|DependencyPropertyKey)( \w+\s*=\s*)DependencyProperty\.(Register|RegisterAttached|RegisterReadOnly)\(')
    result, begin = [], 0
    while match := pattern.search(text, begin):
        opening = match.end() - 1
        closing = matching(text, opening)
        name, value_type, owner, *metadata = arguments(text[opening + 1:closing])
        value_type = re.fullmatch(r'typeof\((.*)\)', value_type, re.S)[1]
        owner_type = re.fullmatch(r'typeof\((.*)\)', owner, re.S)[1]
        metadata_text = metadata[0] if metadata else ''
        inner = re.match(r'new (?:Framework)?PropertyMetadata\((.*)\)$', metadata_text, re.S)
        default = arguments(inner[1])[0] if inner and inner[1].strip() else 'null'
        if default == 'null' and not value_type.endswith('?'):
            value_type += '?'
        kind = match[4]
        # Zeilenumbrüche der Aufrufe behalten
        after_open = re.match(r'\s*', text[opening + 1:])[0]
        if kind == 'RegisterAttached':
            call = f'DependencyProperty.RegisterAttached<{value_type}>({after_open}{name}, {owner}' + (f', {metadata_text}' if metadata_text else '') + ')'
            field_type = f'AttachedProperty<{value_type}>'
        else:
            call = f'DependencyProperty.Register<{owner_type}, {value_type}>({after_open}{name}' + (f', {metadata_text}' if metadata_text else '') + ')'
            field_type = f'StyledProperty<{value_type}>'
        result.append(text[begin:match.start()] + match[1] + field_type + match[3] + call)
        begin = closing + 1
    return ''.join(result) + text[begin:]


BASES = {'FrameworkElement': 'WpfElement', 'RangeBase': 'WpfRangeBase', 'Panel': 'WpfPanel', 'System.Windows.Controls.Panel': 'WpfPanel',
         'Decorator': 'WpfDecorator', 'Control': 'WpfControl', 'System.Windows.Controls.Control': 'WpfControl', 'UserControl': 'WpfUserControl'}
EVENTS = 'PreviewMouseDown|PreviewMouseLeftButtonDown|PreviewMouseLeftButtonUp|PreviewMouseMove|PreviewMouseWheel|MouseLeftButtonDown|MouseLeftButtonUp|MouseMove|MouseLeave|MouseEnter|MouseWheel|MouseDoubleClick|PreviewKeyDown|PreviewKeyUp|IsVisibleChanged|DataContextChanged|LostKeyboardFocus|GotKeyboardFocus|LostMouseCapture'


def add_handlers(text):
    pattern = re.compile(r'(?m)^(\s*)((?:[\w.!]+\.)?)(' + EVENTS + r') \+= ')
    begin = 0
    while match := pattern.search(text, begin):
        position, depth = match.end(), 0
        while not (text[position] == ';' and depth == 0):
            depth += {'(': 1, '{': 1, ')': -1, '}': -1}.get(text[position], 0)
            position += 1
        target = match[2] or 'this.'
        replacement = f'{match[1]}{target}Add{match[3]}Handler({text[match.end():position]})'
        text = text[:match.start()] + replacement + text[position:]
        begin = match.start() + 1
    return text


def register_helpers(text):
    """Anmeldungen über eine eigene Hilfsmethode („RegisterBrush“)."""
    types = {}
    pattern = re.compile(r'(static )DependencyProperty( (\w+)\([^)]*\)\s*=> )DependencyProperty\.Register\((\s*)name, typeof\((.*?)\), typeof\((\w+)\), ', re.S)

    def replace(match):
        types[match[3]] = match[5]
        return f'{match[1]}StyledProperty<{match[5]}>{match[2]}DependencyProperty.Register<{match[6]}, {match[5]}>({match[4]}name, '

    text = pattern.sub(replace, text)
    return re.sub(r'readonly DependencyProperty (\w+ = (\w+)\()', lambda match: f'readonly StyledProperty<{types[match[2]]}> {match[1]}' if match[2] in types else match[0], text)


def read_only(text):
    """Nur lesbare Eigenschaften: aus Schlüssel und Eigenschaft wird eine."""
    return re.sub(
        r'    private static readonly DependencyPropertyKey (\w+)PropertyKey = (DependencyProperty\.Register\w*\(.*?\));\n\n(    /// <summary>[^\n]*\n)    public static readonly DependencyProperty \1Property = \1PropertyKey\.DependencyProperty;',
        r'\3    public static readonly DependencyProperty \1Property = \2;', text, flags=re.S)


def convert(text):
    text = register_helpers(register(read_only(text)))
    text = re.sub(r'(class \w+(?:\([^)]*\))?\s*:\s*)(' + '|'.join(re.escape(base) for base in BASES) + r')\b(?![.<])', lambda match: match[1] + BASES[match[2]], text)
    text = re.sub(r'(?m)^using System\.Windows\.(Controls|Controls\.Primitives|Automation|Automation\.Peers|Automation\.Provider|Threading|Data|Media\.Animation|Interop|Shapes|Shell|Navigation|Markup);\n', '', text)
    text = re.sub(r'(?m)^((?!using ).*)$', lambda line: re.sub(r'\bSystem\.Windows\.(?:Controls\.Primitives|Controls|Input|Threading|Automation\.Peers|Automation|Data|Shapes|Media)\.(?=[A-Z])', '', line[1]), text)
    text = text.replace(' is Visual or Media3D.Visual3D', ' is Visual')
    text = re.sub(r'object(\[\])? Convert(Back)?\(object value, Type targetType, object parameter', r'object\1 Convert\2(object? value, Type targetType, object? parameter', text)
    text = text.replace('Convert(object[] values, Type targetType, object parameter', 'Convert(IList<object?> values, Type targetType, object? parameter').replace('{ Length: >= 2 } && values.Skip', '{ Count: >= 2 } && values.Skip')
    text = re.sub(r'\n\n    /// <inheritdoc />\n    public object\[\] ConvertBack\(object value, Type\[\] targetTypes[^\n]*', '', text)
    text = text.replace('Binding.DoNothing', 'Avalonia.Data.BindingOperations.DoNothing')
    text = re.sub(r'(?m)^ *[\w.!]+\.Freeze\(\);\n', '', text)
    text = re.sub(r'(?m)^ *(?:\w+\.)?SnapsToDevicePixels = true;\n', '', text)
    text = re.sub(r'StartLineCap = (PenLineCap\.\w+), EndLineCap = PenLineCap\.\w+', r'LineCap = \1', text)
    text = re.sub(r'(?:, )?\bDashCap = PenLineCap\.\w+', '', text)
    text = re.sub(r'PlacementMode\.(Bottom|Top)\b', r'PlacementMode.\1EdgeAlignedLeft', text)
    text = re.sub(r'PlacementMode\.(Right|Left)\b(?!Edge)', r'PlacementMode.\1EdgeAlignedTop', text)
    text = re.sub(r'PlacementMode\.Mouse(Point)?\b', 'PlacementMode.Pointer', text)
    text = text.replace('SweepDirection.Counterclockwise', 'SweepDirection.CounterClockwise').replace(', PasswordBox', '').replace('PasswordBox or ', '').replace(' or PasswordBox', '')
    text = re.sub(r'new DragEventHandler\((\w+)\)', r'\1', text)
    text = re.sub(r'\bUIElement\.Preview(Drag\w+Event)', r'DragDrop.\1', text)
    text = re.sub(r'(?:UIElement|FrameworkElement|Control)\.(Drag(?:Over|Leave|Enter)Event|DropEvent|AllowDropProperty)', r'DragDrop.\1', text)
    text = re.sub(r'\.Inflate\((-?[\w.]+), (-?[\w.]+)\)', r'.Inflate(new Thickness(\1, \2))', text)
    text = re.sub(r'(?m)^ *FocusVisualStyle = null;\n', '', text)
    text = re.sub(r'(?m)^( *)(\w[\w.]*)\.ContextMenu\.IsOpen = true;', r'\1\2.ContextMenu.Open(\2);', text)
    text = re.sub(r'(?m)^( *Brush \w+ = )(.*)\.Clone(?:CurrentValue)?\(\);\n *\w+\.Opacity = (.*);$', r'\1\2.WithOpacity(\3);', text)
    text = re.sub(r'\bStyle = \(Style\)', 'Theme = (Style)', text)
    text = re.sub(r'\.Style = (\(Style|\w*[sS]tyle;)', r'.Theme = \1', text)
    text = re.sub(r'\b(\w*[mM]enu)\.IsOpen = true;', r'\1.OpenAtTarget();', text)
    text = text.replace('InternalChildren', 'Children').replace('(Color)ColorConverter.ConvertFromString(', 'Color.Parse(').replace('Palette.Contains(', 'Palette.ContainsKey(')
    text = text.replace('DashStyles.Solid', 'null').replace('AllowsTransparency = true, ', '').replace('IsCheckable = true', 'ToggleType = Avalonia.Controls.MenuItemToggleType.CheckBox')
    text = re.sub(r'\b(\w+)\.TranslatePoint\(', r'\1.PointIn(', text).replace('.ItemContainerGenerator.ContainerFromItem(', '.ContainerFromItem(')
    text = text.replace('StartLineCap = cap, EndLineCap = cap', 'LineCap = cap').replace('{ EndLineCap = ', '{ LineCap = ').replace('pen.StartLineCap =', 'pen.LineCap =')
    text = re.sub(r'(?m)^ *pen\.EndLineCap = .*;\n', '', text)
    text = text.replace('SetResourceReference(StyleProperty,', 'SetResourceReference(ThemeProperty,')
    text = add_handlers(text)
    text = re.sub(r'\bIsVisible\b(?!\s*(=[^=]|Changed))(?=[^"]*(?:"[^"]*"[^"]*)*$)', 'IsVisibleInTree', text, flags=re.M) if 'IsVisibleInTree' not in text else text
    text = text.replace('protected override void OnPropertyChanged(DependencyPropertyChangedEventArgs', 'protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs')
    text = re.sub(r'\bFocusableProperty\.OverrideMetadata\(typeof\((\w+)\), new FrameworkPropertyMetadata\((\w+)\)\)', r'FocusableProperty.OverrideDefaultValue<\1>(\2)', text)
    text = re.sub(r'\b(\w+Property)\.OverrideMetadata\(typeof\((\w+)\), new FrameworkPropertyMetadata\(([^()]+)\)\)', r'\1.OverrideDefaultValue<\2>(\3)', text)
    text = re.sub(r'\n    public static readonly DependencyProperty (\w+)Property = \1PropertyKey\.DependencyProperty;', '', text)
    text = re.sub(r'private static readonly StyledProperty<([^=]+)> (\w+)PropertyKey =', r'public static readonly StyledProperty<\1> \2Property =', text)
    text = re.sub(r'\b(\w+)PropertyKey\b', r'\1Property', text)
    text = text.replace('OnRenderSizeChanged(SizeChangedInfo ', 'OnRenderSizeChanged(SizeChangedEventArgs ')
    text = text.replace('OnLostMouseCapture(MouseEventArgs ', 'OnLostMouseCapture(RoutedEventArgs ')
    text = re.sub(r'On(Got|Lost)KeyboardFocus\(KeyboardFocusChangedEventArgs ', r'On\1KeyboardFocus(FocusChangedEventArgs ', text)
    return text


for path in sys.argv[1:]:
    with open(path, encoding='utf-8-sig', newline='') as file:
        original = file.read()
    line_end = '\r\n' if '\r\n' in original else '\n'
    converted = convert(original.replace('\r\n', '\n')).replace('\n', line_end)
    if converted != original:
        with open(path, 'w', encoding='utf-8', newline='') as file:
            file.write(converted)

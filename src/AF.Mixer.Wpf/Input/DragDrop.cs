using Avalonia;
using Avalonia.Input;
using Avalonia.Platform.Storage;
using System.Windows.Input;

namespace System.Windows;

/// <summary>Zusatztasten beim Ziehen.</summary>
[Flags]
public enum DragDropKeyStates
{
    /// <summary>Keine.</summary>
    None = 0,

    /// <summary>Umschalttaste.</summary>
    ShiftKey = 4,

    /// <summary>Strg.</summary>
    ControlKey = 8,

    /// <summary>Alt.</summary>
    AltKey = 32,
}

/// <summary>Namen der Datenformate von Windows.</summary>
public static class DataFormats
{
    /// <summary>Dateien aus dem Explorer.</summary>
    public const string FileDrop = "FileDrop";
}

/// <summary>Gezogene Daten.</summary>
public interface IDataObject
{
    /// <summary>True, wenn es Daten in diesem Format gibt.</summary>
    bool GetDataPresent(string format);

    /// <summary>True, wenn es Daten dieses Typs gibt.</summary>
    bool GetDataPresent(Type format);

    /// <summary>Daten in diesem Format oder null.</summary>
    object? GetData(string format);

    /// <summary>Daten dieses Typs oder null.</summary>
    object? GetData(Type format);
}

/// <summary>Daten, die innerhalb des Programms gezogen werden.</summary>
public sealed class DataObject(string format, object data) : IDataObject
{
    /// <summary>Erzeugt die Daten mit ihrem Typ als Format.</summary>
    public DataObject(Type format, object data)
        : this(format.FullName!, data)
    {
    }

    /// <inheritdoc />
    public bool GetDataPresent(string requestedFormat) => requestedFormat == format;

    /// <inheritdoc />
    public bool GetDataPresent(Type requestedFormat) => GetDataPresent(requestedFormat.FullName!);

    /// <inheritdoc />
    public object? GetData(string requestedFormat) => requestedFormat == format ? data : null;

    /// <inheritdoc />
    public object? GetData(Type requestedFormat) => GetData(requestedFormat.FullName!);
}

/// <summary>Daten, die aus einem anderen Programm kommen (Dateien aus dem Explorer).</summary>
internal sealed class ForeignDataObject(IDataTransfer transfer) : IDataObject
{
    /// <inheritdoc />
    public bool GetDataPresent(string format) => format == DataFormats.FileDrop && transfer.Contains(DataFormat.File);

    /// <inheritdoc />
    public bool GetDataPresent(Type format) => false;

    /// <inheritdoc />
    public object? GetData(string format)
        => GetDataPresent(format) ? transfer.TryGetFiles()?.Select(file => file.TryGetLocalPath()).OfType<string>().ToArray() : null;

    /// <inheritdoc />
    public object? GetData(Type format) => null;
}

/// <summary>Ziehen und Ablegen mit den Aufrufen von WPF.</summary>
public static class DragDropExtensions
{
    // macOS zieht nur, was auch in der Zwischenablage stehen könnte; ohne solchen Eintrag bricht es das ganze Programm ab.
    private static readonly DataFormat<string> s_marker = OperatingSystem.IsMacOS()
        ? DataFormat.CreateStringApplicationFormat("AF.Mixer.Drag")
        : DataFormat.CreateInProcessFormat<string>("AF.Mixer.Drag");
    private static DataObject? s_current;

    extension(DragDrop)
    {
        /// <summary>Beginnt das Ziehen und kehrt erst nach dem Ablegen zurück.</summary>
        public static DragDropEffects DoDragDrop(AvaloniaObject source, DataObject data, DragDropEffects allowedEffects)
        {
            if (Mouse.LastPressed is not { } pressed)
            {
                return DragDropEffects.None;
            }

            DataTransfer transfer = new();
            transfer.Add(DataTransferItem.Create(s_marker, "1"));
            s_current = data;
            try
            {
                return ModalLoop.Wait(DragDrop.DoDragDropAsync(pressed, transfer, allowedEffects));
            }
            finally
            {
                s_current = null;
            }
        }
    }

    extension(DragEventArgs dragArguments)
    {
        /// <summary>Gezogene Daten.</summary>
        public IDataObject Data => s_current is { } current ? current : new ForeignDataObject(dragArguments.DataTransfer);

        /// <summary>Wirkung, die das Ziel zulässt.</summary>
        public DragDropEffects Effects
        {
            get => dragArguments.DragEffects;
            set => dragArguments.DragEffects = value;
        }

        /// <summary>Zusatztasten.</summary>
        public DragDropKeyStates KeyStates
        {
            get
            {
                DragDropKeyStates states = DragDropKeyStates.None;
                KeyModifiers modifiers = Keyboard.Normalize(dragArguments.KeyModifiers);
                if ((modifiers & KeyModifiers.Shift) != 0)
                {
                    states |= DragDropKeyStates.ShiftKey;
                }

                if ((modifiers & KeyModifiers.Control) != 0)
                {
                    states |= DragDropKeyStates.ControlKey;
                }

                if ((modifiers & KeyModifiers.Alt) != 0)
                {
                    states |= DragDropKeyStates.AltKey;
                }

                return states;
            }
        }

        /// <summary>Element, von dem das Ereignis ausging.</summary>
        public object? OriginalSource => dragArguments.Source;
    }
}

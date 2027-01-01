using Avalonia.Controls;
using Avalonia.Platform.Storage;
using System.Windows;

namespace Microsoft.Win32;

/// <summary>Gemeinsames der Dateidialoge.</summary>
public abstract class FileDialog
{
    /// <summary>Titel.</summary>
    public string Title { get; set; } = string.Empty;

    /// <summary>Dateiarten in der Schreibweise von Windows („Text (*.txt)|*.txt|…“).</summary>
    public string Filter { get; set; } = string.Empty;

    /// <summary>Ordner, der zuerst gezeigt wird.</summary>
    public string InitialDirectory { get; set; } = string.Empty;

    /// <summary>Vorgeschlagener und gewählter Dateiname.</summary>
    public string FileName { get; set; } = string.Empty;

    /// <summary>Endung, die ergänzt wird.</summary>
    public string DefaultExt { get; set; } = string.Empty;

    /// <summary>True, um die Endung zu ergänzen.</summary>
    public bool AddExtension { get; set; }

    /// <summary>True: nur vorhandene Dateien.</summary>
    public bool CheckFileExists { get; set; }

    /// <summary>Zeigt den Dialog; true, wenn etwas gewählt wurde.</summary>
    public abstract bool? ShowDialog(Avalonia.Controls.Window? owner);

    /// <summary>Dateiarten für Avalonia.</summary>
    protected IReadOnlyList<FilePickerFileType> FileTypes()
    {
        string[] parts = Filter.Split('|', StringSplitOptions.RemoveEmptyEntries);
        List<FilePickerFileType> types = [];
        for (int partIndex = 0; partIndex + 1 < parts.Length; partIndex += 2)
        {
            string[] patterns = parts[partIndex + 1].Split(';');
            if (!OperatingSystem.IsWindows())
            {
                // Dort zählt die Schreibweise („SONG.WAV“), und „*.*“ verlangt einen Punkt im Namen.
                patterns = [.. patterns.Select(pattern => pattern == "*.*" ? "*" : pattern).SelectMany(pattern => new[] { pattern, pattern.ToUpperInvariant() }).Distinct()];
            }

            types.Add(new FilePickerFileType(parts[partIndex]) { Patterns = patterns });
        }

        return types;
    }

    /// <summary>Ordner, in dem der Dialog beginnt.</summary>
    protected static IStorageFolder? StartFolder(IStorageProvider storage, string directory)
        => directory.Length > 0 && Directory.Exists(directory) ? ModalLoop.Wait(storage.TryGetFolderFromPathAsync(directory)) : null;
}

/// <summary>Datei öffnen.</summary>
public sealed class OpenFileDialog : FileDialog
{
    /// <summary>True, um mehrere Dateien zu erlauben.</summary>
    public bool Multiselect { get; set; }

    /// <summary>Gewählte Dateien.</summary>
    public string[] FileNames { get; private set; } = [];

    /// <inheritdoc />
    public override bool? ShowDialog(Avalonia.Controls.Window? owner)
    {
        if ((owner ?? WindowExtensions.ActiveWindow)?.StorageProvider is not { } storage)
        {
            return false;
        }

        IReadOnlyList<IStorageFile> files = ModalLoop.Wait(storage.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = Title,
            AllowMultiple = Multiselect,
            FileTypeFilter = FileTypes(),
            SuggestedStartLocation = StartFolder(storage, InitialDirectory),
        }));
        FileNames = files.Select(file => file.TryGetLocalPath()).OfType<string>().ToArray();
        FileName = FileNames.Length > 0 ? FileNames[0] : string.Empty;
        return FileNames.Length > 0;
    }
}

/// <summary>Datei speichern.</summary>
public sealed class SaveFileDialog : FileDialog
{
    /// <inheritdoc />
    public override bool? ShowDialog(Avalonia.Controls.Window? owner)
    {
        if ((owner ?? WindowExtensions.ActiveWindow)?.StorageProvider is not { } storage)
        {
            return false;
        }

        IStorageFile? file = ModalLoop.Wait(storage.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = Title,
            SuggestedFileName = Path.GetFileName(FileName),
            DefaultExtension = DefaultExt.TrimStart('.'),
            FileTypeChoices = FileTypes(),
            ShowOverwritePrompt = true,
            SuggestedStartLocation = StartFolder(storage, InitialDirectory),
        }));
        if (file?.TryGetLocalPath() is not { } path)
        {
            return false;
        }

        FileName = AddExtension && DefaultExt.Length > 0 && !Path.HasExtension(path) ? path + "." + DefaultExt.TrimStart('.') : path;
        return true;
    }
}

/// <summary>Ordner wählen.</summary>
public sealed class OpenFolderDialog
{
    /// <summary>Titel.</summary>
    public string Title { get; set; } = string.Empty;

    /// <summary>Ordner, der zuerst gezeigt wird.</summary>
    public string InitialDirectory { get; set; } = string.Empty;

    /// <summary>In WPF mehrere Ordner; hier immer einer.</summary>
    public bool Multiselect { get; set; }

    /// <summary>Gewählter Ordner.</summary>
    public string FolderName { get; set; } = string.Empty;

    /// <summary>Zeigt den Dialog; true, wenn etwas gewählt wurde.</summary>
    public bool? ShowDialog(Avalonia.Controls.Window? owner)
    {
        if ((owner ?? WindowExtensions.ActiveWindow)?.StorageProvider is not { } storage)
        {
            return false;
        }

        string startDirectory = Directory.Exists(FolderName) ? FolderName : InitialDirectory;
        IReadOnlyList<IStorageFolder> folders = ModalLoop.Wait(storage.OpenFolderPickerAsync(new FolderPickerOpenOptions
        {
            Title = Title,
            SuggestedStartLocation = Directory.Exists(startDirectory) ? ModalLoop.Wait(storage.TryGetFolderFromPathAsync(startDirectory)) : null,
        }));
        if (folders is not [{ } folder, ..] || folder.TryGetLocalPath() is not { } path)
        {
            return false;
        }

        FolderName = path;
        return true;
    }
}

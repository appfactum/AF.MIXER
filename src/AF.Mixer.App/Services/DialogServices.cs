using System.Windows;
using AF.Mixer.App.Views;
using AF.Mixer.Engine.Playback;
using AF.Mixer.Model;
using AF.Mixer.ViewModels;
using AF.Mixer.ViewModels.Menus;
using AF.Mixer.ViewModels.Services;
using Microsoft.Win32;

namespace AF.Mixer.App.Services;

/// <summary>Öffnen- und Speichern-Dialoge von Windows, mit übersetzten Titeln.</summary>
public sealed class FileDialogService : IFileDialogService
{
    private readonly ILocalizationService _localizationService;

    /// <summary>Erzeugt den Dienst.</summary>
    public FileDialogService(ILocalizationService localizationService)
    {
        _localizationService = localizationService;
    }

    private string ProjectFilter => $"{_localizationService["File_FilterName"]} (*{ProjectSerializer.FileExtension})|*{ProjectSerializer.FileExtension}";

    /// <inheritdoc />
    public string? ShowOpenProjectDialog()
    {
        OpenFileDialog openFileDialog = new()
        {
            Title = _localizationService["File_OpenDialogTitle"],
            Filter = ProjectFilter,
            CheckFileExists = true,
        };
        return openFileDialog.ShowDialog(DialogOwner()) == true ? openFileDialog.FileName : null;
    }

    /// <inheritdoc />
    public string? ShowSaveProjectDialog(string suggestedFileName, string? initialDirectory = null)
    {
        SaveFileDialog saveFileDialog = new()
        {
            InitialDirectory = ExistingOrEmpty(initialDirectory),
            Title = _localizationService["File_SaveDialogTitle"],
            Filter = ProjectFilter,
            FileName = suggestedFileName,
            AddExtension = true,
            DefaultExt = ProjectSerializer.FileExtension,
        };
        return saveFileDialog.ShowDialog(DialogOwner()) == true ? saveFileDialog.FileName : null;
    }

    /// <inheritdoc />
    public string? ShowFolderDialog(string title, string? initialDirectory)
    {
        OpenFolderDialog folderDialog = new()
        {
            Title = title,
            InitialDirectory = ExistingOrEmpty(initialDirectory is { Length: > 0 } ? Path.GetDirectoryName(initialDirectory.TrimEnd('\\', '/')) ?? initialDirectory : null),
            FolderName = initialDirectory ?? string.Empty,
        };
        return folderDialog.ShowDialog(DialogOwner()) == true ? folderDialog.FolderName : null;
    }

    // Nur vorhandene Ordner vorschlagen (sonst öffnet Windows einen beliebigen).
    private static string ExistingOrEmpty(string? directory) => directory is { Length: > 0 } && Directory.Exists(directory) ? directory : string.Empty;

    private string MidiFilter => $"{_localizationService["File_FilterMidi"]} (*.mid;*.midi;*.midi2;*.smf;*.kar;*.rmi)|*.mid;*.midi;*.midi2;*.smf;*.kar;*.rmi|{_localizationService["File_FilterAll"]} (*.*)|*.*";

    /// <inheritdoc />
    public string? ShowOpenMidiFileDialog()
    {
        OpenFileDialog openFileDialog = new()
        {
            Title = _localizationService["File_OpenMidiDialogTitle"],
            Filter = MidiFilter,
            CheckFileExists = true,
        };
        return openFileDialog.ShowDialog(DialogOwner()) == true ? openFileDialog.FileName : null;
    }

    /// <inheritdoc />
    public string? ShowSaveMidiFileDialog(string suggestedFileName, string? initialDirectory = null)
    {
        SaveFileDialog saveFileDialog = new()
        {
            Title = _localizationService["File_SaveMidiDialogTitle"],
            Filter = $"{_localizationService["File_FilterMidi"]} (*.mid)|*.mid|{_localizationService["File_FilterMidi2"]} (*.midi2)|*.midi2",
            DefaultExt = ".mid",
            AddExtension = true,
            FileName = SanitizeFileName(suggestedFileName),
            InitialDirectory = ExistingOrEmpty(initialDirectory),
        };
        return saveFileDialog.ShowDialog(DialogOwner()) == true ? saveFileDialog.FileName : null;
    }

    /// <inheritdoc />
    public string? ShowOpenSystemExclusiveDialog()
    {
        OpenFileDialog openFileDialog = new()
        {
            Title = _localizationService["Sysex_SendFile"],
            Filter = $"{_localizationService["File_FilterSysex2"]} (*.syx)|*.syx|{_localizationService["File_FilterAll"]} (*.*)|*.*",
            CheckFileExists = true,
        };
        return openFileDialog.ShowDialog(DialogOwner()) == true ? openFileDialog.FileName : null;
    }

    /// <inheritdoc />
    public string? ShowSaveSystemExclusiveDialog(string suggestedFileName)
    {
        SaveFileDialog saveFileDialog = new()
        {
            Title = _localizationService["Sysex_Save"],
            Filter = $"{_localizationService["File_FilterSysex2"]} (*.syx)|*.syx",
            DefaultExt = ".syx",
            AddExtension = true,
            FileName = SanitizeFileName(suggestedFileName),
        };
        return saveFileDialog.ShowDialog(DialogOwner()) == true ? saveFileDialog.FileName : null;
    }

    /// <inheritdoc />
    public string? ShowSaveVideoFileDialog(string suggestedFileName, string? initialDirectory)
    {
        SaveFileDialog saveFileDialog = new()
        {
            Title = _localizationService["Visualizer_ExportVideo"],
            Filter = "MP4 (*.mp4)|*.mp4",
            DefaultExt = ".mp4",
            AddExtension = true,
            FileName = SanitizeFileName(suggestedFileName),
            InitialDirectory = ExistingOrEmpty(initialDirectory),
        };
        return saveFileDialog.ShowDialog(DialogOwner()) == true ? saveFileDialog.FileName : null;
    }

    /// <inheritdoc />
    public string? ShowOpenProgramDialog(string title)
    {
        OpenFileDialog openFileDialog = new()
        {
            Title = title,
            Filter = $"{_localizationService["File_FilterPrograms"]} (*.exe)|*.exe|{_localizationService["File_FilterAll"]} (*.*)|*.*",
            CheckFileExists = true,
        };
        return openFileDialog.ShowDialog(DialogOwner()) == true ? openFileDialog.FileName : null;
    }

    /// <inheritdoc />
    public string? ShowOpenAudioFileDialog(string title)
    {
        OpenFileDialog openFileDialog = new()
        {
            Title = title,
            Filter = $"{_localizationService["File_FilterAudio"]} (*.wav;*.mp3;*.flac;*.aif;*.aiff;*.m4a;*.ogg)|*.wav;*.mp3;*.flac;*.aif;*.aiff;*.m4a;*.ogg|{_localizationService["File_FilterAll"]} (*.*)|*.*",
            CheckFileExists = true,
        };
        return openFileDialog.ShowDialog(DialogOwner()) == true ? openFileDialog.FileName : null;
    }

    /// <inheritdoc />
    public IReadOnlyList<string> ShowOpenAudioFilesDialog(string title)
    {
        OpenFileDialog openFileDialog = new()
        {
            Title = title,
            Filter = $"{_localizationService["File_FilterAudio"]} (*.wav;*.mp3;*.flac;*.aif;*.aiff;*.m4a;*.ogg)|*.wav;*.mp3;*.flac;*.aif;*.aiff;*.m4a;*.ogg|{_localizationService["File_FilterAll"]} (*.*)|*.*",
            CheckFileExists = true,
            Multiselect = true,
        };
        return openFileDialog.ShowDialog(DialogOwner()) == true ? openFileDialog.FileNames : [];
    }

    /// <inheritdoc />
    public IReadOnlyList<string> ShowOpenSampleFilesDialog(string title)
    {
        OpenFileDialog openFileDialog = new()
        {
            Title = title,
            Filter = $"{_localizationService["File_FilterSamples"]} (*.wav;*.aif;*.aiff;*.flac;*.mp3;*.ogg;*.sf2;*.sfz)|*.wav;*.aif;*.aiff;*.flac;*.mp3;*.ogg;*.sf2;*.sfz|{_localizationService["File_FilterAudio"]} (*.wav;*.aif;*.aiff;*.flac;*.mp3;*.ogg)|*.wav;*.aif;*.aiff;*.flac;*.mp3;*.ogg|SoundFont 2 (*.sf2)|*.sf2|SFZ (*.sfz)|*.sfz|{_localizationService["File_FilterAll"]} (*.*)|*.*",
            CheckFileExists = true,
            Multiselect = true,
        };
        Window dialogOwner = ActiveWindow();
        AF.Mixer.Model.DiagnosticsLog.Write("dialog: open file (ShowOpenSampleFilesDialog), owner " + dialogOwner.GetType().Name);
        bool? dialogResult = openFileDialog.ShowDialog(dialogOwner);
        AF.Mixer.Model.DiagnosticsLog.Write("dialog: closed, result " + (dialogResult?.ToString() ?? "-"));
        return dialogResult == true ? openFileDialog.FileNames : [];
    }

    /// <inheritdoc />
    public string? ShowOpenModelFileDialog(string title)
    {
        OpenFileDialog openFileDialog = new()
        {
            Title = title,
            Filter = $"ONNX (*.onnx)|*.onnx|{_localizationService["File_FilterAll"]} (*.*)|*.*",
            CheckFileExists = true,
        };
        return openFileDialog.ShowDialog(ActiveWindow()) == true ? openFileDialog.FileName : null;
    }

    // Das gerade aktive Fenster (etwa ein Instrument-Fenster), sonst das Hauptfenster.
    internal static Window ActiveWindow()
        => Application.Current.Windows.OfType<Window>().FirstOrDefault(window => window.IsActive) ?? Application.Current.MainWindow;

    /// <summary>Besitzer eines Dialogs: das ausgelagerte Mixer-Fenster, wenn es gerade aktiv ist, sonst das Hauptfenster.</summary>
    internal static Window DialogOwner()
        => ActiveWindow() is DetachedWindow detachedWindow ? detachedWindow : Application.Current.MainWindow;

    /// <inheritdoc />
    public void ShowInFileExplorer(string filePath)
    {
        try
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("explorer.exe", "/select,\"" + filePath + "\"") { UseShellExecute = true });
        }
        catch (Exception exception) when (exception is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            // Ohne Explorer bleibt es beim Pfad in der Statuszeile.
        }
    }

    /// <inheritdoc />
    public string? ShowOpenSoundFileDialog(SoundFileKind soundFileKind)
    {
        string filter = soundFileKind switch
        {
            SoundFileKind.Dx7Sysex => $"{_localizationService["File_FilterSysex"]} (*.syx)|*.syx|{_localizationService["File_FilterAll"]} (*.*)|*.*",
            SoundFileKind.Wavetable => $"WAV (*.wav)|*.wav|{_localizationService["File_FilterAll"]} (*.*)|*.*",
            SoundFileKind.SoundBank => $"{_localizationService["File_FilterSoundBanks"]} (*.sf2;*.sf3;*.dls)|*.sf2;*.sf3;*.dls|{_localizationService["File_FilterAll"]} (*.*)|*.*",
            _ => $"{_localizationService["File_FilterSampleLibraries"]} (*.sf2;*.sf3;*.sfz;*.wav)|*.sf2;*.sf3;*.sfz;*.wav|SoundFont (*.sf2;*.sf3)|*.sf2;*.sf3|SFZ (*.sfz)|*.sfz|WAV (*.wav)|*.wav",
        };
        OpenFileDialog openFileDialog = new()
        {
            Title = _localizationService["File_OpenSoundDialogTitle"],
            Filter = filter,
            CheckFileExists = true,
        };
        Window dialogOwner = DialogOwner();
        AF.Mixer.Model.DiagnosticsLog.Write("dialog: open file (ShowOpenSoundFileDialog), owner " + dialogOwner.GetType().Name);
        bool? dialogResult = openFileDialog.ShowDialog(dialogOwner);
        AF.Mixer.Model.DiagnosticsLog.Write("dialog: closed, result " + (dialogResult?.ToString() ?? "-"));
        return dialogResult == true ? openFileDialog.FileName : null;
    }

    private static string SanitizeFileName(string fileName)
    {
        HashSet<char> invalidCharacters = [.. Path.GetInvalidFileNameChars()];
        string sanitizedName = string.Concat(fileName.Select(character => invalidCharacters.Contains(character) ? '_' : character)).Trim();
        return string.IsNullOrEmpty(sanitizedName) ? "AF.MIXER Export" : sanitizedName;
    }
}

/// <summary>Zeigt die Dialogfenster der Anwendung.</summary>
public sealed class DialogService : IDialogService
{
    private HelpCenterWindow? _helpCenterWindow;

    /// <inheritdoc />
    public bool ShowAudioSettings(AudioSettingsViewModel audioSettingsViewModel)
    {
        AudioSettingsWindow audioSettingsWindow = new()
        {
            DataContext = audioSettingsViewModel,
            Owner = FileDialogService.DialogOwner(),
        };
        return audioSettingsWindow.ShowDialog() == true;
    }

    /// <inheritdoc />
    public bool ShowExport(ViewModels.Export.ExportViewModel exportViewModel)
    {
        ExportWindow exportWindow = new()
        {
            DataContext = exportViewModel,
            Owner = FileDialogService.DialogOwner(),
        };
        return exportWindow.ShowDialog() == true;
    }

    /// <inheritdoc />
    public void ShowHelpCenter(ViewModels.Help.HelpCenterViewModel helpCenter)
    {
        if (_helpCenterWindow is { IsLoaded: true } openWindow)
        {
            if (openWindow.WindowState == WindowState.Minimized)
            {
                openWindow.WindowState = WindowState.Normal;
            }

            openWindow.Activate();
            return;
        }

        _helpCenterWindow = new HelpCenterWindow
        {
            DataContext = helpCenter,
            Owner = Application.Current.MainWindow,
        };
        _helpCenterWindow.Closed += (_, _) => _helpCenterWindow = null;
        _helpCenterWindow.Show();
    }

    /// <inheritdoc />
    public bool ShowMasterAssistant(ViewModels.Assist.MasterAssistantViewModel masterAssistant)
    {
        MasterAssistantWindow window = new()
        {
            DataContext = masterAssistant,
            Owner = FileDialogService.DialogOwner(),
        };
        return window.ShowDialog() == true;
    }

    /// <inheritdoc />
    public int? ShowItemPicker(string title, IReadOnlyList<string> items, int initiallySelectedIndex)
    {
        ItemPickerWindow itemPickerWindow = new(title, items, initiallySelectedIndex) { Owner = FileDialogService.DialogOwner() };
        return itemPickerWindow.ShowDialog() == true ? itemPickerWindow.SelectedItemIndex : null;
    }

    /// <inheritdoc />
    public IReadOnlyList<bool>? ShowMultiChoice(string title, string message, IReadOnlyList<string> items, IReadOnlyList<bool> initiallyChecked)
    {
        MultiChoiceWindow window = new(title, message, items, initiallyChecked) { Owner = FileDialogService.DialogOwner() };
        return window.ShowDialog() == true ? window.CheckedItems : null;
    }

    /// <inheritdoc />
    public bool Confirm(string title, string message)
        => new ConfirmWindow(title, message) { Owner = FileDialogService.DialogOwner() }.ShowDialog() == true;

    /// <inheritdoc />
    public void ShowMessage(string title, string message)
    {
        // Beim Programmstart gibt es noch kein sichtbares Hauptfenster: dann ohne Besitzer, mittig auf dem Bildschirm.
        Window? owner = Application.Current.MainWindow is { IsLoaded: true } mainWindow ? mainWindow : null;
        ConfirmWindow window = new(title, message, isNotice: true) { Owner = owner };
        if (owner is null)
        {
            window.WindowStartupLocation = WindowStartupLocation.CenterScreen;
            window.ShowInTaskbar = true;
        }

        window.ShowDialog();
    }

    /// <inheritdoc />
    public string? PromptText(string title, string label, string initialText)
    {
        PromptWindow window = new(title, label, initialText) { Owner = FileDialogService.DialogOwner() };
        return window.ShowDialog() == true ? window.Text : null;
    }

    /// <inheritdoc />
    public PromptAnswer? PromptTextWithChoices(string title, string label, string initialText, IReadOnlyList<PromptChoice> choices)
    {
        PromptWindow window = new(title, label, initialText, choices) { Owner = FileDialogService.DialogOwner() };
        return window.ShowDialog() == true ? new PromptAnswer(window.Text, window.SelectedIndices) : null;
    }

    /// <inheritdoc />
    public void ShowKeyboardShortcuts(IReadOnlyList<ShortcutListEntry> shortcuts)
        => new KeyboardShortcutsWindow(shortcuts) { Owner = FileDialogService.DialogOwner() }.ShowDialog();

    /// <inheritdoc />
    public void ShowSystemExclusive(ViewModels.Midi.SystemExclusiveViewModel systemExclusive)
    {
        if (_systemExclusiveWindow is { } open)
        {
            open.Activate();
            return;
        }

        _systemExclusiveWindow = new SystemExclusiveWindow { DataContext = systemExclusive, Owner = FileDialogService.DialogOwner() };
        _systemExclusiveWindow.Closed += (_, _) => _systemExclusiveWindow = null;
        _systemExclusiveWindow.Show();
    }

    private SystemExclusiveWindow? _systemExclusiveWindow;

    /// <inheritdoc />
    public void ShowAbout() => new AboutWindow { Owner = FileDialogService.DialogOwner() }.ShowDialog();

    /// <inheritdoc />
    public void OpenLink(string url)
    {
        // Nur Internetadressen: Alles andere könnte Windows als Programm starten.
        if (!Uri.TryCreate(url, UriKind.Absolute, out Uri? address) || address.Scheme != Uri.UriSchemeHttps)
        {
            return;
        }

        try
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(address.AbsoluteUri) { UseShellExecute = true })?.Dispose();
        }
        catch (Exception exception) when (exception is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            AF.Mixer.Model.DiagnosticsLog.Write("open link: " + exception.Message);
        }
    }

    /// <inheritdoc />
    public void RequestExit() => Application.Current.MainWindow?.Close();

    /// <inheritdoc />
    public void RunOnUiThread(Action uiAction) => Application.Current.Dispatcher.BeginInvoke(uiAction);

    /// <inheritdoc />
    public IDisposable ShowBusy(string title, string detail, bool isAnimated)
    {
        // Über dem Hauptfenster, in dessen Farben; dazu der Warte-Mauszeiger. Beim Programmstart (Hauptfenster noch
        // nicht zu sehen) zeigt der Startbildschirm, dass geladen wird.
        Rect bounds = ScreenBounds(Application.Current.MainWindow);
        if (bounds.IsEmpty)
        {
            return NoBusyIndicator.Instance;
        }

        IDisposable indicator = BusyIndicatorHost.Show(Controls.BrandPalette.FromResources(Application.Current.TryFindResource), title, detail, isAnimated, bounds);
        Mouse.OverrideCursor = Cursors.Wait;
        return new BusyScope(indicator);
    }

    // Lage des Fensterinhalts auf dem Bildschirm in geräteunabhängigen Einheiten; leer, wenn das Fenster nicht zu sehen ist.
    private static Rect ScreenBounds(Window? owner)
    {
        if (owner is not { IsVisibleInTree: true } || owner.WindowState == WindowState.Minimized)
        {
            return Rect.Empty;
        }

        Point origin = owner.PointToScreen(new Point(0, 0)).ToPoint(owner.DesktopScaling);
        return new Rect(origin, new Size(owner.ActualWidth, owner.ActualHeight));
    }

    private sealed class BusyScope(IDisposable indicator) : IDisposable
    {
        public void Dispose()
        {
            indicator.Dispose();
            Mouse.OverrideCursor = null;
        }
    }

    /// <inheritdoc />
    public bool ShowStemModelDialog(ViewModels.Stems.StemModelDialogViewModel dialog)
    {
        ArgumentNullException.ThrowIfNull(dialog);
        StemModelWindow window = new(dialog) { Owner = FileDialogService.ActiveWindow() };
        window.ShowDialog();
        return dialog.Result;
    }
}

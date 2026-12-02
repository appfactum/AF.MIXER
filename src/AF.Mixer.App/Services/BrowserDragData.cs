using System.Windows;
using AF.Mixer.ViewModels;

namespace AF.Mixer.App.Services;

/// <summary>Ziehen und Ablegen aus dem Browser und dem Explorer (Klänge und Klangdateien).</summary>
public static class BrowserDragData
{
    /// <summary>Datenformat für Klänge des Browsers.</summary>
    public const string SoundFormat = "AF.Mixer.Sound";

    /// <summary>Datenformat für Dateien des Browsers.</summary>
    public const string FileFormat = "AF.Mixer.File";

    /// <summary>Datenformat für Loops des Browsers.</summary>
    public const string LoopFormat = "AF.Mixer.Loop";

    /// <summary>Datenformat für einen belegten Slot des Clip-Launchers (Ziehen in eine Spur oder in einen anderen Slot).</summary>
    public const string LauncherSlotFormat = "AF.Mixer.LauncherSlot";

    /// <summary>Der gezogene Slot des Clip-Launchers; null, wenn etwas anderes gezogen wird.</summary>
    public static ViewModels.Launcher.LauncherSlotViewModel? LauncherSlot(IDataObject data)
    {
        ArgumentNullException.ThrowIfNull(data);
        return data.GetDataPresent(LauncherSlotFormat) ? data.GetData(LauncherSlotFormat) as ViewModels.Launcher.LauncherSlotViewModel : null;
    }

    /// <summary>Der gezogene Loop (null: die Daten sind kein Loop).</summary>
    public static ViewModels.Loops.LoopItemViewModel? Loop(IDataObject data)
    {
        ArgumentNullException.ThrowIfNull(data);
        return data.GetData(LoopFormat) as ViewModels.Loops.LoopItemViewModel;
    }

    /// <summary>
    /// Der gezogene Loop oder die gezogene Datei als Loop: ein Eintrag der Loop-Liste, eine Audiodatei oder eine einspurige
    /// MIDI-Datei (aus dem Datei-Reiter oder dem Explorer). Null für alles andere.
    /// </summary>
    public static ViewModels.Loops.LoopItemViewModel? LoopItem(IDataObject data, MainViewModel main)
    {
        ArgumentNullException.ThrowIfNull(data);
        ArgumentNullException.ThrowIfNull(main);
        return Loop(data) ?? main.Browser.Loops.ItemForFile(ClipFilePath(data));
    }

    /// <summary>Pfad der gezogenen Datei, wenn sie als Clip in Frage kommt (Audio oder MIDI); sonst null.</summary>
    public static string? ClipFilePath(IDataObject data)
    {
        ArgumentNullException.ThrowIfNull(data);
        string? path = data.GetData(FileFormat) is FileEntryViewModel { IsFolder: false } file ? file.FullPath
            : data.GetData(DataFormats.FileDrop) is string[] { Length: > 0 } paths ? paths[0]
            : null;
        return path is not null && (ViewModels.Loops.LoopLibrary.IsAudioFile(path) || ViewModels.Loops.LoopLibrary.IsMidiLoopFile(path)) ? path : null;
    }

    /// <summary>True, wenn die gezogene Datei auch als Klang auf eine Instrument-Spur passt (WAV, SF2, SFZ, SYX).</summary>
    public static bool IsSoundFile(IDataObject data)
    {
        ArgumentNullException.ThrowIfNull(data);
        string? path = data.GetData(FileFormat) is FileEntryViewModel { IsFolder: false } file ? file.FullPath
            : data.GetData(DataFormats.FileDrop) is string[] { Length: > 0 } paths ? paths[0]
            : null;
        return path is not null && MainViewModel.SoundFileKindOf(path) != Engine.Playback.SoundFileKind.None;
    }

    /// <summary>Datenformat für Plugins des Browsers.</summary>
    public const string PluginFormat = "AF.Mixer.Plugin";

    /// <summary>Datenformat für einen Effekt, der aus der Geräte-Kette gezogen wird (Umordnen, Speichern im Browser).</summary>
    public const string EffectFormat = "AF.Mixer.EffectViewModel";

    /// <summary>Datenformat für gespeicherte Effekte und Ketten des Browsers.</summary>
    public const string ChainFormat = "AF.Mixer.EffectChain";

    /// <summary>Die gezogene gespeicherte Kette (null: die Daten sind keine).</summary>
    public static ViewModels.Devices.EffectChainPreset? Chain(IDataObject data)
    {
        ArgumentNullException.ThrowIfNull(data);
        return (data.GetData(ChainFormat) as ViewModels.PluginBrowser.EffectChainItemViewModel)?.Preset;
    }

    /// <summary>True, wenn die Daten in eine Effektkette passen: ein Plugin oder eine gespeicherte Kette.</summary>
    public static bool FitsChain(IDataObject data) => IsPlugin(data) || Chain(data) is not null;

    /// <summary>True, wenn die Daten ein Plugin sind (aus dem Browser oder eine .vst3/.clap-Datei).</summary>
    public static bool IsPlugin(IDataObject data)
    {
        ArgumentNullException.ThrowIfNull(data);
        return data.GetDataPresent(PluginFormat) || DroppedPluginFile(data) is not null;
    }

    /// <summary>Plugin in eine Kette legen (Geräte-Kette: Ablagefläche).</summary>
    public static bool ApplyPluginToTarget(IDataObject data, MainViewModel main, ViewModels.Devices.DeviceTargetViewModel target)
    {
        ArgumentNullException.ThrowIfNull(data);
        ArgumentNullException.ThrowIfNull(main);
        ArgumentNullException.ThrowIfNull(target);
        if (Chain(data) is { } chain)
        {
            return main.AddEffectChain(chain, target);
        }

        if (data.GetData(PluginFormat) is ViewModels.PluginBrowser.PluginItemViewModel item)
        {
            if (item.IsInstrument)
            {
                main.AddPluginToTrack(item.Plugin, target.Track);
            }
            else
            {
                main.AddPluginEffect(target, item.Plugin);
            }

            return true;
        }

        if (DroppedPluginFile(data) is string pluginFile)
        {
            _ = main.AddPluginFileAsync(pluginFile, target.Track);
            return true;
        }

        return false;
    }

    /// <summary>True, wenn die Daten ein Klang oder eine passende Datei sind.</summary>
    public static bool CanAccept(IDataObject data)
    {
        ArgumentNullException.ThrowIfNull(data);
        return data.GetDataPresent(SoundFormat) || data.GetDataPresent(FileFormat) || data.GetDataPresent(LoopFormat) || data.GetDataPresent(ChainFormat) || ClipFilePath(data) is not null
            || DroppedSoundFile(data) is not null || DroppedMidiFile(data) is not null || IsPlugin(data);
    }

    /// <summary>Legt den Klang bzw. die Datei auf eine Spur.</summary>
    public static bool ApplyToTrack(IDataObject data, MainViewModel main, TrackViewModel track)
    {
        ArgumentNullException.ThrowIfNull(data);
        ArgumentNullException.ThrowIfNull(main);
        if (data.GetData(SoundFormat) is SoundItemViewModel sound)
        {
            _ = main.Browser.ApplyToTrackAsync(sound, track);
            return true;
        }

        if (Chain(data) is { } chain)
        {
            return main.AddEffectChainToTrack(chain, track);
        }

        if (data.GetData(PluginFormat) is ViewModels.PluginBrowser.PluginItemViewModel plugin)
        {
            main.AddPluginToTrack(plugin.Plugin, track);
            return true;
        }

        if (DroppedPluginFile(data) is string pluginFile)
        {
            _ = main.AddPluginFileAsync(pluginFile, track);
            return true;
        }

        if (data.GetData(FileFormat) is FileEntryViewModel file)
        {
            _ = main.Browser.ApplyFileToTrackAsync(file, track);
            return true;
        }

        if (DroppedMidiFile(data) is string midiFile)
        {
            main.ImportMidiFile(midiFile);
            return true;
        }

        if (DroppedSoundFile(data) is string filePath)
        {
            if (track.IsAudioTrack)
            {
                main.SelectTrack(track);
                _ = main.InsertAudioFileAsync(filePath);
            }
            else
            {
                _ = main.LoadSoundFileFromPathAsync(track, filePath);
            }

            return true;
        }

        return false;
    }

    /// <summary>
    /// True, wenn aus den Daten eine neue Spur entstehen kann (Klang, Instrument-Plugin, Loop, Klang- oder Audiodatei) –
    /// dann zeigt das Arrangement an den Kanten der Zeilen eine Einfügemarke.
    /// </summary>
    public static bool CanAddAsNewTrack(IDataObject data)
    {
        ArgumentNullException.ThrowIfNull(data);
        return data.GetDataPresent(SoundFormat) || data.GetDataPresent(LoopFormat)
            || data.GetData(PluginFormat) is ViewModels.PluginBrowser.PluginItemViewModel { IsInstrument: true }
            || data.GetData(FileFormat) is FileEntryViewModel { IsFolder: false } file && !MainViewModel.IsMidiFile(file.FullPath)
            || DroppedSoundFile(data) is not null
            || (ClipFilePath(data) is { } path && ViewModels.Loops.LoopLibrary.IsAudioFile(path));
    }

    /// <summary>Legt mit dem Klang bzw. der Datei eine neue Spur an (Ablegen auf freier Fläche).</summary>
    public static bool AddAsNewTrack(IDataObject data, MainViewModel main)
    {
        ArgumentNullException.ThrowIfNull(data);
        ArgumentNullException.ThrowIfNull(main);
        if (data.GetData(SoundFormat) is SoundItemViewModel sound)
        {
            main.Browser.AddAsNewTrackCommand.Execute(sound);
            return true;
        }

        if (data.GetData(PluginFormat) is ViewModels.PluginBrowser.PluginItemViewModel { IsInstrument: true } plugin)
        {
            main.AddPluginTrack(plugin.Plugin);
            return true;
        }

        if (data.GetData(FileFormat) is FileEntryViewModel file)
        {
            main.Browser.AddFileAsNewTrackCommand.Execute(file);
            return true;
        }

        // Loop auf freier Fläche: eine neue Audiospur mit dem Loop.
        if (Loop(data) is { } loop)
        {
            main.Browser.Loops.AddAsNewTrackCommand.Execute(loop);
            return true;
        }

        if (DroppedMidiFile(data) is string midiFile)
        {
            main.ImportMidiFile(midiFile);
            return true;
        }

        if (DroppedSoundFile(data) is string filePath)
        {
            main.AddTrack(MainViewModel.InstrumentKindForSoundFile(filePath), null, filePath);
            return true;
        }

        // Audiodatei aus dem Explorer (MP3, FLAC …) auf freier Fläche: neue Audiospur mit der Datei als Clip.
        if (main.Browser.Loops.ItemForFile(ClipFilePath(data)) is { } audioFile)
        {
            main.Browser.Loops.AddAsNewTrackCommand.Execute(audioFile);
            return true;
        }

        return false;
    }

    private static string? DroppedMidiFile(IDataObject data)
        => data.GetData(DataFormats.FileDrop) is string[] { Length: > 0 } paths && MainViewModel.IsMidiFile(paths[0]) ? paths[0] : null;

    private static string? DroppedPluginFile(IDataObject data)
        => data.GetData(DataFormats.FileDrop) is string[] { Length: > 0 } paths && MainViewModel.IsPluginFile(paths[0]) ? paths[0] : null;

    private static string? DroppedSoundFile(IDataObject data)
        => data.GetData(DataFormats.FileDrop) is string[] { Length: > 0 } paths && MainViewModel.SoundFileKindOf(paths[0]) != Engine.Playback.SoundFileKind.None ? paths[0] : null;
}

using System.ComponentModel;
using AF.Mixer.Engine.Export;
using AF.Mixer.Engine.Playback;
using AF.Mixer.Model;
using AF.Mixer.ViewModels;
using AF.Mixer.ViewModels.Menus;
using AF.Mixer.ViewModels.Services;

namespace AF.Mixer.Tests.ViewModels;

public sealed class AudioRecoveryTests
{
    [Fact]
    public void DeviceChange_RestartsOutputAfterShortPause()
    {
        FakeAudioOutputService audioOutputService = new();
        using MainViewModel mainViewModel = CreateMainViewModel(audioOutputService);
        int startCountAfterLoad = audioOutputService.StartCount;

        audioOutputService.RaiseDevicesChanged(AudioDeviceChangeKind.DefaultDeviceChanged);
        audioOutputService.RaiseDevicesChanged(AudioDeviceChangeKind.DefaultDeviceChanged);
        mainViewModel.RefreshFromEngine();
        Assert.Equal(startCountAfterLoad, audioOutputService.StartCount);

        Thread.Sleep(500);
        mainViewModel.RefreshFromEngine();

        // Mehrere Meldungen kurz hintereinander führen zu genau einem Neustart.
        Assert.Equal(startCountAfterLoad + 1, audioOutputService.StartCount);
        Assert.True(audioOutputService.StopCount >= 1);
        Assert.Contains("Status_AudioDefaultDeviceChanged", mainViewModel.StatusText, StringComparison.Ordinal);
    }

    [Fact]
    public void FailingDevice_IsRetriedUntilItWorks()
    {
        FakeAudioOutputService audioOutputService = new() { ShouldFailToStart = true };
        using MainViewModel mainViewModel = CreateMainViewModel(audioOutputService);
        Assert.Contains("Status_AudioDeviceError", mainViewModel.StatusText, StringComparison.Ordinal);

        audioOutputService.ShouldFailToStart = false;
        audioOutputService.RaiseDevicesChanged(AudioDeviceChangeKind.DefaultDeviceChanged);
        Thread.Sleep(500);
        mainViewModel.RefreshFromEngine();

        Assert.True(audioOutputService.IsRunning);
    }

    [Fact]
    public void AsioDriverThatOnlyRuns44Kilohertz_IsStartedAtThatRate_InsteadOfFallingBack()
    {
        FakeAudioOutputService audioOutputService = new();
        ImmediateDialogService dialogService = new();
        using MainViewModel mainViewModel = new(new KeyEchoLocalization(), new FakeThemeService(), audioOutputService, new FakeFileDialogService(), dialogService, new FakeMidiInputService());

        // Der Treiber meldet 48 kHz als möglich, startet damit aber nicht.
        audioOutputService.AsioRefusedSampleRates.Add(48_000);
        audioOutputService.AsioRefusedSampleRates.Add(96_000);
        dialogService.AudioSettingsHandler = settings =>
        {
            settings.SelectedDriverKind = AudioDriverKind.Asio;
            return true;
        };
        mainViewModel.ShowAudioSettingsCommand.Execute(null);

        Assert.Equal(AudioDriverKind.Asio, audioOutputService.CurrentSettings.DriverKind);
        Assert.True(audioOutputService.IsRunning);
        Assert.True(mainViewModel.IsAudioRunning);
        Assert.Equal(44_100.0, audioOutputService.Engine!.SampleRate);
        Assert.Equal("Status_AsioSampleRateAdjusted", mainViewModel.StatusText);
        Assert.Empty(dialogService.ShownMessages);
    }

    [Fact]
    public void AsioFailure_AfterDriverChange_SwitchesToWasapi_AndTellsWhy()
    {
        FakeAudioOutputService audioOutputService = new();
        ImmediateDialogService dialogService = new();
        using MainViewModel mainViewModel = new(new KeyEchoLocalization(), new FakeThemeService(), audioOutputService, new FakeFileDialogService(), dialogService, new FakeMidiInputService());
        dialogService.AudioSettingsHandler = settings =>
        {
            settings.SelectedDriverKind = AudioDriverKind.Asio;
            return true;
        };
        mainViewModel.ShowAudioSettingsCommand.Execute(null);
        Assert.Equal(AudioDriverKind.Asio, audioOutputService.CurrentSettings.DriverKind);
        Assert.True(audioOutputService.IsRunning);
        string asioDriver = audioOutputService.CurrentSettings.DeviceIdentifier;

        // Im Treiberfenster wird ein Wert geändert: Der Treiber verlangt einen Neustart – und der scheitert.
        audioOutputService.ShouldFailAsio = true;
        audioOutputService.RaiseDevicesChanged(AudioDeviceChangeKind.DeviceFormatChanged);
        Thread.Sleep(500);
        mainViewModel.RefreshFromEngine();

        Assert.Equal(AudioDriverKind.Wasapi, audioOutputService.CurrentSettings.DriverKind);
        Assert.Equal(string.Empty, audioOutputService.CurrentSettings.DeviceIdentifier);
        Assert.True(audioOutputService.IsRunning);
        Assert.True(mainViewModel.IsAudioRunning);
        Assert.Contains("Status_AudioAsioFallback", mainViewModel.StatusText, StringComparison.Ordinal);

        // Die Meldung erscheint genau einmal (nicht bei jeder Bildaktualisierung erneut).
        mainViewModel.RefreshFromEngine();
        mainViewModel.RefreshFromEngine();
        string shown = Assert.Single(dialogService.ShownMessages);
        Assert.StartsWith("Audio_AsioFallbackTitle|", shown, StringComparison.Ordinal);
        Assert.False(string.IsNullOrEmpty(asioDriver));
    }

    [Fact]
    public void Playback_KeepsTheComputerAwake_AndReleasesItAfterwards()
    {
        FakeAudioOutputService audioOutputService = new();
        using (MainViewModel mainViewModel = CreateMainViewModel(audioOutputService))
        {
            mainViewModel.RefreshFromEngine();
            Assert.Empty(audioOutputService.KeepAwakeCalls);

            audioOutputService.Engine!.Play();
            mainViewModel.RefreshFromEngine();
            mainViewModel.RefreshFromEngine();
            Assert.Equal([true], audioOutputService.KeepAwakeCalls);

            audioOutputService.Engine.Stop();
            mainViewModel.RefreshFromEngine();
            Assert.Equal([true, false], audioOutputService.KeepAwakeCalls);

            audioOutputService.Engine.Play();
            mainViewModel.RefreshFromEngine();
        }

        // Beim Beenden mitten in der Wiedergabe wird der Ruhezustand wieder erlaubt.
        Assert.Equal([true, false, true, false], audioOutputService.KeepAwakeCalls);
    }

    [Fact]
    public void AudioDiagnostics_ShowLoadDropoutsMemoryAndCanBeReset()
    {
        FakeAudioOutputService audioOutputService = new();
        using MainViewModel mainViewModel = CreateMainViewModel(audioOutputService);
        float[] block = new float[512];
        for (int index = 0; index < 20; index++)
        {
            audioOutputService.Engine!.RenderInterleaved(block);
            mainViewModel.RefreshFromEngine();
        }

        string[] lines = mainViewModel.AudioDiagnosticsText.Split(Environment.NewLine);
        Assert.True(lines.Length >= 3, mainViewModel.AudioDiagnosticsText);
        Assert.StartsWith("Diagnostics_Load", lines[0], StringComparison.Ordinal);
        Assert.StartsWith("Diagnostics_Dropouts", lines[1], StringComparison.Ordinal);
        Assert.StartsWith("Diagnostics_Memory", lines[2], StringComparison.Ordinal);

        mainViewModel.ResetAudioDiagnosticsCommand.Execute(null);
        Assert.Equal(0, audioOutputService.Engine!.Performance.LateCallbackCount);
        Assert.Equal(0, audioOutputService.Engine.Performance.OverloadCount);
    }

    [Fact]
    public void DriverPanel_ThatCannotOpen_ShowsTheReasonInsteadOfThrowing()
    {
        FakeAudioOutputService audioOutputService = new() { ShouldFailDriverPanel = true };
        AudioSettingsViewModel settings = new(audioOutputService, new KeyEchoLocalization(), []);
        settings.SelectedDriverKind = AudioDriverKind.Asio;

        settings.ShowDriverControlPanelCommand.Execute(null);

        Assert.Contains("Audio_DriverPanelFailed", settings.BufferHint, StringComparison.Ordinal);
        Assert.Contains("Driver busy", settings.BufferHint, StringComparison.Ordinal);
    }

    [Fact]
    public void AudioSettings_OfferWindowsDefaultDeviceFirst()
    {
        FakeAudioOutputService audioOutputService = new();
        AudioSettingsViewModel audioSettings = new(audioOutputService, new KeyEchoLocalization(), []);

        Assert.Equal("Audio_DefaultDevice", audioSettings.Devices[0].DisplayName);
        Assert.Equal(string.Empty, audioSettings.SelectedDevice!.Identifier);
        Assert.Equal(string.Empty, audioSettings.ToSettings().DeviceIdentifier);
        Assert.False(audioSettings.HasNoDevices);
    }

    [Fact]
    public void Engine_KeepsMusicalPositionWhenSampleRateChanges()
    {
        using PlaybackEngine playbackEngine = new(DemoProjectFactory.CreateStageOneDemo(), workerThreadCount: 0);
        playbackEngine.Prepare(48_000, 256);
        playbackEngine.SeekToBeat(10.0);
        playbackEngine.RenderInterleaved(new float[512]);
        Assert.Equal(10.0, playbackEngine.PositionBeats, 3);

        playbackEngine.Prepare(44_100, 256);
        Assert.Equal(10.0, playbackEngine.PositionBeats, 3);
        playbackEngine.RenderInterleaved(new float[512]);
        Assert.Equal(10.0, playbackEngine.PositionBeats, 3);
    }

    internal static MainViewModel CreateMainViewModel(FakeAudioOutputService audioOutputService)
        => new(new KeyEchoLocalization(), new FakeThemeService(), audioOutputService, new FakeFileDialogService(), new ImmediateDialogService(), new FakeMidiInputService());

    internal sealed class FakeAudioOutputService : IAudioOutputService
    {
        public event EventHandler<AudioDeviceChangeKind>? DevicesChanged;

        public bool ShouldFailToStart { get; set; }

        /// <summary>Verlauf der Aufrufe von <see cref="SetKeepAwake"/>.</summary>
        public List<bool> KeepAwakeCalls { get; } = [];

        public void SetKeepAwake(bool isKeptAwake) => KeepAwakeCalls.Add(isKeptAwake);

        /// <summary>ASIO lässt sich nicht starten (wie nach einer Änderung im Treiberfenster, die der Treiber nicht verkraftet).</summary>
        public bool ShouldFailAsio { get; set; }

        /// <summary>Das Treiberfenster lässt sich nicht öffnen.</summary>
        public bool ShouldFailDriverPanel { get; set; }

        /// <summary>Abtastraten, mit denen der ASIO-Treiber nicht startet (obwohl er sie als möglich meldet).</summary>
        public HashSet<int> AsioRefusedSampleRates { get; } = [];

        public int StartCount { get; private set; }

        public int StopCount { get; private set; }

        public bool IsRunning { get; private set; }

        public bool IsUsingFallbackDevice => false;

        public AudioOutputSettings CurrentSettings { get; private set; } = AudioOutputSettings.Default;

        public string DeviceDescription => "Fake device";

        public IReadOnlyList<string> InputChannelNames { get; set; } = ["Input 1", "Input 2"];

        public double InputLatencySeconds => 0.005;

        public string InputDescription => "Fake input";

        public bool? IsHeadphoneOutput { get; set; }

        public int OutputChannelCount { get; set; } = 4;

        public IReadOnlyList<AudioDeviceInfo> GetAvailableInputDevices() => [new AudioDeviceInfo(AudioDriverKind.Wasapi, "mic", "Microphone")];

        public double OutputLatencySeconds => 0.01;

        public int ActiveBufferSize => IsRunning ? 512 : 0;

        /// <summary>WASAPI: Gerät mit 48 kHz, Windows-Takt 10 ms; ASIO: Treiber mit 64–1024 Samples, Vorgabe 256, 44,1/48/96 kHz.</summary>
        public AudioDeviceCapabilities QueryCapabilities(AudioDriverKind driverKind, string deviceIdentifier, bool isExclusive)
            => SharedCapabilities is not null && driverKind == AudioDriverKind.Wasapi && !isExclusive ? SharedCapabilities
            : driverKind == AudioDriverKind.Asio
                ? new AudioDeviceCapabilities(48_000, [44_100, 48_000, 96_000], [64, 128, 256, 512, 1024], 256)
                : isExclusive
                    ? new AudioDeviceCapabilities(48_000, [44_100, 48_000], AudioOutputSettings.StandardBufferSizes, 1024, 3.0)
                    : new AudioDeviceCapabilities(48_000, AudioOutputSettings.StandardSampleRates, AudioOutputSettings.StandardBufferSizes, 1024, 10.0);

        /// <summary>Eigene Fähigkeiten für WASAPI geteilt (Niedriglatenz-Tests); null = Vorgabe.</summary>
        public AudioDeviceCapabilities? SharedCapabilities { get; set; }

        public void RaiseDevicesChanged(AudioDeviceChangeKind changeKind) => DevicesChanged?.Invoke(this, changeKind);

        public IReadOnlyList<AudioDeviceInfo> GetAvailableDevices(AudioDriverKind driverKind)
            => [new AudioDeviceInfo(driverKind, "speakers", "Speakers"), new AudioDeviceInfo(driverKind, "headphones", "Headphones")];

        public void Configure(AudioOutputSettings settings) => CurrentSettings = settings;

        public int QueryDeviceSampleRate() => ShouldFailToStart ? throw new InvalidOperationException("Device not found") : 48_000;

        public PlaybackEngine? Engine { get; private set; }

        public void Start(PlaybackEngine playbackEngine)
        {
            if (ShouldFailAsio && CurrentSettings.DriverKind == AudioDriverKind.Asio)
            {
                throw new InvalidOperationException("ASE_HWMALFUNCTION");
            }

            if (CurrentSettings.DriverKind == AudioDriverKind.Asio && AsioRefusedSampleRates.Contains((int)playbackEngine.SampleRate))
            {
                throw new InvalidOperationException("ASE_NoClock");
            }

            Engine = playbackEngine;
            StartCount++;
            IsRunning = true;
        }

        public void StopOutput()
        {
            StopCount++;
            IsRunning = false;
        }

        public void ShowDriverControlPanel(string asioDriverName)
        {
            if (ShouldFailDriverPanel)
            {
                throw new InvalidOperationException("Driver busy");
            }
        }

        public void Dispose()
        {
        }
    }

    internal sealed class KeyEchoLocalization : ILocalizationService
    {
        public event PropertyChangedEventHandler? PropertyChanged;

        public event EventHandler? CultureChanged;

        public CultureInfo CurrentCulture { get; private set; } = CultureInfo.GetCultureInfo("en");

        public string this[string resourceKey] => resourceKey;

        public void SetCulture(CultureInfo culture)
        {
            CurrentCulture = culture;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs("Item[]"));
            CultureChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    internal sealed class FakeThemeService : IThemeService
    {
        public event EventHandler? ThemeChanged;

        public bool IsDarkTheme => Mode == ThemePreference.Dark;

        public ThemePreference Mode { get; private set; } = ThemePreference.System;

        public void ApplyThemeMode(ThemePreference mode) => Mode = mode;

        public void SimulateWindowsThemeChange() => ThemeChanged?.Invoke(this, EventArgs.Empty);
    }

    internal sealed class FakeFileDialogService : IFileDialogService
    {
        public string? ShowOpenProjectDialog() => ProjectToOpen;

        public string? ShowSaveProjectDialog(string suggestedFileName, string? initialDirectory = null) => null;

        public string? ShowFolderDialog(string title, string? initialDirectory) => FolderToChoose;

        public string? FolderToChoose { get; set; }

        public string? ShowOpenSoundFileDialog(SoundFileKind soundFileKind) => SoundFileToOpen;

        public string? SoundFileToOpen { get; set; }

        public string? MidiFileToOpen { get; set; }

        public string? MidiFileToSave { get; set; }

        public string? ProgramToOpen { get; set; }

        public string? ShowOpenMidiFileDialog() => MidiFileToOpen;

        public string? ShowSaveMidiFileDialog(string suggestedFileName, string? initialDirectory = null) => MidiFileToSave;

        public string? ShowOpenProgramDialog(string title) => ProgramToOpen;

        public IReadOnlyList<string> AudioFilesToOpen { get; set; } = [];

        public string? ProjectToOpen { get; set; }

        public IReadOnlyList<string> ShowOpenAudioFilesDialog(string title) => AudioFilesToOpen;
    }

    internal sealed class ImmediateDialogService : IDialogService
    {
        /// <summary>Simuliert den Dialog „Audio-Einstellungen“ (Auswahl ändern, true = übernehmen); ohne: Abbruch.</summary>
        public Func<AudioSettingsViewModel, bool>? AudioSettingsHandler { get; set; }

        public bool ShowAudioSettings(AudioSettingsViewModel audioSettingsViewModel) => AudioSettingsHandler?.Invoke(audioSettingsViewModel) ?? false;

        /// <summary>Simuliert den Dialog „Exportieren“ (Auswahl ändern, true = exportieren); ohne: Abbruch.</summary>
        public Func<AF.Mixer.ViewModels.Export.ExportViewModel, bool>? ExportHandler { get; set; }

        public bool ShowExport(AF.Mixer.ViewModels.Export.ExportViewModel exportViewModel) => ExportHandler?.Invoke(exportViewModel) ?? false;

        /// <summary>Gezeigte Anzeigen „bitte warten“ (Titel, Zeile dazu) und wie viele davon wieder geschlossen wurden.</summary>
        public List<(string Title, string Detail)> BusyShown { get; } = [];

        public int BusyClosed { get; private set; }

        public IDisposable ShowBusy(string title, string detail, bool isAnimated)
        {
            BusyShown.Add((title, detail));
            return new BusyMarker(this);
        }

        private sealed class BusyMarker(ImmediateDialogService owner) : IDisposable
        {
            public void Dispose() => owner.BusyClosed++;
        }

        public int? ShowItemPicker(string title, IReadOnlyList<string> items, int initiallySelectedIndex) => ItemPickerHandler?.Invoke(items, initiallySelectedIndex);

        /// <summary>Simuliert die Auswahl aus einer Liste (Einträge, vorgewählter Index → gewählter Index); ohne: Abbruch.</summary>
        public Func<IReadOnlyList<string>, int, int?>? ItemPickerHandler { get; set; }

        /// <summary>Simuliert die Mehrfachauswahl (Häkchen je Eintrag); ohne: Abbruch.</summary>
        public Func<IReadOnlyList<string>, IReadOnlyList<bool>?>? MultiChoiceHandler { get; set; }

        public IReadOnlyList<bool>? ShowMultiChoice(string title, string message, IReadOnlyList<string> items, IReadOnlyList<bool> initiallyChecked)
            => MultiChoiceHandler?.Invoke(items);

        public bool ConfirmResult { get; set; }

        public bool Confirm(string title, string message) => ConfirmResult;

        public List<string> ShownMessages { get; } = [];

        public void ShowMessage(string title, string message) => ShownMessages.Add(title + "|" + message);

        public string? PromptResult { get; set; }

        public string? PromptText(string title, string label, string initialText) => PromptResult;

        /// <summary>Antwort der Auswahlfelder einer Eingabe (null: jede Auswahl bleibt, wie sie war).</summary>
        public IReadOnlyList<int>? PromptChoiceResult { get; set; }

        /// <summary>Die zuletzt gezeigten Auswahlfelder.</summary>
        public IReadOnlyList<PromptChoice> LastPromptChoices { get; private set; } = [];

        public PromptAnswer? PromptTextWithChoices(string title, string label, string initialText, IReadOnlyList<PromptChoice> choices)
        {
            LastPromptChoices = choices;
            return PromptResult is null ? null : new PromptAnswer(PromptResult, PromptChoiceResult ?? [.. choices.Select(choice => choice.SelectedIndex)]);
        }

        public IReadOnlyList<ShortcutListEntry> LastShownShortcuts { get; private set; } = [];

        public int ExitRequestCount { get; private set; }

        public void ShowKeyboardShortcuts(IReadOnlyList<ShortcutListEntry> shortcuts) => LastShownShortcuts = shortcuts;

        public void ShowAbout()
        {
        }

        public void RequestExit() => ExitRequestCount++;

        public void RunOnUiThread(Action uiAction) => uiAction();
    }

    internal sealed class FakeMidiInputService : IMidiInputService
    {
        public event EventHandler<MidiInputMessage>? MessageReceived
        {
            add { }
            remove { }
        }

        /// <summary>Angeschlossene MIDI-Geräte (ohne: keines – dann zeigt AF.MIXER das Bildschirm-Keyboard).</summary>
        public IReadOnlyList<string> DeviceNames { get; init; } = [];

        public IReadOnlyList<string> OpenDeviceNames => DeviceNames;

        public IReadOnlyList<string> RefreshAndOpenAllDevices() => DeviceNames;

        public void Dispose()
        {
        }
    }
}

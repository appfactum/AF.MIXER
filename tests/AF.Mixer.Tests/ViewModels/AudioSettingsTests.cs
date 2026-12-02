using AF.Mixer.ViewModels;
using AF.Mixer.ViewModels.Services;
using AF.Mixer.ViewModels.Settings;

namespace AF.Mixer.Tests.ViewModels;

/// <summary>Dialog „Audio-Einstellungen“: Abtastrate, Puffergröße, exklusiver Modus, ASIO; Speichern und Wiederherstellen.</summary>
public sealed class AudioSettingsTests
{
    [Fact]
    public void Wasapi_OffersSampleRatesAndBufferSizes_AndHintsAtConversionAndWindowsMinimum()
    {
        AudioRecoveryTests.FakeAudioOutputService audioOutputService = new();
        AudioSettingsViewModel settings = new(audioOutputService, new AudioRecoveryTests.KeyEchoLocalization(), []);

        Assert.Equal([0, 44_100, 48_000, 88_200, 96_000, 176_400, 192_000], settings.SampleRates.Select(choice => choice.Value));
        Assert.Equal([0, 32, 64, 128, 256, 512, 1024, 2048, 4096], settings.BufferSizes.Select(choice => choice.Value));
        Assert.Equal(0, settings.SelectedSampleRate!.Value);
        Assert.Equal(0, settings.SelectedBufferSize!.Value);
        Assert.Equal(48_000, settings.EffectiveSampleRate);
        Assert.Equal(1024, settings.EffectiveBufferSize);
        Assert.False(settings.HasSampleRateHint);
        Assert.Equal("Audio_LatencyHint", settings.BufferHint);

        settings.SelectedSampleRate = settings.SampleRates.Single(choice => choice.Value == 96_000);
        settings.SelectedBufferSize = settings.BufferSizes.Single(choice => choice.Value == 256);

        // Windows rechnet 96 kHz auf die 48 kHz des Geräts um; 2,7 ms liegen unter dem Takt von Windows (10 ms).
        Assert.True(settings.HasSampleRateHint);
        Assert.Equal("Audio_SampleRateHintShared", settings.SampleRateHint);
        Assert.Equal("Audio_BufferHintWindowsMinimum", settings.BufferHint);
        AudioOutputSettings chosen = settings.ToSettings();
        Assert.Equal(96_000, chosen.SampleRate);
        Assert.Equal(256, chosen.BufferSize);
        Assert.False(chosen.IsExclusive);
        Assert.Equal(AudioDriverKind.Wasapi, chosen.DriverKind);
    }

    [Fact]
    public void SharedMode_OffersTheSmallWindowsBuffer_OnlyAtTheDeviceRate()
    {
        // Treiber mit Niedriglatenz: kleinster Takt 144 Samples (3 ms), normaler Takt 480 Samples (10 ms) bei 48 kHz.
        AudioRecoveryTests.FakeAudioOutputService audioOutputService = new()
        {
            SharedCapabilities = new AudioDeviceCapabilities(48_000, AudioOutputSettings.StandardSampleRates, AudioOutputSettings.StandardBufferSizes, 1024, 3.0, 144, 480),
        };
        AudioSettingsViewModel settings = new(audioOutputService, new AudioRecoveryTests.KeyEchoLocalization(), []);
        Assert.Equal([0, 144, 512, 1024, 2048, 4096], settings.BufferSizes.Select(choice => choice.Value));
        Assert.Equal("Audio_BufferHintLowLatencyAvailable", settings.BufferHint);
        settings.SelectedBufferSize = settings.BufferSizes.Single(choice => choice.Value == 144);
        Assert.True(settings.IsSharedLowLatencySelected);
        Assert.Equal("Audio_BufferHintLowLatency", settings.BufferHint);
        Assert.Equal(144, settings.ToSettings().BufferSize);

        // Andere Abtastrate: Windows rechnet um, der kleine Puffer entfällt (mit Erklärung).
        settings.SelectedSampleRate = settings.SampleRates.Single(choice => choice.Value == 96_000);
        Assert.DoesNotContain(settings.BufferSizes, choice => choice.Value == 144);
        Assert.False(settings.IsSharedLowLatencySelected);
        Assert.Equal("Audio_BufferHintLowLatencyRate", settings.BufferHint);

        // Treiber ohne kleinen Takt: nur die normalen Puffer, ehrlicher Hinweis.
        audioOutputService.SharedCapabilities = new AudioDeviceCapabilities(48_000, AudioOutputSettings.StandardSampleRates, AudioOutputSettings.StandardBufferSizes, 1024, 10.0, 0, 480);
        AudioSettingsViewModel plain = new(audioOutputService, new AudioRecoveryTests.KeyEchoLocalization(), []);
        Assert.Equal([0, 512, 1024, 2048, 4096], plain.BufferSizes.Select(choice => choice.Value));
        Assert.Equal("Audio_BufferHintNoLowLatency", plain.BufferHint);

        // Ein früher gespeicherter kleiner Puffer (256) meint den kleinen Puffer von Windows.
        audioOutputService.SharedCapabilities = new AudioDeviceCapabilities(48_000, AudioOutputSettings.StandardSampleRates, AudioOutputSettings.StandardBufferSizes, 1024, 3.0, 144, 480);
        audioOutputService.Configure(new AudioOutputSettings(AudioDriverKind.Wasapi, string.Empty, 256));
        AudioSettingsViewModel restored = new(audioOutputService, new AudioRecoveryTests.KeyEchoLocalization(), []);
        Assert.Equal(144, restored.SelectedBufferSize!.Value);
    }

    [Fact]
    public void Exclusive_OffersOnlyRatesOfTheDevice_AndKeepsAFittingBuffer()
    {
        AudioRecoveryTests.FakeAudioOutputService audioOutputService = new();
        AudioSettingsViewModel settings = new(audioOutputService, new AudioRecoveryTests.KeyEchoLocalization(), []);
        settings.SelectedSampleRate = settings.SampleRates.Single(choice => choice.Value == 96_000);
        settings.SelectedBufferSize = settings.BufferSizes.Single(choice => choice.Value == 256);

        settings.IsExclusive = true;

        Assert.Equal([0, 44_100, 48_000], settings.SampleRates.Select(choice => choice.Value));
        Assert.Equal(0, settings.SelectedSampleRate!.Value);

        // Unter dem kleinsten Takt des Geräts (3 ms bei 48 kHz = 144 Samples) gibt es exklusiv keine Puffer.
        Assert.Equal([0, 256, 512, 1024, 2048, 4096], settings.BufferSizes.Select(choice => choice.Value));
        Assert.Equal("Audio_LatencyHint", settings.BufferHint);
        Assert.Equal(256, settings.SelectedBufferSize!.Value);
        Assert.True(settings.ToSettings().IsExclusive);
    }

    [Fact]
    public void Asio_UsesTheBufferSizesOfTheDriver_AndNeverExclusive()
    {
        AudioRecoveryTests.FakeAudioOutputService audioOutputService = new();
        AudioSettingsViewModel settings = new(audioOutputService, new AudioRecoveryTests.KeyEchoLocalization(), []);
        settings.IsExclusive = true;

        settings.SelectedDriverKind = AudioDriverKind.Asio;

        Assert.Equal([0, 44_100, 48_000, 96_000], settings.SampleRates.Select(choice => choice.Value));
        Assert.Equal([0, 64, 128, 256, 512, 1024], settings.BufferSizes.Select(choice => choice.Value));
        Assert.Equal(256, settings.EffectiveBufferSize);
        Assert.Equal("Audio_BufferHintAsio", settings.BufferHint);

        settings.SelectedBufferSize = settings.BufferSizes.Single(choice => choice.Value == 128);
        AudioOutputSettings chosen = settings.ToSettings();
        Assert.Equal(AudioDriverKind.Asio, chosen.DriverKind);
        Assert.Equal("speakers", chosen.DeviceIdentifier);
        Assert.Equal(128, chosen.BufferSize);
        Assert.False(chosen.IsExclusive);
    }

    [Fact]
    public void MainWindow_RestoresTheLastAudioSettings_AndSavesTheDialogChoice()
    {
        AudioRecoveryTests.FakeAudioOutputService audioOutputService = new();
        AudioRecoveryTests.ImmediateDialogService dialogService = new();
        InMemorySettingsStore settingsStore = new(new AppSettings
        {
            IsFirstRunCompleted = true,
            AudioDriver = AudioDriverKind.Asio,
            AudioDevice = "headphones",
            AudioBufferSize = 128,
            AudioSampleRate = 96_000,
        });
        using MainViewModel main = new(
            new AudioRecoveryTests.KeyEchoLocalization(),
            new AudioRecoveryTests.FakeThemeService(),
            audioOutputService,
            new AudioRecoveryTests.FakeFileDialogService(),
            dialogService,
            new AudioRecoveryTests.FakeMidiInputService(),
            settingsStore);

        Assert.Equal(new AudioOutputSettings(AudioDriverKind.Asio, "headphones", 128, string.Empty, 96_000), audioOutputService.CurrentSettings);
        Assert.Contains("512", main.AudioFormatText, StringComparison.Ordinal);

        dialogService.AudioSettingsHandler = dialog =>
        {
            Assert.Equal("headphones", dialog.SelectedDevice!.Identifier);
            Assert.Equal(96_000, dialog.SelectedSampleRate!.Value);
            dialog.SelectedBufferSize = dialog.BufferSizes.Single(choice => choice.Value == 512);
            return true;
        };
        main.ShowAudioSettingsCommand.Execute(null);

        Assert.Equal(512, audioOutputService.CurrentSettings.BufferSize);
        AppSettings saved = settingsStore.Load();
        Assert.Equal(AudioDriverKind.Asio, saved.AudioDriver);
        Assert.Equal("headphones", saved.AudioDevice);
        Assert.Equal(512, saved.AudioBufferSize);
        Assert.Equal(96_000, saved.AudioSampleRate);
    }
}

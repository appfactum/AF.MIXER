using AF.Mixer.ViewModels;
using AF.Mixer.ViewModels.Settings;
using Xunit;

namespace AF.Mixer.Tests.ViewModels;

/// <summary>Stil der Oberfläche (Atelier, Neumorphism): Auswahl in der Kopfzeile, Speichern und Zurücksetzen.</summary>
public sealed class UiStyleTests
{
    /// <summary>Ohne Wahl gilt Atelier; die Liste nennt beide Stile in der Reihenfolge der Aufzählung.</summary>
    [Fact]
    public void Default_IsAtelier()
    {
        using MainViewModel main = AudioRecoveryTests.CreateMainViewModel(new AudioRecoveryTests.FakeAudioOutputService());

        Assert.Equal(["Atelier", "Neumorphism"], main.UiStyleNames);
        Assert.Equal(0, main.UiStyleIndex);
    }

    /// <summary>Die Auswahl wirkt sofort (Darstellung neu anwenden), wird gespeichert und bleibt nach dem Laden.</summary>
    [Fact]
    public void Selection_IsAppliedAndStored()
    {
        using MainViewModel main = AudioRecoveryTests.CreateMainViewModel(new AudioRecoveryTests.FakeAudioOutputService());
        int appliedCount = 0;
        main.AppearanceSettingsChanged += (_, _) => appliedCount++;

        main.UiStyleIndex = 1;
        Assert.Equal(1, appliedCount);
        Assert.Equal(UiStyle.Neumorphism, main.AppSettings.UiStyle);
        Assert.Equal(UiStyle.Neumorphism, AppSettings.FromJson(main.AppSettings.ToJson()).UiStyle);

        // Dieselbe Wahl noch einmal und „keine Auswahl“ der Liste (−1) ändern nichts.
        main.UiStyleIndex = 1;
        main.UiStyleIndex = -1;
        Assert.Equal(1, appliedCount);
        Assert.Equal(1, main.UiStyleIndex);
    }

    /// <summary>„Einstellungen zurücksetzen“ kehrt zum Atelier zurück und meldet es der Kopfzeile.</summary>
    [Fact]
    public void ResetSettings_ReturnsToAtelier()
    {
        using MainViewModel main = AudioRecoveryTests.CreateMainViewModel(new AudioRecoveryTests.FakeAudioOutputService());
        main.UiStyleIndex = 1;
        List<string?> changedProperties = [];
        main.PropertyChanged += (_, changeArguments) => changedProperties.Add(changeArguments.PropertyName);

        main.ResetSettings();
        Assert.Equal(0, main.UiStyleIndex);
        Assert.Contains(nameof(MainViewModel.UiStyleIndex), changedProperties);
    }
}

using AF.Mixer.Model;
using AF.Mixer.ViewModels;
using AF.Mixer.ViewModels.Settings;
using static AF.Mixer.Tests.ViewModels.AudioRecoveryTests;

namespace AF.Mixer.Tests.ViewModels;

/// <summary>Gruppe für Tests, die das (statische) Diagnoseprotokoll umstellen: laufen nie gleichzeitig mit anderen.</summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class DiagnosticsLogGroup
{
    /// <summary>Name der Gruppe.</summary>
    public const string Name = "Diagnoseprotokoll";
}

/// <summary>
/// Hintergrundarbeit nur auf Wunsch: Diagnoseprotokoll und Vorausberechnung sind standardmäßig aus, ältere Einstellungen
/// werden einmal umgestellt, das Protokoll schreibt nie im aufrufenden Thread und der Mix-Assistent rechnet nur, wenn
/// seine Vorschläge zu sehen sind.
/// </summary>
[Collection(DiagnosticsLogGroup.Name)]
public sealed class BackgroundWorkDefaultsTests
{
    /// <summary>Neue Einstellungen (frisch installiert): Vorausberechnung an, ausführliches Protokoll aus.</summary>
    [Fact]
    public void NewSettings_HavePrecomputeOnAndDiagnosticsOff()
    {
        AppSettings settings = new();

        Assert.True(settings.IsPrecomputeEnabled);
        Assert.False(settings.IsDiagnosticsLogEnabled);

        // Wer sie ausschaltet, behält das nach dem Neustart.
        settings.IsPrecomputeEnabled = false;
        Assert.False(AppSettings.FromJson(settings.ToJson()).IsPrecomputeEnabled);
    }

    /// <summary>Ältere Einstellungen (ohne Leistungsstand) bekommen einmal die neuen Vorgaben; danach zählt die eigene Wahl.</summary>
    [Fact]
    public void OldSettings_AreSwitchedOffOnceThenKeepOwnChoice()
    {
        AppSettings migrated = AppSettings.FromJson("""{ "IsPrecomputeEnabled": true, "IsDiagnosticsLogEnabled": true }""");
        Assert.False(migrated.IsPrecomputeEnabled);
        Assert.False(migrated.IsDiagnosticsLogEnabled);

        migrated.IsPrecomputeEnabled = true;
        migrated.IsDiagnosticsLogEnabled = true;
        AppSettings reloaded = AppSettings.FromJson(migrated.ToJson());
        Assert.True(reloaded.IsPrecomputeEnabled);
        Assert.True(reloaded.IsDiagnosticsLogEnabled);
    }

    /// <summary>Ausgeschaltet schreibt das Protokoll nichts – Fehler aber immer.</summary>
    [Fact]
    public void DisabledLog_WritesOnlyErrors()
    {
        string filePath = Path.Combine(Path.GetTempPath(), "afmixer-diagnose-" + Guid.NewGuid().ToString("N") + ".txt");
        try
        {
            DiagnosticsLog.FilePath = filePath;
            DiagnosticsLog.IsEnabled = false;

            DiagnosticsLog.Write("ausführlich");
            DiagnosticsLog.WriteIfSlow("langsam", 0, 0);
            DiagnosticsLog.Flush();
            Assert.False(File.Exists(filePath));

            DiagnosticsLog.WriteError("Fehler XY");
            string text = File.ReadAllText(filePath);
            Assert.Contains("Fehler XY", text, StringComparison.Ordinal);
            Assert.False(text.Contains("ausführlich", StringComparison.Ordinal));
        }
        finally
        {
            DiagnosticsLog.FilePath = string.Empty;
            TestFiles.DeleteFile(filePath);
        }
    }

    /// <summary>Eingeschaltet kommen alle Zeilen aus vielen Threads an (im Hintergrund gesammelt geschrieben).</summary>
    [Fact]
    public void EnabledLog_CollectsLinesFromManyThreads()
    {
        string filePath = Path.Combine(Path.GetTempPath(), "afmixer-diagnose-" + Guid.NewGuid().ToString("N") + ".txt");
        try
        {
            DiagnosticsLog.FilePath = filePath;
            DiagnosticsLog.IsEnabled = true;

            Parallel.For(0, 200, lineNumber => DiagnosticsLog.Write("Zeile " + lineNumber.ToString(System.Globalization.CultureInfo.InvariantCulture) + ";"));
            DiagnosticsLog.Flush();

            string text = File.ReadAllText(filePath);
            for (int lineNumber = 0; lineNumber < 200; lineNumber++)
            {
                Assert.Contains("Zeile " + lineNumber.ToString(System.Globalization.CultureInfo.InvariantCulture) + ";", text, StringComparison.Ordinal);
            }
        }
        finally
        {
            DiagnosticsLog.IsEnabled = false;
            DiagnosticsLog.FilePath = string.Empty;
            TestFiles.DeleteFile(filePath);
        }
    }

    /// <summary>Der Schalter im Hauptmodell schaltet das Protokoll sofort und merkt sich die Wahl.</summary>
    [Fact]
    public void SettingsSwitch_TurnsLogOnAndOff()
    {
        using MainViewModel mainViewModel = CreateMainViewModel(new FakeAudioOutputService());
        try
        {
            DiagnosticsLog.FilePath = Path.Combine(Path.GetTempPath(), "afmixer-diagnose-" + Guid.NewGuid().ToString("N") + ".txt");
            Assert.False(mainViewModel.IsDiagnosticsLogEnabled);
            Assert.False(DiagnosticsLog.IsEnabled);

            mainViewModel.IsDiagnosticsLogEnabled = true;
            Assert.True(DiagnosticsLog.IsEnabled);
            Assert.True(mainViewModel.AppSettings.IsDiagnosticsLogEnabled);

            mainViewModel.IsDiagnosticsLogEnabled = false;
            Assert.False(DiagnosticsLog.IsEnabled);
        }
        finally
        {
            string filePath = DiagnosticsLog.FilePath;
            DiagnosticsLog.IsEnabled = false;
            DiagnosticsLog.FilePath = string.Empty;
            TestFiles.DeleteFile(filePath);
        }
    }

    /// <summary>Der Mix-Assistent rechnet nur, wenn seine Vorschläge zu sehen sind oder der Smart Doctor sie zeigen soll.</summary>
    [Fact]
    public void MixAssist_RunsOnlyWhenItsSuggestionsAreVisible()
    {
        using MainViewModel mainViewModel = CreateMainViewModel(new FakeAudioOutputService());
        mainViewModel.SettingsPage.SetSmartDoctorModeCommand.Execute(SmartDoctorMode.OnProblems);
        mainViewModel.ActiveView = WorkspaceView.Arrangement;
        Assert.Equal(mainViewModel.IsSimpleMixVisible, mainViewModel.IsMixAssistNeeded);

        mainViewModel.ActiveView = WorkspaceView.Mixer;
        Assert.True(mainViewModel.IsMixAssistNeeded);

        mainViewModel.ActiveView = WorkspaceView.Arrangement;
        mainViewModel.SettingsPage.SetSmartDoctorModeCommand.Execute(SmartDoctorMode.Always);
        Assert.True(mainViewModel.IsMixAssistNeeded);
    }

    /// <summary>Ausgeschaltete Vorausberechnung rechnet nichts vor.</summary>
    [Fact]
    public async Task Precompute_SwitchedOff_FreezesNothing()
    {
        using MainViewModel mainViewModel = CreateMainViewModel(new FakeAudioOutputService());
        mainViewModel.IsPrecomputeEnabled = false;

        mainViewModel.RefreshPrecompute(force: true);
        mainViewModel.RefreshPrecompute(force: true);
        await mainViewModel.WaitForPrecomputeAsync();

        Assert.Equal(0, mainViewModel.PrecomputedTrackCount);
        Assert.All(mainViewModel.Tracks, track => Assert.Null(track.Runtime.ChannelStrip.FrozenAudio));
    }
}

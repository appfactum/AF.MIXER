using System.Diagnostics;
using System.Windows;
using System.Windows.Media;
using AF.Mixer.App.Controls;

namespace AF.Mixer.App.Services;

/// <summary>
/// Startbildschirm, solange das Programm lädt. Er läuft in einem eigenen Thread mit eigener Nachrichtenschleife: Der
/// Hauptthread ist beim Start mit dem Laden beschäftigt, die Bewegung im Startbildschirm bleibt trotzdem flüssig.
/// Deshalb verwendet er keine Ressourcen der Anwendung – Farben und Texte werden beim Öffnen als Werte übergeben.
/// Ein Fehler hier darf den Start nie verhindern: er wird nur protokolliert.
/// </summary>
public static class SplashScreenHost
{
    /// <summary>So lange bleibt der Startbildschirm mindestens stehen (sonst blitzt er auf schnellen Rechnern nur auf).</summary>
    private static readonly TimeSpan _minimumTime = TimeSpan.FromMilliseconds(1200);

    private static readonly ManualResetEventSlim _closeRequested = new(false);

    /// <summary>Öffnet den Startbildschirm (kehrt sofort zurück).</summary>
    /// <param name="palette">Farben des Farbschemas und der Akzentfarbe.</param>
    /// <param name="statusText">Ladezeile („Wird geladen“).</param>
    /// <param name="versionText">Version („Version 1.4.0“).</param>
    /// <param name="isAnimated">False: ohne Bewegung (Einstellung „Bewegung reduzieren“).</param>
    public static void Show(BrandPalette palette, string statusText, string versionText, bool isAnimated)
    {
        Thread thread = new(() => Run(palette, statusText, versionText, isAnimated))
        {
            IsBackground = true,
            Name = "AF.MIXER Splash",
        };
        if (OperatingSystem.IsWindows())
        {
            thread.SetApartmentState(ApartmentState.STA);
        }

        thread.Start();
    }

    /// <summary>Schließt den Startbildschirm, sobald die Mindestzeit um ist. Mehrfach aufrufbar.</summary>
    public static void Close() => _closeRequested.Set();

    private static void Run(BrandPalette palette, string statusText, string versionText, bool isAnimated)
    {
        try
        {
            BrandHero hero = new()
            {
                Palette = palette,
                ShowsStatus = true,
                StatusText = statusText,
                VersionText = versionText,
                IsAnimated = isAnimated,
            };
            if (_closeRequested.IsSet)
            {
                return;
            }

            const double Width = 720.0;
            const double Height = 400.0;
            long shownSince = Stopwatch.GetTimestamp();
            ThreadedPictureWindow.Run(
                "AF.MIXER – " + statusText,
                new Size(Width, Height),
                default,
                (drawingContext, scale) => hero.Paint(drawingContext, Width, Height, scale),
                () => _closeRequested.IsSet && Stopwatch.GetElapsedTime(shownSince) >= _minimumTime);
        }
#pragma warning disable CA1031 // Der Startbildschirm ist Zierde: kein Fehler hier darf den Programmstart verhindern.
        catch (Exception exception)
#pragma warning restore CA1031
        {
            AF.Mixer.Model.DiagnosticsLog.WriteError("splash: " + exception);
        }
    }
}

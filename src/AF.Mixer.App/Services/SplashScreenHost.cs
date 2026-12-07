using System.Diagnostics;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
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

    private static readonly object _gate = new();
    private static Dispatcher? _dispatcher;
    private static Window? _window;
    private static Stopwatch? _shownSince;
    private static bool _isClosed;

    /// <summary>Öffnet den Startbildschirm (kehrt sofort zurück).</summary>
    /// <param name="palette">Farben des Farbschemas und der Akzentfarbe.</param>
    /// <param name="statusText">Ladezeile („Wird geladen“).</param>
    /// <param name="versionText">Version („Version 1.2.0“).</param>
    /// <param name="isAnimated">False: ohne Bewegung (Einstellung „Bewegung reduzieren“).</param>
    public static void Show(BrandPalette palette, string statusText, string versionText, bool isAnimated)
    {
        Thread thread = new(() => Run(palette, statusText, versionText, isAnimated))
        {
            IsBackground = true,
            Name = "AF.MIXER Splash",
        };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
    }

    /// <summary>Schließt den Startbildschirm, sobald die Mindestzeit um ist. Mehrfach aufrufbar.</summary>
    public static void Close()
    {
        Dispatcher? dispatcher;
        TimeSpan remaining;
        lock (_gate)
        {
            if (_isClosed)
            {
                return;
            }

            _isClosed = true;
            dispatcher = _dispatcher;
            remaining = _minimumTime - (_shownSince?.Elapsed ?? _minimumTime);
        }

        if (dispatcher is null)
        {
            // Noch nicht geöffnet: Run() sieht _isClosed und öffnet gar nicht erst.
            return;
        }

        dispatcher.BeginInvoke(() =>
        {
            if (remaining <= TimeSpan.Zero)
            {
                Finish(dispatcher);
                return;
            }

            DispatcherTimer timer = new() { Interval = remaining };
            timer.Tick += (_, _) =>
            {
                timer.Stop();
                Finish(dispatcher);
            };
            timer.Start();
        });
    }

    // Im Thread des Startbildschirms: Fenster schließen, dann seine Nachrichtenschleife beenden.
    private static void Finish(Dispatcher dispatcher)
    {
        _window?.Close();
        _window = null;
        dispatcher.InvokeShutdown();
    }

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
            Window window = new()
            {
                Title = "AF.MIXER",
                Width = 720,
                Height = 400,
                WindowStyle = WindowStyle.None,
                ResizeMode = ResizeMode.NoResize,
                WindowStartupLocation = WindowStartupLocation.CenterScreen,
                ShowInTaskbar = false,
                Background = new SolidColorBrush(palette.Surface),
                Content = hero,
            };
            System.Windows.Automation.AutomationProperties.SetName(window, "AF.MIXER – " + statusText);
            lock (_gate)
            {
                if (_isClosed)
                {
                    return;
                }

                _window = window;
                _dispatcher = Dispatcher.CurrentDispatcher;
                _shownSince = Stopwatch.StartNew();
            }

            window.Show();
            Dispatcher.Run();
        }
#pragma warning disable CA1031 // Der Startbildschirm ist Zierde: kein Fehler hier darf den Programmstart verhindern.
        catch (Exception exception)
#pragma warning restore CA1031
        {
            AF.Mixer.Model.DiagnosticsLog.WriteError("splash: " + exception);
        }
    }
}

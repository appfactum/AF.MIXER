using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using System.Windows.Threading;
using AF.Mixer.App.Controls;

namespace AF.Mixer.App.Services;

/// <summary>
/// Kleine Anzeige „bitte warten“ für Vorgänge, die den Hauptthread eine Weile beschäftigen (Projekt öffnen, Spur
/// löschen, Rückgängig – alles, was das Projekt neu aufbaut): Titel,
/// eine Zeile dazu (z. B. der Projektname) und eine laufende Linie in der Akzentfarbe. Wie der Startbildschirm läuft sie
/// in einem eigenen Thread mit eigener Nachrichtenschleife, damit sich die Linie bewegt, während der Hauptthread
/// arbeitet. Sie erscheint erst nach kurzer Zeit (schnelle Vorgänge blitzen nicht auf) und bleibt dann mindestens einen
/// Moment stehen. Ein Fehler hier darf den Vorgang nie stören: er wird nur protokolliert.
/// </summary>
public static class BusyIndicatorHost
{
    private static readonly TimeSpan ShowDelay = TimeSpan.FromMilliseconds(250);
    private static readonly TimeSpan MinimumTime = TimeSpan.FromMilliseconds(450);

    /// <summary>Zeigt die Anzeige über dem angegebenen Bereich des Bildschirms; Schließen durch Dispose.</summary>
    /// <param name="palette">Farben des Farbschemas und der Akzentfarbe.</param>
    /// <param name="title">Was geschieht („Projekt wird geöffnet“).</param>
    /// <param name="detail">Womit (z. B. der Name des Projekts).</param>
    /// <param name="isAnimated">False: ohne Bewegung (Einstellung „Bewegung reduzieren“).</param>
    /// <param name="ownerBounds">Lage des Hauptfensters in geräteunabhängigen Einheiten; leer = Mitte des Bildschirms.</param>
    public static IDisposable Show(BrandPalette palette, string title, string detail, bool isAnimated, Rect ownerBounds)
    {
        Session session = new();
        Thread thread = new(() => Run(session, palette, title, detail, isAnimated, ownerBounds))
        {
            IsBackground = true,
            Name = "AF.MIXER Busy",
        };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        return session;
    }

    private static void Run(Session session, BrandPalette palette, string title, string detail, bool isAnimated, Rect ownerBounds)
    {
        try
        {
            // Kurze Vorgänge zeigen gar nichts.
            if (session.Closed.Wait(ShowDelay))
            {
                return;
            }

            const double PanelWidth = 420.0;
            const double PanelHeight = 132.0;
            const double LineWidth = PanelWidth - 48.0;
            Rectangle runner = new()
            {
                Width = 96.0,
                Height = 3.0,
                RadiusX = 1.5,
                RadiusY = 1.5,
                Fill = new SolidColorBrush(palette.Accent),
                HorizontalAlignment = HorizontalAlignment.Left,
                RenderTransform = new TranslateTransform(isAnimated ? -96.0 : (LineWidth - 96.0) / 2.0, 0.0),
            };
            Grid track = new() { Height = 3.0, Width = LineWidth, ClipToBounds = true, Margin = new Thickness(0, 16, 0, 0), HorizontalAlignment = HorizontalAlignment.Left };
            track.Children.Add(new Rectangle { Fill = new SolidColorBrush(palette.Edge), RadiusX = 1.5, RadiusY = 1.5 });
            track.Children.Add(runner);
            StackPanel content = new() { Margin = new Thickness(24, 22, 24, 22) };
            content.Children.Add(new TextBlock
            {
                Text = title,
                FontFamily = new FontFamily("Space Grotesk, Inter, Segoe UI"),
                FontSize = 17.0,
                FontWeight = FontWeights.SemiBold,
                Foreground = new SolidColorBrush(palette.Text),
                TextTrimming = TextTrimming.CharacterEllipsis,
            });
            content.Children.Add(new TextBlock
            {
                Text = detail,
                FontFamily = new FontFamily("Inter, Segoe UI"),
                FontSize = 12.5,
                Margin = new Thickness(0, 6, 0, 0),
                Foreground = new SolidColorBrush(palette.TextSecondary),
                TextTrimming = TextTrimming.CharacterEllipsis,
            });
            content.Children.Add(track);
            Window window = new()
            {
                Title = title,
                Width = PanelWidth,
                Height = PanelHeight,
                WindowStyle = WindowStyle.None,
                ResizeMode = ResizeMode.NoResize,
                ShowInTaskbar = false,
                ShowActivated = false,
                Topmost = true,
                Focusable = false,
                IsHitTestVisible = false,
                Background = new SolidColorBrush(palette.SurfaceRaised),
                Content = new Border { BorderBrush = new SolidColorBrush(palette.Edge), BorderThickness = new Thickness(1), Child = content },
            };
            if (ownerBounds is { IsEmpty: false, Width: > 0, Height: > 0 })
            {
                window.WindowStartupLocation = WindowStartupLocation.Manual;
                window.Left = ownerBounds.Left + ((ownerBounds.Width - PanelWidth) / 2.0);
                window.Top = ownerBounds.Top + ((ownerBounds.Height - PanelHeight) / 2.0);
            }
            else
            {
                window.WindowStartupLocation = WindowStartupLocation.CenterScreen;
            }

            System.Windows.Automation.AutomationProperties.SetName(window, title + " – " + detail);
            if (isAnimated)
            {
                // Die Linie läuft von links nach rechts durch und beginnt von vorn.
                DoubleAnimation run = new(-96.0, LineWidth, new Duration(TimeSpan.FromMilliseconds(1300)))
                {
                    RepeatBehavior = RepeatBehavior.Forever,
                    EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut },
                };
                runner.RenderTransform.BeginAnimation(TranslateTransform.XProperty, run);
            }

            Dispatcher dispatcher = Dispatcher.CurrentDispatcher;
            Stopwatch shownSince = Stopwatch.StartNew();
            window.Show();

            // Auf das Ende warten, ohne die eigene Nachrichtenschleife anzuhalten.
            DispatcherTimer watch = new() { Interval = TimeSpan.FromMilliseconds(40) };
            watch.Tick += (_, _) =>
            {
                if (session.Closed.IsSet && shownSince.Elapsed >= MinimumTime)
                {
                    watch.Stop();
                    window.Close();
                    dispatcher.InvokeShutdown();
                }
            };
            watch.Start();
            Dispatcher.Run();
        }
#pragma warning disable CA1031 // Die Anzeige ist Beiwerk: kein Fehler hier darf das Öffnen eines Projekts stören.
        catch (Exception exception)
#pragma warning restore CA1031
        {
            AF.Mixer.Model.DiagnosticsLog.WriteError("busy indicator: " + exception);
        }
    }

    private sealed class Session : IDisposable
    {
        public ManualResetEventSlim Closed { get; } = new(false);

        public void Dispose() => Closed.Set();
    }
}

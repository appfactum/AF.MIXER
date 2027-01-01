using System.Diagnostics;
using System.Windows;
using System.Windows.Media;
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
        if (OperatingSystem.IsWindows())
        {
            thread.SetApartmentState(ApartmentState.STA);
        }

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
            const double Inset = 24.0;
            const double LineWidth = PanelWidth - (Inset * 2.0);
            const double RunnerWidth = 96.0;
            FormattedText createText(string text, string fontFamily, double size, FontWeight weight, Color color, double scale)
                => new(text, System.Globalization.CultureInfo.CurrentUICulture, FlowDirection.LeftToRight,
                    new Typeface(new FontFamily(fontFamily), FontStyles.Normal, weight, FontStretches.Normal), size, new SolidColorBrush(color), scale)
                {
                    MaxTextWidth = LineWidth,
                    MaxLineCount = 1,
                    Trimming = TextTrimming.CharacterEllipsis,
                };
            long shownSince = Stopwatch.GetTimestamp();
            ThreadedPictureWindow.Run(
                title + " – " + detail,
                new Size(PanelWidth, PanelHeight),
                ownerBounds,
                (drawingContext, scale) =>
                {
                    drawingContext.DrawRectangle(new SolidColorBrush(palette.SurfaceRaised), new Pen(new SolidColorBrush(palette.Edge), 1.0),
                        new Rect(0.5, 0.5, PanelWidth - 1.0, PanelHeight - 1.0));
                    FormattedText titleText = createText(title, "Space Grotesk, Inter, Segoe UI", 17.0, FontWeights.SemiBold, palette.Text, scale);
                    drawingContext.DrawText(titleText, new Point(Inset, 23.0));
                    FormattedText detailText = createText(detail, "Inter, Segoe UI", 12.5, FontWeights.Normal, palette.TextSecondary, scale);
                    double detailTop = 23.0 + titleText.Height + 6.0;
                    drawingContext.DrawText(detailText, new Point(Inset, detailTop));

                    // Die Linie läuft von links nach rechts durch und beginnt von vorn.
                    Rect track = new(Inset, detailTop + detailText.Height + 16.0, LineWidth, 3.0);
                    drawingContext.DrawRoundedRectangle(new SolidColorBrush(palette.Edge), null, track, 1.5, 1.5);
                    double progress = Stopwatch.GetElapsedTime(shownSince).TotalMilliseconds / 1300.0 % 1.0;
                    double eased = 0.5 - (0.5 * Math.Cos(progress * Math.PI));
                    double offset = isAnimated ? -RunnerWidth + ((LineWidth + RunnerWidth) * eased) : (LineWidth - RunnerWidth) / 2.0;
                    drawingContext.PushClip(new RectangleGeometry(track));
                    drawingContext.DrawRoundedRectangle(new SolidColorBrush(palette.Accent), null, new Rect(track.X + offset, track.Y, RunnerWidth, 3.0), 1.5, 1.5);
                    drawingContext.Pop();
                },
                () => session.Closed.IsSet && Stopwatch.GetElapsedTime(shownSince) >= MinimumTime);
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

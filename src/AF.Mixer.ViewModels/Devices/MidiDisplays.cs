using System.Globalization;
using AF.Mixer.Dsp.Instruments;

namespace AF.Mixer.ViewModels.Devices;

/// <summary>
/// Bilder der MIDI-Effekte (Akkord und Anschlag, Arpeggiator, Humanizer, Groove) – im selben Zeichensystem wie die
/// Bilder der Audio-Effekte. Jede Methode baut ein Bild aus den Einstellungen und dem, was gerade gespielt wird;
/// ohne Spiel zeigt das Bild ein Beispiel, damit man sieht, was der Effekt tun wird.
/// </summary>
public static class MidiDisplays
{
    private const double Left = 8.0;
    private const double Right = DisplaySceneBuilder.Width - 8.0;
    private const double Top = 8.0;
    private const double Bottom = DisplaySceneBuilder.Height - 8.0;
    private static readonly bool[] IsBlackKey = [false, true, false, true, false, false, true, false, true, false, true, false];

    /// <summary>
    /// Akkord, Tonart, Anschlag und Strumming: oben eine Klaviatur mit der gespielten Taste und den Tönen, die daraus
    /// werden; unten links die Anschlagkurve mit dem letzten Anschlag, unten rechts die Töne in der Zeit (Strumming).
    /// </summary>
    public static DisplayScene Chord(
        MidiEffectSettings settings, double strumMilliseconds, StrumDirection strumDirection, int inputNote, IReadOnlyList<int> soundingNotes, double velocityIn, double velocityOut, CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(soundingNotes);
        ArgumentNullException.ThrowIfNull(culture);
        DisplaySceneBuilder scene = new();
        bool isLive = soundingNotes.Count > 0;
        int played = inputNote is >= 0 and <= 127 ? inputNote : 60;
        Span<int> mapped = stackalloc int[MidiEffectProcessor.MaximumNotesPerKey];
        int mappedCount = MidiEffectProcessor.MapNote(played, settings with { IsEnabled = true }, mapped);
        List<int> shown = isLive ? [.. soundingNotes] : [.. mapped[..mappedCount].ToArray()];
        shown.Sort();

        // Klaviatur: drei Oktaven um die Töne.
        int lowest = shown.Count > 0 ? Math.Min(shown[0], played) : played;
        int firstKey = Math.Clamp((lowest / 12 * 12) - (shown.Count > 0 && shown[^1] - lowest > 24 ? 0 : 12), 0, 127 - 36);
        const double keysTop = 12.0;
        const double keysBottom = 78.0;
        const int whiteCount = 21;
        double whiteWidth = (Right - Left) / whiteCount;
        double X(int note)
        {
            int relative = note - firstKey;
            int octave = Math.DivRem(relative, 12, out int pitchClass);
            int whitesBefore = pitchClass switch { 0 => 0, 1 => 0, 2 => 1, 3 => 1, 4 => 2, 5 => 3, 6 => 3, 7 => 4, 8 => 4, 9 => 5, 10 => 5, _ => 6 };
            double left = Left + (((octave * 7) + whitesBefore) * whiteWidth);
            return IsBlackKey[pitchClass] ? left + (whiteWidth * 0.68) : left;
        }

        bool Visible(int note) => note >= firstKey && note < firstKey + 36;
        for (int white = 0; white <= whiteCount; white++)
        {
            scene.VerticalLine(Left + (white * whiteWidth), keysTop, keysBottom, DisplayInk.Grid);
        }

        scene.HorizontalLine(keysTop, Left, Right, DisplayInk.Grid);
        scene.HorizontalLine(keysBottom, Left, Right, DisplayInk.Grid);
        for (int note = firstKey; note < firstKey + 36; note++)
        {
            if (IsBlackKey[note % 12])
            {
                scene.Rectangle(X(note), keysTop, whiteWidth * 0.64, (keysBottom - keysTop) * 0.6, DisplayInk.Secondary, 0.35, 1.0);
            }
        }

        // Gespielte Taste (gedämpft) und die Töne, die daraus werden (kräftig; beim Spielen die klingenden).
        if (Visible(played) && !isLive)
        {
            MarkKey(scene, X(played), whiteWidth, keysTop, keysBottom, IsBlackKey[played % 12], DisplayInk.Secondary, 0.55);
        }

        foreach (int note in shown)
        {
            if (Visible(note))
            {
                MarkKey(scene, X(note), whiteWidth, keysTop, keysBottom, IsBlackKey[note % 12], isLive ? DisplayInk.Accent : DisplayInk.Fill, isLive ? 1.0 : 0.75);
            }
        }

        scene.Label(string.Join(" ", shown.Select(NoteName)), Left + 2, keysBottom + 12, DisplayInk.Primary);

        // Anschlagkurve: Eingang nach rechts, Ausgang nach oben.
        const double curveLeft = Left + 2;
        const double curveRight = 118.0;
        const double curveTop = 98.0;
        double curveBottom = Bottom;
        scene.HorizontalLine(curveBottom, curveLeft, curveRight, DisplayInk.Grid);
        scene.VerticalLine(curveLeft, curveTop, curveBottom, DisplayInk.Grid);
        scene.Line([(curveLeft, curveBottom), (curveRight, curveTop)], DisplayInk.Grid, 1.0, isDashed: true);
        double Shape(double velocity)
        {
            double value = Math.Abs(settings.VelocityCurve) > 1e-6 ? Math.Pow(velocity, Math.Pow(3.0, settings.VelocityCurve)) : velocity;
            double minimum = Math.Clamp(settings.VelocityMinimum, 0.0, 1.0);
            double maximum = Math.Clamp(settings.VelocityMaximum, minimum, 1.0);
            return minimum + (value * (maximum - minimum));
        }

        List<(double X, double Y)> curve = [];
        for (int point = 0; point <= 40; point++)
        {
            double velocity = point / 40.0;
            curve.Add((curveLeft + (velocity * (curveRight - curveLeft)), curveBottom - (Shape(velocity) * (curveBottom - curveTop))));
        }

        if (settings.VelocityRandom > 0.0)
        {
            double spread = settings.VelocityRandom * 0.25 * (curveBottom - curveTop);
            scene.Polygon([.. curve.Select(point => (point.X, Math.Max(curveTop, point.Y - spread))), .. curve.AsEnumerable().Reverse().Select(point => (point.X, Math.Min(curveBottom, point.Y + spread)))], DisplayInk.Fill, 0.18);
        }

        scene.Line(curve, DisplayInk.Curve, 1.8);
        if (velocityIn > 0.0)
        {
            scene.Dot(curveLeft + (Math.Clamp(velocityIn, 0.0, 1.0) * (curveRight - curveLeft)), curveBottom - (Math.Clamp(velocityOut, 0.0, 1.0) * (curveBottom - curveTop)), DisplayInk.Primary, 3.0);
        }

        // Strumming: jeder Ton ein Balken; je später er einsetzt, desto weiter rechts beginnt er.
        const double strumLeft = 134.0;
        double strumRight = Right - 2;
        int toneCount = Math.Max(1, shown.Count);
        bool isDown = strumDirection == StrumDirection.Down;
        double strumSpan = Math.Clamp(strumMilliseconds, 0.0, 120.0) / 120.0 * (strumRight - strumLeft) * 0.6;
        for (int tone = 0; tone < toneCount; tone++)
        {
            // Höchster Ton oben.
            double y = curveBottom - 4.0 - ((curveBottom - curveTop - 8.0) * (toneCount == 1 ? 0.5 : tone / (double)(toneCount - 1)));
            int rank = isDown ? toneCount - 1 - tone : tone;
            double start = strumLeft + (toneCount == 1 ? 0.0 : strumSpan * rank / (toneCount - 1));
            scene.Line([(start, y), (strumRight, y)], isLive ? DisplayInk.Accent : DisplayInk.Curve, 3.0, opacity: isLive ? 1.0 : 0.8);
            scene.Dot(start, y, DisplayInk.Primary, 2.2);
        }

        string strumText = strumMilliseconds < 0.5
            ? Text(culture, "together", "gleichzeitig")
            : strumMilliseconds.ToString("0", culture) + " ms " + strumDirection switch { StrumDirection.Down => "↓", StrumDirection.Alternate => "↓↑", _ => "↑" };
        scene.Label(strumText, strumRight, curveTop - 4, DisplayInk.Secondary, DisplayAnchor.End);
        return scene.Build(Text(culture, "Played key and the notes it becomes; velocity curve; chord strum", "Gespielte Taste und die Töne, die daraus werden; Anschlagkurve; Anschlagen des Akkords"));
    }

    /// <summary>
    /// Arpeggiator: das Muster als Treppe – jeder Schritt ein Balken auf der Höhe seines Tons, so lang wie die Tonlänge.
    /// Der zuletzt gespielte Schritt leuchtet.
    /// </summary>
    public static DisplayScene Arpeggiator(IReadOnlyList<int> pattern, int currentIndex, double gate, string rateText, bool isRandom, CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(pattern);
        ArgumentNullException.ThrowIfNull(culture);
        DisplaySceneBuilder scene = new();
        const double top = 22.0;
        double bottom = Bottom - 6;
        scene.HorizontalLine(bottom + 4, Left, Right, DisplayInk.Grid);
        if (pattern.Count == 0)
        {
            scene.Label(Text(culture, "Hold a chord", "Akkord halten"), DisplaySceneBuilder.Width / 2.0, (top + bottom) / 2.0, DisplayInk.Secondary, DisplayAnchor.Middle, isValue: false);
            return scene.Build(Text(culture, "Arpeggiator pattern", "Muster des Arpeggiators"));
        }

        int lowest = pattern.Min();
        int highest = Math.Max(pattern.Max(), lowest + 1);
        double stepWidth = (Right - Left) / pattern.Count;
        for (int step = 0; step < pattern.Count; step++)
        {
            double x = Left + (step * stepWidth);
            double y = bottom - ((pattern[step] - lowest) / (double)(highest - lowest) * (bottom - top));
            bool isCurrent = step == currentIndex;
            scene.VerticalLine(x, top - 6, bottom + 4, DisplayInk.Grid, opacity: step % 4 == 0 ? 1.0 : 0.45);
            double length = Math.Max(2.0, (stepWidth - 1.5) * Math.Clamp(gate, 0.05, 1.0));
            scene.Rectangle(x + 0.75, y - 3.0, length, 6.0, isCurrent ? DisplayInk.Accent : DisplayInk.Curve, isCurrent ? 1.0 : isRandom ? 0.5 : 0.85, 1.5);
            if (isCurrent)
            {
                scene.Rectangle(x, top - 6, stepWidth, bottom + 10 - top, DisplayInk.Fill, 0.14);
                scene.Label(NoteName(pattern[step]), Math.Clamp(x + (stepWidth / 2.0), Left + 10, Right - 10), top - 9, DisplayInk.Primary, DisplayAnchor.Middle);
            }
        }

        scene.Label(rateText, Right, top - 9, DisplayInk.Secondary, DisplayAnchor.End);
        return scene.Build(Text(culture, "Arpeggiator pattern, current step highlighted", "Muster des Arpeggiators, der laufende Schritt leuchtet"));
    }

    /// <summary>
    /// Humanizer: nach rechts die Verspätung (0 … 50 ms), nach oben und unten die Abweichung des Anschlags. Die getönte
    /// Fläche ist der eingestellte Spielraum; jeder Punkt ist ein gespielter Ton, der neueste am hellsten.
    /// </summary>
    public static DisplayScene Humanizer(double timingMilliseconds, double velocity, double length, IReadOnlyList<TimedNote> recentNotes, bool isEnabled, CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(recentNotes);
        ArgumentNullException.ThrowIfNull(culture);
        DisplaySceneBuilder scene = new();
        const double plotLeft = Left + 22;
        double plotRight = Right - 4;
        const double plotTop = 14.0;
        double plotBottom = Bottom - 14;
        double middle = (plotTop + plotBottom) / 2.0;
        double X(double milliseconds) => plotLeft + (Math.Clamp(milliseconds, 0.0, 50.0) / 50.0 * (plotRight - plotLeft));
        double Y(double deviation) => middle - (Math.Clamp(deviation, -0.3, 0.3) / 0.3 * (plotBottom - plotTop) / 2.0);
        for (int milliseconds = 0; milliseconds <= 50; milliseconds += 10)
        {
            scene.VerticalLine(X(milliseconds), plotTop, plotBottom, DisplayInk.Grid, opacity: milliseconds == 0 ? 1.0 : 0.6);
        }

        scene.HorizontalLine(middle, plotLeft, plotRight, DisplayInk.Grid);
        scene.Label("0", X(0), plotBottom + 11, DisplayInk.Secondary, DisplayAnchor.Middle);
        scene.Label("50 ms", plotRight, plotBottom + 11, DisplayInk.Secondary, DisplayAnchor.End);
        scene.Label("+", Left + 2, plotTop + 8, DisplayInk.Secondary);
        scene.Label("−", Left + 2, plotBottom - 2, DisplayInk.Secondary);

        // Spielraum der Einstellungen.
        double spread = Math.Clamp(velocity, 0.0, 1.0) * 0.3;
        double width = Math.Max(2.0, X(timingMilliseconds) - X(0));
        scene.Rectangle(X(0), Y(spread) - 1.0, width, Math.Max(2.0, Y(-spread) - Y(spread) + 2.0), DisplayInk.Fill, isEnabled ? 0.2 : 0.1, 2.0);
        scene.VerticalLine(X(timingMilliseconds), plotTop, plotBottom, DisplayInk.Accent, 1.2, isDashed: true, opacity: isEnabled ? 0.9 : 0.4);

        // Länge: ein Balken unter dem Feld.
        scene.Rectangle(plotLeft, plotBottom + 2.0, Math.Max(1.0, Math.Clamp(length, 0.0, 1.0) * (plotRight - plotLeft) * 0.4), 2.0, DisplayInk.Modulation, isEnabled ? 0.9 : 0.4);

        if (recentNotes.Count == 0)
        {
            // Beispiel: so würden die nächsten Töne streuen.
            uint state = 0x1234ABCD;
            for (int sample = 0; sample < 14; sample++)
            {
                double first = Next(ref state);
                double second = Next(ref state);
                scene.Dot(X(first * timingMilliseconds), Y(((second * 2.0) - 1.0) * spread), DisplayInk.Curve, 2.2);
            }
        }
        else
        {
            for (int index = recentNotes.Count - 1; index >= 0; index--)
            {
                TimedNote note = recentNotes[index];
                double deviation = note.VelocityBefore > 0f ? (note.VelocityAfter / note.VelocityBefore) - 1.0 : 0.0;
                scene.Dot(X(note.HumanizeMilliseconds), Y(deviation), index == 0 ? DisplayInk.Primary : DisplayInk.Curve, index == 0 ? 4.0 : Math.Max(1.6, 3.2 - (index * 0.12)));
            }
        }

        return scene.Build(Text(culture, "Spread of timing and velocity; each dot is a played note", "Streuung von Zeit und Anschlag; jeder Punkt ist ein gespielter Ton"));
    }

    /// <summary>
    /// Groove: die sechzehn Sechzehntel eines Takts. Jeder Balken steht dort, wohin der Groove den Ton rückt (die feine
    /// Linie zeigt das gerade Raster), seine Höhe ist die Betonung. Beim Abspielen leuchtet das laufende Sechzehntel.
    /// </summary>
    public static DisplayScene Groove(GrooveTemplate template, double amount, double accent, int currentStep, bool isEnabled, CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(culture);
        DisplaySceneBuilder scene = new();
        const double top = 16.0;
        double bottom = Bottom - 14;
        double stepWidth = (Right - Left - 6.0) / MidiTimingProcessor.StepsPerBar;
        scene.HorizontalLine(bottom, Left, Right, DisplayInk.Grid);
        for (int step = 0; step < MidiTimingProcessor.StepsPerBar; step++)
        {
            double gridX = Left + 3.0 + (step * stepWidth);
            bool isBeat = step % 4 == 0;
            scene.VerticalLine(gridX, top - 4, bottom, DisplayInk.Grid, opacity: isBeat ? 1.0 : 0.45);
            if (isBeat)
            {
                scene.Label(((step / 4) + 1).ToString(culture), gridX + 2, bottom + 11, DisplayInk.Secondary);
            }

            double shift = MidiTimingProcessor.TimingOf(template, step) * Math.Clamp(amount, 0.0, 1.0);
            double factor = 1.0 + ((MidiTimingProcessor.AccentOf(template, step) - 1.0) * Math.Clamp(accent, 0.0, 1.0));

            // 0,5 … 1,3 auf die Höhe des Felds.
            double height = Math.Clamp((factor - 0.4) / 0.9, 0.08, 1.0) * (bottom - top);
            double x = gridX + (shift * stepWidth);
            bool isCurrent = step == currentStep;
            if (isCurrent)
            {
                scene.Rectangle(gridX, top - 4, stepWidth, bottom - top + 4, DisplayInk.Fill, 0.16);
            }

            if (shift > 0.01)
            {
                // Pfeil vom Raster zur neuen Stelle.
                scene.Line([(gridX, bottom - height), (x, bottom - height)], DisplayInk.Modulation, 1.2, opacity: isEnabled ? 0.9 : 0.4);
            }

            scene.Rectangle(x - 0.5, bottom - height, Math.Max(3.0, stepWidth * 0.34), height, isCurrent ? DisplayInk.Accent : DisplayInk.Curve, isCurrent ? 1.0 : isEnabled ? (isBeat ? 0.95 : 0.7) : 0.35, 1.0);
        }

        return scene.Build(Text(culture, "Sixteen steps of a bar: position is timing, height is accent", "Sechzehn Schritte eines Takts: Stelle ist die Zeit, Höhe die Betonung"));
    }

    /// <summary>Notenname mit Oktave („C4“; international, wie in den übrigen Anzeigen).</summary>
    public static string NoteName(int noteNumber)
    {
        string[] names = ["C", "C♯", "D", "D♯", "E", "F", "F♯", "G", "G♯", "A", "A♯", "B"];
        int note = Math.Clamp(noteNumber, 0, 127);
        return names[note % 12] + ((note / 12) - 1).ToString(CultureInfo.InvariantCulture);
    }

    private static void MarkKey(DisplaySceneBuilder scene, double x, double whiteWidth, double keysTop, double keysBottom, bool isBlack, DisplayInk ink, double opacity)
    {
        if (isBlack)
        {
            scene.Rectangle(x, keysTop, whiteWidth * 0.64, (keysBottom - keysTop) * 0.6, ink, opacity, 1.0);
        }
        else
        {
            scene.Rectangle(x + 1.5, keysTop + ((keysBottom - keysTop) * 0.62), whiteWidth - 3.0, ((keysBottom - keysTop) * 0.38) - 1.5, ink, opacity, 1.5);
        }
    }

    private static string Text(CultureInfo culture, string english, string german) => new LocalizedName(english, german).ForCulture(culture);

    private static double Next(ref uint state)
    {
        state ^= state << 13;
        state ^= state >> 17;
        state ^= state << 5;
        return state / (double)uint.MaxValue;
    }
}

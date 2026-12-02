using System.Globalization;
using System.Text;
using AF.Mixer.Model;

namespace AF.Mixer.ViewModels.Control;

/// <summary>
/// Bytes des Mackie-Control-Protokolls (MCU, auch Behringer X-Touch, Icon, iCON P1-M im MC-Modus): Notennummern der
/// Tasten, Regler der V-Pots und des Jog-Rads, Fader als Tonhöhenrad je Kanal, Display als SysEx, Leuchtringe und
/// Zeitanzeige als Control Change, Pegel als Kanal-Aftertouch.
/// </summary>
public static class MackieControlProtocol
{
    /// <summary>Kanalzüge je Bank.</summary>
    public const int StripCount = 8;

    /// <summary>MIDI-Kanal des Master-Faders.</summary>
    public const int MasterFaderChannel = 8;

    /// <summary>Zeichen je Kanalzug im Display.</summary>
    public const int StripCharacters = 7;

    /// <summary>Zeichen einer Displayzeile.</summary>
    public const int RowCharacters = StripCount * StripCharacters;

    /// <summary>Aufnahme-Tasten 1–8.</summary>
    public const int RecordArmBase = 0x00;

    /// <summary>Solo-Tasten 1–8.</summary>
    public const int SoloBase = 0x08;

    /// <summary>Mute-Tasten 1–8.</summary>
    public const int MuteBase = 0x10;

    /// <summary>Select-Tasten 1–8.</summary>
    public const int SelectBase = 0x18;

    /// <summary>Druck auf die V-Pots 1–8.</summary>
    public const int VPotPushBase = 0x20;

    /// <summary>Bank nach links (8 Spuren).</summary>
    public const int BankLeft = 0x2E;

    /// <summary>Bank nach rechts (8 Spuren).</summary>
    public const int BankRight = 0x2F;

    /// <summary>Eine Spur nach links.</summary>
    public const int ChannelLeft = 0x30;

    /// <summary>Eine Spur nach rechts.</summary>
    public const int ChannelRight = 0x31;

    /// <summary>Automation: Lesen.</summary>
    public const int AutomationRead = 0x4A;

    /// <summary>Automation: Schreiben.</summary>
    public const int AutomationWrite = 0x4B;

    /// <summary>Automation: Trim.</summary>
    public const int AutomationTrim = 0x4C;

    /// <summary>Automation: Touch.</summary>
    public const int AutomationTouch = 0x4D;

    /// <summary>Automation: Latch.</summary>
    public const int AutomationLatch = 0x4E;

    /// <summary>Speichern.</summary>
    public const int Save = 0x50;

    /// <summary>Rückgängig.</summary>
    public const int Undo = 0x51;

    /// <summary>Schleife (Cycle).</summary>
    public const int Cycle = 0x56;

    /// <summary>Metronom (Click).</summary>
    public const int Click = 0x59;

    /// <summary>Zurückspulen.</summary>
    public const int Rewind = 0x5B;

    /// <summary>Vorspulen.</summary>
    public const int FastForward = 0x5C;

    /// <summary>Stopp.</summary>
    public const int Stop = 0x5D;

    /// <summary>Start.</summary>
    public const int Play = 0x5E;

    /// <summary>Aufnahme.</summary>
    public const int Record = 0x5F;

    /// <summary>Pfeil hoch.</summary>
    public const int CursorUp = 0x60;

    /// <summary>Pfeil runter.</summary>
    public const int CursorDown = 0x61;

    /// <summary>Pfeil links.</summary>
    public const int CursorLeft = 0x62;

    /// <summary>Pfeil rechts.</summary>
    public const int CursorRight = 0x63;

    /// <summary>Berührung der Fader 1–8 (und 9 = Master).</summary>
    public const int FaderTouchBase = 0x68;

    /// <summary>Leuchte „Beats“ der Zeitanzeige.</summary>
    public const int BeatsLed = 0x72;

    /// <summary>Control Change der V-Pots 1–8 (relativ).</summary>
    public const int VPotBase = 0x10;

    /// <summary>Control Change der Leuchtringe 1–8.</summary>
    public const int VPotRingBase = 0x30;

    /// <summary>Control Change des Jog-Rads (relativ).</summary>
    public const int JogWheel = 0x3C;

    /// <summary>Control Change der rechten Stelle der Zeitanzeige (die zehnte Stelle ist 0x49).</summary>
    public const int TimecodeDigitBase = 0x40;

    /// <summary>Stellen der Zeitanzeige.</summary>
    public const int TimecodeDigits = 10;

    /// <summary>Faderstellung 0 … 1 → dB (+6 dB oben, −6 dB in der Mitte, unten stumm).</summary>
    public static double FaderToDecibels(double position)
        => position <= 0.001 ? -120.0 : Math.Max(-120.0, 6.0 + (40.0 * Math.Log10(Math.Min(1.0, position))));

    /// <summary>dB → Faderstellung 0 … 1.</summary>
    public static double DecibelsToFader(double decibels)
        => decibels <= -119.0 ? 0.0 : Math.Clamp(Math.Pow(10.0, (decibels - 6.0) / 40.0), 0.0, 1.0);

    /// <summary>Faderstellung aus dem gemeldeten Tonhöhenrad (−1 … +1).</summary>
    public static double FaderPositionFromPitchBend(double pitchBendValue) => Math.Clamp((pitchBendValue + 1.0) / 2.0, 0.0, 1.0);

    /// <summary>14-Bit-Wert für den Motorfader.</summary>
    public static int FaderRaw(double position) => (int)Math.Round(Math.Clamp(position, 0.0, 1.0) * 16_383.0);

    /// <summary>Rasten eines V-Pots oder des Jog-Rads (Bit 6 = gegen den Uhrzeigersinn).</summary>
    public static int RelativeTicks(int rawValue) => (rawValue & 0x40) != 0 ? -(rawValue & 0x3F) : rawValue & 0x3F;

    /// <summary>Leuchtring für ein Panorama −1 … +1 (einzelner Punkt, 11 Stellungen).</summary>
    public static int PanRing(double pan) => 1 + (int)Math.Round((Math.Clamp(pan, -1.0, 1.0) + 1.0) / 2.0 * 10.0);

    /// <summary>Pegel 0 … 12 für die Pegelanzeige eines Kanalzugs.</summary>
    public static int MeterLevel(double displayPosition) => (int)Math.Round(Math.Clamp(displayPosition, 0.0, 1.0) * 12.0);

    /// <summary>SysEx für das Display: ab <paramref name="offset"/> (0 … 55 oben, 56 … 111 unten).</summary>
    public static byte[] DisplayMessage(int offset, string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        byte[] message = new byte[8 + text.Length];
        byte[] header = [0xF0, 0x00, 0x00, 0x66, 0x14, 0x12];
        header.CopyTo(message, 0);
        message[6] = (byte)Math.Clamp(offset, 0, 111);
        for (int index = 0; index < text.Length; index++)
        {
            message[7 + index] = (byte)text[index];
        }

        message[^1] = 0xF7;
        return message;
    }

    /// <summary>Text für das Display: nur ASCII, Umlaute umschrieben.</summary>
    public static string ToDisplayText(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        StringBuilder builder = new(text.Length);
        foreach (char character in text)
        {
            string replacement = character switch
            {
                'ä' => "ae",
                'ö' => "oe",
                'ü' => "ue",
                'Ä' => "Ae",
                'Ö' => "Oe",
                'Ü' => "Ue",
                'ß' => "ss",
                '−' or '–' => "-",
                _ => character is >= ' ' and <= '~' ? character.ToString() : "?",
            };
            builder.Append(replacement);
        }

        return builder.ToString();
    }

    /// <summary>Feld eines Kanalzugs: höchstens 6 Zeichen und ein Trenner.</summary>
    public static string Strip(string text, bool alignRight = false)
    {
        string fitted = ToDisplayText(text);
        fitted = fitted.Length > StripCharacters - 1 ? fitted[..(StripCharacters - 1)] : fitted;
        return (alignRight ? fitted.PadLeft(StripCharacters - 1) : fitted.PadRight(StripCharacters - 1)) + " ";
    }

    /// <summary>Zeitanzeige „Takt Schlag Sechzehntel Ticks“ als 10 Zeichen (links nach rechts).</summary>
    public static string FormatBeats(MeterMap meter, double beat)
    {
        ArgumentNullException.ThrowIfNull(meter);
        double position = Math.Max(0.0, beat);
        int bar = meter.BarAtBeat(position);
        double inBar = position - meter.BarStartBeat(bar);
        MeterSegment segment = meter.SegmentAtBar(bar);
        double beatLength = segment.BarLengthBeats / Math.Max(1, segment.Numerator);
        int beatInBar = Math.Min(segment.Numerator - 1, (int)Math.Floor(inBar / beatLength));
        double inBeat = inBar - (beatInBar * beatLength);
        int sixteenth = Math.Min(3, (int)Math.Floor(inBeat / beatLength * 4.0));
        int ticks = Math.Min(999, (int)Math.Floor(((inBeat / beatLength * 4.0) - sixteenth) * 1_000.0));
        return string.Create(CultureInfo.InvariantCulture, $"{bar + 1,3}{beatInBar + 1,2}{sixteenth + 1,2}{ticks:000}");
    }

    /// <summary>Zeichen der Siebensegment-Anzeige (Ziffern, Leerzeichen, Buchstaben).</summary>
    public static int TimecodeCharacter(char character) => character switch
    {
        >= '0' and <= '9' => character,
        >= 'A' and <= 'Z' => character - 'A' + 1,
        >= 'a' and <= 'z' => character - 'a' + 1,
        '-' => 0x2D,
        _ => 0x20,
    };
}

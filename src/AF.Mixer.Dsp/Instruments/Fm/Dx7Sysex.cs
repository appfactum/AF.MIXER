namespace AF.Mixer.Dsp.Instruments.Fm;

/// <summary>
/// Liest und schreibt DX7-SysEx-Dateien (.syx): Einzel-Voices (Format 0, 155 Byte) und 32er-Bänke (Format 9, 4096 Byte).
/// Viele frei verfügbare Sound-Sammlungen liegen in diesem Format vor. Eine Datei kann mehrere Nachrichten enthalten;
/// alle gültigen werden gelesen. Prüfsummenfehler werden toleriert (viele alte Dateien haben welche), aber gemeldet.
/// </summary>
public static class Dx7Sysex
{
    private const byte SysexStart = 0xF0;
    private const byte SysexEnd = 0xF7;
    private const byte YamahaManufacturerId = 0x43;
    private const byte SingleVoiceFormat = 0x00;
    private const byte BankFormat = 0x09;
    private const int BankVoiceCount = 32;
    private const int HeaderLength = 6;
    private const int BankDataLength = BankVoiceCount * Dx7VoiceData.PackedSize;

    /// <summary>Ergebnis des Lesens.</summary>
    /// <param name="Voices">Gefundene Voices in Dateireihenfolge.</param>
    /// <param name="HasChecksumErrors">True, wenn mindestens eine Prüfsumme nicht stimmte.</param>
    public sealed record ReadResult(IReadOnlyList<Dx7VoiceData> Voices, bool HasChecksumErrors);

    /// <summary>Liest eine .syx-Datei.</summary>
    public static ReadResult ReadFile(string filePath) => Read(File.ReadAllBytes(filePath));

    /// <summary>
    /// Liest alle DX7-Voices aus SysEx-Daten. Dateien ohne Kopf, die nur aus 4096 Byte Bankdaten bestehen,
    /// werden ebenfalls akzeptiert.
    /// </summary>
    public static ReadResult Read(ReadOnlySpan<byte> sysexData)
    {
        List<Dx7VoiceData> voices = [];
        bool hasChecksumErrors = false;

        if (sysexData.Length == BankDataLength)
        {
            ReadBank(sysexData, voices);
            return new ReadResult(voices, false);
        }

        int searchPosition = 0;
        while (searchPosition < sysexData.Length)
        {
            int messageStart = sysexData[searchPosition..].IndexOf(SysexStart);
            if (messageStart < 0)
            {
                break;
            }

            messageStart += searchPosition;
            int messageEndRelative = sysexData[messageStart..].IndexOf(SysexEnd);
            int messageEnd = messageEndRelative < 0 ? sysexData.Length : messageStart + messageEndRelative;
            ReadOnlySpan<byte> message = sysexData[messageStart..messageEnd];
            searchPosition = messageEnd + 1;

            if (message.Length < HeaderLength || message[1] != YamahaManufacturerId)
            {
                continue;
            }

            byte formatNumber = message[3];
            ReadOnlySpan<byte> payload = message[HeaderLength..];
            if (formatNumber == BankFormat && payload.Length >= BankDataLength)
            {
                hasChecksumErrors |= !IsChecksumValid(payload, BankDataLength);
                ReadBank(payload[..BankDataLength], voices);
            }
            else if (formatNumber == SingleVoiceFormat && payload.Length >= Dx7VoiceData.ParameterCount)
            {
                hasChecksumErrors |= !IsChecksumValid(payload, Dx7VoiceData.ParameterCount);
                voices.Add(new Dx7VoiceData(payload[..Dx7VoiceData.ParameterCount]));
            }
        }

        return new ReadResult(voices, hasChecksumErrors);
    }

    /// <summary>Schreibt eine 32er-Bank (fehlende Plätze werden mit der ersten Voice gefüllt).</summary>
    public static byte[] CreateBankMessage(IReadOnlyList<Dx7VoiceData> voices, int midiChannel = 0)
    {
        ArgumentOutOfRangeException.ThrowIfZero(voices.Count);
        byte[] message = new byte[HeaderLength + BankDataLength + 2];
        message[0] = SysexStart;
        message[1] = YamahaManufacturerId;
        message[2] = (byte)(midiChannel & 0x0F);
        message[3] = BankFormat;
        message[4] = 0x20;
        message[5] = 0x00;
        for (int voiceIndex = 0; voiceIndex < BankVoiceCount; voiceIndex++)
        {
            Dx7VoiceData voice = voices[voiceIndex < voices.Count ? voiceIndex : 0];
            voice.ToPacked().CopyTo(message, HeaderLength + (voiceIndex * Dx7VoiceData.PackedSize));
        }

        message[^2] = CalculateChecksum(message.AsSpan(HeaderLength, BankDataLength));
        message[^1] = SysexEnd;
        return message;
    }

    /// <summary>Schreibt eine Einzel-Voice.</summary>
    public static byte[] CreateSingleVoiceMessage(Dx7VoiceData voice, int midiChannel = 0)
    {
        byte[] message = new byte[HeaderLength + Dx7VoiceData.ParameterCount + 2];
        message[0] = SysexStart;
        message[1] = YamahaManufacturerId;
        message[2] = (byte)(midiChannel & 0x0F);
        message[3] = SingleVoiceFormat;
        message[4] = 0x01;
        message[5] = 0x1B;
        voice.ToParameterBytes().CopyTo(message, HeaderLength);
        message[^2] = CalculateChecksum(message.AsSpan(HeaderLength, Dx7VoiceData.ParameterCount));
        message[^1] = SysexEnd;
        return message;
    }

    /// <summary>Prüfsumme nach Yamaha: Zweierkomplement der Summe, 7 Bit.</summary>
    public static byte CalculateChecksum(ReadOnlySpan<byte> data)
    {
        int byteSum = 0;
        foreach (byte dataByte in data)
        {
            byteSum += dataByte;
        }

        return (byte)((128 - (byteSum & 0x7F)) & 0x7F);
    }

    private static bool IsChecksumValid(ReadOnlySpan<byte> payload, int dataLength)
        => payload.Length <= dataLength || payload[dataLength] == CalculateChecksum(payload[..dataLength]);

    private static void ReadBank(ReadOnlySpan<byte> bankData, List<Dx7VoiceData> voices)
    {
        for (int voiceIndex = 0; voiceIndex < BankVoiceCount; voiceIndex++)
        {
            voices.Add(Dx7VoiceData.FromPacked(bankData.Slice(voiceIndex * Dx7VoiceData.PackedSize, Dx7VoiceData.PackedSize)));
        }
    }
}

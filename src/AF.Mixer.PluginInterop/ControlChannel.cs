using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace AF.Mixer.PluginInterop;

/// <summary>Befehle und Meldungen zwischen AF.MIXER und dem Plugin-Prozess.</summary>
public static class ControlCommands
{
    /// <summary>Plugin laden (Path, Format, ClassId, Number = Abtastrate, Width = Blocklänge, Text = Pfad des gemeinsamen Speichers, Data2 = Signalname).</summary>
    public const string Load = "load";

    /// <summary>Zustand holen (Antwort: Data = Base64).</summary>
    public const string GetState = "getState";

    /// <summary>Zustand setzen (Data = Base64).</summary>
    public const string SetState = "setState";

    /// <summary>Wert als Text (ParameterId, Number).</summary>
    public const string ValueText = "valueText";

    /// <summary>Eigene Oberfläche öffnen (Text = Fenstertitel).</summary>
    public const string OpenEditor = "openEditor";

    /// <summary>Eigene Oberfläche schließen.</summary>
    public const string CloseEditor = "closeEditor";

    /// <summary>Beenden.</summary>
    public const string Shutdown = "shutdown";

    /// <summary>Meldung: Parameter in der Plugin-Oberfläche geändert (ParameterId, Number, Text = „begin“/„end“/leer).</summary>
    public const string ParameterEdited = "parameterEdited";

    /// <summary>Meldung: Oberfläche wurde vom Nutzer geschlossen.</summary>
    public const string EditorClosed = "editorClosed";

    /// <summary>Meldung: Latenz oder Parameterliste hat sich geändert (Description).</summary>
    public const string DescriptionChanged = "descriptionChanged";

    /// <summary>Meldung: Protokoll des Plugins (Text).</summary>
    public const string Log = "log";

    /// <summary>Lebenszeichen: Der Hauptthread des Hosts antwortet sofort (AF.MIXER erkennt so ein hängendes Plugin).</summary>
    public const string Ping = "ping";

    /// <summary>
    /// ARA-Sitzung öffnen statt „load“ (Path, ClassId, Text = Datei mit rohen Abtastwerten, Count = Abtastwerte je Kanal,
    /// Number = Abtastrate, Number2 = Tempo, Width/Height = Taktart, Name, Key = bleibende Kennung der Aufnahme,
    /// Data = Archiv der letzten Sitzung als Base64). Antwort: Text = Angaben, Width = 1, wenn das Archiv gelesen wurde.
    /// </summary>
    public const string AraOpen = "araOpen";

    /// <summary>
    /// Offenen Editor als Kind in ein Fenster von AF.MIXER einbetten (Count = Fenster-Handle des Elternfensters,
    /// Width/Height = Größe in Pixeln).
    /// </summary>
    public const string EmbedEditor = "embedEditor";

    /// <summary>ARA: Ergebnis in eine Datei rechnen (Text = Zieldatei). Die Antwort kommt, wenn die Datei fertig ist.</summary>
    public const string AraRender = "araRender";

    /// <summary>ARA: Stand der Bearbeitung holen (Antwort: Data = Base64, Data2 = Kennung des Archivs).</summary>
    public const string AraStore = "araStore";

    /// <summary>Meldung (ARA): Der Klang hat sich geändert.</summary>
    public const string AraChanged = "araChanged";

    /// <summary>Meldung (ARA): Fortschritt der Analyse (Width = 0 begonnen/1 läuft/2 fertig, Number = 0 … 1).</summary>
    public const string AraProgress = "araProgress";

    /// <summary>Meldung (ARA): Das Plugin bittet um Start/Stopp/Position (Text = „start“/„stop“/„position“, Number = Sekunden).</summary>
    public const string AraTransport = "araTransport";
}

/// <summary>Eine Nachricht (Befehl, Antwort oder Meldung). Antworten tragen die Kennung des Befehls.</summary>
public sealed class ControlMessage
{
    /// <summary>Kennung (0 = Meldung ohne Antwort).</summary>
    public int Id { get; set; }

    /// <summary>Befehl bzw. Meldung (<see cref="ControlCommands"/>); bei Antworten leer.</summary>
    public string Command { get; set; } = string.Empty;

    /// <summary>Antwort: erfolgreich.</summary>
    public bool Ok { get; set; }

    /// <summary>Antwort: Fehlermeldung.</summary>
    public string Error { get; set; } = string.Empty;

    /// <summary>Datei.</summary>
    public string Path { get; set; } = string.Empty;

    /// <summary>Format.</summary>
    public PluginFormat Format { get; set; }

    /// <summary>Klassen-Kennung.</summary>
    public string ClassId { get; set; } = string.Empty;

    /// <summary>Parameter-Kennung.</summary>
    public uint ParameterId { get; set; }

    /// <summary>Zahl (Wert, Abtastrate …).</summary>
    public double Number { get; set; }

    /// <summary>Zweite Zahl (ARA: Tempo).</summary>
    public double Number2 { get; set; }

    /// <summary>Anzahl (ARA: Abtastwerte je Kanal).</summary>
    public long Count { get; set; }

    /// <summary>Name (ARA: Name der Aufnahme).</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Kennung (ARA: bleibende Kennung der Aufnahme).</summary>
    public string Key { get; set; } = string.Empty;

    /// <summary>ARA: Datei des gemeinsamen Audio-Speichers für das Mithören in Echtzeit (leer = ohne).</summary>
    public string SharedPath { get; set; } = string.Empty;

    /// <summary>ARA: Abtastrate der Wiedergabe von AF.MIXER (für das Mithören in Echtzeit).</summary>
    public double LiveSampleRate { get; set; }

    /// <summary>ARA: größte Blocklänge der Wiedergabe von AF.MIXER.</summary>
    public int LiveFrames { get; set; }

    /// <summary>Breite bzw. Blocklänge.</summary>
    public int Width { get; set; }

    /// <summary>Höhe.</summary>
    public int Height { get; set; }

    /// <summary>Text.</summary>
    public string Text { get; set; } = string.Empty;

    /// <summary>Daten (Base64).</summary>
    public string Data { get; set; } = string.Empty;

    /// <summary>Zweiter Text (Signalname).</summary>
    public string Data2 { get; set; } = string.Empty;

    /// <summary>Beschreibung des geladenen Plugins.</summary>
    public PluginDescription? Description { get; set; }
}

/// <summary>
/// Nachrichten mit Längenpräfix (4 Byte, Little Endian) und JSON über einen Datenstrom (Named Pipe).
/// Schreiben ist thread-sicher; Lesen geschieht in genau einem Thread.
/// </summary>
public sealed class ControlChannel : IDisposable
{
    private const int MaximumMessageBytes = 64 * 1024 * 1024;

    private static readonly JsonSerializerOptions Options = new()
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingDefault,
        Converters = { new JsonStringEnumConverter() },
    };

    private readonly Stream _stream;
    private readonly Lock _writeLock = new();

    /// <summary>Erzeugt den Kanal über einem verbundenen Strom.</summary>
    public ControlChannel(Stream stream) => _stream = stream;

    /// <summary>Sendet eine Nachricht.</summary>
    public void Send(ControlMessage message)
    {
        byte[] payload = JsonSerializer.SerializeToUtf8Bytes(message, Options);
        byte[] frame = new byte[4 + payload.Length];
        BitConverter.TryWriteBytes(frame.AsSpan(0, 4), payload.Length);
        payload.CopyTo(frame, 4);
        lock (_writeLock)
        {
            _stream.Write(frame);
            _stream.Flush();
        }
    }

    /// <summary>Liest die nächste Nachricht; null am Ende des Stroms.</summary>
    public ControlMessage? Receive()
    {
        byte[] lengthBytes = new byte[4];
        if (!ReadExactly(lengthBytes))
        {
            return null;
        }

        int length = BitConverter.ToInt32(lengthBytes);
        if (length is < 0 or > MaximumMessageBytes)
        {
            throw new InvalidDataException("Control message too large.");
        }

        byte[] payload = new byte[length];
        return ReadExactly(payload) ? JsonSerializer.Deserialize<ControlMessage>(payload, Options) : null;
    }

    /// <summary>JSON einer einzelnen Beschreibung (eine Zeile im Prüfbericht).</summary>
    public static string ToJson(PluginDescription description) => JsonSerializer.Serialize(description, Options);

    /// <summary>Beschreibung aus JSON.</summary>
    public static PluginDescription? DescriptionFromJson(string json) => JsonSerializer.Deserialize<PluginDescription>(json, Options);

    /// <summary>Beliebiges Objekt als JSON (Zwischenspeicher der Plugin-Liste).</summary>
    public static string Serialize<T>(T value) => JsonSerializer.Serialize(value, Options);

    /// <summary>Beliebiges Objekt aus JSON.</summary>
    public static T? Deserialize<T>(string json) => JsonSerializer.Deserialize<T>(json, Options);

    /// <inheritdoc />
    public void Dispose() => _stream.Dispose();

    private bool ReadExactly(byte[] buffer)
    {
        int read = 0;
        while (read < buffer.Length)
        {
            int count = _stream.Read(buffer, read, buffer.Length - read);
            if (count <= 0)
            {
                return false;
            }

            read += count;
        }

        return true;
    }
}

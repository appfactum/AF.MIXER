using AF.Mixer.PluginInterop;

namespace AF.Mixer.PluginHost;

/// <summary>
/// Merkt sich den Ausdruck je Taste (Tonhöhe, Klangfarbe, Lautstärke, Panorama, Druck). AF.MIXER schickt Werte schon vor
/// dem Anschlag, Plugins nehmen sie erst für eine klingende Note an: Der Host reicht sie direkt nach dem Anschlag nach.
/// </summary>
internal sealed class NoteExpressionMemory
{
    private const int KindCount = PluginEvent.NotePan - PluginEvent.NotePitch + 1;
    private readonly float[] _values = new float[KindCount * 128];

    /// <summary>Erzeugt den Speicher mit neutralen Werten.</summary>
    public NoteExpressionMemory() => Reset();

    /// <summary>Art des ersten und letzten Ausdrucks.</summary>
    public static (short First, short Last) Kinds => (PluginEvent.NotePitch, PluginEvent.NotePan);

    /// <summary>Wert, mit dem eine Note klingt wie ohne Ausdruck.</summary>
    public static float Neutral(short type) => type switch
    {
        PluginEvent.NoteTimbre => -1f,
        PluginEvent.NoteVolume => 1f,
        _ => 0f,
    };

    /// <summary>Alle Tasten neutral.</summary>
    public void Reset()
    {
        for (short type = PluginEvent.NotePitch; type <= PluginEvent.NotePan; type++)
        {
            _values.AsSpan((type - PluginEvent.NotePitch) * 128, 128).Fill(Neutral(type));
        }
    }

    /// <summary>Merkt einen Wert.</summary>
    public void Set(short type, short key, float value) => _values[((type - PluginEvent.NotePitch) * 128) + (key & 127)] = value;

    /// <summary>Liest einen Wert; false, wenn er neutral ist.</summary>
    public bool TryGet(short type, short key, out float value)
    {
        value = _values[((type - PluginEvent.NotePitch) * 128) + (key & 127)];
        return value != Neutral(type);
    }
}

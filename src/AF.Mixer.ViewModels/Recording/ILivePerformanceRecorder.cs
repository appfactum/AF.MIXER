using AF.Mixer.Model;

namespace AF.Mixer.ViewModels.Recording;

/// <summary>Merkt sich Ausdruck und Regler gespielter Noten (Aufnahme und nachträgliche Aufnahme). Thread-sicher.</summary>
public interface ILivePerformanceRecorder
{
    /// <summary>Merkt einen Regler einer einzelnen Note (Tonhöhe, Druck, Klangfarbe …).</summary>
    void SetNoteExpression(NoteExpressionKind kind, int noteNumber, double value, double beatPosition);

    /// <summary>Merkt einen Regler, der bei MPE zu den Noten eines Kanals gehört.</summary>
    void SetChannelExpression(NoteExpressionKind kind, int channel, double value, double beatPosition);

    /// <summary>Merkt einen Regler, der für alle Noten gilt (<see cref="ClipControllerPoint"/>).</summary>
    void SetController(int controller, double value, double beatPosition);

    /// <summary>Haltepedal gedrückt oder losgelassen.</summary>
    void SetSustainPedal(bool isDown, double beatPosition);
}

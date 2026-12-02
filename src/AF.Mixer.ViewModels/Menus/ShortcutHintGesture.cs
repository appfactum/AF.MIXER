namespace AF.Mixer.ViewModels.Menus;

/// <summary>
/// Erkennt „Alt gedrückt halten“: Bleibt Alt allein eine kurze Zeit gedrückt, erscheinen an den Bedienelementen ihre
/// Tastenkürzel; Loslassen blendet sie wieder aus. Jede andere Taste oder ein Mausklick bricht ab – Kürzel mit Alt und
/// Alt+Ziehen bleiben unberührt. Ohne WPF, damit sich der Ablauf prüfen lässt.
/// </summary>
public sealed class ShortcutHintGesture
{
    /// <summary>So lange muss Alt allein gedrückt bleiben (Millisekunden).</summary>
    public const double HoldMilliseconds = 350.0;

    private bool _isArmed;
    private double _pressedAt;

    /// <summary>True, solange die Kürzel eingeblendet sind.</summary>
    public bool IsShowing { get; private set; }

    /// <summary>True, solange Alt gedrückt ist und die Wartezeit läuft.</summary>
    public bool IsWaiting => _isArmed;

    /// <summary>Alt wurde gedrückt (Tastenwiederholungen ändern nichts).</summary>
    /// <param name="nowMilliseconds">Laufende Zeit.</param>
    public void AltPressed(double nowMilliseconds)
    {
        if (_isArmed || IsShowing)
        {
            return;
        }

        _isArmed = true;
        _pressedAt = nowMilliseconds;
    }

    /// <summary>Zeit ist vergangen. Liefert true, sobald die Kürzel zu zeigen sind.</summary>
    /// <param name="nowMilliseconds">Laufende Zeit.</param>
    public bool Tick(double nowMilliseconds)
    {
        if (_isArmed && nowMilliseconds - _pressedAt >= HoldMilliseconds)
        {
            _isArmed = false;
            IsShowing = true;
        }

        return IsShowing;
    }

    /// <summary>Andere Taste, Mausklick oder Fensterwechsel: abbrechen und ausblenden.</summary>
    public void Cancel()
    {
        _isArmed = false;
        IsShowing = false;
    }

    /// <summary>
    /// Alt wurde losgelassen. Liefert true, wenn die Kürzel zu sehen waren – dann soll das Loslassen nicht auch noch
    /// die Menüleiste aktivieren.
    /// </summary>
    public bool AltReleased()
    {
        bool wasShowing = IsShowing;
        Cancel();
        return wasShowing;
    }
}

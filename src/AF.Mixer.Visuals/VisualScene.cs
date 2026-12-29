namespace AF.Mixer.Visuals;

/// <summary>
/// Alles, woraus ein Bild entsteht. Ein Stil liest nur hieraus und merkt sich nichts zwischen zwei Bildern: Dieselbe
/// Songzeit mit demselben Klang ergibt immer dasselbe Bild – in der Vorschau wie im Video.
/// </summary>
public sealed class VisualScene
{
    /// <summary>Abklingzeit eines Schlags in Sekunden.</summary>
    public const double PulseSeconds = 0.18;

    /// <summary>Der Song.</summary>
    public VisualSong Song { get; set; } = VisualSong.Empty;

    /// <summary>Songzeit in Sekunden.</summary>
    public double Time { get; set; }

    /// <summary>Position in Schlägen.</summary>
    public double Beat { get; private set; }

    /// <summary>Klang des Augenblicks.</summary>
    public SoundFrame Sound { get; } = new();

    /// <summary>Klang der letzten Sekunden.</summary>
    public SoundHistory History { get; set; } = new();

    /// <summary>Farben.</summary>
    public VisualColors Colors { get; set; } = VisualColors.Parse("#000000", "#000000", "#ffffff");

    /// <summary>Titel des Songs.</summary>
    public string Title { get; set; } = string.Empty;

    /// <summary>Texteinblendung; null = keine.</summary>
    public TextOverlay? Overlay { get; set; }

    /// <summary>Uhr der Texteinblendung in Sekunden, wenn sie unabhängig vom Song vorgeführt wird; sonst null.</summary>
    public double? OverlayPreviewTime { get; set; }

    /// <summary>Songzeit, an der die Texteinblendung den Anfang sieht (Ausschnitt als Video).</summary>
    public double OverlayStart { get; set; }

    /// <summary>Songzeit, an der die Texteinblendung das Ende sieht; null = Ende des Songs.</summary>
    public double? OverlayEnd { get; set; }

    /// <summary>Abdunklung des fertigen Bildes (0 = keine, 1 = schwarz), z. B. am Ende eines Videos.</summary>
    public float Darkness { get; set; }

    /// <summary>Bassdrum: 1 beim Schlag, dann abklingend.</summary>
    public float Kick { get; private set; }

    /// <summary>Snare: 1 beim Schlag, dann abklingend.</summary>
    public float Snare { get; private set; }

    /// <summary>Hi-Hat: 1 beim Schlag, schnell abklingend.</summary>
    public float Hat { get; private set; }

    /// <summary>
    /// Rechnet Schläge und Position zur eingestellten Zeit aus. Ohne Schlagzeug-Noten (nur Audio) zählen die im Klang
    /// erkannten Schläge.
    /// </summary>
    /// <param name="strength">Stärke der Ausschläge (1 = normal).</param>
    public void Prepare(float strength)
    {
        Beat = Song.BeatAt(Time);
        Kick = Song.Kicks.Length > 0 ? VisualSong.Pulse(Song.Kicks, Time, PulseSeconds) * strength : Sound.BassOnset;
        Snare = Song.Snares.Length > 0 ? VisualSong.Pulse(Song.Snares, Time, PulseSeconds) * strength : Sound.HighOnset;
        Hat = VisualSong.Pulse(Song.Hats, Time, 0.08) * strength;
    }
}

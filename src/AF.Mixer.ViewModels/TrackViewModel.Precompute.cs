namespace AF.Mixer.ViewModels;

/// <summary>Anzeige der Vorausberechnung im Spurkopf.</summary>
public sealed partial class TrackViewModel
{
    /// <summary>
    /// True, solange die Spur aus ihrer vorausberechneten Fassung spielt (Instrument und Inserts aus dem Speicher;
    /// Spurkopf zeigt ein Freeze-Symbol). Wählen oder Ändern macht sie sofort wieder live.
    /// </summary>
    public bool IsPrecomputed
    {
        get;
        internal set => SetProperty(ref field, value);
    }
}

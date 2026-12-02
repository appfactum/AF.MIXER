using AF.Mixer.ViewModels.Services;

namespace AF.Mixer.ViewModels.Instruments;

/// <summary>Preset-Bibliothek, Datei-Dialoge und Meldungen für den Editor von AF Wave.</summary>
/// <param name="Library">Eigene Klänge (Presets\Wavetable).</param>
/// <param name="FileDialogs">Datei öffnen (WAV-Wavetables, Audio für neue Tabellen).</param>
/// <param name="Dialogs">Bestätigungen und Eingaben.</param>
/// <param name="ReportStatus">Meldung in der Statuszeile.</param>
public sealed record WaveEditorServices(WavePresetLibrary Library, IFileDialogService FileDialogs, IDialogService Dialogs, Action<string> ReportStatus);

/// <summary>Ziel für eine per Ziehen und Ablegen zugewiesene Modulationsquelle (die Ansicht ruft es beim Ablegen auf).</summary>
public interface IModulationDropTarget
{
    /// <summary>Nimmt überhaupt Quellen an (Modulationsziel, nicht gesperrt).</summary>
    bool CanAcceptModulation { get; }

    /// <summary>
    /// Was beim Ablegen dieser Quelle hier passieren würde (Schild „LFO 1 → Cutoff · +50 %“, Startstärke, schon
    /// verbunden); null = diese Quelle passt hier nicht. Die Ansicht fragt es beim Ziehen für jedes Ziel ab.
    /// </summary>
    ModulationDropPreview? PreviewModulation(object source);

    /// <summary>Legt eine Quelle ab (ein <see cref="IModulationDragSource"/>: Modulator der Leiste oder Quelle).</summary>
    void AcceptModulation(object source);
}

/// <summary>Was das Ablegen einer gezogenen Quelle auf einem Ziel bewirkt.</summary>
/// <param name="Text">Schild am Ziel („LFO 1 → Cutoff · +50 %“ bzw. „… · schon verbunden“).</param>
/// <param name="IsLinked">Die Quelle bewegt das Ziel schon – Ablegen ändert nichts.</param>
/// <param name="Amount">Startstärke einer neuen Verbindung (−1 … +1, wie in der Matrix bzw. bei den Pad-Zielen).</param>
/// <param name="Travel">Dieselbe Stärke als Anteil des Reglerwegs (−1 … +1) – so zeigt sie der Ring.</param>
public sealed record ModulationDropPreview(string Text, bool IsLinked, double Amount, double Travel)
{
    /// <summary>Ablegen legt eine Verbindung an.</summary>
    public bool CanDrop => !IsLinked;
}

/// <summary>
/// Gruppe von Zielen, die man beim Ziehen öffnen kann (Feld der Signalweg-Leiste, Gruppe im Detailfeld): zeigt, wie
/// viele Ziele sie für die gezogene Quelle hat, und öffnet sich, wenn man mit der Quelle darüber verweilt.
/// </summary>
public interface IModulationDropGroup
{
    /// <summary>Schon offen (im Detailfeld zu sehen).</summary>
    bool IsDropGroupOpen { get; }

    /// <summary>Ziele für diese Quelle, die noch nicht mit ihr verbunden sind.</summary>
    int CountDropTargets(object source);

    /// <summary>Zähler im Feld („3 Ziele“).</summary>
    string DropTargetsText(int count);

    /// <summary>Öffnet die Gruppe (wählt das Modul bzw. die Gruppe).</summary>
    void OpenDropGroup();
}

/// <summary>Großes Bild mit eigenen Zielen (AF Organ: Zugriegel-Gruppen, Leslie), die das Feld beim Ziehen mitzählt.</summary>
public interface IModulationDropTargetSet
{
    /// <summary>Die Ziele des Bilds.</summary>
    IEnumerable<IModulationDropTarget> DropTargets { get; }
}

/// <summary>Werte einer Balkenreihe, die man mit der Maus zeichnet (Schritt-Modulator, Obertöne).</summary>
public interface IBarEditor
{
    /// <summary>Werte (−1 … 1 bei <see cref="IsBipolar"/>, sonst 0 … 1).</summary>
    IReadOnlyList<double> Values { get; }

    /// <summary>Von der Mitte aus (−1 … 1).</summary>
    bool IsBipolar { get; }

    /// <summary>Hervorgehobener Balken (−1 = keiner), z. B. der laufende Schritt.</summary>
    int HighlightedIndex { get; }

    /// <summary>Setzt einen Wert während des Zeichnens.</summary>
    void SetValue(int index, double value);

    /// <summary>Zeichnen beendet (ein Rückgängig-Schritt).</summary>
    void EndEdit();
}

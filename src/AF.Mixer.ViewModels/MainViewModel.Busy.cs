namespace AF.Mixer.ViewModels;

/// <summary>
/// Anzeige „bitte warten“ für Vorgänge, die die Oberfläche eine Weile beschäftigen: Spur löschen oder hinzufügen,
/// Busse und Routing ändern, Rückgängig/Wiederherstellen, Projekt laden oder neu aufbauen. Die Anzeige selbst läuft in
/// einem eigenen Thread (siehe <see cref="Services.IDialogService.ShowBusy"/>) und erscheint deshalb auch, während der
/// Hauptthread arbeitet – kurze Vorgänge zeigen nichts.
/// </summary>
public sealed partial class MainViewModel
{
    private int _busyDepth;
    private IDisposable? _busyIndicator;

    /// <summary>
    /// Beginnt einen länger dauernden Vorgang. Verschachtelte Vorgänge (eine Spur löschen baut das Projekt neu auf, das
    /// lädt es neu) zeigen nur die äußerste Anzeige – mit deren Titel. Beenden durch Dispose.
    /// </summary>
    /// <param name="title">Was geschieht („Spur löschen“).</param>
    /// <param name="detail">Zeile darunter (z. B. der Projektname oder was gerade aufgebaut wird).</param>
    internal IDisposable BeginBusy(string title, string detail)
    {
        if (_busyDepth++ == 0)
        {
            _busyIndicator = _dialogService.ShowBusy(title, detail, !_settings.ReduceMotion);
        }

        return new BusyScope(this);
    }

    // Rückgängig/Wiederholen: „Rückgängig: Spur löschen“; ohne bekannten Schritt der allgemeine Titel.
    private IDisposable beginHistoryBusy(string prefixKey, string descriptionKey)
        => BeginBusy(
            descriptionKey.Length > 0 ? _localizationService[prefixKey] + " " + _localizationService[descriptionKey] : _localizationService["Busy_RebuildingTitle"],
            _localizationService["Busy_RebuildingDetail"]);

    // Ende eines Vorgangs: Mit dem äußersten schließt die Anzeige.
    private void endBusy()
    {
        if (_busyDepth == 0 || --_busyDepth > 0)
        {
            return;
        }

        IDisposable? indicator = _busyIndicator;
        _busyIndicator = null;
        indicator?.Dispose();
    }

    /// <summary>Ein laufender Vorgang; Dispose beendet ihn (mehrfaches Dispose schadet nicht).</summary>
    private sealed class BusyScope(MainViewModel owner) : IDisposable
    {
        private bool _isDisposed;

        /// <summary>Beendet den Vorgang.</summary>
        public void Dispose()
        {
            if (_isDisposed)
            {
                return;
            }

            _isDisposed = true;
            owner.endBusy();
        }
    }
}

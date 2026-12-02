namespace AF.Mixer.Engine.Playback;

/// <summary>
/// Kennzeichnet, dass gerade eine Engine für das Offline-Rechnen (Export, Vorausberechnung) aufgebaut wird.
/// Plugins legen dann eine eigene Sandbox an, statt die laufende zu übernehmen, und warten auf jeden Block.
/// </summary>
public static class RenderScope
{
    [ThreadStatic]
    private static int _offlineDepth;

    /// <summary>True, solange im aktuellen Thread eine Offline-Engine entsteht.</summary>
    public static bool IsOffline => _offlineDepth > 0;

    /// <summary>Beginnt einen Offline-Abschnitt (mit using beenden).</summary>
    public static IDisposable BeginOffline()
    {
        _offlineDepth++;
        return new Scope();
    }

    private sealed class Scope : IDisposable
    {
        private bool _isDisposed;

        public void Dispose()
        {
            if (!_isDisposed)
            {
                _isDisposed = true;
                _offlineDepth--;
            }
        }
    }
}

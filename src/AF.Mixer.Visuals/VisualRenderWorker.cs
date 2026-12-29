using AF.Mixer.Model;

namespace AF.Mixer.Visuals;

/// <summary>Auftrag für ein Bild. Die Oberfläche füllt ihn, solange der Zeichen-Thread ihn nicht liest.</summary>
public sealed class VisualFrameRequest
{
    /// <summary>Jüngste Samples des Ausgangs (Mono), älteste zuerst.</summary>
    public float[] Samples { get; } = new float[8_192];

    /// <summary>
    /// So viele Samples am Ende von <see cref="Samples"/> sind noch nicht zu hören (Verzögerung der Audioausgabe).
    /// </summary>
    public int InaudibleSampleCount { get; set; }

    /// <summary>Abtastrate.</summary>
    public double SampleRate { get; set; } = 48_000.0;

    /// <summary>Der Song.</summary>
    public VisualSong Song { get; set; } = VisualSong.Empty;

    /// <summary>Songzeit in Sekunden.</summary>
    public double Time { get; set; }

    /// <summary>Titel.</summary>
    public string Title { get; set; } = string.Empty;

    /// <summary>Stil.</summary>
    public VisualStyle Style { get; set; } = VisualStyle.All[0];

    /// <summary>Farbwelt.</summary>
    public VisualPalette Palette { get; set; } = VisualPalette.All[0];

    /// <summary>Stärke der Ausschläge (1 = normal).</summary>
    public float Strength { get; set; } = 1f;

    /// <summary>Texteinblendung; null = keine.</summary>
    public TextOverlay? Overlay { get; set; }

    /// <summary>Uhr der vorgeführten Texteinblendung in Sekunden; null = nach der Songzeit.</summary>
    public double? OverlayPreviewTime { get; set; }

    /// <summary>Breite des Bildes in Pixeln.</summary>
    public int PixelWidth { get; set; }

    /// <summary>Höhe des Bildes in Pixeln.</summary>
    public int PixelHeight { get; set; }
}

/// <summary>
/// Zeichnet die Bilder der Vorschau in einem eigenen Thread mit niedrigem Vorrang: Weder die Oberfläche noch der
/// Audio-Thread warten darauf. Es ist immer nur ein Bild unterwegs; ist der Rechner zu langsam, gibt es weniger Bilder.
/// </summary>
public sealed class VisualRenderWorker : IDisposable
{
    private const int StateIdle = 0;
    private const int StateRequested = 1;
    private const int StateReady = 2;
    private const int StateStopped = 3;

    // Ohne Grafikkarte: kleineres Bild und Pausen, damit genug Rechenzeit für die Musik bleibt.
    private const int MaximumProcessorWidth = 1_280;
    private const double MaximumProcessorPauseMilliseconds = 60.0;
    private const int MaximumFailures = 3;

    // So lange bewegt sich das Bild nach dem letzten Ton noch (der Klangverlauf läuft aus).
    private const double SettleSeconds = 4.5;

    private readonly AutoResetEvent _wakeUp = new(false);
    private readonly Thread _thread;
    private readonly bool _usesGraphicsCard;
    private byte[] _pixels = [];
    private int _state;
    private volatile bool _isDisposed;
    private volatile bool _isOnGraphicsCard;

    /// <summary>Startet den Zeichen-Thread.</summary>
    /// <param name="usesGraphicsCard">False: nur Prozessor.</param>
    public VisualRenderWorker(bool usesGraphicsCard = true)
    {
        _usesGraphicsCard = usesGraphicsCard;
        _thread = new Thread(run) { IsBackground = true, Name = "AF.MIXER visualizer", Priority = ThreadPriority.BelowNormal };
        _thread.Start();
    }

    /// <summary>Auftrag; nur füllen, solange <see cref="IsIdle"/> gilt.</summary>
    public VisualFrameRequest Request { get; } = new();

    /// <summary>True: bereit für den nächsten Auftrag.</summary>
    public bool IsIdle => Volatile.Read(ref _state) == StateIdle;

    /// <summary>True: Ein neues Bild liegt bereit (<see cref="TakeFrame"/>).</summary>
    public bool IsFrameReady => Volatile.Read(ref _state) == StateReady;

    /// <summary>True, wenn die Grafikkarte zeichnet (steht nach dem ersten Bild fest).</summary>
    public bool IsOnGraphicsCard => _isOnGraphicsCard;

    /// <summary>Breite des fertigen Bildes.</summary>
    public int FrameWidth { get; private set; }

    /// <summary>Höhe des fertigen Bildes.</summary>
    public int FrameHeight { get; private set; }

    /// <summary>Gibt den gefüllten Auftrag ab.</summary>
    public void Submit()
    {
        if (Interlocked.CompareExchange(ref _state, StateRequested, StateIdle) == StateIdle)
        {
            _wakeUp.Set();
        }
    }

    /// <summary>
    /// Reicht das fertige Bild (BGRA) an <paramref name="copy"/> weiter und gibt den Zeichen-Thread für das nächste frei.
    /// </summary>
    /// <returns>False, wenn keines bereitliegt.</returns>
    public bool TakeFrame(Action<byte[]> copy)
    {
        ArgumentNullException.ThrowIfNull(copy);
        if (!IsFrameReady)
        {
            return false;
        }

        copy(_pixels);
        Interlocked.CompareExchange(ref _state, StateIdle, StateReady);
        return true;
    }

    /// <summary>Beendet den Thread, ohne auf ein laufendes Bild zu warten. Das Wecksignal räumt die Speicherbereinigung ab: Beide Seiten könnten es noch benutzen.</summary>
    public void Dispose()
    {
        _isDisposed = true;
        Interlocked.Exchange(ref _state, StateStopped);
        _wakeUp.Set();
    }

    private void run()
    {
        VisualSurface surface = new(_usesGraphicsCard);
        int failureCount = 0;
        _isOnGraphicsCard = surface.IsOnGraphicsCard;
        DiagnosticsLog.Write("visualizer: " + surface.Description);
        SoundAnalyzer analyzer = new();
        VisualScene scene = new();
        double clock = 0.0;
        double silentSeconds = SettleSeconds;
        PictureKey previous = default;
        long previousMeasurement = Stopwatch.GetTimestamp();
        while (!_isDisposed)
        {
            _wakeUp.WaitOne(200);
            surface.PumpMessages();

            if (_isDisposed || Volatile.Read(ref _state) != StateRequested)
            {
                continue;
            }

            long start = Stopwatch.GetTimestamp();
            int audible = Math.Clamp(Request.Samples.Length - Request.InaudibleSampleCount, SoundAnalyzer.SampleCount, Request.Samples.Length);
            double elapsedSeconds = Math.Min(0.25, Stopwatch.GetElapsedTime(previousMeasurement, start).TotalSeconds);
            analyzer.Measure(Request.Samples.AsSpan(audible - SoundAnalyzer.SampleCount, SoundAnalyzer.SampleCount), Request.SampleRate, elapsedSeconds);
            clock += elapsedSeconds;
            scene.History.Add(analyzer.Frame, clock);
            silentSeconds = analyzer.Frame.IsSilent ? silentSeconds + elapsedSeconds : 0.0;
            previousMeasurement = start;
            (int width, int height) = pictureSize(surface.IsOnGraphicsCard);
            PictureKey key = new(Request.Song, Request.Time, Request.Title, Request.Style, Request.Palette, Request.Strength, Request.Overlay, Request.OverlayPreviewTime, width, height);
            bool isSettled = silentSeconds >= SettleSeconds;
            bool isUnchanged = key == previous && isSettled;
            if (!isUnchanged)
            {
                if (_pixels.Length < width * height * 4)
                {
                    _pixels = new byte[width * height * 4];
                }

                Fill(scene, Request, analyzer.Frame);
                bool isDrawn = surface.Render(Request.Style, scene, width, height, _pixels);
                previous = isSettled && isDrawn ? key : default;
                FrameWidth = width;
                FrameHeight = height;
                isUnchanged = !isDrawn;
                failureCount = isDrawn ? 0 : failureCount + 1;
                if (failureCount >= MaximumFailures && surface.IsOnGraphicsCard)
                {
                    // Die Grafikkarte antwortet nicht mehr (z. B. neuer Treiber im laufenden Betrieb): ohne sie weiter.
                    surface.Dispose();
                    surface = new VisualSurface(usesGraphicsCard: false);
                    _isOnGraphicsCard = false;
                    DiagnosticsLog.Write("visualizer: graphics card lost, using CPU");
                }
            }

            Interlocked.CompareExchange(ref _state, isUnchanged ? StateIdle : StateReady, StateRequested);
            if (!isUnchanged && !surface.IsOnGraphicsCard)
            {
                Thread.Sleep((int)Math.Min(MaximumProcessorPauseMilliseconds, Stopwatch.GetElapsedTime(start).TotalMilliseconds));
            }
        }

        surface.Dispose();
    }

    /// <summary>Überträgt einen Auftrag und den gemessenen Klang in die Szene.</summary>
    internal static void Fill(VisualScene scene, VisualFrameRequest request, SoundFrame sound)
    {
        scene.Song = request.Song;
        scene.Time = request.Time;
        scene.Title = request.Title;
        scene.Overlay = request.Overlay;
        scene.OverlayPreviewTime = request.OverlayPreviewTime;
        scene.Colors = request.Palette.ColorsFor(request.Style);
        scene.Sound.CopyFrom(sound, request.Strength);
        scene.Prepare(request.Strength);
    }

    private (int Width, int Height) pictureSize(bool isOnGraphicsCard)
    {
        int width = Math.Max(16, Request.PixelWidth);
        int height = Math.Max(9, Request.PixelHeight);
        return isOnGraphicsCard || width <= MaximumProcessorWidth
            ? (width, height)
            : (MaximumProcessorWidth, Math.Max(9, (int)Math.Round(height * (MaximumProcessorWidth / (double)width))));
    }

    // Woraus ein Bild ohne Klang entsteht: Bleibt alles gleich, muss nicht neu gezeichnet werden.
    private readonly record struct PictureKey(VisualSong? Song, double Time, string? Title, VisualStyle? Style, VisualPalette? Palette, float Strength, TextOverlay? Overlay, double? OverlayPreviewTime, int Width, int Height);
}

using SkiaSharp;

namespace AF.Mixer.Visuals;

/// <summary>
/// OpenGL ohne sichtbares Fenster: Skia zeichnet damit über die Grafikkarte. Gehört dem Thread, der es anlegt. Je System
/// gibt es einen Weg dorthin (Windows: WGL, Linux: EGL, macOS: CGL).
/// </summary>
internal abstract class GraphicsCardContext : IDisposable
{
    // Rechnen auf dem Prozessor und geben sich als Grafikkarte aus: Skia selbst ist dort schneller.
    private static readonly string[] s_softwareRenderers = ["GDI Generic", "llvmpipe", "softpipe", "SWR", "Software Rasterizer", "Apple Software Renderer"];

    /// <summary>Nur für Tests: auch Treiber ohne Grafikkarte annehmen.</summary>
    internal static bool AcceptsSoftwareRenderers { get; set; }

    /// <summary>Skia-Zugang zur Grafikkarte.</summary>
    public GRContext Graphics { get; protected set; } = null!;

    /// <summary>Name der Grafikkarte laut Treiber (für das Protokoll).</summary>
    public string Renderer { get; protected set; } = string.Empty;

    /// <summary>Legt den Zugang an; null, wenn es keinen brauchbaren gibt – Skia rechnet dann auf dem Prozessor.</summary>
    public static GraphicsCardContext? TryCreate()
        => OperatingSystem.IsWindows() ? OpenGlContext.TryCreateForWindows() : OperatingSystem.IsLinux() ? EglContext.TryCreateForLinux()
            : OperatingSystem.IsMacOS() ? CglContext.TryCreateForMac() : null;

    /// <inheritdoc />
    public abstract void Dispose();

    /// <summary>True, wenn hinter dem Namen eine Grafikkarte steckt.</summary>
    protected static bool IsGraphicsCard(string renderer)
        => AcceptsSoftwareRenderers || !s_softwareRenderers.Any(name => renderer.Contains(name, StringComparison.OrdinalIgnoreCase));
}

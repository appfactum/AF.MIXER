using System.Collections.Concurrent;
using SkiaSharp;

namespace AF.Mixer.Visuals.Styles;

/// <summary>
/// Fertige Bilder, die nur von Songtitel und Farbwelt abhängen: einmal gezeichnet, danach kosten sie nur noch das
/// Kopieren. Mehrere Zeichen-Threads teilen sie sich.
/// </summary>
/// <param name="capacity">So viele Bilder bleiben im Speicher.</param>
/// <param name="create">Zeichnet ein Bild.</param>
internal sealed class TitlePictures(int capacity, Func<string, VisualColors, SKImage> create)
{
    private readonly ConcurrentDictionary<Key, Lazy<SKImage>> _pictures = new();

    /// <summary>Das Bild zu Titel und Farben.</summary>
    public SKImage For(string title, VisualColors colors)
    {
        Key key = new(title, colors.Dark, colors.Middle, colors.Of(0), colors.Of(1), colors.Of(2), colors.Of(3), colors.Of(4));
        if (_pictures.TryGetValue(key, out Lazy<SKImage>? known))
        {
            return known.Value;
        }

        // Ein anderer Thread kann ein altes Bild gerade noch zeichnen: Freigegeben wird es erst von der Speicherbereinigung.
        if (_pictures.Count >= capacity)
        {
            _pictures.Clear();
        }

        return _pictures.GetOrAdd(key, _ => new Lazy<SKImage>(() => create(title, colors))).Value;
    }

    private readonly record struct Key(string Title, SKColor Dark, SKColor Middle, SKColor First, SKColor Second, SKColor Third, SKColor Fourth, SKColor Fifth);
}

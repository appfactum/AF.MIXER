using System.Net.Http;
using System.Text.Json;

namespace AF.Mixer.ViewModels.Updates;

/// <summary>Eine veröffentlichte Fassung von AF.MIXER.</summary>
/// <param name="Version">Version.</param>
/// <param name="Notes">Beschreibung der Änderungen.</param>
/// <param name="PublishedAt">Tag der Veröffentlichung.</param>
/// <param name="PageUrl">Seite der Fassung auf GitHub.</param>
/// <param name="DownloadUrl">Adresse des Setups; ohne Setup die Seite.</param>
/// <param name="DownloadBytes">Größe des Setups; 0 ohne Setup.</param>
public sealed record UpdateRelease(Version Version, string Notes, DateTimeOffset PublishedAt, string PageUrl, string DownloadUrl, long DownloadBytes)
{
    /// <summary>Version als Text („1.8.0“).</summary>
    public string VersionText => Version.ToString(3);
}

/// <summary>
/// Fragt GitHub nach der neuesten veröffentlichten Fassung. Es ist eine einfache Abfrage der öffentlichen Adresse, ohne
/// Kennung des Rechners oder des Anwenders. Vorabfassungen zählen nicht.
/// </summary>
public static class UpdateFeed
{
    /// <summary>Adresse der neuesten Fassung.</summary>
    public const string LatestReleaseUrl = "https://api.github.com/repos/appfactum/AF.MIXER/releases/latest";

    private const string ProjectUrl = "https://github.com/appfactum/AF.MIXER/";
    private const string SetupSuffix = "-setup-x64.exe";

    /// <summary>Lädt die neueste Fassung.</summary>
    /// <param name="client">Verbindung.</param>
    /// <param name="cancellationToken">Abbruch.</param>
    /// <returns>Die Fassung oder null, wenn die Antwort keine brauchbare enthält.</returns>
    public static async Task<UpdateRelease?> FetchLatestAsync(HttpClient client, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(client);
        using HttpRequestMessage request = new(HttpMethod.Get, LatestReleaseUrl);
        // GitHub verlangt einen Namen des Programms; mehr wird nicht mitgeschickt.
        request.Headers.UserAgent.ParseAdd("AF.MIXER");
        request.Headers.Accept.ParseAdd("application/vnd.github+json");
        using HttpResponseMessage response = await client.SendAsync(request, cancellationToken).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();

        // Das Setup ist für Windows; unter Linux führt der Weg über die Seite mit den Paketen.
        return Parse(await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false), linksToSetup: OperatingSystem.IsWindows());
    }

    /// <summary>Liest die Antwort von GitHub.</summary>
    /// <param name="json">Antwort.</param>
    /// <param name="linksToSetup">False: immer die Seite der Fassung statt des Setups.</param>
    /// <returns>Die Fassung; null bei Entwürfen, Vorabfassungen, fremden Adressen oder unlesbarer Version.</returns>
    public static UpdateRelease? Parse(string json, bool linksToSetup = true)
    {
        using JsonDocument document = JsonDocument.Parse(json);
        JsonElement root = document.RootElement;
        if (root.ValueKind != JsonValueKind.Object || isTrue(root, "draft") || isTrue(root, "prerelease") || ParseVersion(textOf(root, "tag_name")) is not { } version)
        {
            return null;
        }

        string pageUrl = textOf(root, "html_url");
        if (!isProjectUrl(pageUrl))
        {
            return null;
        }

        string downloadUrl = pageUrl;
        long downloadBytes = 0;
        if (linksToSetup && root.TryGetProperty("assets", out JsonElement assets) && assets.ValueKind == JsonValueKind.Array)
        {
            foreach (JsonElement asset in assets.EnumerateArray())
            {
                string assetUrl = textOf(asset, "browser_download_url");
                if (isProjectUrl(assetUrl) && assetUrl.EndsWith(SetupSuffix, StringComparison.OrdinalIgnoreCase))
                {
                    downloadUrl = assetUrl;
                    downloadBytes = asset.TryGetProperty("size", out JsonElement size) && size.TryGetInt64(out long bytes) ? bytes : 0;
                    break;
                }
            }
        }

        _ = DateTimeOffset.TryParse(textOf(root, "published_at"), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out DateTimeOffset publishedAt);
        return new UpdateRelease(version, textOf(root, "body").Trim(), publishedAt, pageUrl, downloadUrl, downloadBytes);
    }

    /// <summary>Liest eine Version („1.8.0“, „v1.8“, „1.8.0+abc“); null, wenn es keine ist.</summary>
    /// <param name="text">Text.</param>
    public static Version? ParseVersion(string? text)
    {
        string cleaned = (text ?? string.Empty).Trim().TrimStart('v', 'V');
        int suffixIndex = cleaned.IndexOfAny(['+', '-', ' ']);
        if (suffixIndex >= 0)
        {
            cleaned = cleaned[..suffixIndex];
        }

        // Fehlende Stellen zählen als 0, sonst wäre „1.8“ kleiner als „1.8.0“.
        return Version.TryParse(cleaned, out Version? version) ? new Version(version.Major, version.Minor, Math.Max(0, version.Build)) : null;
    }

    private static bool isTrue(JsonElement element, string name) => element.TryGetProperty(name, out JsonElement value) && value.ValueKind == JsonValueKind.True;

    private static string textOf(JsonElement element, string name)
        => element.TryGetProperty(name, out JsonElement value) && value.ValueKind == JsonValueKind.String ? value.GetString() ?? string.Empty : string.Empty;

    private static bool isProjectUrl(string url) => url.StartsWith(ProjectUrl, StringComparison.OrdinalIgnoreCase);
}

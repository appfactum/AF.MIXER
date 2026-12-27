using System.Net;
using System.Net.Http;
using AF.Mixer.ViewModels;
using AF.Mixer.ViewModels.Updates;
using Xunit;

namespace AF.Mixer.Tests.ViewModels;

/// <summary>Hinweis auf neue Fassungen: Antwort von GitHub lesen, vergleichen, einmal je Fassung melden.</summary>
public sealed class UpdateNoticeTests
{
    private static string answer(string tag, string extra = "") => $$"""
        {"tag_name":"{{tag}}","html_url":"https://github.com/appfactum/AF.MIXER/releases/tag/{{tag}}","published_at":"2026-12-27T14:56:42Z","body":"Neu: Vocoder.",{{extra}}
         "assets":[{"browser_download_url":"https://github.com/appfactum/AF.MIXER/releases/download/{{tag}}/AF.MIXER-{{tag}}-setup-x64.exe","size":89956970}]}
        """;

    private static MainViewModel create(string currentVersion, Func<HttpResponseMessage> respond)
    {
        MainViewModel main = AudioRecoveryTests.CreateMainViewModel(new AudioRecoveryTests.FakeAudioOutputService());
        main.Updates.CurrentVersion = currentVersion;
        main.Updates.HttpClientFactory = () => new HttpClient(new FakeHandler(respond));
        return main;
    }

    private static HttpResponseMessage ok(string json) => new(HttpStatusCode.OK) { Content = new StringContent(json) };

    [Theory]
    [InlineData("1.8.0", "1.8.0")]
    [InlineData("v1.10", "1.10.0")]
    [InlineData("1.7.0+abc123", "1.7.0")]
    [InlineData("DAW", null)]
    [InlineData("", null)]
    public void ParseVersion_ReadsTags(string text, string? expected) => Assert.Equal(expected, UpdateFeed.ParseVersion(text)?.ToString(3));

    [Fact]
    public void Parse_TakesTheSetup_AndIgnoresPreviewsAndForeignLinks()
    {
        UpdateRelease release = UpdateFeed.Parse(answer("1.8.0"))!;
        Assert.EndsWith("-setup-x64.exe", release.DownloadUrl, StringComparison.Ordinal);
        Assert.Equal(89956970, release.DownloadBytes);
        Assert.Null(UpdateFeed.Parse(answer("1.8.0", "\"prerelease\":true,")));
        Assert.Null(UpdateFeed.Parse(answer("1.8.0").Replace("github.com/appfactum", "example.com/appfactum", StringComparison.Ordinal)));
        Assert.Null(UpdateFeed.Parse("[]"));
    }

    [Fact]
    public async Task NewVersion_OpensTheCardOnlyOnce_ButKeepsTheButton()
    {
        using MainViewModel main = create("1.9.0", () => ok(answer("1.10.0")));
        await main.Updates.CheckOnStartAsync();
        Assert.True(main.Updates.IsUpdateAvailable);
        Assert.True(main.Updates.IsCardOpen);
        main.Updates.LaterCommand.Execute(null);
        Assert.False(main.Updates.IsCardOpen);
        await main.Updates.CheckOnStartAsync();
        Assert.True(main.Updates.IsUpdateAvailable);
        Assert.False(main.Updates.IsCardOpen);
        await main.Updates.CheckNowCommand.ExecuteAsync(null);
        Assert.True(main.Updates.IsCardOpen);
    }

    [Fact]
    public async Task SameVersion_NoNetwork_OrSwitchedOff_ShowNothing()
    {
        using MainViewModel same = create("1.8.0", () => ok(answer("1.8.0")));
        await same.Updates.CheckOnStartAsync();
        Assert.False(same.Updates.IsUpdateAvailable);

        using MainViewModel offline = create("1.8.0", () => throw new HttpRequestException("offline"));
        await offline.Updates.CheckOnStartAsync();
        await offline.Updates.CheckNowCommand.ExecuteAsync(null);
        Assert.False(offline.Updates.IsUpdateAvailable);

        int requestCount = 0;
        using MainViewModel off = create("1.8.0", () =>
        {
            requestCount++;
            return ok(answer("1.9.0"));
        });
        off.Updates.ChecksOnStart = false;
        await off.Updates.CheckOnStartAsync();
        Assert.Equal(0, requestCount);
    }

    /// <summary>Beantwortet Anfragen ohne Netz.</summary>
    private sealed class FakeHandler(Func<HttpResponseMessage> respond) : HttpMessageHandler
    {
        /// <inheritdoc />
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) => Task.FromResult(respond());
    }
}

using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Semver;
using SpeedAZ.Infrastructure;

namespace SpeedAZ.UnitTests;

public sealed class ReleaseTests : IDisposable
{
    private const string Setup = "SpeedAZ-Setup-win-x64.exe";
    private readonly string folder = Directory.CreateTempSubdirectory().FullName;
    private static readonly byte[] Data = "unit-test bytes"u8.ToArray();
    private static readonly string Manifest = Convert.ToHexString(SHA256.HashData(Data)) + "  " + Setup + "\n";
    private static SemVersion Version(string value) => SemVersion.Parse(value, SemVersionStyles.Strict);
    private static Release Candidate => new(Version("1.2.3"), "Notes", Data.Length, Manifest.Length, false);

    private sealed class Handler(Func<HttpRequestMessage, HttpResponseMessage> send) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            return Task.FromResult(send(request));
        }
    }

    private static object Entry(string tag, bool preview = false, bool draft = false, string name = Setup)
    {
        object Asset(string file, long size) => new
        {
            name = file, size,
            browser_download_url = $"https://github.com/Ayazur-Rehman007/SpeedAZ/releases/download/{tag}/{file}"
        };
        return new { tag_name = tag, prerelease = preview, draft, body = "Notes",
            assets = new[] { Asset(name, Data.Length), Asset("SHA256SUMS.txt", Manifest.Length) } };
    }

    [Fact]
    public void SelectsNewestMatchingChannelAndArchitectureUsingSemver()
    {
        var json = JsonSerializer.Serialize(new[]
        {
            Entry("v2.0.0-rc.10", true), Entry("v2.0.0-rc.2", true), Entry("v1.2.3"),
            Entry("v4.0.0", draft: true), Entry("v3.0.0", name: "SpeedAZ-arm64.exe"),
            Entry("v8.0.0-beta"), Entry("v01.0.0"), Entry("v3.0"), Entry("v1.0.0")
        });
        Assert.Equal(Candidate, ReleaseClient.Select(json, false, false));
        Assert.Equal("2.0.0-rc.10", ReleaseClient.Select(json, true, false)!.Version.ToString());
        Assert.Null(ReleaseClient.Select(json, true, true));
        Assert.Null(ReleaseClient.Select(json.Replace("github.com", "github.com.invalid"), true, false));
        Assert.Throws<JsonException>(() => ReleaseClient.Select("{}", true, false));
    }

    [Fact]
    public async Task CachesWithEtagAndRevalidates()
    {
        int calls = 0;
        using var client = new ReleaseClient(new Handler(request =>
        {
            Assert.Equal("api.github.com", request.RequestUri?.Host);
            if (++calls == 2)
            {
                Assert.Equal("\"abc\"", request.Headers.IfNoneMatch.Single().Tag);
                return new(HttpStatusCode.NotModified);
            }
            return new(HttpStatusCode.OK)
            {
                Content = new StringContent(JsonSerializer.Serialize(new[] { Entry("v1.2.3") })),
                Headers = { ETag = new("\"abc\"") }
            };
        }));
        Assert.Equal(Candidate, await client.CheckAsync(false, false, default));
        Assert.Equal(Candidate, await client.CheckAsync(false, false, default));
    }

    [Fact]
    public async Task RateLimitPreventsRepeatRequest()
    {
        int calls = 0;
        using var client = new ReleaseClient(new Handler(_ =>
        {
            calls++;
            return new(HttpStatusCode.TooManyRequests) { Headers = { RetryAfter = new(TimeSpan.FromMinutes(1)) } };
        }));
        for (int i = 0; i < 2; i++)
            await Assert.ThrowsAsync<HttpRequestException>(() => client.CheckAsync(false, false, default));
        Assert.Equal(1, calls);
    }

    [Fact]
    public async Task OfflineOrCancelledNeverReturnsUpdate()
    {
        using var client = new ReleaseClient(new Handler(_ => throw new HttpRequestException("offline")));
        await Assert.ThrowsAsync<HttpRequestException>(() => client.CheckAsync(false, false, default));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            client.DownloadAsync(Candidate, Version("1.0.0"), folder, null, new CancellationToken(true)));
        Assert.Empty(Directory.GetFiles(folder));
    }

    [Theory]
    [InlineData("1.2.3")]
    [InlineData("1.2.3+metadata")]
    [InlineData("2.0.0-alpha")]
    public async Task RefusesSameVersionAndDowngrades(string installed)
    {
        using var client = new ReleaseClient(new Handler(_ => throw new InvalidOperationException()));
        await Assert.ThrowsAsync<InvalidDataException>(() =>
            client.DownloadAsync(Candidate, Version(installed), folder, null, default));
    }

    [Theory]
    [InlineData("corrupt")]
    [InlineData("incomplete")]
    [InlineData("redirect")]
    [InlineData("cancel")]
    [InlineData("interrupted")]
    [InlineData("success")]
    public async Task OnlyCompleteVerifiedDownloadsSurvive(string scenario)
    {
        using var cancel = new CancellationTokenSource();
        using var client = new ReleaseClient(new Handler(request =>
        {
            if (request.RequestUri!.AbsolutePath.EndsWith("SHA256SUMS.txt", StringComparison.Ordinal))
                return new(HttpStatusCode.OK) { Content = new StringContent(Manifest) };
            if (scenario == "redirect")
                return new(HttpStatusCode.Found) { Headers = { Location = new("https://github.com.evil.invalid/setup") } };
            if (scenario == "interrupted") throw new IOException();
            if (scenario == "cancel") cancel.Cancel();
            byte[] response = scenario switch
            {
                "corrupt" => new byte[Data.Length],
                "incomplete" => Data[..^1],
                _ => Data
            };
            return new(HttpStatusCode.OK) { Content = new ByteArrayContent(response) };
        }));
        var download = client.DownloadAsync(Candidate, Version("1.0.0"), folder, null, cancel.Token);
        if (scenario == "success")
        {
            var result = await download;
            Assert.Equal(Data, await File.ReadAllBytesAsync(result.Path));
            return;
        }
        if (scenario == "interrupted") await Assert.ThrowsAsync<IOException>(() => download);
        else if (scenario == "cancel") await Assert.ThrowsAnyAsync<OperationCanceledException>(() => download);
        else await Assert.ThrowsAsync<InvalidDataException>(() => download);
        Assert.Empty(Directory.GetFiles(folder));
    }

    public void Dispose() => Directory.Delete(folder, true);
}

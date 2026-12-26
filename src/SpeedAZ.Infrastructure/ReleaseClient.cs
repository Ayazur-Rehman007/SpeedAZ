using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Semver;

namespace SpeedAZ.Infrastructure;

public sealed record Release(SemVersion Version, string Notes, long Bytes, long ManifestBytes, bool Portable)
{
    public string FileName => Portable ? "SpeedAZ-Portable-win-x64.zip" : "SpeedAZ-Setup-win-x64.exe";
    public string BaseUrl => $"https://github.com/Ayazur-Rehman007/SpeedAZ/releases/download/v{Version}/";
}

public sealed class ReleaseClient : IDisposable
{
    private const string Api = "https://api.github.com/repos/Ayazur-Rehman007/SpeedAZ/releases?per_page=100";
    private const string Checksums = "SHA256SUMS.txt";
    private const int Maximum = 256 * 1024 * 1024;
    private readonly HttpClient http;
    private EntityTagHeaderValue? etag;
    private string? cached;
    public DateTimeOffset RetryAt { get; private set; }

    public ReleaseClient(HttpMessageHandler? handler = null)
    {
        http = new HttpClient(handler ?? new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false })
        {
            Timeout = TimeSpan.FromSeconds(30)
        };
        http.DefaultRequestHeaders.UserAgent.ParseAdd("SpeedAZ-Updater");
    }

    private sealed record Asset(string Name, long Size,
        [property: JsonPropertyName("browser_download_url")] string Url);
    private sealed record Entry([property: JsonPropertyName("tag_name")] string Tag,
        bool Draft, bool Prerelease, string? Body, Asset[]? Assets);

    public static Release? Select(string json, bool previews, bool portable)
    {
        var entries = JsonSerializer.Deserialize<Entry[]>(json, JsonSerializerOptions.Web)
            ?? throw new InvalidDataException("Missing release list.");
        Release? latest = null;
        foreach (var item in entries)
        {
            if (item == null || item.Draft || item.Tag is not { Length: > 1 and <= 100 } ||
                item.Tag[0] != 'v' || !SemVersion.TryParse(item.Tag[1..], SemVersionStyles.Strict, out var version) ||
                version.IsPrerelease != item.Prerelease || (!previews && version.IsPrerelease) ||
                item.Assets == null || (latest != null && version.ComparePrecedenceTo(latest.Version) <= 0))
                continue;

            var release = new Release(version, item.Body ?? "", 0, 0, portable);
            long Size(string name, int limit)
            {
                var candidates = item.Assets.Where(a => a != null && a.Name == name).ToArray();
                return candidates is [var a] && a.Size > 0 && a.Size <= limit && a.Url == release.BaseUrl + name
                    ? a.Size : 0;
            }
            long bytes = Size(release.FileName, Maximum), manifest = Size(Checksums, 16384);
            if (bytes > 0 && manifest > 0)
                latest = release with { Bytes = bytes, ManifestBytes = manifest };
        }
        return latest;
    }

    public async Task<Release?> CheckAsync(bool previews, bool portable, CancellationToken token)
    {
        if (DateTimeOffset.UtcNow < RetryAt) throw new HttpRequestException("Check deferred.");
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(token);
        deadline.CancelAfter(TimeSpan.FromSeconds(30));
        using var request = new HttpRequestMessage(HttpMethod.Get, Api);
        if (etag != null) request.Headers.IfNoneMatch.Add(etag);
        using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead,
            deadline.Token).ConfigureAwait(false);
        if (response.StatusCode is HttpStatusCode.Forbidden or HttpStatusCode.TooManyRequests or HttpStatusCode.ServiceUnavailable)
        {
            var retry = response.Headers.RetryAfter;
            RetryAt = retry?.Date ?? DateTimeOffset.UtcNow.Add(retry?.Delta ?? TimeSpan.FromMinutes(5));
            if (response.Headers.TryGetValues("X-RateLimit-Reset", out var values) &&
                long.TryParse(values.FirstOrDefault(), out long seconds) && seconds is > 0 and < 253402300800)
            {
                var reset = DateTimeOffset.FromUnixTimeSeconds(seconds);
                if (reset > RetryAt) RetryAt = reset;
            }
        }
        if (response.StatusCode == HttpStatusCode.NotModified && cached != null)
            return Select(cached, previews, portable);
        response.EnsureSuccessStatusCode();
        await response.Content.LoadIntoBufferAsync(4 * 1024 * 1024, deadline.Token).ConfigureAwait(false);
        var json = await response.Content.ReadAsStringAsync(deadline.Token).ConfigureAwait(false);
        var selected = Select(json, previews, portable);
        bool canCache = response.Headers.CacheControl?.NoStore != true;
        cached = canCache ? json : null;
        etag = canCache ? response.Headers.ETag : null;
        return selected;
    }

    private async Task FetchAsync(Uri uri, long expected, Stream output, IProgress<int>? progress,
        CancellationToken token)
    {
        for (int hop = 0; hop < 4; hop++)
        {
            using var response = await http.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead, token)
                .ConfigureAwait(false);
            if (response.StatusCode is HttpStatusCode.Found or HttpStatusCode.MovedPermanently
                or HttpStatusCode.SeeOther or HttpStatusCode.TemporaryRedirect or HttpStatusCode.PermanentRedirect)
            {
                var next = response.Headers.Location;
                if (next is not { IsAbsoluteUri: true, Scheme: "https", IsDefaultPort: true, UserInfo: "" }
                    || next.IdnHost is not ("release-assets.githubusercontent.com" or "objects.githubusercontent.com"))
                    throw new InvalidDataException("Untrusted redirect.");
                uri = next;
                continue;
            }
            response.EnsureSuccessStatusCode();
            if (response.StatusCode != HttpStatusCode.OK ||
                (response.Content.Headers.ContentLength is long length && length != expected))
                throw new InvalidDataException("Incorrect response size.");
            await using var source = await response.Content.ReadAsStreamAsync(token).ConfigureAwait(false);
            var buffer = new byte[81920];
            long total = 0;
            int prior = -1;
            while (true)
            {
                int count = await source.ReadAsync(buffer, token).ConfigureAwait(false);
                if (count == 0) break;
                total += count;
                if (total > expected) throw new InvalidDataException("Excess download data.");
                await output.WriteAsync(buffer.AsMemory(0, count), token).ConfigureAwait(false);
                int percent = (int)(100 * total / expected);
                if (percent != prior) progress?.Report(percent);
                prior = percent;
            }
            if (total != expected) throw new InvalidDataException("Incomplete download.");
            return;
        }
        throw new InvalidDataException("Too many redirects.");
    }

    public async Task<(string Path, string Hash)> DownloadAsync(Release release, SemVersion installed, string directory,
        IProgress<int>? progress, CancellationToken token)
    {
        if (release.Version.ComparePrecedenceTo(installed) <= 0 || release.Bytes is <= 0 or > Maximum ||
            release.ManifestBytes is <= 0 or > 16384) throw new InvalidDataException("Invalid update.");
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(token);
        deadline.CancelAfter(TimeSpan.FromMinutes(10));
        var ct = deadline.Token;
        using var manifest = new MemoryStream();
        await FetchAsync(new(release.BaseUrl + Checksums), release.ManifestBytes, manifest, null, ct).ConfigureAwait(false);
        var matches = Encoding.ASCII.GetString(manifest.ToArray()).Split('\n', StringSplitOptions.TrimEntries)
            .Where(line => line.EndsWith("  " + release.FileName, StringComparison.Ordinal)).ToArray();
        if (matches.Length != 1 || matches[0].Length != release.FileName.Length + 66 ||
            !matches[0][..64].All(Uri.IsHexDigit)) throw new InvalidDataException("Invalid checksum manifest.");

        Directory.CreateDirectory(directory);
        if (File.GetAttributes(directory).HasFlag(FileAttributes.ReparsePoint))
            throw new InvalidDataException("Unsafe update folder.");
        string path = Path.Combine(directory, release.FileName + ".part");
        await using var file = new FileStream(path, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None,
            81920, FileOptions.Asynchronous);
        try
        {
            await FetchAsync(new(release.BaseUrl + release.FileName), release.Bytes, file, progress, ct).ConfigureAwait(false);
            file.Position = 0;
            byte[] digest = await SHA256.HashDataAsync(file, ct).ConfigureAwait(false);
            if (!CryptographicOperations.FixedTimeEquals(digest, Convert.FromHexString(matches[0][..64])))
                throw new InvalidDataException("Checksum mismatch.");
            return (path, Convert.ToHexString(digest));
        }
        catch
        {
            await file.DisposeAsync();
            File.Delete(path);
            throw;
        }
    }

    public void Dispose() => http.Dispose();
}

using System.Diagnostics;
using Serilog;

namespace HlidacStatu.CrvzImport;

/// <summary>Downloads the CSV export of the register; the request is logged with its URL, status, size and duration.</summary>
internal sealed class SourceClient(HttpClient httpClient)
{
    public const string HttpClientName = "crvz-source";

    private static readonly ILogger Logger = Log.ForContext<SourceClient>();

    /// <summary>Downloads the resource at <paramref name="url"/>; a non-success status throws <see cref="HttpRequestException"/>.</summary>
    public async Task<byte[]> GetBytesAsync(string url, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(url);

        var stopwatch = Stopwatch.StartNew();
        using var response = await httpClient.GetAsync(url, cancellationToken);
        var body = await response.Content.ReadAsByteArrayAsync(cancellationToken);
        Logger.Information("Source request {Url} returned {StatusCode} with {Bytes} bytes in {ElapsedMs} ms",
            url, (int)response.StatusCode, body.Length, stopwatch.ElapsedMilliseconds);

        if (!response.IsSuccessStatusCode)
            throw new HttpRequestException($"GET {url} returned {(int)response.StatusCode}.", null, response.StatusCode);
        return body;
    }
}

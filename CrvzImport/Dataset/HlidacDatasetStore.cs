using System.Diagnostics;
using System.Net;
using HlidacStatu.Api.V2.Dataset.Api;
using HlidacStatu.Api.V2.Dataset.Client;
using Newtonsoft.Json.Linq;
using Serilog;

namespace HlidacStatu.CrvzImport.Dataset;

/// <summary>
/// <see cref="IDatasetStore"/> over the Hlídač státu REST API (NuGet client HlidacStatu.Api.V2.Dataset). Every call
/// waits <see cref="ImportOptions.HlidacApiDelayMilliseconds"/> first, so a bulk run never floods the API, and is logged
/// with its duration.
/// </summary>
internal sealed class HlidacDatasetStore(IDatasetyApiAsync datasets, ICoreApiAsync core, ImportOptions options) : IDatasetStore
{
    /// <summary>"rewrite": the sent record replaces the stored one as a whole (the other mode, "merge", keeps old fields).</summary>
    private const string InsertModeRewrite = "rewrite";

    /// <summary>Value of the "desc" parameter of api/v2/datasety/{id}/hledat for an ascending sort.</summary>
    private const string SortAscending = "0";

    private const int FirstPage = 1;

    private static readonly ILogger Logger = Log.ForContext<HlidacDatasetStore>();

    /// <inheritdoc />
    public async Task<bool> ExistsAsync(CancellationToken cancellationToken)
    {
        await PauseAsync(cancellationToken);
        try
        {
            var registration = await datasets.ApiV2DatasetyDetailAsync(options.DatasetId, cancellationToken: cancellationToken);
            if (registration is null)
                await PingAsync(cancellationToken);
            return string.Equals(registration?.DatasetId, options.DatasetId, StringComparison.OrdinalIgnoreCase);
        }
        catch (ApiException e) when (e.ErrorCode == (int)HttpStatusCode.NotFound)
        {
            return false;
        }
    }

    /// <inheritdoc />
    public async Task<SearchPage> SearchAsync(string query, string? sortField, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(query);
        await PauseAsync(cancellationToken);

        var stopwatch = Stopwatch.StartNew();
        var result = EnsureResponse(await datasets.ApiV2DatasetyDatasetSearchAsync(options.DatasetId, query, FirstPage,
            sort: sortField, desc: sortField is null ? null : SortAscending, cancellationToken: cancellationToken), "read the dataset records");
        var items = (result.Results ?? []).Select(i => i as JObject ?? JObject.FromObject(i)).ToList();
        Logger.Information("Dataset search {Query} sorted by {Sort} returned {Count} of {Total} records in {ElapsedMs} ms",
            query, sortField, items.Count, result.Total, stopwatch.ElapsedMilliseconds);
        return new SearchPage(items, result.Total);
    }

    /// <inheritdoc />
    public async Task UpsertAsync(string id, JObject record, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        ArgumentNullException.ThrowIfNull(record);
        await PauseAsync(cancellationToken);

        EnsureResponse(await datasets.ApiV2DatasetyDatasetItemUpdateAsync(options.DatasetId, id, record, InsertModeRewrite,
            cancellationToken: cancellationToken), "write record " + id);
    }

    private Task PauseAsync(CancellationToken cancellationToken) => Task.Delay(options.HlidacApiDelayMilliseconds, cancellationToken);

    /// <summary>
    /// Distinguishes "dataset does not exist" from "the token is not accepted": api/v2/ping answers an accepted token,
    /// a refused one is redirected to the login page and the client returns null.
    /// </summary>
    private async Task PingAsync(CancellationToken cancellationToken)
    {
        await PauseAsync(cancellationToken);
        string? pong;
        try
        {
            pong = await core.ApiV2PingAsync(options.DatasetId, cancellationToken: cancellationToken);
        }
        catch (ApiException e)
        {
            throw new InvalidOperationException(
                $"Hlídač státu API does not accept the API token (api/v2/ping failed with {e.ErrorCode}); check --apikey.", e);
        }

        if (string.IsNullOrEmpty(pong))
            throw new InvalidOperationException("Hlídač státu API does not accept the API token (api/v2/ping returned nothing); check --apikey.");
    }

    /// <summary>
    /// The generated client returns null instead of throwing when the API answers with a redirect to the login page,
    /// which is what an invalid or missing API token gets.
    /// </summary>
    private static T EnsureResponse<T>(T? response, string operation) where T : class =>
        response ?? throw new InvalidOperationException(
            $"Hlídač státu API returned no data when trying to {operation}; check the API token (--apikey).");
}

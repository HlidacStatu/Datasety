using Newtonsoft.Json.Linq;

namespace HlidacStatu.CrvzImport.Dataset;

/// <summary>One page of a dataset search: the stored records as JSON and the number of all records matching the query.</summary>
internal sealed record SearchPage(IReadOnlyList<JObject> Items, long Total);

/// <summary>Access to the records of one Hlídač státu dataset.</summary>
internal interface IDatasetStore
{
    /// <summary>True when the dataset is registered; an API failure other than "not found" throws.</summary>
    Task<bool> ExistsAsync(CancellationToken cancellationToken);

    /// <summary>
    /// First page of the records matching <paramref name="query"/> (dataset query syntax); sorted ascending by
    /// <paramref name="sortField"/>, or in the server default order when it is null.
    /// </summary>
    Task<SearchPage> SearchAsync(string query, string? sortField, CancellationToken cancellationToken);

    /// <summary>Stores the record under <paramref name="id"/>, replacing a stored record with the same id as a whole.</summary>
    Task UpsertAsync(string id, JObject record, CancellationToken cancellationToken);
}

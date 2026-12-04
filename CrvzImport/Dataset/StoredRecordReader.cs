using System.Globalization;
using Newtonsoft.Json.Linq;

namespace HlidacStatu.CrvzImport.Dataset;

/// <summary>
/// Reads every record stored in the dataset with keyset paging over the numeric field "id_zaznamu": each request asks
/// for the first page of records with a larger id than the last one read, sorted ascending. Unlike page numbers this
/// has no upper limit (Elasticsearch refuses deep pages) and no overlaps between pages.
/// </summary>
internal sealed class StoredRecordReader(IDatasetStore store)
{
    public const string RecordIdField = "id_zaznamu";
    public const string IdField = "id";

    private const string MatchAllQuery = "*";

    /// <summary>
    /// All stored records; throws <see cref="InvalidDataException"/> when the read is incomplete (a record without
    /// <see cref="RecordIdField"/>, a duplicate id or fewer records than the dataset reports), so an incomplete read
    /// never makes stored records look new.
    /// </summary>
    public async Task<IReadOnlyList<JObject>> ReadAllAsync(CancellationToken cancellationToken)
    {
        var probe = await store.SearchAsync(MatchAllQuery, null, cancellationToken);
        if (probe.Total == 0)
            return [];

        List<JObject> stored = [];
        long? lastRecordId = null;
        while (stored.Count < probe.Total)
        {
            var page = await store.SearchAsync(KeysetQuery(lastRecordId), RecordIdField, cancellationToken);
            if (page.Items.Count == 0)
                break;

            var pageLastId = page.Items.Max(RecordIdOf);
            if (lastRecordId is not null && pageLastId <= lastRecordId)
                throw new InvalidDataException($"Dataset paging did not advance past {RecordIdField} {lastRecordId}; run again.");
            stored.AddRange(page.Items);
            lastRecordId = pageLastId;
        }

        return EnsureComplete(stored, probe.Total);
    }

    /// <summary>Query of the next keyset page: everything for the first page, then records with a larger record id.</summary>
    public static string KeysetQuery(long? lastRecordId) =>
        lastRecordId is null ? MatchAllQuery : $"{RecordIdField}:>{lastRecordId.Value.ToString(CultureInfo.InvariantCulture)}";

    /// <summary>Value of <see cref="RecordIdField"/>; a record without it cannot be paged and fails the read.</summary>
    public static long RecordIdOf(JObject record)
    {
        var token = record[RecordIdField];
        return token?.Type switch
        {
            JTokenType.Integer => token.Value<long>(),
            JTokenType.Float when token.Value<double>() % 1 == 0 => (long)token.Value<double>(),
            JTokenType.String when long.TryParse(token.Value<string>(), NumberStyles.None, CultureInfo.InvariantCulture, out var id) => id,
            _ => throw new InvalidDataException($"Stored record {record[IdField]} has no valid {RecordIdField}."),
        };
    }

    /// <summary>Fails when the read returned a record twice or a different number of records than the dataset reports.</summary>
    public static IReadOnlyList<JObject> EnsureComplete(IReadOnlyList<JObject> stored, long total)
    {
        ArgumentNullException.ThrowIfNull(stored);

        var duplicates = stored.GroupBy(s => (string?)s[IdField], StringComparer.Ordinal).Where(g => g.Count() > 1).Select(g => g.Key).ToList();
        if (duplicates.Count > 0)
            throw new InvalidDataException($"Dataset records read more than once ({string.Join(", ", duplicates)}); run again.");
        if (stored.Count != total)
            throw new InvalidDataException($"{stored.Count} dataset records read, the dataset reports {total}; run again.");
        return stored;
    }
}

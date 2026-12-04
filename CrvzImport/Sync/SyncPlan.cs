using System.Globalization;
using HlidacStatu.CrvzImport.Dataset;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace HlidacStatu.CrvzImport.Sync;

/// <summary>A source record that differs from its stored version, with the differing fields.</summary>
public sealed record ChangedReport(AnnualReport Report, IReadOnlyList<FieldChange> Changes);

/// <summary>
/// What an import run writes: records missing in the dataset (<see cref="New"/>) and records whose stored version
/// differs (<see cref="Changed"/>). Stored records no longer in the source are only reported
/// (<see cref="StoredOnlyIds"/>), never deleted: the register is the archive of all reports and a record dropping out of
/// the export is more likely a source glitch than a withdrawn report.
/// </summary>
public sealed record SyncPlan(
    IReadOnlyList<AnnualReport> New,
    IReadOnlyList<ChangedReport> Changed,
    int UnchangedCount,
    IReadOnlyList<string> StoredOnlyIds)
{
    private static readonly JsonSerializer Serializer = JsonSerializer.Create(new JsonSerializerSettings
    {
        NullValueHandling = NullValueHandling.Include,
        DateTimeZoneHandling = DateTimeZoneHandling.Unspecified,
    });

    /// <summary>JSON object of a report as stored in the dataset; dates are written without offset ("2026-01-01T00:00:00").</summary>
    public static JObject ToJson(AnnualReport report) => JObject.FromObject(report, Serializer);

    /// <summary>Compares the source records with the stored ones by their dataset id.</summary>
    public static SyncPlan Create(IReadOnlyList<AnnualReport> source, IReadOnlyList<JObject> stored)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(stored);

        var storedById = stored.ToDictionary(StoredIdOf, StringComparer.Ordinal);
        List<AnnualReport> added = [];
        List<ChangedReport> changed = [];
        var unchanged = 0;

        foreach (var report in source)
        {
            if (!storedById.TryGetValue(report.Id, out var storedRecord))
            {
                added.Add(report);
                continue;
            }

            var changes = RecordComparer.ChangedFields(ToJson(report), storedRecord);
            if (changes.Count > 0)
                changed.Add(new ChangedReport(report, changes));
            else
                unchanged++;
        }

        var sourceIds = source.Select(r => r.Id).ToHashSet(StringComparer.Ordinal);
        var storedOnly = storedById.Keys.Where(id => !sourceIds.Contains(id)).Order(StringComparer.Ordinal).ToList();
        return new SyncPlan(added, changed, unchanged, storedOnly);
    }

    private static string StoredIdOf(JObject record)
    {
        var id = record[StoredRecordReader.IdField] is JValue { Value: not null } value ? value.ToString(CultureInfo.InvariantCulture) : null;
        return string.IsNullOrWhiteSpace(id)
            ? throw new InvalidDataException($"Stored record without an id: {record.ToString(Formatting.None)}")
            : id;
    }
}

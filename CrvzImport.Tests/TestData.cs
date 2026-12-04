using System.Text;
using HlidacStatu.CrvzImport.Dataset;
using Newtonsoft.Json.Linq;

namespace HlidacStatu.CrvzImport.Tests;

/// <summary>Shared test data; Fixtures/crvz-sample.csv holds real rows of the export saved on 2026-12-04.</summary>
internal static class TestData
{
    public const string SampleCsv = "Fixtures/crvz-sample.csv";

    public static Stream Open(string relativePath) => File.OpenRead(Path.Combine(AppContext.BaseDirectory, relativePath));

    public static Stream Csv(string content) => new MemoryStream(Encoding.UTF8.GetBytes(content));

    public static string Header => string.Join(",", AnnualReportCsvParser.ExpectedHeader.Select(Quote));

    public static AnnualReport Report(long recordId, int version = 1) => new()
    {
        Id = recordId.ToString(System.Globalization.CultureInfo.InvariantCulture),
        RecordId = recordId,
        DataMessageId = 1627256314,
        ObligedBody = "Obec Střítež nad Ludinou",
        Ico = "00302023",
        DataBoxId = "a9cbj73",
        Year = 2025,
        Published = new DateTime(2026, 1, 2),
        Url = "http://portal.gov.cz/moduly/crvz-106/a9cbj73-obec-stritez-nad-ludinou/2025",
        Version = version,
        LastChange = new DateTime(2026, 1, 2),
        RequestsFiled = 2,
        RequestsRefused = 0,
        AppealsFiled = 0,
        ComplaintsFiled = 0,
        ExclusiveLicencesGranted = 0,
        ContainsJudgmentCopy = "false",
        ContainsOtherInformation = "false",
    };

    private static string Quote(string value) => value.Contains(',') ? $"\"{value}\"" : value;
}

/// <summary>In-memory <see cref="IDatasetStore"/> that answers the queries the importer sends, like the dataset API does.</summary>
internal sealed class FakeDatasetStore(int pageSize) : IDatasetStore
{
    public List<JObject> Records { get; } = [];
    public List<string> Queries { get; } = [];
    public Dictionary<string, JObject> Upserts { get; } = new(StringComparer.Ordinal);
    public bool Exists { get; init; } = true;

    /// <summary>When set, the reported total differs from the real count (simulates a read that misses records).</summary>
    public long? ReportedTotal { get; init; }

    public Task<bool> ExistsAsync(CancellationToken cancellationToken) => Task.FromResult(Exists);

    public Task<SearchPage> SearchAsync(string query, string? sortField, CancellationToken cancellationToken)
    {
        Queries.Add(query);
        var matching = Records.AsEnumerable();
        const string greaterThan = StoredRecordReader.RecordIdField + ":>";
        if (query.StartsWith(greaterThan, StringComparison.Ordinal))
        {
            var last = long.Parse(query[greaterThan.Length..], System.Globalization.CultureInfo.InvariantCulture);
            matching = matching.Where(r => StoredRecordReader.RecordIdOf(r) > last);
        }

        if (sortField is not null)
            matching = matching.OrderBy(StoredRecordReader.RecordIdOf);

        return Task.FromResult(new SearchPage(matching.Take(pageSize).ToList(), ReportedTotal ?? Records.Count));
    }

    public Task UpsertAsync(string id, JObject record, CancellationToken cancellationToken)
    {
        Upserts[id] = record;
        return Task.CompletedTask;
    }
}

using System.Globalization;
using Microsoft.Extensions.Configuration;

namespace HlidacStatu.CrvzImport;

/// <summary>
/// Settings of the import, bound from the "CrvzImport" section of appsettings.json.
/// Every value is required; <see cref="Load"/> fails at startup when one is missing or invalid.
/// </summary>
public sealed record ImportOptions
{
    public const string SectionName = "CrvzImport";

    /// <summary>CSV export of the register on portal.gov.cz (module crvz-106).</summary>
    public required string SourceCsvUrl { get; init; }

    /// <summary>Id of the existing Hlídač státu dataset the records are written to.</summary>
    public required string DatasetId { get; init; }

    /// <summary>Base address of the Hlídač státu REST API, without a trailing slash.</summary>
    public required string HlidacApiBaseUrl { get; init; }

    /// <summary>User-Agent sent to the source and to the Hlídač státu API.</summary>
    public required string UserAgent { get; init; }

    public required int HttpTimeoutSeconds { get; init; }

    /// <summary>
    /// Pause before every call of the Hlídač státu API (reads and writes). Bulk calls without a pause got the
    /// importing IP address banned, so it must stay well below the API rate limit.
    /// </summary>
    public required int HlidacApiDelayMilliseconds { get; init; }

    /// <summary>Safety limit: a CSV with fewer rows (truncated or broken export) stops the import.</summary>
    public required int MinimumSourceRecords { get; init; }

    /// <summary>
    /// Reads and validates the section; throws <see cref="InvalidOperationException"/> naming every missing or invalid key.
    /// </summary>
    public static ImportOptions Load(IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        var section = configuration.GetSection(SectionName);
        List<string> errors = [];

        string Text(string key)
        {
            var value = section[key];
            if (string.IsNullOrWhiteSpace(value))
                errors.Add(key);
            return value ?? string.Empty;
        }

        int PositiveInt(string key)
        {
            if (int.TryParse(section[key], NumberStyles.Integer, CultureInfo.InvariantCulture, out var value) && value > 0)
                return value;
            errors.Add(key);
            return 0;
        }

        var options = new ImportOptions
        {
            SourceCsvUrl = Text(nameof(SourceCsvUrl)),
            DatasetId = Text(nameof(DatasetId)),
            HlidacApiBaseUrl = Text(nameof(HlidacApiBaseUrl)),
            UserAgent = Text(nameof(UserAgent)),
            HttpTimeoutSeconds = PositiveInt(nameof(HttpTimeoutSeconds)),
            HlidacApiDelayMilliseconds = PositiveInt(nameof(HlidacApiDelayMilliseconds)),
            MinimumSourceRecords = PositiveInt(nameof(MinimumSourceRecords)),
        };

        if (errors.Count > 0)
            throw new InvalidOperationException(
                $"Missing or invalid configuration {SectionName}: {string.Join(", ", errors.Select(e => SectionName + ":" + e))}");

        if (options.HlidacApiBaseUrl.EndsWith('/'))
            throw new InvalidOperationException($"{SectionName}:{nameof(HlidacApiBaseUrl)} must not end with '/'.");

        return options;
    }
}

using System.Globalization;
using System.Text;
using CsvHelper;
using CsvHelper.Configuration;

namespace HlidacStatu.CrvzImport;

/// <summary>
/// Parses the CSV export of portal.gov.cz module crvz-106 (UTF-8, comma separated, quoted fields, header row).
/// The header must match <see cref="ExpectedHeader"/> exactly, so a change of the export format stops the import
/// instead of writing shifted values. Text values are trimmed; an empty IČO becomes null.
/// </summary>
internal static class AnnualReportCsvParser
{
    private const string DateFormat = "yyyy-MM-dd";
    private const string TrueValue = "true";
    private const string FalseValue = "false";

    /// <summary>Columns of the export in their order (state as of 2026-12).</summary>
    public static readonly string[] ExpectedHeader =
    [
        "ID záznamu",
        "ID DZ",
        "Povinný subjekt",
        "IČO",
        "ID DS",
        "Výroční zpráva za rok",
        "Zveřejněno",
        "URL",
        "Verze",
        "Poslední změna",
        "Počet podaných žádostí o informace",
        "Počet odmítnutých žádostí o informace",
        "Počet podaných odvolání proti rozhodnutí",
        "Počet stížností podaných podle § 16a",
        "Počet poskytnutých výhradních licencí",
        "Obsahuje opis rozsudku",
        "Obsahuje další informace",
    ];

    private enum Column
    {
        RecordId,
        DataMessageId,
        ObligedBody,
        Ico,
        DataBoxId,
        Year,
        Published,
        Url,
        Version,
        LastChange,
        RequestsFiled,
        RequestsRefused,
        AppealsFiled,
        ComplaintsFiled,
        ExclusiveLicencesGranted,
        ContainsJudgmentCopy,
        ContainsOtherInformation,
    }

    /// <summary>
    /// Parses all rows; throws <see cref="InvalidDataException"/> naming the line and column of the first invalid value,
    /// on an unexpected header and on a record id that occurs twice.
    /// </summary>
    public static IReadOnlyList<AnnualReport> Parse(Stream csv)
    {
        ArgumentNullException.ThrowIfNull(csv);

        using var reader = new StreamReader(csv, Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
        using var parser = new CsvReader(reader, new CsvConfiguration(CultureInfo.InvariantCulture));

        if (!parser.Read() || !parser.ReadHeader())
            throw new InvalidDataException("The CSV export is empty.");
        EnsureHeader(parser.HeaderRecord ?? []);

        List<AnnualReport> reports = [];
        HashSet<long> recordIds = [];
        while (parser.Read())
        {
            var report = ParseRow(new Row(parser));
            if (!recordIds.Add(report.RecordId))
                throw new InvalidDataException($"CSV line {parser.Parser.RawRow}: record id {report.RecordId} occurs more than once.");
            reports.Add(report);
        }

        return reports;
    }

    private static void EnsureHeader(string[] header)
    {
        if (!header.SequenceEqual(ExpectedHeader, StringComparer.Ordinal))
            throw new InvalidDataException(
                $"Unexpected CSV header \"{string.Join(",", header)}\", expected \"{string.Join(",", ExpectedHeader)}\".");
    }

    private static AnnualReport ParseRow(Row row)
    {
        var recordId = row.Long(Column.RecordId);
        return new AnnualReport
        {
            Id = recordId.ToString(CultureInfo.InvariantCulture),
            RecordId = recordId,
            DataMessageId = row.Long(Column.DataMessageId),
            ObligedBody = row.RequiredText(Column.ObligedBody),
            Ico = row.Ico(Column.Ico),
            DataBoxId = row.RequiredText(Column.DataBoxId),
            Year = row.Int(Column.Year),
            Published = row.Date(Column.Published),
            Url = row.RequiredText(Column.Url),
            Version = row.Int(Column.Version),
            LastChange = row.Date(Column.LastChange),
            RequestsFiled = row.Int(Column.RequestsFiled),
            RequestsRefused = row.Int(Column.RequestsRefused),
            AppealsFiled = row.Int(Column.AppealsFiled),
            ComplaintsFiled = row.Int(Column.ComplaintsFiled),
            ExclusiveLicencesGranted = row.Int(Column.ExclusiveLicencesGranted),
            ContainsJudgmentCopy = row.Flag(Column.ContainsJudgmentCopy),
            ContainsOtherInformation = row.Flag(Column.ContainsOtherInformation),
        };
    }

    /// <summary>Typed access to the fields of the current row with errors that name the line and the column.</summary>
    private readonly struct Row(CsvReader reader)
    {
        private const int IcoLength = 8;

        public string Text(Column column) => (reader.GetField((int)column) ?? string.Empty).Trim();

        public string RequiredText(Column column)
        {
            var value = Text(column);
            return value.Length > 0 ? value : throw Invalid(column, value);
        }

        public long Long(Column column)
        {
            var value = Text(column);
            return long.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var number) ? number : throw Invalid(column, value);
        }

        public int Int(Column column)
        {
            var value = Text(column);
            return int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var number) ? number : throw Invalid(column, value);
        }

        public DateTime Date(Column column)
        {
            var value = Text(column);
            return DateTime.TryParseExact(value, DateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
                ? date
                : throw Invalid(column, value);
        }

        public string Flag(Column column)
        {
            var value = Text(column);
            if (value.Equals(TrueValue, StringComparison.OrdinalIgnoreCase))
                return TrueValue;
            return value.Equals(FalseValue, StringComparison.OrdinalIgnoreCase) ? FalseValue : throw Invalid(column, value);
        }

        public string? Ico(Column column)
        {
            var value = Text(column);
            if (value.Length == 0)
                return null;
            return value.Length == IcoLength && value.All(char.IsAsciiDigit) ? value : throw Invalid(column, value);
        }

        private InvalidDataException Invalid(Column column, string value) =>
            new($"CSV line {reader.Parser.RawRow}, column \"{ExpectedHeader[(int)column]}\": invalid value \"{value}\".");
    }
}

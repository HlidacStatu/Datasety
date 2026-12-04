using System.Globalization;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace HlidacStatu.CrvzImport.Sync;

/// <summary>A field whose stored value differs from the source; values are shown as compact JSON (null when absent).</summary>
public sealed record FieldChange(string Field, string? StoredValue, string SourceValue);

/// <summary>
/// Compares a record built from the source with the stored one field by field. The comparison follows the type of the
/// source value and tolerates representations the dataset may have stored differently: a number stored as text,
/// a date with a time part or as text ("2026-01-01T00:00:00", "2026-01-01"), a flag stored as JSON boolean, and an
/// empty text instead of null. Fields that exist only in the stored record (e.g. added by the server) are ignored.
/// </summary>
internal static class RecordComparer
{
    private const int DatePrefixLength = 10;
    private const string DateFormat = "yyyy-MM-dd";

    /// <summary>Fields of <paramref name="source"/> whose value differs in <paramref name="stored"/>.</summary>
    public static IReadOnlyList<FieldChange> ChangedFields(JObject source, JObject stored)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(stored);

        return source.Properties()
            .Where(p => !SameValue(p.Value, stored[p.Name]))
            .Select(p => new FieldChange(p.Name, stored[p.Name]?.ToString(Formatting.None), p.Value.ToString(Formatting.None)))
            .ToList();
    }

    /// <summary>True when <paramref name="stored"/> holds the same value as <paramref name="source"/>.</summary>
    public static bool SameValue(JToken source, JToken? stored)
    {
        ArgumentNullException.ThrowIfNull(source);

        return source.Type switch
        {
            JTokenType.Null or JTokenType.Undefined => IsBlank(stored),
            JTokenType.Integer or JTokenType.Float => TryNumber(stored, out var number) && number == source.Value<decimal>(),
            JTokenType.Date => TryDate(stored, out var date) && date == DateOf(source),
            JTokenType.String when IsBlank(source) => IsBlank(stored),
            _ => string.Equals(TextOf(source), stored is null ? null : TextOf(stored), StringComparison.Ordinal),
        };
    }

    private static bool IsBlank(JToken? token) =>
        token is null
        || token.Type is JTokenType.Null or JTokenType.Undefined
        || (token.Type == JTokenType.String && string.IsNullOrWhiteSpace(token.Value<string>()));

    private static bool TryNumber(JToken? token, out decimal number)
    {
        number = 0;
        return token?.Type switch
        {
            JTokenType.Integer or JTokenType.Float => TryConvert(token, out number),
            JTokenType.String => decimal.TryParse(token.Value<string>(), NumberStyles.Number, CultureInfo.InvariantCulture, out number),
            _ => false,
        };
    }

    private static bool TryConvert(JToken token, out decimal number)
    {
        try
        {
            number = token.Value<decimal>();
            return true;
        }
        catch (OverflowException)
        {
            number = 0;
            return false;
        }
    }

    private static bool TryDate(JToken? token, out DateTime date)
    {
        date = default;
        switch (token?.Type)
        {
            case JTokenType.Date:
                date = DateOf(token);
                return true;
            case JTokenType.String:
                var text = token.Value<string>() ?? string.Empty;
                return text.Length >= DatePrefixLength && DateTime.TryParseExact(text[..DatePrefixLength], DateFormat,
                    CultureInfo.InvariantCulture, DateTimeStyles.None, out date);
            default:
                return false;
        }
    }

    /// <summary>Calendar date of a date token as written, whatever offset or kind it carries.</summary>
    private static DateTime DateOf(JToken token) =>
        ((JValue)token).Value switch
        {
            DateTimeOffset offset => offset.Date,
            DateTime dateTime => dateTime.Date,
            var other => throw new InvalidDataException($"Unexpected date value {other}."),
        };

    private static string TextOf(JToken token) =>
        token.Type switch
        {
            JTokenType.String => token.Value<string>() ?? string.Empty,
            JTokenType.Boolean => token.Value<bool>() ? "true" : "false",
            _ => token.ToString(Formatting.None),
        };
}

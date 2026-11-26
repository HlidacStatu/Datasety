using System.Globalization;
using System.Net.Mail;
using HtmlAgilityPack;

namespace HlidacStatu.ParlamentImport.Import;

/// <summary>Turns scraped <c>mailto:</c> links into one plain, lower-cased e-mail address.</summary>
internal static class MailtoAddress
{
    private const string MailtoPrefix = "mailto:";

    /// <summary>Characters that never belong to a plain address and would break HTML or the "; " joined list.</summary>
    private static readonly char[] ForbiddenAddressChars = ['"', '<', '>', ';', ',', ' ', '(', ')', '`'];

    /// <summary>
    /// First link that holds a single plain address (no display name, no list, no markup characters); the query part
    /// is dropped. Null when none does.
    /// </summary>
    public static string? FirstPlain(IEnumerable<HtmlNode>? links) =>
        links?
            .Select(link => Plain(link.GetAttributeValue("href", string.Empty)))
            .FirstOrDefault(address => address is not null);

    /// <summary>
    /// The single plain address of one <c>mailto:</c> URI (scraped href or API value), lower-cased and without the query
    /// part; null when it is not a <c>mailto:</c> URI or does not hold exactly one plain address.
    /// </summary>
    public static string? Plain(string? mailto)
    {
        var address = AddressOf(mailto ?? string.Empty);
        return IsPlainAddress(address) ? address : null;
    }

    private static bool IsPlainAddress(string address) =>
        address.IndexOfAny(ForbiddenAddressChars) < 0
        && MailAddress.TryCreate(address, out var parsed)
        && string.Equals(parsed.Address, address, StringComparison.Ordinal);

    private static string AddressOf(string href)
    {
        var decoded = HtmlEntity.DeEntitize(href);
        if (!decoded.StartsWith(MailtoPrefix, StringComparison.OrdinalIgnoreCase))
            return string.Empty;
        var address = decoded[MailtoPrefix.Length..];
        var query = address.IndexOf('?', StringComparison.Ordinal);
        if (query >= 0)
            address = address[..query];
        return Uri.UnescapeDataString(address).Trim().ToLower(CultureInfo.InvariantCulture);
    }
}

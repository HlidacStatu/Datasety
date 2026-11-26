using System.Globalization;
using System.Net.Mail;
using HtmlAgilityPack;

namespace HlidacStatu.ParlamentImport.Psp;

/// <summary>
/// Reads the e-mail of a deputy from the psp.cz profile page (detail.sqw?id={id_osoba}). The open data archive has no
/// e-mails for the current term, the page lists the address as a mailto link in the "Kontaktní informace" block.
/// </summary>
internal static class PspProfileParser
{
    private const string MailtoPrefix = "mailto:";

    /// <summary>Characters that never belong to a plain address and would break HTML or the "; " joined list.</summary>
    private static readonly char[] ForbiddenAddressChars = ['"', '<', '>', ';', ',', ' ', '(', ')', '`'];

    /// <summary>
    /// The deputy's own mail item (<c>li.mail</c>) of the contact block; assistants listed in the same block
    /// (<c>ul.assistants</c>) have plain mailto links and are skipped.
    /// </summary>
    private const string ContactLinksXPath =
        "//div[contains(concat(' ', normalize-space(@class), ' '), ' block-contact-information ')]"
        + "//li[contains(concat(' ', normalize-space(@class), ' '), ' mail ')]/a[starts-with(@href, 'mailto:')]";

    /// <summary>
    /// E-mail the deputy publishes in the contact block, in any domain (owner decision 2026-11-26), lower-cased;
    /// null when the page has none.
    /// </summary>
    public static string? ParseEmail(string html)
    {
        ArgumentNullException.ThrowIfNull(html);

        var document = new HtmlDocument();
        document.LoadHtml(html);
        var links = document.DocumentNode.SelectNodes(ContactLinksXPath);
        if (links is null)
            return null;

        return links
            .Select(link => AddressOf(link.GetAttributeValue("href", string.Empty)))
            .FirstOrDefault(IsPlainAddress);
    }

    /// <summary>A single plain address (no display name, no list, no markup characters).</summary>
    private static bool IsPlainAddress(string address) =>
        address.IndexOfAny(ForbiddenAddressChars) < 0
        && MailAddress.TryCreate(address, out var parsed)
        && string.Equals(parsed.Address, address, StringComparison.Ordinal);

    private static string AddressOf(string href)
    {
        var address = HtmlEntity.DeEntitize(href)[MailtoPrefix.Length..];
        var query = address.IndexOf('?', StringComparison.Ordinal);
        if (query >= 0)
            address = address[..query];
        return Uri.UnescapeDataString(address).Trim().ToLower(CultureInfo.InvariantCulture);
    }
}

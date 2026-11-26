using System.Globalization;
using HtmlAgilityPack;

namespace HlidacStatu.ParlamentImport.Psp;

/// <summary>
/// Reads the e-mail of a deputy from the psp.cz profile page (detail.sqw?id={id_osoba}). The open data archive has no
/// e-mails for the current term, the page lists the address as a mailto link in the "Kontaktní informace" block.
/// </summary>
internal static class PspProfileParser
{
    private const string MailtoPrefix = "mailto:";

    private const string ContactLinksXPath =
        "//div[contains(concat(' ', normalize-space(@class), ' '), ' block-contact-information ')]//a[starts-with(@href, 'mailto:')]";

    /// <summary>
    /// First mailto address of the contact block whose domain is <paramref name="domain"/>, lower-cased;
    /// null when the page has no such address.
    /// </summary>
    public static string? ParseEmail(string html, string domain)
    {
        ArgumentNullException.ThrowIfNull(html);
        ArgumentException.ThrowIfNullOrWhiteSpace(domain);

        var document = new HtmlDocument();
        document.LoadHtml(html);
        var links = document.DocumentNode.SelectNodes(ContactLinksXPath);
        if (links is null)
            return null;

        var suffix = "@" + domain;
        return links
            .Select(link => AddressOf(link.GetAttributeValue("href", string.Empty)))
            .FirstOrDefault(address => address.EndsWith(suffix, StringComparison.OrdinalIgnoreCase)
                                       && address.Length > suffix.Length);
    }

    private static string AddressOf(string href)
    {
        var address = HtmlEntity.DeEntitize(href)[MailtoPrefix.Length..];
        var query = address.IndexOf('?', StringComparison.Ordinal);
        if (query >= 0)
            address = address[..query];
        return Uri.UnescapeDataString(address).Trim().ToLower(CultureInfo.InvariantCulture);
    }
}

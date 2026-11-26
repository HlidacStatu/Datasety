using HlidacStatu.ParlamentImport.Import;
using HtmlAgilityPack;

namespace HlidacStatu.ParlamentImport.Senat;

/// <summary>
/// Reads the e-mail of a senator from the senat.cz profile page (senatori/index.php?par_3={id}). The senator's own
/// address is in the table row labelled "E-mail"; the "Kontakty" blocks below (<c>div.oneContact</c>) belong to
/// assistants and are skipped.
/// </summary>
internal static class SenatProfileParser
{
    private const string EmailRowXPath =
        "//tr[td[1][normalize-space(.) = 'E-mail']]/td[2]//a[starts-with(@href, 'mailto:')]";

    /// <summary>The senator's own e-mail in any domain, lower-cased; null when the page has none.</summary>
    public static string? ParseEmail(string html)
    {
        ArgumentNullException.ThrowIfNull(html);

        var document = new HtmlDocument();
        document.LoadHtml(html);
        return MailtoAddress.FirstPlain(document.DocumentNode.SelectNodes(EmailRowXPath));
    }
}

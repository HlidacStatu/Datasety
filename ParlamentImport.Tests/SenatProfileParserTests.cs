using HlidacStatu.ParlamentImport.Senat;

namespace HlidacStatu.ParlamentImport.Tests;

/// <summary>
/// senat-profile-480.html is a real senator profile saved on 2026-11-26 with the assistants' contacts replaced by one
/// placeholder contact (asistent@example.test) in the same markup.
/// </summary>
public sealed class SenatProfileParserTests
{
    private static string Table(string emailCell) =>
        "<html><body><table><tr><td class=\"odd\">WWW</td><td class=\"even\"><a href=\"https://example.test\">web</a></td></tr>"
        + "<tr><td class=\"odd\">E-mail</td><td class=\"even\">" + emailCell + "</td></tr></table></body></html>";

    [Fact]
    public void ParseEmail_Profile_ReturnsSenatorsOwnAddress()
    {
        Assert.Equal("baliks@senat.cz", SenatProfileParser.ParseEmail(TestData.Fixture("senat-profile-480.html")));
    }

    [Fact]
    public void ParseEmail_OnlyAssistantContact_ReturnsNull()
    {
        const string html = "<html><body><div class=\"oneContact\"><dl class=\"contactsList\"><dt>E-mail</dt>"
                            + "<dd><a href=\"mailto:asistent@example.test\">asistent@example.test</a></dd></dl></div></body></html>";

        Assert.Null(SenatProfileParser.ParseEmail(html));
    }

    [Fact]
    public void ParseEmail_RowWithoutMailto_ReturnsNull()
    {
        Assert.Null(SenatProfileParser.ParseEmail(Table("neuvedeno")));
    }

    [Fact]
    public void ParseEmail_PersonalDomain_IsReturned()
    {
        Assert.Equal("senator@example.test", SenatProfileParser.ParseEmail(Table("<a href=\"mailto:Senator@Example.test\">x</a>")));
    }

    [Fact]
    public void ParseEmail_InvalidAddress_ReturnsNull()
    {
        Assert.Null(SenatProfileParser.ParseEmail(Table("<a href=\"mailto:a@b.cz;c@d.cz\">x</a>")));
    }
}

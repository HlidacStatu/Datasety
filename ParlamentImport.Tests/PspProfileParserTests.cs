using HlidacStatu.ParlamentImport.Psp;

namespace HlidacStatu.ParlamentImport.Tests;

/// <summary>
/// Real profile pages saved on 2026-11-26 (converted to UTF-8): psp-profile-6994.html lists an @psp.cz address,
/// psp-profile-7030.html only a personal address and an assistant's e-mail in the same contact block;
/// psp-profile-no-email.html is psp-profile-6994.html with its <c>li.mail</c> element removed.
/// </summary>
public sealed class PspProfileParserTests
{
    private static string ContactBlock(string inner) =>
        "<html><body><div class=\"block block-contact-information\"><ul class=\"button-list\">" + inner + "</ul></div></body></html>";

    [Fact]
    public void ParseEmail_ProfileWithMail_ReturnsAddress()
    {
        Assert.Equal("brzeskovam@psp.cz", PspProfileParser.ParseEmail(TestData.Fixture("psp-profile-6994.html")));
    }

    [Fact]
    public void ParseEmail_ProfileWithoutMail_ReturnsNull()
    {
        Assert.Null(PspProfileParser.ParseEmail(TestData.Fixture("psp-profile-no-email.html")));
    }

    [Fact]
    public void ParseEmail_PersonalAddress_IsReturned()
    {
        Assert.Equal("jan@papajanovsky.cz", PspProfileParser.ParseEmail(TestData.Fixture("psp-profile-7030.html")));
    }

    [Fact]
    public void ParseEmail_OnlyAssistantMail_ReturnsNull()
    {
        var html = ContactBlock("<li class=\"page\"><a href=\"https://example.test\">web</a></li></ul>"
                                + "<ul class=\"assistants\"><li><strong>Asistent</strong><a href=\"mailto:asistent@example.test\">asistent@example.test</a>");

        Assert.Null(PspProfileParser.ParseEmail(html));
    }

    [Fact]
    public void ParseEmail_MailtoOutsideContactBlock_IsIgnored()
    {
        const string html = "<html><body><div class=\"footer\"><ul><li class=\"mail\"><a href=\"mailto:posta@psp.cz\">posta@psp.cz</a></li></ul></div></body></html>";

        Assert.Null(PspProfileParser.ParseEmail(html));
    }

    [Theory]
    [InlineData("mailto:x@y%22%3E%3Cscript%3E")]
    [InlineData("mailto:a@b.cz;c@d.cz")]
    [InlineData("mailto:not-an-address")]
    public void ParseEmail_InvalidAddress_ReturnsNull(string href)
    {
        var html = ContactBlock($"<li class=\"mail\"><a href=\"{href}\">x</a></li>");

        Assert.Null(PspProfileParser.ParseEmail(html));
    }

    [Fact]
    public void ParseEmail_UpperCaseAndQuery_Normalized()
    {
        var html = ContactBlock("<li class=\"mail\"><a href=\"mailto:NovakJ@PSP.cz?subject=x\">NovakJ@PSP.cz</a></li>");

        Assert.Equal("novakj@psp.cz", PspProfileParser.ParseEmail(html));
    }
}

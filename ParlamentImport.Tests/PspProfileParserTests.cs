using HlidacStatu.ParlamentImport.Psp;

namespace HlidacStatu.ParlamentImport.Tests;

/// <summary>
/// psp-profile-6994.html is the real profile page of a deputy saved on 2026-11-26 (converted to UTF-8);
/// psp-profile-no-email.html is the same page with its <c>li.mail</c> element removed.
/// </summary>
public sealed class PspProfileParserTests
{
    private const string Domain = "psp.cz";

    private static string ContactBlock(string inner) =>
        "<html><body><div class=\"block block-contact-information\"><ul class=\"button-list\">" + inner + "</ul></div></body></html>";

    [Fact]
    public void ParseEmail_ProfileWithMail_ReturnsAddress()
    {
        Assert.Equal("brzeskovam@psp.cz", PspProfileParser.ParseEmail(TestData.Fixture("psp-profile-6994.html"), Domain));
    }

    [Fact]
    public void ParseEmail_ProfileWithoutMail_ReturnsNull()
    {
        Assert.Null(PspProfileParser.ParseEmail(TestData.Fixture("psp-profile-no-email.html"), Domain));
    }

    [Fact]
    public void ParseEmail_OtherDomain_ReturnsNull()
    {
        var html = ContactBlock("<li class=\"mail\"><a href=\"mailto:x@gmail.com\">x@gmail.com</a></li>");

        Assert.Null(PspProfileParser.ParseEmail(html, Domain));
    }

    [Fact]
    public void ParseEmail_MailtoOutsideContactBlock_IsIgnored()
    {
        const string html = "<html><body><div class=\"footer\"><a href=\"mailto:posta@psp.cz\">posta@psp.cz</a></div></body></html>";

        Assert.Null(PspProfileParser.ParseEmail(html, Domain));
    }

    [Fact]
    public void ParseEmail_UpperCaseAndQuery_Normalized()
    {
        var html = ContactBlock("<li class=\"mail\"><a href=\"mailto:NovakJ@PSP.cz?subject=x\">NovakJ@PSP.cz</a></li>");

        Assert.Equal("novakj@psp.cz", PspProfileParser.ParseEmail(html, Domain));
    }
}

using System.Net;
using System.Text;
using HlidacStatu.ParlamentImport.Import;
using HlidacStatu.ParlamentImport.Psp;

namespace HlidacStatu.ParlamentImport.Tests;

public sealed class ProfileEmailEnricherTests
{
    /// <summary>Serves fixed responses per URL; an unknown URL answers 404. Counts the requests.</summary>
    private sealed class StubHandler : HttpMessageHandler
    {
        public Dictionary<string, (HttpStatusCode Status, byte[] Body)> Responses { get; } = new(StringComparer.Ordinal);

        public int Requests { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests++;
            var (status, body) = Responses.TryGetValue(request.RequestUri!.ToString(), out var response)
                ? response
                : (HttpStatusCode.NotFound, []);
            return Task.FromResult(new HttpResponseMessage(status) { Content = new ByteArrayContent(body) });
        }
    }

    private static ParliamentMember Deputy(int personId, string? email) => new()
    {
        Id = "psp-" + personId,
        Chamber = ParliamentChamber.Psp,
        FirstName = "Jan",
        LastName = "Novák",
        FullName = "Jan Novák",
        SourceUrl = "https://psp.test/detail?id=" + personId,
        Email = email,
        ImportedUtc = new DateTime(2026, 11, 26, 0, 0, 0, DateTimeKind.Utc),
    };

    private static byte[] Profile(string fixture) => UnlReader.SourceEncoding.GetBytes(TestData.Fixture(fixture));

    private static (ProfileEmailEnricher Enricher, StubHandler Handler) Create()
    {
        var handler = new StubHandler();
        return (ProfileEmailEnricher.ForPsp(new SourceClient(new HttpClient(handler), TestData.Options), TestData.Options), handler);
    }

    [Fact]
    public async Task EnrichAsync_Senator_ReadFromUtf8Profile()
    {
        var handler = new StubHandler();
        var enricher = ProfileEmailEnricher.ForSenat(new SourceClient(new HttpClient(handler), TestData.Options), TestData.Options);
        var senator = Deputy(480, null) with { Id = "senat-480", Chamber = ParliamentChamber.Senat };
        handler.Responses["https://psp.test/detail?id=480"] = (HttpStatusCode.OK, Encoding.UTF8.GetBytes(TestData.Fixture("senat-profile-480.html")));

        var result = await enricher.EnrichAsync([senator], CancellationToken.None);

        Assert.Equal("baliks@senat.cz", Assert.Single(result).Email);
    }

    [Fact]
    public async Task EnrichAsync_EmailFromOpenData_NoRequest()
    {
        var (enricher, handler) = Create();

        var result = await enricher.EnrichAsync([Deputy(1, "a@psp.cz")], CancellationToken.None);

        Assert.Equal("a@psp.cz", Assert.Single(result).Email);
        Assert.Equal(0, handler.Requests);
    }

    [Fact]
    public async Task EnrichAsync_MissingEmail_ReadFromProfile()
    {
        var (enricher, handler) = Create();
        handler.Responses["https://psp.test/detail?id=6994"] = (HttpStatusCode.OK, Profile("psp-profile-6994.html"));

        var result = await enricher.EnrichAsync([Deputy(6994, null)], CancellationToken.None);

        Assert.Equal("brzeskovam@psp.cz", Assert.Single(result).Email);
    }

    [Fact]
    public async Task EnrichAsync_ProfileWithoutEmail_KeepsNull()
    {
        var (enricher, handler) = Create();
        handler.Responses["https://psp.test/detail?id=2"] = (HttpStatusCode.OK, Profile("psp-profile-no-email.html"));

        var result = await enricher.EnrichAsync([Deputy(2, null)], CancellationToken.None);

        Assert.Null(Assert.Single(result).Email);
    }

    [Fact]
    public async Task EnrichAsync_MissesOverLimit_Throws()
    {
        var (enricher, handler) = Create();
        handler.Responses["https://psp.test/detail?id=2"] = (HttpStatusCode.OK, Profile("psp-profile-no-email.html"));

        var error = await Assert.ThrowsAsync<InvalidDataException>(() =>
            enricher.EnrichAsync([Deputy(2, null), Deputy(3, null)], CancellationToken.None));

        Assert.Contains("2", error.Message, StringComparison.Ordinal);
    }
}

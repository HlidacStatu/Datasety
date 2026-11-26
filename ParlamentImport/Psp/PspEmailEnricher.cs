using Serilog;

namespace HlidacStatu.ParlamentImport.Psp;

/// <summary>
/// Fills the e-mail of deputies the open data archive has none for (all of the current term as of 2026-11) from their
/// psp.cz profile page (<see cref="ParliamentMember.SourceUrl"/>). Pages are read one by one through
/// <see cref="SourceClient"/>; a deputy without an address keeps a null e-mail, more than
/// <see cref="ImportOptions.MaximumPspMissingEmails"/> of them stop the import.
/// </summary>
internal sealed class PspEmailEnricher(SourceClient sourceClient, ImportOptions options)
{
    private static readonly ILogger Logger = Log.ForContext<PspEmailEnricher>();

    /// <summary>Deputies with their e-mail filled where the open data or the profile page has one.</summary>
    public async Task<IReadOnlyList<ParliamentMember>> EnrichAsync(IReadOnlyList<ParliamentMember> deputies,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(deputies);

        List<ParliamentMember> result = [];
        int fromOpenData = 0, fromProfile = 0;
        List<string> missing = [];
        foreach (var deputy in deputies)
        {
            if (!string.IsNullOrWhiteSpace(deputy.Email))
            {
                fromOpenData++;
                result.Add(deputy);
                continue;
            }

            var email = await ReadProfileEmailAsync(deputy, cancellationToken);
            if (email is null)
                missing.Add(deputy.Id);
            else
                fromProfile++;
            result.Add(deputy with { Email = email });
        }

        Logger.Information("Deputy e-mails: {FromOpenData} from open data, {FromProfile} from profile pages, {Missing} missing",
            fromOpenData, fromProfile, missing.Count);

        if (missing.Count > options.MaximumPspMissingEmails)
            throw new InvalidDataException(
                $"Psp: {missing.Count} deputies without an e-mail, at most {options.MaximumPspMissingEmails} allowed; import stopped. "
                + "Missing: " + string.Join(", ", missing));

        return result;
    }

    private async Task<string?> ReadProfileEmailAsync(ParliamentMember deputy, CancellationToken cancellationToken)
    {
        try
        {
            var page = await sourceClient.GetBytesAsync(deputy.SourceUrl, null, cancellationToken);
            var email = PspProfileParser.ParseEmail(UnlReader.SourceEncoding.GetString(page), options.PspEmailDomain);
            if (email is null)
                Logger.Warning("Deputy {MemberId}: no @{Domain} e-mail on the profile page {Url}", deputy.Id, options.PspEmailDomain,
                    deputy.SourceUrl);
            return email;
        }
        catch (HttpRequestException e)
        {
            Logger.Warning(e, "Deputy {MemberId}: profile page {Url} could not be read", deputy.Id, deputy.SourceUrl);
            return null;
        }
    }
}

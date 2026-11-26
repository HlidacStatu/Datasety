using System.Text;
using HlidacStatu.ParlamentImport.Psp;
using HlidacStatu.ParlamentImport.Senat;
using Serilog;

namespace HlidacStatu.ParlamentImport.Import;

/// <summary>
/// Fills the e-mail of members the source data has none for from their profile page
/// (<see cref="ParliamentMember.SourceUrl"/>): psp.cz for deputies (open data has no e-mails for the current term),
/// senat.cz for senators. Pages are read one by one through <see cref="SourceClient"/>; a member without an address
/// keeps a null e-mail, more than the chamber's limit of them stop the import.
/// </summary>
internal sealed class ProfileEmailEnricher(SourceClient sourceClient, ParliamentChamber chamber, Encoding pageEncoding,
    Func<string, string?> parseEmail, int maximumMissing)
{
    private static readonly ILogger Logger = Log.ForContext<ProfileEmailEnricher>();

    /// <summary>Deputies: psp.cz profile pages (windows-1250), limit <see cref="ImportOptions.MaximumPspMissingEmails"/>.</summary>
    public static ProfileEmailEnricher ForPsp(SourceClient sourceClient, ImportOptions options) =>
        new(sourceClient, ParliamentChamber.Psp, UnlReader.SourceEncoding, PspProfileParser.ParseEmail, options.MaximumPspMissingEmails);

    /// <summary>Senators: senat.cz profile pages (UTF-8), limit <see cref="ImportOptions.MaximumSenatMissingEmails"/>.</summary>
    public static ProfileEmailEnricher ForSenat(SourceClient sourceClient, ImportOptions options) =>
        new(sourceClient, ParliamentChamber.Senat, Encoding.UTF8, SenatProfileParser.ParseEmail, options.MaximumSenatMissingEmails);

    /// <summary>Members with their e-mail filled where the source data or the profile page has one.</summary>
    public async Task<IReadOnlyList<ParliamentMember>> EnrichAsync(IReadOnlyList<ParliamentMember> members,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(members);

        List<ParliamentMember> result = [];
        int fromSource = 0, fromProfile = 0;
        List<string> missing = [];
        foreach (var member in members)
        {
            if (!string.IsNullOrWhiteSpace(member.Email))
            {
                fromSource++;
                result.Add(member);
                continue;
            }

            var email = await ReadProfileEmailAsync(member, cancellationToken);
            if (email is null)
                missing.Add(member.Id);
            else
                fromProfile++;
            result.Add(member with { Email = email });
        }

        Logger.Information("{Chamber} e-mails: {FromSource} from source data, {FromProfile} from profile pages, {Missing} missing",
            chamber, fromSource, fromProfile, missing.Count);

        if (missing.Count > maximumMissing)
            throw new InvalidDataException(
                $"{chamber}: {missing.Count} members without an e-mail, at most {maximumMissing} allowed; import stopped. "
                + "Missing: " + string.Join(", ", missing));

        return result;
    }

    private async Task<string?> ReadProfileEmailAsync(ParliamentMember member, CancellationToken cancellationToken)
    {
        try
        {
            var page = await sourceClient.GetBytesAsync(member.SourceUrl, null, cancellationToken);
            var email = parseEmail(pageEncoding.GetString(page));
            if (email is null)
                Logger.Warning("{MemberId}: no e-mail on the profile page {Url}", member.Id, member.SourceUrl);
            return email;
        }
        catch (HttpRequestException e)
        {
            Logger.Warning(e, "{MemberId}: profile page {Url} could not be read", member.Id, member.SourceUrl);
            return null;
        }
    }
}

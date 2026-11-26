using System.Globalization;
using Newtonsoft.Json;

namespace HlidacStatu.ParlamentImport.Import;

/// <summary>
/// JSON backup of the stored records written before <c>--recreate-dataset</c> deletes the dataset. The format is the
/// dataset record format, the same as the <c>--dry-run</c> output, so a backup can be inspected or restored by hand.
/// </summary>
internal static class DatasetBackup
{
    private const string FileNameFormat = "yyyyMMdd-HHmmss";

    /// <summary>Writes the records to {directory}/parlament-slozeni-{utcNow}.json and returns the full path.</summary>
    public static async Task<string> WriteAsync(IReadOnlyList<ParliamentMember> stored, string directory, DateTime utcNow,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(stored);
        ArgumentException.ThrowIfNullOrWhiteSpace(directory);

        var fullDirectory = Path.GetFullPath(directory);
        Directory.CreateDirectory(fullDirectory);
        var path = Path.Combine(fullDirectory,
            $"{ParliamentMember.DatasetId}-{utcNow.ToString(FileNameFormat, CultureInfo.InvariantCulture)}.json");
        await File.WriteAllTextAsync(path,
            JsonConvert.SerializeObject(stored.Select(DatasetApiWriter.ToJson), Formatting.Indented), cancellationToken);
        return path;
    }

    /// <summary>Records of a backup written by <see cref="WriteAsync"/>.</summary>
    public static async Task<IReadOnlyList<ParliamentMember>> ReadAsync(string path, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        var json = await File.ReadAllTextAsync(path, cancellationToken);
        return JsonConvert.DeserializeObject<List<ParliamentMember>>(json)
               ?? throw new InvalidDataException($"Backup {path} holds no record array.");
    }

    /// <summary>
    /// NameIds to reuse by record id: the stored record's NameId wins, a backup fills members the dataset lacks;
    /// records without a NameId are skipped.
    /// </summary>
    public static IReadOnlyDictionary<string, string> MergeNameIds(IReadOnlyList<ParliamentMember> stored,
        IReadOnlyList<ParliamentMember> backup)
    {
        ArgumentNullException.ThrowIfNull(stored);
        ArgumentNullException.ThrowIfNull(backup);

        Dictionary<string, string> nameIds = new(StringComparer.Ordinal);
        foreach (var record in stored.Concat(backup).Where(r => !string.IsNullOrWhiteSpace(r.NameId)))
            nameIds.TryAdd(record.Id, record.NameId!);
        return nameIds;
    }
}

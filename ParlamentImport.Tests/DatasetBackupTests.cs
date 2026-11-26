using HlidacStatu.ParlamentImport.Import;
using Newtonsoft.Json.Linq;

namespace HlidacStatu.ParlamentImport.Tests;

public sealed class DatasetBackupTests : IDisposable
{
    private static readonly DateTime UtcNow = new(2026, 11, 26, 10, 15, 0, DateTimeKind.Utc);

    private readonly string directory = Path.Combine(Path.GetTempPath(), "parlament-backup-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(directory))
            Directory.Delete(directory, recursive: true);
    }

    private static ParliamentMember Member(string id, string? nameId, string? email) => new()
    {
        Id = id,
        Chamber = ParliamentChamber.Psp,
        FirstName = "Jan",
        LastName = "Novák",
        FullName = "Jan Novák",
        NameId = nameId,
        Email = email,
        SourceUrl = "https://psp.test/detail?id=1",
        ImportedUtc = UtcNow,
    };

    [Fact]
    public async Task WriteAsync_Records_RoundTripThroughJson()
    {
        ParliamentMember[] stored = [Member("psp-1", "jan-novak", null), Member("psp-2", null, "novakj@psp.cz")];

        var path = await DatasetBackup.WriteAsync(stored, directory, UtcNow, CancellationToken.None);

        Assert.Equal("parlament-slozeni-20261126-101500.json", Path.GetFileName(path));
        var records = JArray.Parse(await File.ReadAllTextAsync(path)).Select(t => t.ToObject<ParliamentMember>()!).ToList();
        Assert.Equal(["psp-1", "psp-2"], records.Select(r => r.Id));
        Assert.Equal("jan-novak", records[0].NameId);
        Assert.Equal("novakj@psp.cz", records[1].Email);
    }

    [Fact]
    public async Task ReadAsync_WrittenBackup_ReturnsSameRecords()
    {
        var path = await DatasetBackup.WriteAsync([Member("psp-1", "jan-novak", "a@psp.cz")], directory, UtcNow, CancellationToken.None);

        var records = await DatasetBackup.ReadAsync(path, CancellationToken.None);

        var record = Assert.Single(records);
        Assert.Equal("psp-1", record.Id);
        Assert.Equal("jan-novak", record.NameId);
    }

    [Fact]
    public void MergeNameIds_StoredWinsBackupFillsMissing()
    {
        ParliamentMember[] stored = [Member("psp-1", "stored-1", null), Member("psp-2", null, null)];
        ParliamentMember[] backup = [Member("psp-1", "backup-1", null), Member("psp-2", "backup-2", null), Member("psp-3", null, null)];

        var nameIds = DatasetBackup.MergeNameIds(stored, backup);

        Assert.Equal(2, nameIds.Count);
        Assert.Equal("stored-1", nameIds["psp-1"]);
        Assert.Equal("backup-2", nameIds["psp-2"]);
    }

    [Fact]
    public async Task WriteAsync_EmptyList_WritesEmptyArray()
    {
        var path = await DatasetBackup.WriteAsync([], directory, UtcNow, CancellationToken.None);

        Assert.Empty(JArray.Parse(await File.ReadAllTextAsync(path)));
    }

    [Fact]
    public async Task WriteAsync_MissingDirectory_IsCreated()
    {
        var nested = Path.Combine(directory, "nested");

        var path = await DatasetBackup.WriteAsync([], nested, UtcNow, CancellationToken.None);

        Assert.True(File.Exists(path));
        Assert.Equal(Path.GetFullPath(nested), Path.GetDirectoryName(path));
    }
}

public sealed class StoredRecordsCheckTests
{
    private static ParliamentMember Member(string id) => new()
    {
        Id = id,
        Chamber = ParliamentChamber.Psp,
        FirstName = "Jan",
        LastName = "Novák",
        FullName = "Jan Novák",
        SourceUrl = "https://psp.test/detail?id=1",
        ImportedUtc = new DateTime(2026, 11, 26, 0, 0, 0, DateTimeKind.Utc),
    };

    [Fact]
    public void EnsureComplete_AllUnique_ReturnsRecords()
    {
        ParliamentMember[] stored = [Member("psp-1"), Member("psp-2")];

        Assert.Same(stored, DatasetApiWriter.EnsureComplete(stored, 2));
    }

    [Fact]
    public void EnsureComplete_DuplicateId_Throws()
    {
        var error = Assert.Throws<InvalidDataException>(() =>
            DatasetApiWriter.EnsureComplete([Member("psp-1"), Member("psp-1")], 2));

        Assert.Contains("psp-1", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void EnsureComplete_FewerThanTotal_Throws()
    {
        Assert.Throws<InvalidDataException>(() => DatasetApiWriter.EnsureComplete([Member("psp-1")], 2));
    }
}

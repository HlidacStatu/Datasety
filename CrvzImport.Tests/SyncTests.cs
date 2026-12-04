using HlidacStatu.CrvzImport.Dataset;
using HlidacStatu.CrvzImport.Sync;
using Newtonsoft.Json.Linq;

namespace HlidacStatu.CrvzImport.Tests;

public sealed class RecordComparerTests
{
    private static JObject Source() => SyncPlan.ToJson(TestData.Report(106129));

    /// <summary>Parses dates with their offset, so the test does not depend on the time zone of the machine.</summary>
    private static JObject ParseKeepingOffsets(string json)
    {
        using var reader = new Newtonsoft.Json.JsonTextReader(new StringReader(json)) { DateParseHandling = Newtonsoft.Json.DateParseHandling.DateTimeOffset };
        return JObject.Load(reader);
    }

    [Fact]
    public void ChangedFields_IdenticalRecord_None()
    {
        var stored = Source();

        var changes = RecordComparer.ChangedFields(Source(), stored);

        Assert.Empty(changes);
    }

    [Fact]
    public void ChangedFields_StoredInOtherRepresentations_None()
    {
        var stored = ParseKeepingOffsets("""
            {
              "id": "106129", "id_zaznamu": 106129.0, "id_dz": "1627256314", "povinny_subjekt": "Obec Střítež nad Ludinou",
              "ico": "00302023", "id_ds": "a9cbj73", "vyrocni_zprava_za_rok": 2025, "zverejneno": "2026-01-02",
              "url": "http://portal.gov.cz/moduly/crvz-106/a9cbj73-obec-stritez-nad-ludinou/2025", "verze": 1,
              "posledni_zmena": "2026-01-02T00:00:00+01:00", "pocet_podanych_zadosti_o_informace": 2,
              "pocet_odmitnutych_zadosti_o_informace": 0, "pocet_podanych_odvolani_proti_rozhodnuti": 0,
              "pocet_stiznosti_podanych_podle_16a": 0, "pocet_poskytnutych_vyhradnich_licenci": 0,
              "obsahuje_opis_rozsudku": false, "obsahuje_dalsi_informace": "false", "DbCreated": "2026-12-04T13:00:00"
            }
            """);

        var changes = RecordComparer.ChangedFields(Source(), stored);

        Assert.Empty(changes);
    }

    [Fact]
    public void ChangedFields_NewVersion_ReportsVersionAndCount()
    {
        var stored = Source();
        var source = SyncPlan.ToJson(TestData.Report(106129, version: 2) with { RequestsFiled = 5 });

        var changes = RecordComparer.ChangedFields(source, stored);

        Assert.Equal(["verze", "pocet_podanych_zadosti_o_informace"], changes.Select(c => c.Field));
        Assert.Equal("1", changes[0].StoredValue);
        Assert.Equal("2", changes[0].SourceValue);
    }

    [Fact]
    public void ChangedFields_StoredFieldMissing_IsChange()
    {
        var stored = Source();
        stored.Remove("id_ds");

        var change = Assert.Single(RecordComparer.ChangedFields(Source(), stored));

        Assert.Equal("id_ds", change.Field);
        Assert.Null(change.StoredValue);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void SameValue_NullSourceAndBlankStored_True(string? stored)
    {
        Assert.True(RecordComparer.SameValue(JValue.CreateNull(), stored is null ? JValue.CreateNull() : new JValue(stored)));
    }

    [Fact]
    public void SameValue_NullSourceAndStoredText_False()
    {
        Assert.False(RecordComparer.SameValue(JValue.CreateNull(), new JValue("00302023")));
    }

    [Fact]
    public void SameValue_DateShiftedToPreviousDay_False()
    {
        Assert.False(RecordComparer.SameValue(new JValue(new DateTime(2026, 1, 2)), new JValue("2026-01-01T23:00:00Z")));
    }

    [Fact]
    public void SameValue_NumberAsUnparsableText_False()
    {
        Assert.False(RecordComparer.SameValue(new JValue(2), new JValue("dva")));
    }
}

public sealed class SyncPlanTests
{
    [Fact]
    public void ToJson_UsesDatasetContractNamesAndFormats()
    {
        var json = SyncPlan.ToJson(TestData.Report(106129) with { Ico = null });

        Assert.Equal("106129", (string?)json["id"]);
        Assert.Equal(106129, (long?)json["id_zaznamu"]);
        Assert.Equal(JTokenType.Null, json["ico"]!.Type);
        Assert.Equal("false", (string?)json["obsahuje_opis_rozsudku"]);
        Assert.Equal("\"2026-01-02T00:00:00\"", json["zverejneno"]!.ToString(Newtonsoft.Json.Formatting.None));
        Assert.Equal(18, json.Properties().Count());
    }

    [Fact]
    public void Create_SortsSourceIntoNewChangedAndUnchanged()
    {
        IReadOnlyList<AnnualReport> source = [TestData.Report(1), TestData.Report(2, version: 2), TestData.Report(3)];
        IReadOnlyList<JObject> stored = [SyncPlan.ToJson(TestData.Report(2)), SyncPlan.ToJson(TestData.Report(3)), SyncPlan.ToJson(TestData.Report(9))];

        var plan = SyncPlan.Create(source, stored);

        Assert.Equal(["1"], plan.New.Select(r => r.Id));
        var changed = Assert.Single(plan.Changed);
        Assert.Equal("2", changed.Report.Id);
        Assert.Equal("verze", Assert.Single(changed.Changes).Field);
        Assert.Equal(1, plan.UnchangedCount);
        Assert.Equal(["9"], plan.StoredOnlyIds);
    }

    [Fact]
    public void Create_StoredRecordWithNumericId_IsMatched()
    {
        var stored = SyncPlan.ToJson(TestData.Report(5));
        stored["id"] = 5;

        var plan = SyncPlan.Create([TestData.Report(5)], [stored]);

        Assert.Empty(plan.New);
        Assert.Empty(plan.Changed);
        Assert.Equal(1, plan.UnchangedCount);
    }

    [Fact]
    public void Create_StoredRecordWithoutId_Throws()
    {
        var stored = SyncPlan.ToJson(TestData.Report(5));
        stored.Remove("id");

        Assert.Throws<InvalidDataException>(() => SyncPlan.Create([TestData.Report(5)], [stored]));
    }
}

public sealed class StoredRecordReaderTests
{
    private static FakeDatasetStore StoreWith(int pageSize, params long[] recordIds)
    {
        var store = new FakeDatasetStore(pageSize);
        store.Records.AddRange(recordIds.Select(id => SyncPlan.ToJson(TestData.Report(id))));
        return store;
    }

    [Fact]
    public async Task ReadAllAsync_SeveralPages_ReadsEveryRecordOnce()
    {
        var store = StoreWith(2, 5, 1, 4, 2, 3);

        var stored = await new StoredRecordReader(store).ReadAllAsync(CancellationToken.None);

        Assert.Equal([1L, 2, 3, 4, 5], stored.Select(StoredRecordReader.RecordIdOf));
        Assert.Equal(["*", "*", "id_zaznamu:>2", "id_zaznamu:>4"], store.Queries);
    }

    [Fact]
    public async Task ReadAllAsync_EmptyDataset_OnlyProbes()
    {
        var store = StoreWith(2);

        var stored = await new StoredRecordReader(store).ReadAllAsync(CancellationToken.None);

        Assert.Empty(stored);
        Assert.Single(store.Queries);
    }

    [Fact]
    public async Task ReadAllAsync_FewerRecordsThanReported_Throws()
    {
        var store = new FakeDatasetStore(2) { ReportedTotal = 4 };
        store.Records.AddRange([SyncPlan.ToJson(TestData.Report(1)), SyncPlan.ToJson(TestData.Report(2)), SyncPlan.ToJson(TestData.Report(3))]);

        await Assert.ThrowsAsync<InvalidDataException>(() => new StoredRecordReader(store).ReadAllAsync(CancellationToken.None));
    }

    [Fact]
    public async Task ReadAllAsync_RecordWithoutRecordId_Throws()
    {
        var store = StoreWith(2, 1);
        store.Records[0].Remove(StoredRecordReader.RecordIdField);

        await Assert.ThrowsAsync<InvalidDataException>(() => new StoredRecordReader(store).ReadAllAsync(CancellationToken.None));
    }

    [Fact]
    public void EnsureComplete_DuplicateId_Throws()
    {
        IReadOnlyList<JObject> stored = [SyncPlan.ToJson(TestData.Report(1)), SyncPlan.ToJson(TestData.Report(1))];

        Assert.Throws<InvalidDataException>(() => StoredRecordReader.EnsureComplete(stored, 2));
    }

    [Theory]
    [InlineData(null, "*")]
    [InlineData(109335L, "id_zaznamu:>109335")]
    public void KeysetQuery_BuildsRangeQuery(long? lastRecordId, string expected)
    {
        Assert.Equal(expected, StoredRecordReader.KeysetQuery(lastRecordId));
    }
}

public sealed class DatasetSyncTests
{
    [Fact]
    public async Task ApplyAsync_WritesNewAndChangedOnly()
    {
        var store = new FakeDatasetStore(25);
        var plan = SyncPlan.Create([TestData.Report(1), TestData.Report(2, version: 2), TestData.Report(3)],
            [SyncPlan.ToJson(TestData.Report(2)), SyncPlan.ToJson(TestData.Report(3))]);

        var written = await new DatasetSync(store).ApplyAsync(plan, CancellationToken.None);

        Assert.Equal(2, written);
        Assert.Equal(["1", "2"], store.Upserts.Keys.Order(StringComparer.Ordinal));
        Assert.Equal(2, (int?)store.Upserts["2"]["verze"]);
    }
}

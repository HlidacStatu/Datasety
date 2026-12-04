using Microsoft.Extensions.Configuration;

namespace HlidacStatu.CrvzImport.Tests;

public sealed class RunArgumentsTests
{
    [Fact]
    public void Parse_AllSwitches_SplitsOverridesFromSwitches()
    {
        var run = RunArguments.Parse(["--apikey", "abc", "--dry-run", "out.json", "--CrvzImport:HlidacApiDelayMilliseconds=5"]);

        Assert.Equal("abc", run.ApiKey);
        Assert.Equal("out.json", run.DryRunPath);
        Assert.Equal(["--CrvzImport:HlidacApiDelayMilliseconds=5"], run.ConfigurationOverrides);
    }

    public static TheoryData<string[]> InvalidArguments => new()
    {
        Array.Empty<string>(),
        new[] { "--apikey" },
        new[] { "--apikey", "--dry-run", "x.json" },
        new[] { "--apikey", "abc", "--dry-run" },
    };

    [Theory]
    [MemberData(nameof(InvalidArguments))]
    public void Parse_InvalidArguments_Throws(string[] args)
    {
        Assert.Throws<ArgumentException>(() => RunArguments.Parse(args));
    }
}

public sealed class ImportOptionsTests
{
    private static Dictionary<string, string?> Valid() => new()
    {
        ["CrvzImport:SourceCsvUrl"] = "https://source.test/export.csv",
        ["CrvzImport:DatasetId"] = "dataset-test",
        ["CrvzImport:HlidacApiBaseUrl"] = "https://api.test",
        ["CrvzImport:UserAgent"] = "test",
        ["CrvzImport:HttpTimeoutSeconds"] = "10",
        ["CrvzImport:HlidacApiDelayMilliseconds"] = "300",
        ["CrvzImport:MinimumSourceRecords"] = "100",
    };

    private static IConfiguration Configuration(Dictionary<string, string?> values) =>
        new ConfigurationBuilder().AddInMemoryCollection(values).Build();

    [Fact]
    public void Load_ValidSection_BindsEveryValue()
    {
        var options = ImportOptions.Load(Configuration(Valid()));

        Assert.Equal("https://source.test/export.csv", options.SourceCsvUrl);
        Assert.Equal("dataset-test", options.DatasetId);
        Assert.Equal(300, options.HlidacApiDelayMilliseconds);
        Assert.Equal(100, options.MinimumSourceRecords);
    }

    [Fact]
    public void Load_ShippedAppSettings_IsValid()
    {
        var configuration = new ConfigurationBuilder()
            .AddJsonFile(Path.Combine(AppContext.BaseDirectory, "appsettings.json"), optional: false)
            .Build();

        var options = ImportOptions.Load(configuration);

        Assert.Equal("centralni-registr-vyrocnich-zprav-v-oblasti-poskytovani-informaci", options.DatasetId);
    }

    [Theory]
    [InlineData("CrvzImport:SourceCsvUrl", null)]
    [InlineData("CrvzImport:DatasetId", " ")]
    [InlineData("CrvzImport:HlidacApiDelayMilliseconds", "0")]
    [InlineData("CrvzImport:MinimumSourceRecords", "abc")]
    [InlineData("CrvzImport:HlidacApiBaseUrl", "https://api.test/")]
    public void Load_MissingOrInvalidValue_ThrowsNamingTheKey(string key, string? value)
    {
        var values = Valid();
        values[key] = value;

        var error = Assert.Throws<InvalidOperationException>(() => ImportOptions.Load(Configuration(values)));

        Assert.Contains(key.Split(':')[1], error.Message, StringComparison.Ordinal);
    }
}

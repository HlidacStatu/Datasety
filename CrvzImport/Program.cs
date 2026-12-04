using System.Diagnostics;
using HlidacStatu.Api.V2.Dataset.Api;
using HlidacStatu.CrvzImport;
using HlidacStatu.CrvzImport.Dataset;
using HlidacStatu.CrvzImport.Sync;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Serilog;

const int ExitSuccess = 0;
const int ExitFailure = 1;
const int ExitInvalidArguments = 2;
const string AuthorizationHeader = "Authorization";

RunArguments run;
try
{
    run = RunArguments.Parse(args);
}
catch (ArgumentException e)
{
    await Console.Error.WriteLineAsync(e.Message);
    await Console.Error.WriteLineAsync(RunArguments.Usage);
    return ExitInvalidArguments;
}

var configuration = new ConfigurationBuilder()
    .SetBasePath(AppContext.BaseDirectory)
    .AddJsonFile("appsettings.json", optional: false)
    .AddJsonFile("logger.serilog.json", optional: false)
    .AddCommandLine(run.ConfigurationOverrides)
    .Build();

Log.Logger = new LoggerConfiguration()
    .ReadFrom.Configuration(configuration)
    .Enrich.FromLogContext()
    .Enrich.WithProperty("application_name", "CrvzImport")
    .WriteTo.Console()
    .CreateLogger();
var logger = Log.ForContext("SourceContext", "HlidacStatu.CrvzImport");

using var cancellation = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) =>
{
    e.Cancel = true;
    cancellation.Cancel();
};
var cancellationToken = cancellation.Token;
var stopwatch = Stopwatch.StartNew();

try
{
    var options = ImportOptions.Load(configuration);
    logger.Information("CrvzImport started, dataset {DatasetId}, dry run: {DryRun}", options.DatasetId, run.DryRunPath is not null);

    var services = new ServiceCollection();
    services.AddHttpClient(SourceClient.HttpClientName, client =>
    {
        client.Timeout = TimeSpan.FromSeconds(options.HttpTimeoutSeconds);
        client.DefaultRequestHeaders.UserAgent.ParseAdd(options.UserAgent);
    });
    await using var provider = services.BuildServiceProvider();
    var sourceClient = new SourceClient(provider.GetRequiredService<IHttpClientFactory>().CreateClient(SourceClient.HttpClientName));

    var datasetConfiguration = new HlidacStatu.Api.V2.Dataset.Client.Configuration
    {
        BasePath = options.HlidacApiBaseUrl,
        UserAgent = options.UserAgent,
        Timeout = (int)TimeSpan.FromSeconds(options.HttpTimeoutSeconds).TotalMilliseconds,
    };
    datasetConfiguration.DefaultHeaders.Add(AuthorizationHeader, run.ApiKey);
    var store = new HlidacDatasetStore(new DatasetyApi(datasetConfiguration), new CoreApi(datasetConfiguration), options);

    var csv = await sourceClient.GetBytesAsync(options.SourceCsvUrl, cancellationToken);
    IReadOnlyList<AnnualReport> source;
    using (var csvStream = new MemoryStream(csv))
        source = AnnualReportCsvParser.Parse(csvStream);
    logger.Information("Source parsed: {SourceCount} annual reports", source.Count);
    if (source.Count < options.MinimumSourceRecords)
        throw new InvalidDataException(
            $"Only {source.Count} annual reports parsed, at least {options.MinimumSourceRecords} expected; import stopped.");

    if (!await store.ExistsAsync(cancellationToken))
        throw new InvalidOperationException($"Dataset {options.DatasetId} does not exist; register it on hlidacstatu.cz first.");

    var stored = await new StoredRecordReader(store).ReadAllAsync(cancellationToken);
    var plan = SyncPlan.Create(source, stored);
    logger.Information(
        "Dataset holds {StoredCount} records; {NewCount} new, {ChangedCount} changed, {UnchangedCount} unchanged, {StoredOnlyCount} only in the dataset",
        stored.Count, plan.New.Count, plan.Changed.Count, plan.UnchangedCount, plan.StoredOnlyIds.Count);
    if (plan.StoredOnlyIds.Count > 0)
        logger.Warning("Records in the dataset but not in the source (kept): {StoredOnlyIds}", plan.StoredOnlyIds);

    if (run.DryRunPath is not null)
    {
        await File.WriteAllTextAsync(run.DryRunPath, DryRunReport(plan).ToString(Formatting.Indented), cancellationToken);
        logger.Information("Dry run: plan written to {Path}, dataset not touched", run.DryRunPath);
    }
    else
    {
        var written = await new DatasetSync(store).ApplyAsync(plan, cancellationToken);
        logger.Information("Dataset {DatasetId}: {Written} records written", options.DatasetId, written);
    }

    logger.Information("CrvzImport finished in {ElapsedMs} ms", stopwatch.ElapsedMilliseconds);
    return ExitSuccess;
}
catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
{
    logger.Warning("CrvzImport cancelled after {ElapsedMs} ms", stopwatch.ElapsedMilliseconds);
    return ExitFailure;
}
catch (Exception e)
{
    logger.Error(e, "CrvzImport failed after {ElapsedMs} ms", stopwatch.ElapsedMilliseconds);
    return ExitFailure;
}
finally
{
    await Log.CloseAndFlushAsync();
}

static JObject DryRunReport(SyncPlan plan) => new()
{
    ["new"] = new JArray(plan.New.Select(SyncPlan.ToJson)),
    ["changed"] = new JArray(plan.Changed.Select(c => new JObject
    {
        ["id"] = c.Report.Id,
        ["changes"] = JArray.FromObject(c.Changes),
        ["record"] = SyncPlan.ToJson(c.Report),
    })),
    ["unchangedCount"] = plan.UnchangedCount,
    ["storedOnlyIds"] = new JArray(plan.StoredOnlyIds),
};

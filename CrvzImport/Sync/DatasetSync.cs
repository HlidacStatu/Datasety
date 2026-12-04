using HlidacStatu.CrvzImport.Dataset;
using Serilog;

namespace HlidacStatu.CrvzImport.Sync;

/// <summary>Writes the new and changed records of a <see cref="SyncPlan"/>; each write is logged with its changes for backtesting.</summary>
internal sealed class DatasetSync(IDatasetStore store)
{
    private static readonly ILogger Logger = Log.ForContext<DatasetSync>();

    /// <summary>Upserts every new and changed record; returns the number of records written.</summary>
    public async Task<int> ApplyAsync(SyncPlan plan, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(plan);

        var written = 0;
        foreach (var report in plan.New)
        {
            await store.UpsertAsync(report.Id, SyncPlan.ToJson(report), cancellationToken);
            written++;
            Logger.Information("New record {RecordId} written: {ObligedBody}, year {Year}, version {Version}",
                report.Id, report.ObligedBody, report.Year, report.Version);
        }

        foreach (var changed in plan.Changed)
        {
            await store.UpsertAsync(changed.Report.Id, SyncPlan.ToJson(changed.Report), cancellationToken);
            written++;
            Logger.Information("Changed record {RecordId} written, fields {ChangedFields}, changes {@Changes}",
                changed.Report.Id, changed.Changes.Select(c => c.Field).ToList(), changed.Changes);
        }

        return written;
    }
}

namespace HlidacStatu.CrvzImport;

/// <summary>
/// Command line of the importer: <c>--apikey &lt;token&gt;</c> (required), <c>--dry-run &lt;path&gt;</c>;
/// every other argument is passed to the configuration as an override (<c>--Section:Key=value</c>).
/// </summary>
internal sealed record RunArguments(string ApiKey, string? DryRunPath, string[] ConfigurationOverrides)
{
    public const string ApiKeySwitch = "--apikey";
    public const string DryRunSwitch = "--dry-run";

    public const string Usage = """
        CrvzImport --apikey <token> [--dry-run <file.json>] [--Section:Key=value ...]
          --apikey <token>      Hlídač státu API token (required); needs write access to the dataset
          --dry-run <file.json> download, parse and compare with the dataset only; write the new and changed
                                records to the file, not to the dataset
          --Section:Key=value   override a configuration value, e.g. --CrvzImport:HlidacApiDelayMilliseconds=1000

        Exit codes: 0 success, 1 import failed or cancelled, 2 invalid command line.
        """;

    /// <summary>Parses the arguments; throws <see cref="ArgumentException"/> with a readable message when they are invalid.</summary>
    public static RunArguments Parse(IReadOnlyList<string> args)
    {
        ArgumentNullException.ThrowIfNull(args);
        string? apiKey = null;
        string? dryRunPath = null;
        List<string> overrides = [];

        for (var i = 0; i < args.Count; i++)
        {
            switch (args[i])
            {
                case ApiKeySwitch:
                    apiKey = Value(args, ++i, ApiKeySwitch);
                    break;
                case DryRunSwitch:
                    dryRunPath = Value(args, ++i, DryRunSwitch);
                    break;
                default:
                    overrides.Add(args[i]);
                    break;
            }
        }

        if (string.IsNullOrWhiteSpace(apiKey))
            throw new ArgumentException($"{ApiKeySwitch} <token> is required.");

        return new RunArguments(apiKey, dryRunPath, [.. overrides]);
    }

    private static string Value(IReadOnlyList<string> args, int index, string name) =>
        index < args.Count && !args[index].StartsWith("--", StringComparison.Ordinal)
            ? args[index]
            : throw new ArgumentException($"{name} needs a value.");
}

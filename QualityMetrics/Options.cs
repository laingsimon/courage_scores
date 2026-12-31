namespace QualityMetrics;

internal sealed class Options
{
    public Dictionary<string, (int Warning, int Error)> Limits { get; } = new()
    {
        [".cs"] = (450, 500),
        [".ts"] = (450, 500),
        [".tsx"] = (900, 1000),
    };

    public bool Npm { get; private set; }
    public bool SkipSizes { get; private set; }
    public bool SkipWarnings { get; private set; }
    public int? PullRequest { get; private set; }

    public static Options Parse(string[] args)
    {
        var options = new Options();
        for (var i = 0; i < args.Length; i++)
        {
            var arg = args[i];
            switch (arg)
            {
                case "--npm":
                    options.Npm = true;
                    break;
                case "--skip-sizes":
                    options.SkipSizes = true;
                    break;
                case "--skip-warnings":
                    options.SkipWarnings = true;
                    break;
                case "--pull-request":
                    if (++i >= args.Length || !int.TryParse(args[i], out var pr) || pr <= 0)
                    {
                        throw new ArgumentException("--pull-request requires a positive PR number");
                    }

                    options.PullRequest = pr;
                    break;
                case "--cs" or "--ts" or "--tsx":
                    if (i + 2 >= args.Length || !int.TryParse(args[++i], out var warning)
                        || !int.TryParse(args[++i], out var error) || warning < 0 || error < 0
                        || (error == 0 ? warning == 0 : error <= warning))
                    {
                        throw new ArgumentException($"{arg} requires increasing positive thresholds or one disabled threshold (0)");
                    }

                    options.Limits["." + arg[2..]] = (warning, error);
                    break;
                default:
                    throw new ArgumentException($"Unknown option {arg}");
            }
        }

        if (options.SkipSizes && !options.Npm)
        {
            throw new ArgumentException("--skip-sizes requires --npm so at least one check runs");
        }

        return options;
    }
}

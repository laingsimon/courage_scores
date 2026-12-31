# Quality metrics

Run `dotnet run --project QualityMetrics` from the repository root with the .NET 10 SDK. It writes JSON grouped by project to stdout. The default scan is local. It counts nonblank lines and excludes generated directories such as `bin`, `obj` and `node_modules`.

## Workflow parameters

Each extension accepts a warning and an error threshold. A file must exceed the threshold to be reported. Set either threshold to zero to disable it. This example uses the defaults from `.github/workflows/audit.yml`.

```sh
dotnet run --project QualityMetrics -- --cs 450 500 --ts 450 500 --tsx 900 1000
```

Use `--npm --skip-sizes` to check only dependencies. To include dependencies, install each Node project's locked dependencies first, then pass `--npm`. This runs `npm outdated --json` and `npm audit --json` in each project. Outdated packages are warnings and audit findings are errors. These are raw results without PowerShell suppressions. Findings do not change the exit code. Invalid options and failed npm or GitHub requests fail the run.

## Pull request summary

Only pass `--pull-request NUMBER` in a trusted GitHub Actions job with a writable `GITHUB_TOKEN`. GitHub Actions sets `GITHUB_REPOSITORY` automatically. Never run untrusted pull request code with a write token. For example, a trusted workflow can supply the target PR and its thresholds as arguments.

```sh
dotnet run --project QualityMetrics -- --pull-request "$PR_NUMBER" --cs "$CS_WARNING" "$CS_ERROR"
```

The first report with findings posts a summary. Later runs update the marked comment by `github-actions[bot]`, including when findings clear. Pass `--skip-warnings` to hide warnings from the summary. An owner, member or collaborator can also post the exact comment `bypass quality warnings` and rerun the job. Remove that comment and rerun to restore warnings. Errors remain visible and stdout always contains the full JSON report.

Run `dotnet test QualityMetrics.Tests` to check the scanner and reporting behavior without contacting GitHub or the npm registry.

# Local quality report

From the repository root, run `dotnet run --project Scripts/QualityMetrics` with the .NET 10 SDK. The command writes JSON to stdout, grouped by project, without contacting GitHub or changing the CI checks.

It counts non-blank lines in C# and TypeScript files. As in `.github/workflows/audit.yml`, the warning/error thresholds are 450/500 for .cs and .ts, and 900/1000 for .tsx. A file must exceed a threshold to be reported.

To include dependency findings, install each Node project's locked dependencies first, then run `dotnet run --project Scripts/QualityMetrics -- --npm`. This runs `npm outdated --json` and `npm audit --json` against the configured registry in each project. Outdated packages are warnings and audit findings are errors. This is a raw local report, so CI comment overrides and suppressions do not apply. Findings are data in the report. A failed npm command or invalid response fails the run.

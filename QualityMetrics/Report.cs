namespace QualityMetrics;

internal record Report(string Name, string Path, string Type)
{
    public List<Finding> Warnings { get; } = [];
    public List<Finding> Errors { get; } = [];
}

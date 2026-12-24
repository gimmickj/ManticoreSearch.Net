namespace Manticore.Models;

public sealed record ManticoreHit<T>(
    long Id,
    double Score,
    T Source,
    Dictionary<string, List<string>>? Highlight = null,
    double? KnnDist = null);
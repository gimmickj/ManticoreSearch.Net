namespace Manticore.Search;

/// <summary>KNN query target: document id, text string or numeric vector.</summary>
public sealed record KnnQuery(
    string Field,
    object Target,
    int K,
    IReadOnlyDictionary<string, object>? Options = null);

/// <summary>Reciprocal Rank Fusion settings for combining multiple KNN branches.</summary>
public sealed record RrfOptions(IReadOnlyDictionary<string, object>? Options = null);

/// <summary>Hybrid full-text + vector search.</summary>
public sealed record HybridQuery(string Query, string? Field = null);

/// <summary>Conversational (chat) search.</summary>
public sealed record ChatQuery(
    string Query,
    string Table,
    string ModelName,
    string? ConversationUuid = null,
    string? VectorField = null);

/// <summary>Table join definition.</summary>
public sealed record JoinQuery(
    string Type,
    string Table,
    string LeftField,
    string RightField,
    string? LeftFieldType = null,
    string? Query = null);

/// <summary>Static factories for Manticore <c>aggs</c> definitions.</summary>
public static class Agg
{
    /// <summary>Terms facet aggregation (<c>{"terms": {"field": ..., "size": ...}}</c>).</summary>
    public static Dictionary<string, object?> Terms(string field, int? size = null,
        string? sortField = null, string sortDirection = "desc")
    {
        var terms = new Dictionary<string, object?> { ["field"] = field };
        if (size.HasValue) terms["size"] = size.Value;
        var agg = new Dictionary<string, object?> { ["terms"] = terms };
        if (sortField is not null)
            agg["sort"] = new[] { new Dictionary<string, string> { [sortField] = sortDirection } };
        return agg;
    }

    /// <summary>Composite multi-facet aggregation.</summary>
    public static Dictionary<string, object?> Composite(string group, int? size = null,
        params KeyValuePair<string, object>[] sources)
    {
        var composite = new Dictionary<string, object?> { ["sources"] = sources.ToList() };
        if (size.HasValue) composite["size"] = size.Value;
        return new Dictionary<string, object?> { [group] = new Dictionary<string, object?> { ["composite"] = composite } };
    }

    /// <summary>Metric aggregation such as avg, min, max, sum.</summary>
    public static Dictionary<string, object?> Metric(string type, string field)
        => new() { [type] = new Dictionary<string, object?> { ["field"] = field } };

    /// <summary>Verbatim aggregation body.</summary>
    public static object Raw(object definition) => definition;
}

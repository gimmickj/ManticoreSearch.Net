namespace Manticore.Search;

/// <summary>
/// Flat declarative search parameters in the Meilisearch / Typesense style:
/// <c>await movies.SearchAsync("space team", new ManticoreSearchQuery { Sort = ["_year:desc"], Limit = 10, Highlight = ["title"] })</c>.
/// </summary>
public sealed class ManticoreSearchQuery
{
    public ManticoreSearchQuery() { }
    public ManticoreSearchQuery(string query) => Query = query;

    /// <summary>Full-text query string (compiled to <c>query_string</c>).</summary>
    public string? Query { get; set; }

    /// <summary>Escaping hatch: verbatim <c>query</c> JSON node matching Manticore's <c>/search</c> schema, overriding <see cref="Query"/>.</summary>
    public object? RawQuery { get; set; }

    /// <summary>Sort specs like <c>"_year:desc"</c>.</summary>
    public IList<string> Sort { get; set; } = [];

    /// <summary>Fields to highlight, plus optional raw highlight settings (pre_tags, etc.).</summary>
    public IList<string> Highlight { get; set; } = [];
    public object? HighlightSettings { get; set; }

    public IList<KnnQuery> Knn { get; set; } = [];
    public RrfOptions? Rrf { get; set; }
    public HybridQuery? Hybrid { get; set; }
    public ChatQuery? Chat { get; set; }
    public IList<JoinQuery> Join { get; set; } = [];

    public IDictionary<string, object?> Aggregations { get; } = new Dictionary<string, object?>();
    public IDictionary<string, object?> ScriptFields { get; } = new Dictionary<string, object?>();
    public object? Expressions { get; set; }
    public object? Source { get; set; }

    public int? Limit { get; set; }
    public int? Offset { get; set; }
    public int? MaxMatches { get; set; }
    public bool? TrackScores { get; set; }
    public bool? StripBadUtf8 { get; set; }
    public bool Profile { get; set; }
    public string? FacetFilterMode { get; set; }

    public IDictionary<string, object?> Options { get; } = new Dictionary<string, object?>();
    public IDictionary<string, object?> Extra { get; } = new Dictionary<string, object?>();
}

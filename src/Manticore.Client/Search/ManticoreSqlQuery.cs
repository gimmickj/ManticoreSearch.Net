namespace Manticore.Search;

/// <summary>
/// Flat query in the Meilisearch / Typesense style, executed over Manticore's native <c>/sql</c> endpoint:
/// <c>await movies.SearchAsync("space team", new ManticoreSqlQuery { Filter = "_year &gt;= 2000", Limit = 10 })</c>.
/// <see cref="Filter"/> and <see cref="Sort"/> are official Manticore SQL fragments passed verbatim,
/// not a client-side DSL.
/// </summary>
public sealed class ManticoreSqlQuery
{
    /// <summary>Default alias of the <c>HIGHLIGHT()</c> projection column.</summary>
    public const string DefaultHighlightAlias = "_highlight";

    /// <summary>Official SQL WHERE condition without the <c>WHERE</c> keyword, e.g. <c>"_year &gt;= 2000 AND rating &gt;= 7.0"</c>.</summary>
    public string? Filter { get; set; }

    /// <summary>Projection clause; defaults to <c>*</c>.</summary>
    public string Select { get; set; } = "*";

    /// <summary>Order clause without the keyword, e.g. <c>"_year DESC"</c>.</summary>
    public string? Sort { get; set; }
    public int? Limit { get; set; }
    public int? Offset { get; set; }
    public int? MaxMatches { get; set; }

    /// <summary>Adds <c>HIGHLIGHT() AS <see cref="HighlightAlias"/></c>; the column is moved to <c>ManticoreHit&lt;T&gt;.Highlight</c>.</summary>
    public bool Highlight { get; set; }
    public string HighlightAlias { get; set; } = DefaultHighlightAlias;

    /// <summary>Verbatim SQL suffix, e.g. <c>"OPTION ranker = bm25"</c>.</summary>
    public string? Extra { get; set; }
}

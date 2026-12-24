using System.Text.Json;

namespace Manticore.Models;

public sealed class ManticoreResultSet<T>
{
    public long Total { get; init; }
    public string TotalRelation { get; init; } = "eq";
    public long Took { get; init; }
    public bool TimedOut { get; init; }
    public IReadOnlyList<ManticoreHit<T>> Hits { get; init; } = [];
    public JsonElement Facets { get; init; }
    public JsonElement Aggregations { get; init; }
    public JsonElement Profile { get; init; }

    public static ManticoreResultSet<T> Parse(JsonElement root) => Parse(root, ManticoreClient.JsonOptions);

    public static ManticoreResultSet<T> Parse(JsonElement root, JsonSerializerOptions jsonOptions)
        => Parse(root, jsonOptions, highlightColumn: null);

    public static ManticoreResultSet<T> Parse(JsonElement root, JsonSerializerOptions jsonOptions,
        string? highlightColumn)
    {
        var hitsObj = root.GetProperty("hits");
        var totalEl = hitsObj.GetProperty("total");
        var total = totalEl.ValueKind == JsonValueKind.Object
            ? totalEl.GetProperty("value").GetInt64()
            : totalEl.GetInt64();
        var relation = hitsObj.TryGetProperty("total_relation", out var rel) ? rel.GetString() ?? "eq" : "eq";

        var hits = new List<ManticoreHit<T>>();
        foreach (var hit in hitsObj.GetProperty("hits").EnumerateArray())
        {
            var sourceElement = hit.GetProperty("_source");
            Dictionary<string, List<string>>? highlight = null;
            if (highlightColumn is not null && sourceElement.ValueKind == JsonValueKind.Object &&
                sourceElement.TryGetProperty(highlightColumn, out var hlCol) &&
                hlCol.ValueKind == JsonValueKind.String)
            {
                highlight = new Dictionary<string, List<string>>
                {
                    [highlightColumn] = [hlCol.GetString() ?? ""]
                };
                var remaining = new Dictionary<string, JsonElement>();
                foreach (var prop in sourceElement.EnumerateObject())
                    if (prop.Name != highlightColumn)
                        remaining[prop.Name] = prop.Value.Clone();
                sourceElement = JsonSerializer.SerializeToElement(remaining);
            }

            var source = sourceElement.Deserialize<T>(jsonOptions)!;
            if (highlight is null && hit.TryGetProperty("highlight", out var hl) && hl.ValueKind == JsonValueKind.Object)
            {
                highlight = new Dictionary<string, List<string>>();
                foreach (var field in hl.EnumerateObject())
                {
                    var lines = new List<string>();
                    if (field.Value.ValueKind == JsonValueKind.Array)
                        foreach (var item in field.Value.EnumerateArray())
                            lines.Add(item.GetString() ?? "");
                    highlight[field.Name] = lines;
                }
            }
            double? knnDist = hit.TryGetProperty("_knn_dist", out var distEl) && distEl.TryGetDouble(out var d)
                ? d : null;
            hits.Add(new ManticoreHit<T>(
                hit.TryGetProperty("_id", out var idEl) ? idEl.GetInt64() : 0,
                hit.TryGetProperty("_score", out var scoreEl) && scoreEl.TryGetDouble(out var s) ? s : 0,
                source,
                highlight,
                knnDist));
        }

        return new ManticoreResultSet<T>
        {
            Total = total,
            TotalRelation = relation,
            Took = root.TryGetProperty("took", out var took) ? took.GetInt64() : 0,
            TimedOut = root.TryGetProperty("timed_out", out var timedOut) && timedOut.GetBoolean(),
            Hits = hits,
            Facets = root.TryGetProperty("facets", out var f) ? f.Clone() : default,
            Aggregations = root.TryGetProperty("aggregations", out var a) ? a.Clone() : default,
            Profile = root.TryGetProperty("profile", out var p) ? p.Clone() : default
        };
    }
}

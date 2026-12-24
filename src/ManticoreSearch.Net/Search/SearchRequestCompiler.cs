using System.Collections;
using System.Text.Json;

namespace Manticore.Search;

/// <summary>Compiles a flat <see cref="ManticoreSearchQuery"/> into a Manticore <c>/search</c> JSON body.</summary>
internal static class QueryCompiler
{
    internal static Dictionary<string, object?> BuildBody(string table, string? query, ManticoreSearchQuery? options)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(table);
        var opts = options ?? new ManticoreSearchQuery();
        var hasChat = opts.Chat is not null;
        var hasRawQuery = opts.RawQuery is not null;
        var knnBranches = opts.Knn.Select(BuildKnn).ToList();
        var boolQuery = hasRawQuery ? new Dictionary<string, object?>() : BuildBool(query, opts);
        object? queryNode = null;
        if (hasRawQuery) queryNode = ToObject(opts.RawQuery!);
        else if (boolQuery.Count > 0) queryNode = new Dictionary<string, object?> { ["bool"] = boolQuery };
        var hasQuery = queryNode is not null;
        var isRrf = opts.Rrf is not null ||
                    (opts.Options.TryGetValue("fusion_method", out var fusion) && AsString(fusion) == "rrf");

        if (hasChat && (opts.Hybrid is not null || knnBranches.Count > 0 || hasQuery))
            throw new InvalidOperationException("Chat search cannot be combined with hybrid, KNN or other queries.");
        if (opts.Hybrid is not null && knnBranches.Count > 0)
            throw new InvalidOperationException("Hybrid search cannot be combined with KNN search.");
        if (knnBranches.Count > 1 && !isRrf)
            throw new InvalidOperationException("Multiple KNN searches require RRF fusion.");

        var body = new Dictionary<string, object?> { ["table"] = table };

        if (knnBranches.Count > 0)
        {
            if (!isRrf && hasQuery)
                foreach (var knn in knnBranches)
                    knn["filter"] = queryNode!;

            body["knn"] = isRrf ? knnBranches : knnBranches[0];
            if (isRrf && hasQuery)
                body["query"] = queryNode!;
        }
        else if (hasQuery)
            body["query"] = queryNode!;
        else if (!hasChat) body["query"] = new Dictionary<string, object?> { ["match_all"] = new { } };

        if (hasChat) body.Remove("table");
        if (opts.Hybrid is not null) body["hybrid"] = BuildHybrid(opts.Hybrid);
        if (opts.Chat is not null) body["chat"] = BuildChat(opts.Chat);
        if (opts.Sort.Count > 0) body["sort"] = opts.Sort.Select(ParseSort).ToList();
        if (opts.Limit.HasValue) body["limit"] = opts.Limit.Value;
        if (opts.Offset.HasValue) body["offset"] = opts.Offset.Value;
        if (opts.MaxMatches.HasValue) body["max_matches"] = opts.MaxMatches.Value;
        if (opts.Source is not null) body["_source"] = ToObject(opts.Source);
        if (opts.TrackScores.HasValue) body["track_scores"] = opts.TrackScores.Value;
        if (opts.StripBadUtf8.HasValue) body["strip_bad_utf8"] = opts.StripBadUtf8.Value;
        if (opts.Profile) body["profile"] = true;
        if (opts.FacetFilterMode is not null) body["facet_filter_mode"] = opts.FacetFilterMode;

        if (opts.Highlight.Count > 0)
        {
            var fields = new Dictionary<string, object>();
            foreach (var f in opts.Highlight) fields[f] = new { };
            var hl = new Dictionary<string, object?> { ["fields"] = fields };
            if (opts.HighlightSettings is not null)
                foreach (var prop in ToObject(opts.HighlightSettings).EnumerateObject())
                    hl[prop.Name] = prop.Value.Clone();
            body["highlight"] = hl;
        }

        if (opts.Join.Count > 0)
        {
            var joins = new List<Dictionary<string, object?>>();
            foreach (var j in opts.Join)
            {
                var left = new Dictionary<string, object> { ["field"] = j.LeftField };
                if (j.LeftFieldType is not null) left["type"] = j.LeftFieldType;
                var join = new Dictionary<string, object?>
                {
                    ["type"] = j.Type,
                    ["table"] = j.Table,
                    ["main_table"] = table,
                    ["on"] = new[]
                    {
                        new Dictionary<string, object>
                        {
                            ["left"] = left,
                            ["operator"] = "eq",
                            ["right"] = new Dictionary<string, object> { ["field"] = j.RightField, ["table"] = j.Table }
                        }
                    }
                };
                if (j.Query is not null) join["query"] = j.Query;
                joins.Add(join);
            }
            body["join"] = joins;
        }

        if (opts.ScriptFields.Count > 0) body["script_fields"] = ToObject(opts.ScriptFields);
        if (opts.Expressions is not null) body["expressions"] = ToObject(opts.Expressions);
        if (opts.Aggregations.Count > 0) body["aggs"] = ToObject(opts.Aggregations);
        if (opts.Options.Count > 0) body["options"] = ToObject(opts.Options);

        if (opts.Rrf is not null)
        {
            body.TryGetValue("options", out var existing);
            var bodyOptions = existing is Dictionary<string, object?> dict
                ? dict
                : new Dictionary<string, object?>();
            if (existing is JsonElement { ValueKind: JsonValueKind.Object } optionsEl)
                foreach (var prop in optionsEl.EnumerateObject())
                    bodyOptions[prop.Name] = prop.Value.Clone();
            bodyOptions["fusion_method"] = "rrf";
            if (opts.Rrf.Options is not null)
                foreach (var (key, value) in opts.Rrf.Options)
                    bodyOptions[key] = value is JsonElement el ? el : ToObject(value);
            body["options"] = bodyOptions;
        }

        if (opts.Extra.Count > 0)
            foreach (var (key, value) in opts.Extra)
                body[key] = value is null ? null : ToObject(value);

        return body;
    }

    private static Dictionary<string, object?> BuildBool(string? queryArg, ManticoreSearchQuery opts)
    {
        var text = queryArg ?? opts.Query;
        return string.IsNullOrWhiteSpace(text)
            ? new Dictionary<string, object?>()
            : new Dictionary<string, object?>
            {
                ["must"] = new List<object> { new Dictionary<string, object?> { ["query_string"] = text } }
            };
    }

    /// <summary>Parses <c>"field:desc"</c>, <c>"field:asc"</c> or plain <c>"field"</c>.</summary>
    private static Dictionary<string, object> ParseSort(string spec)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(spec);
        var parts = spec.Split(':');
        var field = parts[0].Trim();
        if (field.Length == 0)
            throw new FormatException("Sort field cannot be empty.");
        if (parts.Length == 1) return new Dictionary<string, object> { [field] = "asc" };
        var direction = parts[1].Trim();
        if (direction.Equals("desc", StringComparison.OrdinalIgnoreCase))
            direction = "desc";
        else if (direction.Equals("asc", StringComparison.OrdinalIgnoreCase))
            direction = "asc";
        else
            return new Dictionary<string, object>
            {
                [field] = new Dictionary<string, string> { ["order"] = "asc", ["mode"] = direction }
            };
        return new Dictionary<string, object>
        {
            [field] = parts.Length > 2
                ? new Dictionary<string, string> { ["order"] = direction, ["mode"] = parts[2].Trim() }
                : direction
        };
    }

    private static Dictionary<string, object?> BuildKnn(KnnQuery q)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(q.Field);
        var key = q.Target switch
        {
            int or long => "doc_id",
            string => "query",
            IEnumerable => "query_vector",
            _ => throw new ArgumentException("KNN target must be a doc id, query string or numeric vector.", nameof(q))
        };
        var knn = new Dictionary<string, object?> { ["field"] = q.Field, [key] = ToObject(q.Target), ["k"] = q.K };
        if (q.Options is not null)
            foreach (var (name, value) in q.Options)
                knn[name] = ToObject(value);
        return knn;
    }

    private static Dictionary<string, object?> BuildHybrid(HybridQuery q)
    {
        var hybrid = new Dictionary<string, object?> { ["query"] = q.Query };
        if (q.Field is not null) hybrid["field"] = q.Field;
        return hybrid;
    }

    private static Dictionary<string, object?> BuildChat(ChatQuery q)
    {
        var chat = new Dictionary<string, object?>
        {
            ["query"] = q.Query,
            ["table"] = q.Table,
            ["model_name"] = q.ModelName
        };
        if (q.ConversationUuid is not null) chat["conversation_uuid"] = q.ConversationUuid;
        if (q.VectorField is not null) chat["vector_field"] = q.VectorField;
        return chat;
    }

    private static JsonElement ToObject(object value)
        => value is JsonElement el ? el : JsonSerializer.SerializeToElement(value, ManticoreClient.JsonOptions);

    private static string? AsString(object? value) => value switch
    {
        string s => s,
        JsonElement { ValueKind: JsonValueKind.String } el => el.GetString(),
        _ => null
    };
}

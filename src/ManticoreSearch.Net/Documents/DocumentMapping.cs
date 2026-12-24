using System.Text.Json;
using Manticore.Models;

namespace Manticore.Documents;

internal static class DocumentMapping
{
    /// <summary>Splits the <c>id</c> field from the document body expected by <c>/insert</c> and <c>/bulk</c>.</summary>
    internal static (long Id, Dictionary<string, object?> Fields) ExtractDocument(object document)
    {
        ArgumentNullException.ThrowIfNull(document);
        var element = JsonSerializer.SerializeToElement(document, ManticoreClient.JsonOptions);
        if (element.ValueKind != JsonValueKind.Object)
            throw new ArgumentException("Document must serialize to a JSON object.", nameof(document));

        var fields = new Dictionary<string, object?>();
        long id = 0;
        foreach (var prop in element.EnumerateObject())
        {
            if (prop.Name.Equals("id", StringComparison.OrdinalIgnoreCase))
            {
                if (prop.Value.ValueKind == JsonValueKind.Number && prop.Value.TryGetInt64(out var parsed))
                    id = parsed;
                continue;
            }
            fields[prop.Name] = prop.Value.Clone();
        }
        return (id, fields);
    }
}

using System.Text.Json;

namespace Manticore.Utility;

/// <summary>Auxiliary endpoints: suggest, keywords, autocomplete, explain and tokenization.</summary>
public interface IUtilityOperations
{
    Task<JsonDocument> SuggestAsync(string table, string query,
        IReadOnlyDictionary<string, object>? options = null, CancellationToken ct = default);

    Task<JsonDocument> QSuggestAsync(string table, string query,
        IReadOnlyDictionary<string, object>? options = null, CancellationToken ct = default);

    Task<JsonDocument> KeywordsAsync(string table, string query,
        IReadOnlyDictionary<string, object>? options = null, CancellationToken ct = default);

    Task<JsonDocument> AutocompleteAsync(object body, CancellationToken ct = default);
    Task<JsonDocument> ExplainQueryAsync(string table, string query, CancellationToken ct = default);
    Task<JsonDocument> TokenAsync(object body, CancellationToken ct = default);
}

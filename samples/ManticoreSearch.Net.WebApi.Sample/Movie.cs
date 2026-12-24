using System.Text.Json.Serialization;

public sealed record Movie(
    [property: JsonPropertyName("id")] long Id,
    [property: JsonPropertyName("title")] string Title,
    [property: JsonPropertyName("_year")] int Year,
    [property: JsonPropertyName("rating")] double Rating);

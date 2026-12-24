using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using Manticore.Sql;
using Manticore.Models;

namespace Manticore.Admin;

public sealed class AdminOperations : IAdminOperations
{
    internal IManticoreTransport Transport { get; }
    internal AdminOperations(IManticoreTransport transport) => Transport = transport;

    private Task<JsonDocument> SqlAsync(string sql, CancellationToken ct)
        => Transport.SendAsync(HttpMethod.Post, "/sql?mode=raw", sql, plainText: true, ct: ct);

    public async Task CreateTableAsync<T>(string table, bool ifNotExists = true, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(table);
        var columns = new List<string> { "id bigint" };
        foreach (var prop in typeof(T).GetProperties())
        {
            if (!prop.CanRead || prop.GetCustomAttribute<JsonIgnoreAttribute>() is not null) continue;
            var col = prop.GetCustomAttribute<ManticoreColumnAttribute>();
            var colName = col?.Name
                ?? prop.GetCustomAttribute<JsonPropertyNameAttribute>()?.Name
                ?? JsonNamingPolicy.CamelCase.ConvertName(prop.Name);
            if (colName.Equals("id", StringComparison.OrdinalIgnoreCase)) continue;
            columns.Add($"{SqlIdentifier.Escape(colName)} {col?.Type ?? InferColumnType(prop.PropertyType)}");
        }

        using var _ = await SqlAsync(
            $"CREATE TABLE {(ifNotExists ? "IF NOT EXISTS " : "")}{SqlIdentifier.Escape(table)} ({string.Join(", ", columns)})", ct);
    }

    public Task<JsonDocument> DescribeAsync(string table, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(table);
        return SqlAsync($"DESCRIBE {SqlIdentifier.Escape(table)}", ct);
    }

    public async Task DropAsync(string table, bool ifExists = true, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(table);
        using var _ = await SqlAsync(
            $"DROP TABLE {(ifExists ? "IF EXISTS " : "")}{SqlIdentifier.Escape(table)}", ct);
    }

    public async Task TruncateAsync(string table, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(table);
        using var _ = await SqlAsync($"TRUNCATE TABLE {SqlIdentifier.Escape(table)}", ct);
    }

    public Task<JsonDocument> ShowTablesAsync(CancellationToken ct = default)
        => SqlAsync("SHOW TABLES", ct);

    public async Task<string> GetVersionAsync(CancellationToken ct = default)
    {
        using var doc = await SqlAsync("SELECT VERSION()", ct);
        var root = doc.RootElement;
        var obj = root.ValueKind == JsonValueKind.Array && root.GetArrayLength() > 0 ? root[0] : root;
        if (obj.ValueKind == JsonValueKind.Object &&
            obj.TryGetProperty("data", out var data) && data.GetArrayLength() > 0)
        {
            var row = data[0];
            foreach (var key in new[] { "version()", "version" })
                if (row.TryGetProperty(key, out var version))
                    return version.GetString() ?? "";
        }
        return root.ToString();
    }

    public Task<JsonDocument> StatusAsync(string table, string? pattern = null, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(table);
        return SqlAsync($"SHOW TABLE {SqlIdentifier.Escape(table)} STATUS" +
            (pattern is null ? "" : $" LIKE {SqlLiteral.Format(pattern)}"), ct);
    }

    public Task<JsonDocument> SettingsAsync(string table, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(table);
        return SqlAsync($"SHOW TABLE {SqlIdentifier.Escape(table)} SETTINGS", ct);
    }

    public async Task OptimizeAsync(string table, bool sync = false, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(table);
        using var _ = await SqlAsync($"OPTIMIZE TABLE {SqlIdentifier.Escape(table)}" +
            (sync ? " OPTION sync='1'" : ""), ct);
    }

    public async Task FlushRamChunkAsync(string table, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(table);
        using var _ = await SqlAsync($"FLUSH RAMCHUNK {SqlIdentifier.Escape(table)}", ct);
    }

    public async Task FlushRtTableAsync(string table, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(table);
        using var _ = await SqlAsync($"FLUSH TABLE {SqlIdentifier.Escape(table)}", ct);
    }

    public async Task AlterAddColumnAsync(string table, string column, string type,
        string? options = null, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(table);
        var def = $"{SqlIdentifier.Escape(column)} {type}" + (options is null ? "" : $" {options}");
        using var _ = await SqlAsync($"ALTER TABLE {SqlIdentifier.Escape(table)} ADD COLUMN {def}", ct);
    }

    public async Task AlterDropColumnAsync(string table, string column, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(table);
        using var _ = await SqlAsync(
            $"ALTER TABLE {SqlIdentifier.Escape(table)} DROP COLUMN {SqlIdentifier.Escape(column)}", ct);
    }

    public async Task ImportAsync(string table, string path, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(table);
        using var _ = await SqlAsync(
            $"IMPORT TABLE {SqlIdentifier.Escape(table)} FROM {SqlLiteral.Format(path)}", ct);
    }

    private static string InferColumnType(Type type)
    {
        var t = Nullable.GetUnderlyingType(type) ?? type;
        if (t == typeof(string)) return "text";
        if (t == typeof(bool)) return "bool";
        if (t == typeof(float) || t == typeof(double) || t == typeof(decimal)) return "float";
        if (t == typeof(DateTime) || t == typeof(DateTimeOffset)) return "timestamp";
        if (t.IsPrimitive || t.IsEnum) return "integer";
        return "json";
    }
}

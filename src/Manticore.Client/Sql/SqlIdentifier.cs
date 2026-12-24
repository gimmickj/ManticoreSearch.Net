namespace Manticore.Sql;

/// <summary>
/// Escapes table and column names for backtick-quoted Manticore SQL identifiers.
/// </summary>
internal static class SqlIdentifier
{
    internal static string Escape(string identifier)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(identifier);
        return "`" + identifier.Replace("`", "``") + "`";
    }
}

using System.Globalization;

namespace Manticore.Sql;

/// <summary>
/// Formats CLR values as Manticore SQL literals, using invariant numeric formatting.
/// </summary>
internal static class SqlLiteral
{
    internal static string Format(object? value) => value switch
    {
        null => "NULL",
        string s => "'" + s.Replace("\\", "\\\\").Replace("'", "\\'") + "'",
        bool b => b ? "1" : "0",
        IFormattable f => f.ToString(null, CultureInfo.InvariantCulture),
        _ => "'" + (value.ToString() ?? "").Replace("\\", "\\\\").Replace("'", "\\'") + "'"
    };
}

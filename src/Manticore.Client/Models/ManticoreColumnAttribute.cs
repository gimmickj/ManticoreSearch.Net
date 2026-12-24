namespace Manticore.Models;

/// <summary>Overrides the inferred column type or name when creating a table from a CLR type.</summary>
[AttributeUsage(AttributeTargets.Property)]
public sealed class ManticoreColumnAttribute : Attribute
{
    public ManticoreColumnAttribute(string type) => Type = type;

    public string Type { get; }
    public string? Name { get; set; }
}
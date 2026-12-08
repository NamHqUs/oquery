#pragma warning disable IDE0130
namespace OQuery;
#pragma warning restore IDE0130

public sealed record Field
{
    public Field()
    {
        Name = string.Empty;
    }

    public Field(
        string Name,
        string? DbColumn = null,
        DataType DataType = DataType.String,
        bool IsRawSql = false)
    {
        this.Name = Name;
        this.DbColumn = DbColumn;
        this.DataType = DataType;
        this.IsRawSql = IsRawSql;
    }

    public string Name { get; init; }
    public string? DbColumn { get; init; }
    public DataType DataType { get; init; }
    public bool IsRawSql { get; init; }

    public bool IsRequired { get; init; } = false;
    public bool IsNullable { get; init; } = false;
    public bool IsPrimaryKey { get; init; } = false;
    public object? DefaultValue { get; init; } = null;
    public bool HasDefault { get; init; } = false;
    public bool IsIdentity { get; init; } = false;
    public NumericKind NumericKind { get; init; } = NumericKind.None;
}

public enum DataType
{
    String = 0,
    Number,
    Datetime,
    Boolean,
}

/// <summary>Refines <see cref="DataType.Number"/> so clients can validate integers separately from decimals and floats.</summary>
public enum NumericKind
{
    None = 0,
    Integer,
    Decimal,
    Float,
}

namespace XSpecification.Core;

public class StringFilter : NullableFilterBase, ICloneable
{
    public StringFilter(string value)
    {
        Value = value;
    }

    public StringFilter()
    {
    }

    /// <summary>
    ///     Indicates that filtering must be inverted, eg != "someValue"
    /// </summary>
    public bool IsInverted { get; set; }

    public bool Contains { get; set; }

    public bool StartsWith { get; set; }

    public bool EndsWith { get; set; }

    /// <summary>
    ///     The value to use in filtering
    /// </summary>
    public string? Value { get; set; }

    public static implicit operator StringFilter(string value)
    {
        return new StringFilter(value);
    }

    public StringFilter Clone()
    {
        return new StringFilter
        {
            IsNotNull = IsNotNull,
            IsNull = IsNull,
            Value = Value,
            Contains = Contains,
            EndsWith = EndsWith,
            StartsWith = StartsWith,
            IsInverted = IsInverted,
        };
    }

    /// <summary>
    ///     Checks if the filter has some filtering rules
    /// </summary>
    public bool HasValue()
    {
        return HasNullCheck || !IsEmpty();
    }

    /// <summary>
    ///     Checks if the filter contains a string value
    /// </summary>
    public bool IsEmpty()
    {
        return string.IsNullOrEmpty(Value);
    }

    public void Reset()
    {
        ResetNullChecks();
        Value = null;
        Contains = false;
        EndsWith = false;
        StartsWith = false;
        IsInverted = false;
    }

    object ICloneable.Clone()
    {
        return Clone();
    }

    public override string ToString()
    {
        return !HasValue()
            ? "Empty"
            : $"{nameof(IsInverted)}: {IsInverted}, {nameof(Contains)}: {Contains}, {nameof(StartsWith)}: {StartsWith}, {nameof(EndsWith)}: {EndsWith}, {nameof(IsNotNull)}: {IsNotNull}, {nameof(IsNull)}: {IsNull}, {nameof(Value)}: {Value}";
    }
}

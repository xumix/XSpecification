using System.Text.Json.Serialization;

namespace XSpecification.Core;

public class RangeFilter<T> : NullableFilterBase, ICloneable, IRangeFilter
    where T : struct
{
    [JsonIgnore]
    public Type ElementType => typeof(T);

    /// <summary>
    ///  Range end, inclusive
    /// </summary>
    public virtual T? End { get; set; }

    /// <summary>
    ///  Indicates the range is exclusive
    /// </summary>
    public bool IsExclusive { get; set; }

    /// <summary>
    ///     Range start, inclusive
    /// </summary>
    public T? Start { get; set; }

    /// <summary>
    /// If set the start value is used as constant value instead of range
    /// </summary>
    public bool UseStartAsEquals { get; set; }

    object? IRangeFilter.End
    {
        get => End;
        set => End = (T?)value;
    }

    object? IRangeFilter.Start
    {
        get => Start;
        set => Start = (T?)value;
    }

    public object Clone()
    {
        return new RangeFilter<T>
        {
            Start = Start,
            End = End,
            IsExclusive = IsExclusive,
            IsNotNull = IsNotNull,
            IsNull = IsNull,
            UseStartAsEquals = UseStartAsEquals,
        };
    }

    /// <summary>
    ///     Checks if the filter has some filtering rules
    /// </summary>
    public bool HasValue()
    {
        return Start.HasValue || End.HasValue || HasNullCheck;
    }

    /// <summary>
    ///     Resets the filter to its default (empty) state.
    /// </summary>
    public void Reset()
    {
        Start = null;
        End = null;
        IsExclusive = false;
        ResetNullChecks();
        UseStartAsEquals = false;
    }

    public override string ToString()
    {
        return
            !HasValue()
                ? "Empty"
                : $"Start: {Start}, End: {End}, IsExclusive: {IsExclusive}, UseStartAsEquals: {UseStartAsEquals}, IsNull: {IsNull}, IsNotNull: {IsNotNull}, HasValue: {HasValue()}";
    }
}

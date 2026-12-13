namespace XSpecification.Core;

/// <summary>
///     Base class for filters supporting mutually exclusive <see cref="IsNull" /> and <see cref="IsNotNull" /> checks.
/// </summary>
public abstract class NullableFilterBase : INullableFilter
{
    private bool _isNotNull;
    private bool _isNull;

    /// <summary>
    ///     Indicates that filtering must check model field for non-null value
    /// </summary>
    public bool IsNotNull
    {
        get => _isNotNull;

        set
        {
            _isNotNull = value;
            if (_isNotNull)
            {
                _isNull = false;
            }
        }
    }

    /// <summary>
    ///     Indicates that filtering must check model field for null
    /// </summary>
    public bool IsNull
    {
        get => _isNull;

        set
        {
            _isNull = value;
            if (_isNull)
            {
                _isNotNull = false;
            }
        }
    }

    /// <summary>
    ///     Returns <see langword="true" /> when either <see cref="IsNull" /> or <see cref="IsNotNull" /> is set.
    /// </summary>
    protected bool HasNullCheck => IsNull || IsNotNull;

    /// <summary>
    ///     Resets both <see cref="IsNull" /> and <see cref="IsNotNull" /> to <see langword="false" />.
    /// </summary>
    protected void ResetNullChecks()
    {
        _isNull = false;
        _isNotNull = false;
    }
}

using FluentAssertions;

using NUnit.Framework;

using XSpecification.Core;

namespace XSpecification.Core.Tests;

[TestFixture]
public class RangeFilterTests
{
    [Test]
    public void DefaultState_HasExpectedDefaults()
    {
        var filter = new RangeFilter<int>();

        filter.ElementType.Should().Be(typeof(int));
        filter.Start.Should().BeNull();
        filter.End.Should().BeNull();
        filter.IsExclusive.Should().BeFalse();
        filter.UseStartAsEquals.Should().BeFalse();
        filter.IsNull.Should().BeFalse();
        filter.IsNotNull.Should().BeFalse();
        filter.HasValue().Should().BeFalse();
    }

    [Test]
    public void ExplicitInterfaceStartAndEnd_GetAndSetValues()
    {
        IRangeFilter filter = new RangeFilter<int>();

        filter.Start = 10;
        filter.End = 20;

        filter.Start.Should().Be(10);
        filter.End.Should().Be(20);
        ((RangeFilter<int>)filter).Start.Should().Be(10);
        ((RangeFilter<int>)filter).End.Should().Be(20);
    }

    [Test]
    public void IsNull_And_IsNotNull_AreMutuallyExclusiveWhenSetTrue()
    {
        var filter = new RangeFilter<int>();

        filter.IsNull = true;
        filter.IsNull.Should().BeTrue();
        filter.IsNotNull.Should().BeFalse();

        filter.IsNotNull = true;
        filter.IsNotNull.Should().BeTrue();
        filter.IsNull.Should().BeFalse();

        filter.IsNull = false;
        filter.IsNotNull.Should().BeTrue();

        filter.IsNotNull = false;
        filter.IsNotNull.Should().BeFalse();
    }

    [Test]
    public void HasValue_ReflectsStartEndIsNullAndIsNotNull()
    {
        new RangeFilter<int>().HasValue().Should().BeFalse();
        new RangeFilter<int> { Start = 1 }.HasValue().Should().BeTrue();
        new RangeFilter<int> { End = 5 }.HasValue().Should().BeTrue();
        new RangeFilter<int> { IsNull = true }.HasValue().Should().BeTrue();
        new RangeFilter<int> { IsNotNull = true }.HasValue().Should().BeTrue();
    }

    [Test]
    public void Clone_CopiesFieldsExceptIsExclusive()
    {
        // Characterization: RangeFilter<T>.Clone() does NOT copy IsExclusive.
        var original = new RangeFilter<int>
        {
            Start = 1,
            End = 10,
            IsNotNull = true,
            UseStartAsEquals = true,
            IsExclusive = true,
        };

        var clone = (RangeFilter<int>)original.Clone();

        clone.Should().NotBeSameAs(original);
        clone.Start.Should().Be(1);
        clone.End.Should().Be(10);
        clone.IsNotNull.Should().BeTrue();
        clone.IsNull.Should().BeFalse();
        clone.UseStartAsEquals.Should().BeTrue();
        clone.IsExclusive.Should().BeFalse();
    }

    [Test]
    public void Reset_ClearsFieldsExceptIsExclusive()
    {
        // Characterization: RangeFilter<T>.Reset() does NOT reset IsExclusive.
        var filter = new RangeFilter<int>
        {
            Start = 1,
            End = 10,
            IsNull = true,
            UseStartAsEquals = true,
            IsExclusive = true,
        };

        filter.Reset();

        filter.Start.Should().BeNull();
        filter.End.Should().BeNull();
        filter.IsNull.Should().BeFalse();
        filter.IsNotNull.Should().BeFalse();
        filter.UseStartAsEquals.Should().BeFalse();
        filter.IsExclusive.Should().BeTrue();
    }

    [Test]
    public void ToString_ReturnsEmptyOrFormattedSummary()
    {
        new RangeFilter<int>().ToString().Should().Be("Empty");

        var filter = new RangeFilter<int>
        {
            Start = 2,
            End = 8,
            UseStartAsEquals = true,
        };

        filter.ToString().Should().Be(
            "Start: 2, End: 8, UseStartAsEquals: True, IsNull: False, IsNotNull: False, HasValue: True");
    }
}

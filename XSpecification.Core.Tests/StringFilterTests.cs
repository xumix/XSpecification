using FluentAssertions;

using NUnit.Framework;

using XSpecification.Core;

namespace XSpecification.Core.Tests;

[TestFixture]
public class StringFilterTests
{
    [Test]
    public void ConstructorsAndImplicitConversion_SetExpectedState()
    {
        var empty = new StringFilter();
        empty.Value.Should().BeNull();
        empty.IsEmpty().Should().BeTrue();
        empty.HasValue().Should().BeFalse();

        var withValue = new StringFilter("abc");
        withValue.Value.Should().Be("abc");
        withValue.IsEmpty().Should().BeFalse();
        withValue.HasValue().Should().BeTrue();

        StringFilter implicitFilter = "xyz";
        implicitFilter.Value.Should().Be("xyz");
        implicitFilter.HasValue().Should().BeTrue();

        var emptyString = new StringFilter(string.Empty);
        emptyString.IsEmpty().Should().BeTrue();
        emptyString.HasValue().Should().BeFalse();
    }

    [Test]
    public void IsNull_And_IsNotNull_AreMutuallyExclusiveWhenSetTrue()
    {
        var filter = new StringFilter();

        filter.IsNull = true;
        filter.IsNull.Should().BeTrue();
        filter.IsNotNull.Should().BeFalse();
        filter.HasValue().Should().BeTrue();

        filter.IsNotNull = true;
        filter.IsNotNull.Should().BeTrue();
        filter.IsNull.Should().BeFalse();
        filter.HasValue().Should().BeTrue();

        filter.IsNull = false;
        filter.IsNotNull.Should().BeTrue();

        filter.IsNotNull = false;
        filter.IsNotNull.Should().BeFalse();
        filter.HasValue().Should().BeFalse();
    }

    [Test]
    public void Clone_CopiesAllProperties()
    {
        var original = new StringFilter("hello")
        {
            Contains = true,
            StartsWith = true,
            EndsWith = true,
            IsInverted = true,
            IsNotNull = true,
        };

        var typedClone = original.Clone();
        var ifaceClone = (StringFilter)((ICloneable)original).Clone();

        foreach (var clone in new[] { typedClone, ifaceClone })
        {
            clone.Should().NotBeSameAs(original);
            clone.Value.Should().Be("hello");
            clone.Contains.Should().BeTrue();
            clone.StartsWith.Should().BeTrue();
            clone.EndsWith.Should().BeTrue();
            clone.IsInverted.Should().BeTrue();
            clone.IsNotNull.Should().BeTrue();
            clone.IsNull.Should().BeFalse();
        }
    }

    [Test]
    public void Reset_ClearsAllProperties()
    {
        var filter = new StringFilter("hello")
        {
            Contains = true,
            StartsWith = true,
            EndsWith = true,
            IsInverted = true,
            IsNull = true,
        };

        filter.Reset();

        filter.Value.Should().BeNull();
        filter.Contains.Should().BeFalse();
        filter.StartsWith.Should().BeFalse();
        filter.EndsWith.Should().BeFalse();
        filter.IsInverted.Should().BeFalse();
        filter.IsNull.Should().BeFalse();
        filter.IsNotNull.Should().BeFalse();
        filter.HasValue().Should().BeFalse();
    }

    [Test]
    public void ToString_ReturnsEmptyOrFormattedSummary()
    {
        new StringFilter().ToString().Should().Be("Empty");

        var filter = new StringFilter("val")
        {
            Contains = true,
            IsInverted = true,
        };

        filter.ToString().Should().Be(
            "IsInverted: True, Contains: True, StartsWith: False, EndsWith: False, IsNotNull: False, IsNull: False, Value: val");
    }
}

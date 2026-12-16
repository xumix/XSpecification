using FluentAssertions;

using NUnit.Framework;

namespace XSpecification.Core.Tests;

[TestFixture]
public class BoolFilterTests
{
    [Test]
    public void DefaultState_HasExpectedDefaults()
    {
        var filter = new BoolFilter();

        filter.Value.Should().BeNull();
        filter.IsNull.Should().BeFalse();
        filter.IsNotNull.Should().BeFalse();
        filter.HasValue().Should().BeFalse();
    }

    [Test]
    public void ImplicitConversion_CreatesFilterWithBooleanValue()
    {
        BoolFilter trueFilter = true;
        BoolFilter falseFilter = false;

        trueFilter.Value.Should().BeTrue();
        trueFilter.HasValue().Should().BeTrue();

        falseFilter.Value.Should().BeFalse();
        falseFilter.HasValue().Should().BeTrue();
    }

    [Test]
    public void IsNull_And_IsNotNull_AreMutuallyExclusiveWhenSetTrue()
    {
        var filter = new BoolFilter();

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
        filter.IsNull.Should().BeFalse();
        filter.IsNotNull.Should().BeFalse();
        filter.HasValue().Should().BeFalse();
    }

    [Test]
    public void HasValue_ReflectsValueAndNullChecks()
    {
        new BoolFilter().HasValue().Should().BeFalse();
        new BoolFilter { Value = true }.HasValue().Should().BeTrue();
        new BoolFilter { Value = false }.HasValue().Should().BeTrue();
        new BoolFilter { IsNull = true }.HasValue().Should().BeTrue();
        new BoolFilter { IsNotNull = true }.HasValue().Should().BeTrue();
    }

    [Test]
    public void Reset_ClearsValueAndNullChecks()
    {
        var filter = new BoolFilter
        {
            Value = true,
            IsNull = true,
        };

        filter.Reset();

        filter.Value.Should().BeNull();
        filter.IsNull.Should().BeFalse();
        filter.IsNotNull.Should().BeFalse();
        filter.HasValue().Should().BeFalse();
    }

    [Test]
    public void Clone_AndICloneableClone_CopyAllProperties()
    {
        var original = new BoolFilter
        {
            Value = false,
            IsNotNull = true,
        };

        var directClone = (BoolFilter)original.Clone();
        var ifaceClone = (BoolFilter)((ICloneable)original).Clone();

        foreach (var clone in new[] { directClone, ifaceClone })
        {
            clone.Should().NotBeSameAs(original);
            clone.Value.Should().BeFalse();
            clone.IsNotNull.Should().BeTrue();
            clone.IsNull.Should().BeFalse();
        }
    }

    [Test]
    public void ToString_ReturnsEmptyOrFormattedSummary()
    {
        new BoolFilter().ToString().Should().Be("Empty");

        var filter = new BoolFilter
        {
            Value = true,
            IsNotNull = true,
        };

        filter.ToString().Should().Be("Value: True, IsNull: False, IsNotNull: True");
    }
}

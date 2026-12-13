using System;
using System.Collections;
using FluentAssertions;
using NUnit.Framework;
using XSpecification.Core;

namespace XSpecification.Linq.Tests;

[TestFixture]
public class CoreFilterPrimitivesTests
{
    [Test]
    public void ListFilter_Clone_DeepCopiesValues_And_PreservesIsInverted()
    {
        var original = new ListFilter<int>(1, 2) { IsInverted = true, IsNotNull = true };
        var clone = original.Clone();

        clone.IsInverted.Should().BeTrue();
        clone.IsNotNull.Should().BeTrue();
        clone.Values.Should().Equal(1, 2);

        clone.Add(3);
        original.Values.Should().Equal(1, 2);
    }

    [Test]
    public void ListFilter_Reset_ClearsIsInverted_NullFlags_And_Values()
    {
        var filter = new ListFilter<int>(1, 2) { IsInverted = true, IsNull = true };
        filter.Reset();

        filter.IsInverted.Should().BeFalse();
        filter.IsNull.Should().BeFalse();
        filter.IsNotNull.Should().BeFalse();
        filter.Values.Should().BeNull();
        filter.IsEmpty().Should().BeTrue();
        filter.HasValue().Should().BeFalse();
    }

    [Test]
    public void ListFilter_InterfaceValuesSetter_AcceptsArrays_And_UntypedEnumerable()
    {
        IListFilter filter = new ListFilter<int>();
        filter.Values = new[] { 10, 20 };
        ((ListFilter<int>)filter).Values.Should().Equal(10, 20);

        filter.Values = new ArrayList { 30, 40 };
        ((ListFilter<int>)filter).Values.Should().Equal(30, 40);

        filter.Values = null;
        filter.IsEmpty().Should().BeTrue();
    }

    [Test]
    public void ListFilter_Distinguishes_NullValues_From_ExplicitEmptyList()
    {
        var unset = new ListFilter<int>();
        unset.IsEmpty().Should().BeTrue();
        unset.HasValue().Should().BeFalse();

        var explicitEmpty = new ListFilter<int>(Array.Empty<int>());
        explicitEmpty.IsEmpty().Should().BeFalse();
        explicitEmpty.Count.Should().Be(0);
        explicitEmpty.HasValue().Should().BeTrue();
    }

    [Test]
    public void RangeFilter_Clone_Reset_And_ToString_IncludeIsExclusive()
    {
        var original = new RangeFilter<int> { Start = 1, End = 10, IsExclusive = true, UseStartAsEquals = true, IsNotNull = true };
        var clone = (RangeFilter<int>)original.Clone();

        clone.IsExclusive.Should().BeTrue();
        clone.Start.Should().Be(1);
        clone.End.Should().Be(10);
        clone.UseStartAsEquals.Should().BeTrue();
        clone.IsNotNull.Should().BeTrue();
        original.ToString().Should().Contain("IsExclusive: True");

        original.Reset();
        original.IsExclusive.Should().BeFalse();
        original.Start.Should().BeNull();
        original.End.Should().BeNull();
        original.HasValue().Should().BeFalse();
    }

    [Test]
    public void AllNullableFilters_Inherit_NullableFilterBase_And_EnforceMutualExclusion()
    {
        INullableFilter[] filters = [new BoolFilter(), new StringFilter(), new ListFilter<int>(), new RangeFilter<int>()];
        foreach (var filter in filters)
        {
            filter.Should().BeAssignableTo<NullableFilterBase>();
            filter.IsNull = true;
            filter.IsNull.Should().BeTrue();
            filter.IsNotNull.Should().BeFalse();

            filter.IsNotNull = true;
            filter.IsNotNull.Should().BeTrue();
            filter.IsNull.Should().BeFalse();
        }
    }
}

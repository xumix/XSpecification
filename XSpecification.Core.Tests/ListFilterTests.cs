using System.Collections;

using FluentAssertions;

using NUnit.Framework;

namespace XSpecification.Core.Tests;

[TestFixture]
public class ListFilterTests
{
    [Test]
    public void DefaultConstructor_InitializesEmptyState()
    {
        var filter = new ListFilter<int>();

        filter.ElementType.Should().Be(typeof(int));
        filter.Values.Should().BeNull();
        filter.Count.Should().Be(0);
        filter.IsInverted.Should().BeFalse();
        filter.IsNull.Should().BeFalse();
        filter.IsNotNull.Should().BeFalse();
        filter.IsEmpty().Should().BeTrue();
        filter.HasValue().Should().BeFalse();
    }

    [Test]
    public void ParamsConstructor_CopiesValues()
    {
        var filter = new ListFilter<int>(1, 2, 3);

        filter.Values.Should().Equal(1, 2, 3);
        filter.Count.Should().Be(3);
        filter.IsEmpty().Should().BeFalse();
        filter.HasValue().Should().BeTrue();
    }

    [Test]
    public void ParamsConstructor_WithNullArray_KeepsValuesNull()
    {
        var filter = new ListFilter<int>((int[]?)null);

        filter.Values.Should().BeNull();
        filter.Count.Should().Be(0);
        filter.IsEmpty().Should().BeTrue();
        filter.HasValue().Should().BeFalse();
    }

    [Test]
    public void EnumerableConstructor_WithEmptyCollection_IsNotEmptyAndHasValue()
    {
        // By design: IsEmpty() checks `Values == null`, so an empty non-null list reports IsEmpty() == false and HasValue() == true.
        var filter = new ListFilter<int>(Array.Empty<int>().AsEnumerable());

        filter.Values.Should().NotBeNull().And.BeEmpty();
        filter.Count.Should().Be(0);
        filter.IsEmpty().Should().BeFalse();
        filter.HasValue().Should().BeTrue();
    }

    [Test]
    public void ExplicitInterfaceValues_MakesDefensiveCopyAndSupportsNonGenericEnumerableAndNull()
    {
        IListFilter filter = new ListFilter<int>();
        var list = new List<int> { 10, 20 };

        filter.Values = list;

        filter.Values.Should().BeEquivalentTo(list);
        ((ListFilter<int>)filter).Values.Should().NotBeSameAs(list).And.BeEquivalentTo(list);

        list.Add(99);
        ((ListFilter<int>)filter).Values.Should().Equal(10, 20);

        filter.Values = new ArrayList { 30, 40 };
        ((ListFilter<int>)filter).Values.Should().Equal(30, 40);

        filter.Values = null;
        filter.Values.Should().BeNull();
        ((ListFilter<int>)filter).Values.Should().BeNull();
    }

    [Test]
    public void IsNull_And_IsNotNull_AreMutuallyExclusiveWhenSetTrue()
    {
        var filter = new ListFilter<int>();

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
    public void ImplicitOperators_ConvertSingleArrayAndList()
    {
        ListFilter<int> fromSingle = 42;
        ListFilter<int> fromArray = new[] { 1, 2 };
        ListFilter<int> fromNullArray = (int[]?)null;
        ListFilter<int> fromList = new List<int> { 3, 4 };
        ListFilter<int> fromNullList = (List<int>?)null;

        fromSingle.Values.Should().Equal(42);
        fromArray.Values.Should().Equal(1, 2);
        fromNullArray.Values.Should().BeNull();
        fromList.Values.Should().Equal(3, 4);
        fromNullList.Values.Should().BeNull();
    }

    [Test]
    public void Add_ThrowsOnNull_AndAppendsToLazyList()
    {
        var filter = new ListFilter<int>();

        var act = () => filter.Add(null!);
        act.Should().Throw<ArgumentNullException>();

        filter.Add(1, 2);
        filter.Add(3);

        filter.Values.Should().Equal(1, 2, 3);
    }

    [Test]
    public void Remove_ThrowsOnNull_KeepsNullWhenValuesNull_AndRemovesMatchingItems()
    {
        var filter = new ListFilter<int>();

        var act = () => filter.Remove(null!);
        act.Should().Throw<ArgumentNullException>();

        filter.Remove(99);
        filter.Values.Should().BeNull();
        filter.IsEmpty().Should().BeTrue();
        filter.HasValue().Should().BeFalse();

        filter.Add(1, 2, 3, 2);
        filter.Remove(2, 99);

        filter.Values.Should().Equal(1, 3, 2);
    }

    [Test]
    public void ClearValues_HandlesNullAndNonNullValues()
    {
        var empty = new ListFilter<int>();
        empty.ClearValues();
        empty.Values.Should().BeNull();

        var populated = new ListFilter<int>(1, 2);
        populated.ClearValues();
        populated.Values.Should().NotBeNull().And.BeEmpty();
    }

    [Test]
    public void Reset_ClearsNullFlagsValuesAndIsInverted()
    {
        var filter = new ListFilter<int>(1, 2)
        {
            IsNull = true,
            IsInverted = true,
        };

        filter.Reset();

        filter.Values.Should().BeNull();
        filter.IsNull.Should().BeFalse();
        filter.IsNotNull.Should().BeFalse();
        filter.IsInverted.Should().BeFalse();
    }

    [Test]
    public void Clone_CopiesAllFlagsAndDeepCopiesValuesList()
    {
        var original = new ListFilter<int>(1, 2)
        {
            IsNotNull = true,
            IsInverted = true,
        };

        var typedClone = original.Clone();
        var ifaceClone = (ListFilter<int>)((ICloneable)original).Clone();

        typedClone.Should().NotBeSameAs(original);
        typedClone.IsNotNull.Should().BeTrue();
        typedClone.IsNull.Should().BeFalse();
        typedClone.IsInverted.Should().BeTrue();
        typedClone.Values.Should().NotBeSameAs(original.Values).And.Equal(1, 2);

        typedClone.Values!.Add(99);
        original.Values.Should().Equal(1, 2);

        ifaceClone.IsNotNull.Should().BeTrue();
        ifaceClone.IsInverted.Should().BeTrue();
        ifaceClone.Values.Should().NotBeSameAs(original.Values).And.Equal(1, 2);

        var nullClone = new ListFilter<int>().Clone();
        nullClone.Values.Should().BeNull();
    }

    [Test]
    public void Enumerators_IterateEmptyWhenNull_AndElementsWhenPopulated()
    {
        var nullFilter = new ListFilter<int>();
        nullFilter.ToArray().Should().BeEmpty();
        CollectViaNonGenericEnumerator(nullFilter).Should().BeEmpty();

        var populated = new ListFilter<int>(5, 6);
        populated.ToArray().Should().Equal(5, 6);
        CollectViaNonGenericEnumerator(populated).Should().Equal(5, 6);
    }

    [Test]
    public void ToString_ReturnsEmptyOrFormattedSummary()
    {
        var empty = new ListFilter<int>();
        empty.ToString().Should().Be("Empty");

        var nullFlagOnly = new ListFilter<int> { IsNull = true };
        nullFlagOnly.ToString().Should().Be(
            "IsInverted: False, IsNull: True, IsNotNull: False, HasValue: True, Count: 0, Values: ");

        var populated = new ListFilter<int>(1, 2) { IsInverted = true };
        populated.ToString().Should().Be(
            "IsInverted: True, IsNull: False, IsNotNull: False, HasValue: True, Count: 2, Values: 1,2");
    }

    private static List<object?> CollectViaNonGenericEnumerator(IEnumerable source)
    {
        var items = new List<object?>();
        var enumerator = source.GetEnumerator();
        while (enumerator.MoveNext())
        {
            items.Add(enumerator.Current);
        }

        return items;
    }
}

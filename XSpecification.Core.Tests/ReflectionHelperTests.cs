using System.Collections;

using FluentAssertions;

using NUnit.Framework;

namespace XSpecification.Core.Tests;

[TestFixture]
public class ReflectionHelperTests
{
    private enum SampleEnum
    {
        None = 0,
        Active = 1,
    }

    private class BaseGeneric<T>
    {
    }

    private class DerivedGeneric : BaseGeneric<string>
    {
    }

    private sealed class DeepDerivedGeneric : DerivedGeneric
    {
    }

    private sealed class CustomList : List<decimal>
    {
    }

    private sealed class CustomFilter : IFilter
    {
    }

    private sealed class SampleTarget
    {
        public int FieldValue = 1;

        public int Id { get; set; }

        public string Name { get; set; } = string.Empty;

        public string Compute() => Name;
    }

    [Test]
    public void GetClosedOfOpenGeneric_ResolvesDirectDerivedAndNonMatchingTypes()
    {
        typeof(BaseGeneric<int>).GetClosedOfOpenGeneric(typeof(BaseGeneric<>))
            .Should().Be(typeof(BaseGeneric<int>));

        typeof(DeepDerivedGeneric).GetClosedOfOpenGeneric(typeof(BaseGeneric<>))
            .Should().Be(typeof(BaseGeneric<string>));

        typeof(string).GetClosedOfOpenGeneric(typeof(BaseGeneric<>)).Should().BeNull();
        typeof(object).GetClosedOfOpenGeneric(typeof(BaseGeneric<>)).Should().BeNull();
        ((Type?)null).GetClosedOfOpenGeneric(typeof(BaseGeneric<>)).Should().BeNull();
    }

    [Test]
    public void GetPropertyInfo_ResolvesPropertyAndBoxedValueType_AndThrowsOnInvalidInputs()
    {
        ReflectionHelper.GetPropertyInfo<SampleTarget, string>(x => x.Name)
            .Should().BeSameAs(typeof(SampleTarget).GetProperty(nameof(SampleTarget.Name)));

        ReflectionHelper.GetPropertyInfo<SampleTarget, object>(x => x.Id)
            .Should().BeSameAs(typeof(SampleTarget).GetProperty(nameof(SampleTarget.Id)));

        var nullAct = () => ReflectionHelper.GetPropertyInfo<SampleTarget, string>(null!);
        nullAct.Should().Throw<ArgumentNullException>();

        var fieldAct = () => ReflectionHelper.GetPropertyInfo<SampleTarget, int>(x => x.FieldValue);
        fieldAct.Should().Throw<InvalidCastException>().WithMessage("*is not a property*");

        var methodAct = () => ReflectionHelper.GetPropertyInfo<SampleTarget, string>(x => x.Compute());
        methodAct.Should().Throw<InvalidCastException>().WithMessage("*is not a property*");
    }

    [Test]
    public void GetMemberInfo_ResolvesPropertyFieldMethodAndUnary_AndThrowsOnConstant()
    {
        var target = new SampleTarget();

        target.GetMemberInfo(x => x.Name).Name.Should().Be(nameof(SampleTarget.Name));
        target.GetMemberInfo(x => x.FieldValue).Name.Should().Be(nameof(SampleTarget.FieldValue));
        target.GetMemberInfo(x => x.Compute()).Name.Should().Be(nameof(SampleTarget.Compute));
        target.GetMemberInfo<SampleTarget, object>(x => x.Id).Name.Should().Be(nameof(SampleTarget.Id));

        var invalidAct = () => target.GetMemberInfo(_ => 42);
        invalidAct.Should().Throw<ArgumentException>();
    }

    [Test]
    public void IsNullable_DetectsReferenceNullableAndNonNullableTypes()
    {
        typeof(string).IsNullable().Should().BeTrue();
        typeof(object).IsNullable().Should().BeTrue();
        typeof(int?).IsNullable().Should().BeTrue();
        typeof(DateTime?).IsNullable().Should().BeTrue();
        typeof(int).IsNullable().Should().BeFalse();
        typeof(DateTime).IsNullable().Should().BeFalse();
    }

    [Test]
    public void ToArray_HandlesNullAndCastsEnumerableToTypedArray()
    {
        ((IEnumerable?)null).ToArray(typeof(int)).Should().BeNull();

        IEnumerable source = new object[] { 1, 2, 3 };
        var intArray = source.ToArray(typeof(int));
        intArray.Should().BeOfType<int[]>();
        intArray.Cast<int>().Should().Equal(1, 2, 3);

        var nullableArray = source.ToArray(typeof(int?));
        nullableArray.Should().BeOfType<int?[]>();
        nullableArray.Cast<int?>().Should().Equal(1, 2, 3);
    }

    [Test]
    public void GetGenericElementType_ResolvesArraysEnumerablesDerivedListsAndNonCollections()
    {
        typeof(int[]).GetGenericElementType().Should().Be(typeof(int));
        typeof(IEnumerable<string>).GetGenericElementType().Should().Be(typeof(string));
        typeof(List<Guid>).GetGenericElementType().Should().Be(typeof(Guid));
        typeof(CustomList).GetGenericElementType().Should().Be(typeof(decimal));
        typeof(int).GetGenericElementType().Should().Be(typeof(int));
        typeof(object).GetGenericElementType().Should().Be(typeof(object));
    }

    [Test]
    public void TryGetEnumerableElementType_HandlesCollectionsStringsAndScalars()
    {
        ReflectionHelper.TryGetEnumerableElementType(typeof(string), out var stringElement).Should().BeFalse();
        stringElement.Should().BeNull();

        ReflectionHelper.TryGetEnumerableElementType(typeof(int), out var intElement).Should().BeFalse();
        intElement.Should().BeNull();

        ReflectionHelper.TryGetEnumerableElementType(typeof(int[]), out var arrayElement).Should().BeTrue();
        arrayElement.Should().Be(typeof(int));

        ReflectionHelper.TryGetEnumerableElementType(typeof(IEnumerable<string>), out var enumerableElement).Should().BeTrue();
        enumerableElement.Should().Be(typeof(string));

        ReflectionHelper.TryGetEnumerableElementType(typeof(CustomList), out var listElement).Should().BeTrue();
        listElement.Should().Be(typeof(decimal));
    }

    [Test]
    public void CheckModelCompatibility_ThrowsOnNullArguments()
    {
        var nullSource = () => ReflectionHelper.CheckModelCompatibility(null!, typeof(int));
        nullSource.Should().Throw<ArgumentNullException>();

        var nullType = () => ReflectionHelper.CheckModelCompatibility(123, null!);
        nullType.Should().Throw<ArgumentNullException>();
    }

    [Test]
    public void CheckModelCompatibility_ValidatesScalarsAndBuiltInFilters()
    {
        var validScalar = () => ReflectionHelper.CheckModelCompatibility(123, typeof(int?));
        validScalar.Should().NotThrow();

        var mismatchScalar = () => ReflectionHelper.CheckModelCompatibility(123, typeof(string));
        mismatchScalar.Should().Throw<InvalidOperationException>()
            .WithMessage("*Int32*incompatible*String*");

        var stringFilterValid = () => ReflectionHelper.CheckModelCompatibility(new StringFilter("a"), typeof(string));
        stringFilterValid.Should().NotThrow();

        var stringFilterMismatch = () => ReflectionHelper.CheckModelCompatibility(new StringFilter("a"), typeof(int));
        stringFilterMismatch.Should().Throw<InvalidOperationException>();

        var boolFilterValid = () => ReflectionHelper.CheckModelCompatibility(new BoolFilter { Value = true }, typeof(bool));
        boolFilterValid.Should().NotThrow();

        var boolFilterNullableValid = () => ReflectionHelper.CheckModelCompatibility(new BoolFilter { Value = false }, typeof(bool?));
        boolFilterNullableValid.Should().NotThrow();

        var boolFilterMismatch = () => ReflectionHelper.CheckModelCompatibility(new BoolFilter { Value = true }, typeof(int));
        boolFilterMismatch.Should().Throw<InvalidOperationException>();

        var rangeFilterValid = () => ReflectionHelper.CheckModelCompatibility(new RangeFilter<int> { Start = 1 }, typeof(int?));
        rangeFilterValid.Should().NotThrow();

        var rangeFilterMismatch = () => ReflectionHelper.CheckModelCompatibility(new RangeFilter<int> { Start = 1 }, typeof(string));
        rangeFilterMismatch.Should().Throw<InvalidOperationException>();

        var customFilter = () => ReflectionHelper.CheckModelCompatibility(new CustomFilter(), typeof(Guid));
        customFilter.Should().NotThrow();
    }

    [Test]
    public void CheckModelCompatibility_ValidatesArraysAndListFiltersIncludingNullableElements()
    {
        var intArrayAgainstInt = () => ReflectionHelper.CheckModelCompatibility(new[] { 1, 2 }, typeof(int));
        intArrayAgainstInt.Should().NotThrow();

        var intArrayAgainstNullableInt = () => ReflectionHelper.CheckModelCompatibility(new[] { 1, 2 }, typeof(int?));
        intArrayAgainstNullableInt.Should().NotThrow();

        var intArrayAgainstObject = () => ReflectionHelper.CheckModelCompatibility(new[] { 1, 2 }, typeof(object));
        intArrayAgainstObject.Should().NotThrow();

        var nullableArrayAgainstNullableInt = () => ReflectionHelper.CheckModelCompatibility(new int?[] { 1, null }, typeof(int?));
        nullableArrayAgainstNullableInt.Should().NotThrow();

        var nullableArrayAgainstInt = () => ReflectionHelper.CheckModelCompatibility(new int?[] { 1, null }, typeof(int));
        nullableArrayAgainstInt.Should().Throw<InvalidOperationException>();

        var listFilterAgainstInt = () => ReflectionHelper.CheckModelCompatibility(new ListFilter<int>(1, 2), typeof(int));
        listFilterAgainstInt.Should().NotThrow();

        var nullableListFilterAgainstNullableInt = () => ReflectionHelper.CheckModelCompatibility(new ListFilter<int?>(1, null), typeof(int?));
        nullableListFilterAgainstNullableInt.Should().NotThrow();

        var nullableListFilterAgainstInt = () => ReflectionHelper.CheckModelCompatibility(new ListFilter<int?>(1, null), typeof(int));
        nullableListFilterAgainstInt.Should().Throw<InvalidOperationException>();

        var stringArrayAgainstInt = () => ReflectionHelper.CheckModelCompatibility(new[] { "a" }, typeof(int));
        stringArrayAgainstInt.Should().Throw<InvalidOperationException>();

        var enumByIntList = () => ReflectionHelper.CheckModelCompatibility(new ListFilter<int>(1), typeof(SampleEnum));
        enumByIntList.Should().NotThrow();

        var enumByStringList = () => ReflectionHelper.CheckModelCompatibility(new ListFilter<string>("Active"), typeof(SampleEnum));
        enumByStringList.Should().NotThrow();
    }

    [Test]
    public void CheckModelCompatibility_ValidatesNonGenericArrayListAndNullElements()
    {
        var nonNullArrayListAgainstInt = () => ReflectionHelper.CheckModelCompatibility(new ArrayList { 1, 2 }, typeof(int));
        nonNullArrayListAgainstInt.Should().NotThrow();

        var nullContainingArrayListAgainstNullableInt = () => ReflectionHelper.CheckModelCompatibility(new ArrayList { 1, null }, typeof(int?));
        nullContainingArrayListAgainstNullableInt.Should().NotThrow();

        var nullContainingArrayListAgainstInt = () => ReflectionHelper.CheckModelCompatibility(new ArrayList { 1, null }, typeof(int));
        nullContainingArrayListAgainstInt.Should().Throw<InvalidOperationException>();

        var mismatchedArrayListAgainstInt = () => ReflectionHelper.CheckModelCompatibility(new ArrayList { 1, "bad" }, typeof(int));
        mismatchedArrayListAgainstInt.Should().Throw<InvalidOperationException>();
    }

    [Test]
    public void CheckModelCompatibility_SupportsUnwrappingModelCollection()
    {
        var scalarAgainstCollection = () => ReflectionHelper.CheckModelCompatibility(123, typeof(List<int>), unwrapModelCollection: true);
        scalarAgainstCollection.Should().NotThrow();

        var arrayAgainstCollection = () => ReflectionHelper.CheckModelCompatibility(new[] { 1, 2 }, typeof(int[]), unwrapModelCollection: true);
        arrayAgainstCollection.Should().NotThrow();

        var mismatchAgainstCollection = () => ReflectionHelper.CheckModelCompatibility("bad", typeof(List<int>), unwrapModelCollection: true);
        mismatchAgainstCollection.Should().Throw<InvalidOperationException>();
    }
}

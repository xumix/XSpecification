using System.Collections;
using System.Linq.Expressions;
using System.Reflection;

using FluentAssertions;

using NUnit.Framework;

using XSpecification.Core;

namespace XSpecification.Core.Tests;

[TestFixture]
public class ReflectionHelperTests
{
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

    private sealed class SampleTarget
    {
        public int FieldValue = 1;

        public int Id { get; set; }

        public string Name { get; set; } = string.Empty;

        public string Compute() => Name;

        private string EchoInstance<T>(T value) => $"{typeof(T).Name}:{value}";

        private static string EchoStatic<T>(T value) => $"static:{typeof(T).Name}:{value}";

        private string ZeroArgGeneric<T>() => $"zero:{typeof(T).Name}";

        public void Ambiguous<T>(T a)
        {
        }

        public void Ambiguous<T>(int a)
        {
        }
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
    public void CallGenericMethod_InvokesInstanceAndStaticMethods_AndThrowsOnErrors()
    {
        var target = new SampleTarget();

        ReflectionHelper.CallGenericMethod(target, "EchoInstance", typeof(int), 42)
            .Should().Be("Int32:42");

        ReflectionHelper.CallGenericMethod(target, "EchoStatic", typeof(string), "hi")
            .Should().Be("static:String:hi");

        ReflectionHelper.CallGenericMethod(target, "ZeroArgGeneric", typeof(int), null!)
            .Should().Be("zero:Int32");

        var nullAct = () => ReflectionHelper.CallGenericMethod(null!, "EchoInstance", typeof(int), 1);
        nullAct.Should().Throw<ArgumentNullException>();

        var missingAct = () => ReflectionHelper.CallGenericMethod(target, "DoesNotExist", typeof(int), 1);
        missingAct.Should().Throw<MissingMethodException>();

        var ambiguousAct = () => ReflectionHelper.CallGenericMethod(target, nameof(SampleTarget.Ambiguous), typeof(int), 1);
        ambiguousAct.Should().Throw<AmbiguousMatchException>();
    }

    [Test]
    public void GetGenericElementType_ResolvesArraysEnumerablesDerivedListsAndNonCollections()
    {
        typeof(int[]).GetGenericElementType().Should().Be(typeof(int));
        typeof(IEnumerable<string>).GetGenericElementType().Should().Be(typeof(string));
        typeof(List<Guid>).GetGenericElementType().Should().Be(typeof(Guid));
        typeof(CustomList).GetGenericElementType().Should().Be(typeof(decimal));
        // Characterization: GetGenericElementType mutates `type = type.BaseType` in a loop until BaseType == null,
        // so non-enumerable types walk up to typeof(object) (or self for interfaces/object).
        typeof(int).GetGenericElementType().Should().Be(typeof(object));
        typeof(object).GetGenericElementType().Should().Be(typeof(object));
    }
}

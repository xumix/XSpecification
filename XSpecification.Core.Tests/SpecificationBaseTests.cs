using System.Linq.Expressions;
using System.Reflection;

using FluentAssertions;

using NUnit.Framework;

using XSpecification.Core;

namespace XSpecification.Core.Tests;

[TestFixture]
public class SpecificationBaseTests
{
    private sealed class TestModel
    {
        public int Id { get; set; }

        public string? Name { get; set; }

        public int TargetCode { get; set; }
    }

    private sealed class TestFilter
    {
        public int? Id { get; set; }

        public string? Name { get; set; }

        public int? Code { get; set; }

        public string? Ignored { get; set; }

        public int[]? RawArray { get; set; }

        public ListFilter<int>? ListFilterProp { get; set; }
    }

    private sealed class TestSpecification : SpecificationBase<TestModel, TestFilter, string>
    {
        public TestSpecification(
            bool disablePropertyAutoHandling = false,
            Action<TestSpecification>? configure = null)
            : base(disablePropertyAutoHandling)
        {
            configure?.Invoke(this);
        }

        public string Execute(TestFilter filter) => CreateFilterResult(filter);

        public void RegisterDelegate<TProp>(
            Expression<Func<TestFilter, TProp>> filterProp,
            Func<PropertyInfo, TestFilter, string?> handler)
        {
            HandleField(filterProp, (p, f) => handler(p, f));
        }

        public void RegisterMapping<TFilterProp, TModelProp>(
            Expression<Func<TestFilter, TFilterProp>> filterProp,
            Expression<Func<TestModel, TModelProp>> entityProp)
        {
            HandleField(filterProp, entityProp);
        }

        public void RegisterIgnore<TProp>(Expression<Func<TestFilter, TProp>> filterProp)
        {
            IgnoreField(filterProp);
        }

        public static Type ExposeGetPropertyFilterType(PropertyInfo prop, object value)
            => GetPropertyFilterType(prop, value);

        public static void ExposeCheckTypeCompatibility(object value, Type propType)
            => CheckTypeCompatibility(value, propType);

        protected override string CombineResults(IReadOnlyCollection<string> results)
        {
            return string.Join(";", results);
        }

        protected override string? CreateResultFromFilterProperty<TProperty>(
            PropertyInfo filterProp,
            Expression<Func<TestModel, TProperty>>? modelProp,
            object? sourceValue)
        {
            if (sourceValue == null)
            {
                return null;
            }

            var memberName = (modelProp?.Body as MemberExpression)?.Member.Name ?? "null";
            return $"{filterProp.Name}->{memberName}:{sourceValue}";
        }
    }

    [Test]
    public void CreateFilterResult_AutoHandlesMatchingProperties_AndSkipsNullAndEmptyStrings()
    {
        var spec = new TestSpecification(configure: s =>
        {
            s.RegisterMapping(f => f.Code, m => m.TargetCode);
            s.RegisterIgnore(f => f.Ignored);
            s.RegisterIgnore(f => f.RawArray);
            s.RegisterIgnore(f => f.ListFilterProp);
        });

        var result = spec.Execute(new TestFilter
        {
            Id = 7,
            Name = string.Empty,
            Code = 99,
        });

        result.Should().Be("Id->Id:7;Code->TargetCode:99");
    }

    [Test]
    public void CreateFilterResult_DisablePropertyAutoHandling_SkipsAutoHandledProperties_ButRunsExplicitHandlers()
    {
        var spec = new TestSpecification(
            disablePropertyAutoHandling: true,
            configure: s =>
            {
                s.RegisterDelegate(f => f.Code, (p, f) => f.Code.HasValue ? $"explicit:{f.Code}" : null);
                s.RegisterIgnore(f => f.Ignored);
                s.RegisterIgnore(f => f.RawArray);
                s.RegisterIgnore(f => f.ListFilterProp);
            });

        var result = spec.Execute(new TestFilter
        {
            Id = 7,
            Name = "auto-ignored",
            Code = 42,
        });

        result.Should().Be("explicit:42");
    }

    [Test]
    public void CreateFilterResult_ThrowsWhenUnmatchedPropertiesExist()
    {
        var spec = new TestSpecification();

        var act = () => spec.Execute(new TestFilter());

        act.Should().Throw<InvalidOperationException>()
            .WithMessage($"*{nameof(TestFilter.Code)}*")
            .WithMessage($"*{nameof(TestFilter.Ignored)}*")
            .WithMessage("*are not mapped*");

        // Second call exercises the compiler-cached lambda branch on UnmatchedProps.Select.
        act.Should().Throw<InvalidOperationException>()
            .WithMessage("*are not mapped*");
    }

    [Test]
    public void HandleField_DelegateOverload_ThrowsWhenPropertyAlreadyHandledOrAutoMatched()
    {
        var spec = new TestSpecification(configure: s =>
        {
            s.RegisterDelegate(f => f.Code, (_, _) => "first");
        });

        var duplicateAct = () => spec.RegisterDelegate(f => f.Code, (_, _) => "second");
        duplicateAct.Should().Throw<InvalidOperationException>()
            .WithMessage("*property already handled*");

        // Auto-matched property is not in UnmatchedProps, so HandleField(delegate) throws.
        var autoMatchedAct = () => spec.RegisterDelegate(f => f.Id, (_, _) => "override");
        autoMatchedAct.Should().Throw<InvalidOperationException>()
            .WithMessage("*property already handled*");
    }

    [Test]
    public void HandleField_EntityPropOverload_SilentlyOverwritesWhenCalledTwice()
    {
        // Characterization: HandleField(filterProp, entityProp) wraps List<string>.Remove in try/catch instead of checking its bool return,
        // so calling it twice on the same property (or on an auto-matched property) silently overwrites the explicit handler.
        var spec = new TestSpecification(configure: s =>
        {
            s.RegisterMapping(f => f.Code, m => m.Id);
            s.RegisterMapping(f => f.Code, m => m.TargetCode);
            s.RegisterIgnore(f => f.Ignored);
            s.RegisterIgnore(f => f.RawArray);
            s.RegisterIgnore(f => f.ListFilterProp);
        });

        var result = spec.Execute(new TestFilter { Code = 5 });
        result.Should().Be("Code->TargetCode:5");
    }

    [Test]
    public void GetPropertyFilterType_DistinguishesRawEnumerableFromStringIFilterAndScalar()
    {
        var rawArrayProp = typeof(TestFilter).GetProperty(nameof(TestFilter.RawArray))!;
        var nameProp = typeof(TestFilter).GetProperty(nameof(TestFilter.Name))!;
        var listFilterProp = typeof(TestFilter).GetProperty(nameof(TestFilter.ListFilterProp))!;
        var idProp = typeof(TestFilter).GetProperty(nameof(TestFilter.Id))!;

        TestSpecification.ExposeGetPropertyFilterType(rawArrayProp, new[] { 1, 2 })
            .Should().Be(typeof(int));

        TestSpecification.ExposeGetPropertyFilterType(nameProp, "hello")
            .Should().Be(typeof(string));

        TestSpecification.ExposeGetPropertyFilterType(listFilterProp, new ListFilter<int>(1))
            .Should().Be(typeof(ListFilter<int>));

        TestSpecification.ExposeGetPropertyFilterType(idProp, 123)
            .Should().Be(typeof(int?));
    }

    [Test]
    public void CheckTypeCompatibility_ValidatesMatchingAndMismatchingTypes()
    {
        var validDirect = () => TestSpecification.ExposeCheckTypeCompatibility(123, typeof(int?));
        validDirect.Should().NotThrow();

        var validEnumerableObject = () => TestSpecification.ExposeCheckTypeCompatibility(new[] { 1, 2 }, typeof(object));
        validEnumerableObject.Should().NotThrow();

        // Characterization: string is IEnumerable and typeof(int).GetGenericElementType() walks up to typeof(object),
        // so CheckTypeCompatibility("not-an-int", typeof(int)) unexpectedly does NOT throw.
        var stringAgainstInt = () => TestSpecification.ExposeCheckTypeCompatibility("not-an-int", typeof(int));
        stringAgainstInt.Should().NotThrow();

        var mismatch = () => TestSpecification.ExposeCheckTypeCompatibility(123, typeof(string));
        mismatch.Should().Throw<InvalidOperationException>()
            .WithMessage("Filter property type: 'String' does not match with source value type: 'Int32'");
    }
}

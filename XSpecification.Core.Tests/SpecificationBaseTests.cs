using System.Linq.Expressions;
using System.Reflection;

using FluentAssertions;

using NUnit.Framework;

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

        public IReadOnlyCollection<string> ExposeUnhandledFilterProperties => UnhandledFilterProperties;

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

        public void RegisterOrGroup<TFilterProp, TModelProp>(
            Expression<Func<TestFilter, TFilterProp>> filterProp,
            params Expression<Func<TestModel, TModelProp>>[] modelProps)
        {
            OrGroup(filterProp, modelProps);
        }

        public void RegisterAndGroup<TFilterProp, TModelProp>(
            Expression<Func<TestFilter, TFilterProp>> filterProp,
            params Expression<Func<TestModel, TModelProp>>[] modelProps)
        {
            AndGroup(filterProp, modelProps);
        }

        public static void ExposeCheckModelCompatibility(object value, Type propType)
            => CheckModelCompatibility(value, propType);

        protected override string CombineResults(IReadOnlyCollection<string> results)
        {
            return string.Join(";", results);
        }

        protected override string CombineOr(IReadOnlyCollection<string> results)
        {
            return $"({string.Join("|", results)})";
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
            s.ExposeUnhandledFilterProperties.Should().BeEquivalentTo(
                nameof(TestFilter.Code),
                nameof(TestFilter.Ignored),
                nameof(TestFilter.RawArray),
                nameof(TestFilter.ListFilterProp));

            s.RegisterMapping(f => f.Code, m => m.TargetCode);
            s.RegisterIgnore(f => f.Ignored);
            s.RegisterIgnore(f => f.RawArray);
            s.RegisterIgnore(f => f.ListFilterProp);
        });

        spec.ExposeUnhandledFilterProperties.Should().BeEmpty();

        var result = spec.Execute(new TestFilter
        {
            Id = 7,
            Name = string.Empty,
            Code = 99,
        });

        result.Should().Be("Id->Id:7;Code->TargetCode:99");
    }

    [Test]
    public void CreateFilterResult_DisablePropertyAutoHandling_ThrowsForUnhandledAutoMatchedProperties()
    {
        var spec = new TestSpecification(
            disablePropertyAutoHandling: true,
            configure: s =>
            {
                s.ExposeUnhandledFilterProperties.Should().BeEquivalentTo(
                    nameof(TestFilter.Id),
                    nameof(TestFilter.Name),
                    nameof(TestFilter.Code),
                    nameof(TestFilter.Ignored),
                    nameof(TestFilter.RawArray),
                    nameof(TestFilter.ListFilterProp));

                s.RegisterDelegate(f => f.Code, (_, f) => f.Code.HasValue ? $"explicit:{f.Code}" : null);
                s.RegisterIgnore(f => f.Ignored);
                s.RegisterIgnore(f => f.RawArray);
                s.RegisterIgnore(f => f.ListFilterProp);
            });

        spec.ExposeUnhandledFilterProperties.Should().BeEquivalentTo(
            nameof(TestFilter.Id),
            nameof(TestFilter.Name));

        var act = () => spec.Execute(new TestFilter { Id = 7, Code = 42 });

        act.Should().Throw<InvalidOperationException>()
            .WithMessage($"*{nameof(TestFilter.Id)}*")
            .WithMessage($"*{nameof(TestFilter.Name)}*")
            .WithMessage("*are not mapped*");
    }

    [Test]
    public void CreateFilterResult_DisablePropertyAutoHandling_RunsExplicitHandlersWhenAllPropertiesHandledOrIgnored()
    {
        var spec = new TestSpecification(
            disablePropertyAutoHandling: true,
            configure: s =>
            {
                s.RegisterIgnore(f => f.Id);
                s.RegisterIgnore(f => f.Name);
                s.RegisterDelegate(f => f.Code, (_, f) => f.Code.HasValue ? $"explicit:{f.Code}" : null);
                s.RegisterIgnore(f => f.Ignored);
                s.RegisterIgnore(f => f.RawArray);
                s.RegisterIgnore(f => f.ListFilterProp);
            });

        spec.ExposeUnhandledFilterProperties.Should().BeEmpty();

        var result = spec.Execute(new TestFilter
        {
            Id = 7,
            Name = "auto-ignored",
            Code = 42,
        });

        result.Should().Be("explicit:42");
    }

    [Test]
    public void CreateFilterResult_ThrowsWhenUnhandledPropertiesExist()
    {
        var spec = new TestSpecification();

        var act = () => spec.Execute(new TestFilter());

        act.Should().Throw<InvalidOperationException>()
            .WithMessage($"*{nameof(TestFilter.Code)}*")
            .WithMessage($"*{nameof(TestFilter.Ignored)}*")
            .WithMessage("*are not mapped*");

        act.Should().Throw<InvalidOperationException>()
            .WithMessage("*are not mapped*");
    }

    [Test]
    public void HandleField_DelegateOverload_AllowsOverridingAutoMatched_AndThrowsOnDuplicate()
    {
        var spec = new TestSpecification(configure: s =>
        {
            s.RegisterDelegate(f => f.Code, (_, _) => "first");
            s.RegisterDelegate(f => f.Id, (_, f) => f.Id.HasValue ? $"override-id:{f.Id}" : null);
            s.RegisterIgnore(f => f.Ignored);
            s.RegisterIgnore(f => f.RawArray);
            s.RegisterIgnore(f => f.ListFilterProp);
        });

        var duplicateAct = () => spec.RegisterDelegate(f => f.Code, (_, _) => "second");
        duplicateAct.Should().Throw<InvalidOperationException>()
            .WithMessage("*property already handled*");

        var duplicateAutoMatchedAct = () => spec.RegisterDelegate(f => f.Id, (_, _) => "override-again");
        duplicateAutoMatchedAct.Should().Throw<InvalidOperationException>()
            .WithMessage("*property already handled*");

        spec.Execute(new TestFilter { Id = 7 }).Should().Be("override-id:7;first");
    }

    [Test]
    public void HandleField_EntityPropOverload_AllowsOverridingAutoMatched_AndThrowsOnDuplicate()
    {
        var spec = new TestSpecification(configure: s =>
        {
            s.RegisterMapping(f => f.Code, m => m.TargetCode);
            s.RegisterMapping(f => f.Id, m => m.TargetCode);
            s.RegisterIgnore(f => f.Ignored);
            s.RegisterIgnore(f => f.RawArray);
            s.RegisterIgnore(f => f.ListFilterProp);
        });

        var duplicateAct = () => spec.RegisterMapping(f => f.Code, m => m.Id);
        duplicateAct.Should().Throw<InvalidOperationException>()
            .WithMessage("*property already handled*");

        var duplicateAutoMatchedAct = () => spec.RegisterMapping(f => f.Id, m => m.Id);
        duplicateAutoMatchedAct.Should().Throw<InvalidOperationException>()
            .WithMessage("*property already handled*");

        spec.Execute(new TestFilter { Id = 5, Code = 9 }).Should().Be("Id->TargetCode:5;Code->TargetCode:9");
    }

    [Test]
    public void OrGroup_And_AndGroup_CombineBranchesUsingCombineOrAndCombineAnd()
    {
        var spec = new TestSpecification(configure: s =>
        {
            s.RegisterOrGroup(f => f.Code, m => m.Id, m => m.TargetCode);
            s.RegisterAndGroup(f => f.Ignored, m => m.Name, m => m.Name);
            s.RegisterIgnore(f => f.RawArray);
            s.RegisterIgnore(f => f.ListFilterProp);
        });

        var result = spec.Execute(new TestFilter
        {
            Code = 11,
            Ignored = "abc",
        });

        result.Should().Be("(Code->Id:11|Code->TargetCode:11);Ignored->Name:abc;Ignored->Name:abc");
    }

    [Test]
    public void CheckModelCompatibility_DelegatesToReflectionHelper()
    {
        var valid = () => TestSpecification.ExposeCheckModelCompatibility(123, typeof(int?));
        valid.Should().NotThrow();

        var invalid = () => TestSpecification.ExposeCheckModelCompatibility(123, typeof(string));
        invalid.Should().Throw<InvalidOperationException>();
    }
}

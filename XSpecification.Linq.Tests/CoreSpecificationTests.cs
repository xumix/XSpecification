using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using NUnit.Framework;
using XSpecification.Core;
using XSpecification.Linq.Pipeline;

namespace XSpecification.Linq.Tests;

[TestFixture]
public class CoreSpecificationTests
{
    [Test]
    public void DisablePropertyAutoHandling_True_Throws_When_NameMatchedProperty_IsNotExplicitlyHandled()
    {
        using var provider = BuildProvider(
            cfg => cfg.AddSpecification<StrictMissingNameSpec>(),
            disablePropertyAutoHandling: true);

        var spec = provider.GetRequiredService<StrictMissingNameSpec>();
        var filter = new StrictTestFilter { Id = 1, Name = "Alice" };

        var createAct = () => spec.CreateFilterExpression(filter);
        createAct.Should().Throw<InvalidOperationException>()
            .Which.Message.Should().Contain(nameof(StrictTestFilter.Name));

        var validateAct = () => provider.ValidateSpecifications();
        validateAct.Should().Throw<AggregateException>()
            .Which.InnerExceptions.Should().ContainSingle()
            .Which.Should().BeOfType<InvalidOperationException>()
            .Which.Message.Should().Contain(nameof(StrictTestFilter.Name));
    }

    [Test]
    public void DisablePropertyAutoHandling_True_Succeeds_When_AllProperties_HandledOrIgnored()
    {
        using var provider = BuildProvider(
            cfg => cfg.AddSpecification<StrictAllHandledSpec>(),
            disablePropertyAutoHandling: true);

        var validateAct = () => provider.ValidateSpecifications();
        validateAct.Should().NotThrow();

        var spec = provider.GetRequiredService<StrictAllHandledSpec>();
        var expression = spec.CreateFilterExpression(new StrictTestFilter
        {
            Id = 2,
            Name = "ShouldBeIgnored",
        });

        var items = new[]
        {
            new StrictTestModel { Id = 1, Name = "Alice" },
            new StrictTestModel { Id = 2, Name = "Bob" },
            new StrictTestModel { Id = 3, Name = "ShouldBeIgnored" },
        };

        var matched = items.AsQueryable().Where(expression).ToArray();
        matched.Select(m => m.Id).Should().Equal(2);
    }

    [Test]
    public void Model_WithIndexer_And_ShadowedProperty_DoesNotThrow_TypeInitializationException()
    {
        using var provider = BuildProvider(cfg => cfg.AddSpecification<ShadowSpec>());

        var validateAct = () => provider.ValidateSpecifications();
        validateAct.Should().NotThrow();

        var spec = provider.GetRequiredService<ShadowSpec>();
        var expression = spec.CreateFilterExpression(new ShadowDerivedFilter
        {
            Code = "C1",
            Name = "Alice",
        });

        var items = new[]
        {
            new ShadowDerivedModel { Code = "C1", Name = "Alice" },
            new ShadowDerivedModel { Code = "C2", Name = "Alice" },
            new ShadowDerivedModel { Code = "C1", Name = "Bob" },
        };

        var matched = items.AsQueryable().Where(expression).ToArray();
        matched.Should().ContainSingle()
            .Which.Should().BeEquivalentTo(new { Code = "C1", Name = "Alice" });
    }

    [Test]
    public void OrGroup_And_AndGroup_AcceptDifferentFilterAndModelTypes()
    {
        using var provider = BuildProvider(
            cfg => cfg.AddSpecification<GroupTestSpec>(),
            disablePropertyAutoHandling: true);

        var spec = provider.GetRequiredService<GroupTestSpec>();

        var rows = new[]
        {
            new GroupTestModel { FirstName = "Alice", LastName = "Smith", MinScore = 10, MaxScore = 20 },
            new GroupTestModel { FirstName = "Bob", LastName = "Alisson", MinScore = 12, MaxScore = 18 },
            new GroupTestModel { FirstName = "Alice", LastName = "Smith", MinScore = 5, MaxScore = 20 },
            new GroupTestModel { FirstName = "Alice", LastName = "Smith", MinScore = 10, MaxScore = 25 },
            new GroupTestModel { FirstName = "Bob", LastName = "Jones", MinScore = 10, MaxScore = 20 },
        };

        var filteredExpr = spec.CreateFilterExpression(new GroupTestFilter
        {
            Search = new StringFilter("Ali") { Contains = true },
            ScoreRange = new RangeFilter<int> { Start = 10, End = 20 },
        });

        var matched = rows.AsQueryable().Where(filteredExpr).ToArray();
        matched.Should().HaveCount(2);
        matched.Select(r => r.LastName).Should().Equal("Smith", "Alisson");

        var emptyExpr = spec.CreateFilterExpression(new GroupTestFilter
        {
            Search = new StringFilter(),
            ScoreRange = new RangeFilter<int>(),
        });

        rows.AsQueryable().Where(emptyExpr).ToArray().Should().HaveCount(5);

        var nullFilterAct = () => spec.CreateFilterExpression(null!);
        nullFilterAct.Should().Throw<ArgumentNullException>();
    }

    [Test]
    public void AddSpecification_WithInvalidType_ThrowsArgumentException_Immediately()
    {
        var services = new ServiceCollection();
        services.AddLogging();

        var invalidNonSpecAct = () => services.AddLinqSpecification(cfg => cfg.AddSpecification<string>());
        invalidNonSpecAct.Should().Throw<ArgumentException>();

        var abstractSpecAct = () => services.AddLinqSpecification(cfg => cfg.AddSpecification<AbstractCoreTestSpec>());
        abstractSpecAct.Should().Throw<ArgumentException>();

        var interfaceSpecAct = () => services.AddLinqSpecification(cfg => cfg.AddSpecifications(typeof(ISpecification)));
        interfaceSpecAct.Should().Throw<ArgumentException>();

        var nullItemAct = () => services.AddLinqSpecification(cfg => cfg.AddSpecifications(new Type[] { null! }));
        nullItemAct.Should().Throw<ArgumentException>();
    }

    [Test]
    public void ISpecification_ResolvesSameSingletonInstance_AsConcreteSpec()
    {
        using var provider = BuildProvider(
            cfg => cfg.AddSpecification<GroupTestSpec>(),
            disablePropertyAutoHandling: true);

        var concrete = provider.GetRequiredService<GroupTestSpec>();
        var viaInterface = provider.GetRequiredService<ISpecification>();

        ReferenceEquals(viaInterface, concrete).Should().BeTrue();
    }

    [Test]
    public void HandleField_WithTransformedValue_And_UnaryExpressionModelProp_Succeeds()
    {
        using var provider = BuildProvider(cfg => cfg.AddSpecification<TransformedSpec>());

        var spec = provider.GetRequiredService<TransformedSpec>();
        var expression = spec.CreateFilterExpression(new TransformedFilter
        {
            Conditional = true,
            Id = 42,
        });

        var items = new[]
        {
            new TransformedModel { Id = 42, Name = "True" },
            new TransformedModel { Id = 42, Name = "False" },
            new TransformedModel { Id = 7, Name = "True" },
        };

        var matched = items.AsQueryable().Where(expression).ToArray();
        matched.Should().ContainSingle()
            .Which.Should().BeEquivalentTo(new { Id = 42, Name = "True" });
    }

    [Test]
    public void CoreCompatibilityAndGuards_ValidateTypesAndNullsCorrectly()
    {
        var probe = new CoreCompatibilityProbeSpec();

        probe.VerifyCompatibility(new[] { 1, 2 }, typeof(int));
        probe.VerifyCompatibility(new[] { 1, 2 }, typeof(int?));
        probe.VerifyCompatibility(new ListFilter<int>(1, 2), typeof(int?));
        probe.VerifyCompatibility(new RangeFilter<int> { Start = 1, End = 5 }, typeof(int?));
        probe.VerifyCompatibility(new BoolFilter { Value = true }, typeof(bool?));
        probe.VerifyCompatibility(new StringFilter("abc"), typeof(string));
        probe.VerifyCompatibility(new CustomUserFilter(), typeof(string));
        probe.VerifyCompatibility(new System.Collections.ArrayList { 1, 2 }, typeof(int));
        probe.VerifyCompatibility(new System.Collections.ArrayList { 1, null }, typeof(int?));

        var incompatibleArrayListAct = () => probe.VerifyCompatibility(new System.Collections.ArrayList { "bad" }, typeof(int));
        incompatibleArrayListAct.Should().Throw<InvalidOperationException>();

        var incompatibleArrayListNullAct = () => probe.VerifyCompatibility(new System.Collections.ArrayList { 1, null }, typeof(int));
        incompatibleArrayListNullAct.Should().Throw<InvalidOperationException>();

        var incompatibleListAct = () => probe.VerifyCompatibility(new ListFilter<int>(1, 2), typeof(DateTime?));
        incompatibleListAct.Should().Throw<InvalidOperationException>();

        var incompatibleArrayAct = () => probe.VerifyCompatibility(new[] { 1, 2 }, typeof(DateTime?));
        incompatibleArrayAct.Should().Throw<InvalidOperationException>();

        var incompatibleStringAct = () => probe.VerifyCompatibility(new StringFilter("abc"), typeof(int));
        incompatibleStringAct.Should().Throw<InvalidOperationException>();

        var incompatibleBoolAct = () => probe.VerifyCompatibility(new BoolFilter { Value = true }, typeof(string));
        incompatibleBoolAct.Should().Throw<InvalidOperationException>();

        var nullFilterAct = () => probe.RunCreateFilterResult(null!);
        nullFilterAct.Should().Throw<ArgumentNullException>();

        var emptyGroupAct = () => new InvalidEmptyGroupSpec();
        emptyGroupAct.Should().Throw<ArgumentException>();

        var nullBranchGroupAct = () => new InvalidNullBranchGroupSpec();
        nullBranchGroupAct.Should().Throw<ArgumentNullException>();

        var duplicateHandlerAct = () => new DuplicateHandlerSpec();
        duplicateHandlerAct.Should().Throw<InvalidOperationException>();
    }

    private static ServiceProvider BuildProvider(
        Action<Core.Pipeline.IRegistrationConfigurator<LinqFilterHandlerCollection>> configure,
        bool disablePropertyAutoHandling = false)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddLinqSpecification(
            configure,
            cfg => cfg.DisablePropertyAutoHandling = disablePropertyAutoHandling);
        return services.BuildServiceProvider();
    }

    public sealed class StrictTestModel
    {
        public int Id { get; set; }

        public string Name { get; set; } = string.Empty;
    }

    public sealed class StrictTestFilter
    {
        public int? Id { get; set; }

        public string? Name { get; set; }
    }

    public sealed class StrictMissingNameSpec : SpecificationBase<StrictTestModel, StrictTestFilter>
    {
        public StrictMissingNameSpec(
            ILogger<StrictMissingNameSpec> logger,
            LinqSpecificationConfiguration configuration,
            IFilterHandlerPipeline<StrictTestModel> handlerPipeline)
            : base(logger, configuration, handlerPipeline)
        {
            HandleField(f => f.Id, m => m.Id);
        }
    }

    public sealed class StrictAllHandledSpec : SpecificationBase<StrictTestModel, StrictTestFilter>
    {
        public StrictAllHandledSpec(
            ILogger<StrictAllHandledSpec> logger,
            LinqSpecificationConfiguration configuration,
            IFilterHandlerPipeline<StrictTestModel> handlerPipeline)
            : base(logger, configuration, handlerPipeline)
        {
            HandleField(f => f.Id, m => m.Id);
            IgnoreField(f => f.Name);
        }
    }

    public class ShadowBaseModel
    {
        public int Code { get; set; }

        public string Name { get; set; } = string.Empty;
    }

    public sealed class ShadowDerivedModel : ShadowBaseModel
    {
        public new string Code { get; set; } = string.Empty;

        public new string Name { get; set; } = string.Empty;

        public string this[int index] => $"{index}:{Name}";

        public string this[string key] => $"{key}:{Code}";

        public string WriteOnly
        {
            set { _ = value; }
        }
    }

    public class ShadowBaseFilter
    {
        public int Code { get; set; }

        public string? Name { get; set; }
    }

    public sealed class ShadowDerivedFilter : ShadowBaseFilter
    {
        public new string? Code { get; set; }

        public string this[int index] => $"{index}:{Name}";

        public string WriteOnlyFilter
        {
            set { _ = value; }
        }
    }

    public sealed class ShadowSpec : SpecificationBase<ShadowDerivedModel, ShadowDerivedFilter>
    {
        public ShadowSpec(
            ILogger<ShadowSpec> logger,
            LinqSpecificationConfiguration configuration,
            IFilterHandlerPipeline<ShadowDerivedModel> handlerPipeline)
            : base(logger, configuration, handlerPipeline)
        {
        }
    }

    public sealed class GroupTestModel
    {
        public string FirstName { get; set; } = string.Empty;

        public string LastName { get; set; } = string.Empty;

        public int MinScore { get; set; }

        public int MaxScore { get; set; }
    }

    public sealed class GroupTestFilter
    {
        public StringFilter? Search { get; set; }

        public RangeFilter<int>? ScoreRange { get; set; }
    }

    public sealed class GroupTestSpec : SpecificationBase<GroupTestModel, GroupTestFilter>
    {
        public GroupTestSpec(
            ILogger<GroupTestSpec> logger,
            LinqSpecificationConfiguration configuration,
            IFilterHandlerPipeline<GroupTestModel> handlerPipeline)
            : base(logger, configuration, handlerPipeline)
        {
            OrGroup(f => f.Search, m => m.FirstName, m => m.LastName);
            AndGroup(f => f.ScoreRange, m => m.MinScore, m => m.MaxScore);
        }
    }

    public abstract class AbstractCoreTestSpec : SpecificationBase<StrictTestModel, StrictTestFilter>
    {
        protected AbstractCoreTestSpec(
            ILogger<AbstractCoreTestSpec> logger,
            LinqSpecificationConfiguration configuration,
            IFilterHandlerPipeline<StrictTestModel> handlerPipeline)
            : base(logger, configuration, handlerPipeline)
        {
        }
    }

    public sealed class TransformedModel
    {
        public int Id { get; set; }

        public string Name { get; set; } = string.Empty;
    }

    public sealed class TransformedFilter
    {
        public bool Conditional { get; set; }

        public int? Id { get; set; }
    }

    public sealed class TransformedSpec : SpecificationBase<TransformedModel, TransformedFilter>
    {
        public TransformedSpec(
            ILogger<TransformedSpec> logger,
            LinqSpecificationConfiguration configuration,
            IFilterHandlerPipeline<TransformedModel> handlerPipeline)
            : base(logger, configuration, handlerPipeline)
        {
            HandleField(f => f.Id, m => (int?)m.Id);
            HandleField(
                f => f.Conditional,
                (prop, filter) => CreateExpressionFromFilterProperty(prop, m => m.Name, filter.Conditional.ToString()));
        }
    }

    private sealed class CoreCompatibilityProbeSpec : XSpecification.Core.SpecificationBase<StrictTestModel, StrictTestFilter, string>
    {
        public CoreCompatibilityProbeSpec()
            : base(false)
        {
        }

        public void VerifyCompatibility(object sourceValue, Type modelPropertyType) =>
            CheckModelCompatibility(sourceValue, modelPropertyType);

        public string RunCreateFilterResult(StrictTestFilter filter) => CreateFilterResult(filter);

        protected override string CombineResults(IReadOnlyCollection<string> results) => string.Join(" AND ", results);

        protected override string CombineOr(IReadOnlyCollection<string> results) => string.Join(" OR ", results);

        protected override string? CreateResultFromFilterProperty<TProperty>(
            System.Reflection.PropertyInfo filterProp,
            Expression<Func<StrictTestModel, TProperty>>? modelProp,
            object? sourceValue) => null;
    }

    private sealed class InvalidEmptyGroupSpec : XSpecification.Core.SpecificationBase<StrictTestModel, StrictTestFilter, string>
    {
        public InvalidEmptyGroupSpec()
            : base(false)
        {
            OrGroup<string?, string>(f => f.Name);
        }

        protected override string CombineResults(IReadOnlyCollection<string> results) => string.Empty;

        protected override string CombineOr(IReadOnlyCollection<string> results) => string.Empty;

        protected override string? CreateResultFromFilterProperty<TProperty>(
            System.Reflection.PropertyInfo filterProp,
            Expression<Func<StrictTestModel, TProperty>>? modelProp,
            object? sourceValue) => null;
    }

    private sealed class CustomUserFilter : IFilter
    {
    }

    private sealed class DuplicateHandlerSpec : XSpecification.Core.SpecificationBase<StrictTestModel, StrictTestFilter, string>
    {
        public DuplicateHandlerSpec()
            : base(true)
        {
            HandleField(f => f.Name, m => m.Name);
            HandleField(f => f.Name, m => m.Name);
        }

        protected override string CombineResults(IReadOnlyCollection<string> results) => string.Empty;

        protected override string CombineOr(IReadOnlyCollection<string> results) => string.Empty;

        protected override string? CreateResultFromFilterProperty<TProperty>(
            System.Reflection.PropertyInfo filterProp,
            Expression<Func<StrictTestModel, TProperty>>? modelProp,
            object? sourceValue) => null;
    }

    private sealed class InvalidNullBranchGroupSpec : XSpecification.Core.SpecificationBase<StrictTestModel, StrictTestFilter, string>
    {
        public InvalidNullBranchGroupSpec()
            : base(false)
        {
            AndGroup<string?, string>(f => f.Name, m => m.Name, null!);
        }

        protected override string CombineResults(IReadOnlyCollection<string> results) => string.Empty;

        protected override string CombineOr(IReadOnlyCollection<string> results) => string.Empty;

        protected override string? CreateResultFromFilterProperty<TProperty>(
            System.Reflection.PropertyInfo filterProp,
            Expression<Func<StrictTestModel, TProperty>>? modelProp,
            object? sourceValue) => null;
    }
}

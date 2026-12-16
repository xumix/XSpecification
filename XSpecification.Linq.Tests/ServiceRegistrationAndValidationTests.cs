using System;
using System.Linq;
using System.Linq.Expressions;

using FluentAssertions;

using Microsoft.Extensions.DependencyInjection;

using NUnit.Framework;

using XSpecification.Linq.Handlers;
using XSpecification.Linq.Tests.Specs;

namespace XSpecification.Linq.Tests;

[TestFixture]
public class ServiceRegistrationAndValidationTests
{
    private sealed class NonBaseSpecification : ISpecification
    {
        public bool WasCalled { get; private set; }

        public LambdaExpression CreateFilterExpression(object filter)
        {
            WasCalled = true;
            Expression<Func<LinqTestModel, bool>> expr = static _ => true;
            return expr;
        }
    }

    [Test]
    public void AddLinqSpecification_RegistersDefaultHandlersInExactOrder_AndConfiguresOptions()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddLinqSpecification(
            cfg => cfg.AddSpecification<LinqTestSpec>(),
            o => o.DisablePropertyAutoHandling = true);

        using var provider = services.BuildServiceProvider();

        var handlers = provider.GetRequiredService<LinqFilterHandlerCollection>();
        handlers.Should().Equal(
            typeof(ConstantFilterHandler),
            typeof(EnumerableFilterHandler),
            typeof(NullableFilterHandler),
            typeof(BoolFilterHandler),
            typeof(ListFilterHandler),
            typeof(StringFilterHandler),
            typeof(RangeFilterHandler));

        provider.GetRequiredService<LinqSpecificationConfiguration>().DisablePropertyAutoHandling.Should().BeTrue();
    }

    [Test]
    public void ValidateSpecifications_SucceedsForValidSpecs_AndSkipsNonSpecificationBaseImplementations()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<NonBaseSpecification>();
        services.AddTransient<ISpecification>(sp => sp.GetRequiredService<NonBaseSpecification>());
        services.AddLinqSpecification(cfg => cfg.AddSpecification<LinqTestSpec>());

        using var provider = services.BuildServiceProvider();

        var act = () => provider.ValidateSpecifications();
        act.Should().NotThrow();

        provider.GetRequiredService<NonBaseSpecification>().WasCalled.Should().BeFalse();
    }

    [Test]
    public void ValidateSpecifications_AggregatesErrorsAcrossMultipleInvalidSpecs()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddLinqSpecification(cfg =>
        {
            cfg.AddSpecification<UnhandledLinqTestSpec>();
            cfg.AddSpecification<UnhandledLinqTestSpec>();
        });

        using var provider = services.BuildServiceProvider();

        var act = () => provider.ValidateSpecifications();
        act.Should().Throw<AggregateException>()
            .Which.InnerExceptions.Should().HaveCount(2);
    }

    [Test]
    public void ExplicitISpecification_CreateFilterExpression_ReturnsEquivalentPredicate_AndThrowsOnNull()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddLinqSpecification(cfg => cfg.AddSpecification<LinqTestSpec>());

        using var provider = services.BuildServiceProvider();
        var spec = provider.GetRequiredService<LinqTestSpec>();
        ISpecification untypedSpec = spec;

        var filter = new LinqTestFilter { Id = 2, Name = "beta" };
        var typedPredicate = spec.CreateFilterExpression(filter);
        var untypedLambda = untypedSpec.CreateFilterExpression((object)filter);

        untypedLambda.Should().BeAssignableTo<Expression<Func<LinqTestModel, bool>>>();
        var untypedPredicate = (Expression<Func<LinqTestModel, bool>>)untypedLambda;

        var rows = new[]
        {
            new LinqTestModel { Id = 1, Name = "alpha" },
            new LinqTestModel { Id = 2, Name = "beta" },
            new LinqTestModel { Id = 2, Name = "gamma" },
        };

        var expectedIds = rows.AsQueryable().Where(typedPredicate).Select(m => m.Id).ToArray();
        var actualIds = rows.AsQueryable().Where(untypedPredicate).Select(m => m.Id).ToArray();

        actualIds.Should().Equal(expectedIds).And.Equal(2);

        var nullAct = () => untypedSpec.CreateFilterExpression(null!);
        nullAct.Should().Throw<ArgumentNullException>();
    }
}

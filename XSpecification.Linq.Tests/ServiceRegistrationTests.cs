using System;
using System.Linq.Expressions;

using FluentAssertions;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

using NUnit.Framework;

using XSpecification.Linq.Handlers;
using XSpecification.Linq.Tests.Specs;

using Options = XSpecification.Core.Options;

namespace XSpecification.Linq.Tests;

[TestFixture]
public class ServiceRegistrationTests
{
    private sealed class NonBaseSpecification : ISpecification
    {
        public bool WasCalled { get; private set; }

        public LambdaExpression CreateFilterExpression(object filter)
        {
            WasCalled = true;
            Expression<Func<LinqTestModel, bool>> expr = _ => true;
            return expr;
        }
    }

    [Test]
    public void AddLinqSpecification_RegistersDefaultHandlersInExactOrder_AndConfiguresOptions()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddLinqSpecification(cfg => cfg.AddSpecification<LinqTestSpec>())
            .Configure(o => o.DisablePropertyAutoHandling = true);

        using var provider = services.BuildServiceProvider();

        var handlers = provider.GetRequiredService<LinqFilterHandlerCollection>();
        handlers.Should().Equal(
            typeof(ConstantFilterHandler),
            typeof(EnumerableFilterHandler),
            typeof(NullableFilterHandler),
            typeof(ListFilterHandler),
            typeof(StringFilterHandler),
            typeof(RangeFilterHandler));

        provider.GetRequiredService<IOptions<Options>>().Value.DisablePropertyAutoHandling.Should().BeTrue();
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
}

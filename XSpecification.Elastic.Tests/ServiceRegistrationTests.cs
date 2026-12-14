using System;

using FluentAssertions;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

using Nest;

using NUnit.Framework;

using XSpecification.Elastic.Tests.Specs;
using XSpecification.Elasticsearch;
using XSpecification.Elasticsearch.Handlers;

using Options = XSpecification.Core.Options;

namespace XSpecification.Elastic.Tests;

[TestFixture]
public class ServiceRegistrationTests
{
    private sealed class NonBaseSpecification : ISpecification
    {
        public bool WasCalled { get; private set; }

        public QueryContainer CreateFilterQuery(object filter)
        {
            WasCalled = true;
            return new QueryContainer();
        }
    }

    [Test]
    public void AddElasticSpecification_RegistersDefaultHandlersInExactOrder_AndConfiguresOptions()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddElasticSpecification(cfg => cfg.AddSpecification<LinqTestSpec>())
            .Configure(o => o.DisablePropertyAutoHandling = true);

        using var provider = services.BuildServiceProvider();

        var handlers = provider.GetRequiredService<ElasticFilterHandlerCollection>();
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
        services.AddElasticSpecification(cfg => cfg.AddSpecification<LinqTestSpec>());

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
        services.AddElasticSpecification(cfg =>
        {
            cfg.AddSpecification<UnhandledTestSpec>();
            cfg.AddSpecification<UnhandledTestSpec>();
        });

        using var provider = services.BuildServiceProvider();

        var act = () => provider.ValidateSpecifications();
        act.Should().Throw<AggregateException>()
            .Which.InnerExceptions.Should().HaveCount(2);
    }
}

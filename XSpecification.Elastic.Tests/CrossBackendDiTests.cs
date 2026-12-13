using System;
using System.Linq;
using System.Text.Json.Nodes;

using FluentAssertions;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

using NUnit.Framework;

using XSpecification.Elasticsearch;
using XSpecification.Elasticsearch.Pipeline;
using XSpecification.Linq;
using XSpecification.Linq.Pipeline;

namespace XSpecification.Elastic.Tests;

[TestFixture]
public class CrossBackendDiTests
{
    [Test]
    public void Linq_Strict_And_Elastic_AutoHandling_Stay_Isolated_In_Shared_ServiceCollection()
    {
        var services = new ServiceCollection();
        services.AddLogging(c => c.AddDebug());
        services.AddLinqSpecification(
            cfg => cfg.AddSpecification<StrictLinqSpec>(),
            cfg => cfg.DisablePropertyAutoHandling = true);
        services.AddElasticSpecification(
            cfg => cfg.AddSpecification<AutoElasticSpec>(),
            cfg => cfg.DisablePropertyAutoHandling = false);

        using var provider = services.BuildServiceProvider();

        provider.GetRequiredService<LinqSpecificationConfiguration>().DisablePropertyAutoHandling.Should().BeTrue();
        provider.GetRequiredService<ElasticSpecificationConfiguration>().DisablePropertyAutoHandling.Should().BeFalse();

        var linqSpec = provider.GetRequiredService<StrictLinqSpec>();
        var elasticSpec = provider.GetRequiredService<AutoElasticSpec>();

        ReferenceEquals(provider.GetRequiredService<XSpecification.Linq.ISpecification>(), linqSpec).Should().BeTrue();
        ReferenceEquals(provider.GetRequiredService<XSpecification.Elasticsearch.ISpecification>(), elasticSpec).Should().BeTrue();

        var filter = new SharedFilter { Name = "alice" };

        var linqAct = () => linqSpec.CreateFilterExpression(filter);
        linqAct.Should().Throw<InvalidOperationException>()
            .Which.Message.Should().Contain(nameof(SharedFilter.Name));

        var linqValidateAct = () => XSpecification.Linq.ServiceRegistrationExtensions.ValidateSpecifications(provider);
        linqValidateAct.Should().Throw<AggregateException>()
            .Which.InnerExceptions.Should().ContainSingle()
            .Which.Should().BeOfType<InvalidOperationException>()
            .Which.Message.Should().Contain(nameof(SharedFilter.Name));

        var elasticValidateAct = () => XSpecification.Elasticsearch.ServiceRegistrationExtensions.ValidateSpecifications(provider);
        elasticValidateAct.Should().NotThrow();

        var query = elasticSpec.CreateFilterQuery(filter);
        var json = JsonNode.Parse(query.ToPrettyString())!.AsObject();
        var filterClause = json["bool"]!["filter"]!;
        filterClause["term"]!["name"]!["value"]!.GetValue<string>().Should().Be("alice");
    }

    [Test]
    public void Elastic_Strict_And_Linq_AutoHandling_Stay_Isolated_In_Shared_ServiceCollection()
    {
        var services = new ServiceCollection();
        services.AddLogging(c => c.AddDebug());
        services.AddElasticSpecification(
            cfg => cfg.AddSpecification<StrictElasticSpec>(),
            cfg => cfg.DisablePropertyAutoHandling = true);
        services.AddLinqSpecification(
            cfg => cfg.AddSpecification<AutoLinqSpec>(),
            cfg => cfg.DisablePropertyAutoHandling = false);

        using var provider = services.BuildServiceProvider();

        provider.GetRequiredService<ElasticSpecificationConfiguration>().DisablePropertyAutoHandling.Should().BeTrue();
        provider.GetRequiredService<LinqSpecificationConfiguration>().DisablePropertyAutoHandling.Should().BeFalse();

        var linqSpec = provider.GetRequiredService<AutoLinqSpec>();
        var elasticSpec = provider.GetRequiredService<StrictElasticSpec>();

        var filter = new SharedFilter { Name = "alice" };

        var elasticAct = () => elasticSpec.CreateFilterQuery(filter);
        elasticAct.Should().Throw<InvalidOperationException>()
            .Which.Message.Should().Contain(nameof(SharedFilter.Name));

        var linqValidateAct = () => XSpecification.Linq.ServiceRegistrationExtensions.ValidateSpecifications(provider);
        linqValidateAct.Should().NotThrow();

        var rows = new[]
        {
            new SharedModel { Name = "alice" },
            new SharedModel { Name = "bob" },
        };
        var matched = rows.AsQueryable().Where(linqSpec.CreateFilterExpression(filter)).ToArray();
        matched.Should().ContainSingle().Which.Name.Should().Be("alice");
    }

    public sealed class SharedModel
    {
        public string Name { get; set; } = string.Empty;
    }

    public sealed class SharedFilter
    {
        public string? Name { get; set; }
    }

    public sealed class StrictLinqSpec : XSpecification.Linq.SpecificationBase<SharedModel, SharedFilter>
    {
        public StrictLinqSpec(
            ILogger<StrictLinqSpec> logger,
            LinqSpecificationConfiguration configuration,
            IFilterHandlerPipeline<SharedModel> handlerPipeline)
            : base(logger, configuration, handlerPipeline)
        {
        }
    }

    public sealed class AutoLinqSpec : XSpecification.Linq.SpecificationBase<SharedModel, SharedFilter>
    {
        public AutoLinqSpec(
            ILogger<AutoLinqSpec> logger,
            LinqSpecificationConfiguration configuration,
            IFilterHandlerPipeline<SharedModel> handlerPipeline)
            : base(logger, configuration, handlerPipeline)
        {
        }
    }

    public sealed class AutoElasticSpec : XSpecification.Elasticsearch.SpecificationBase<SharedModel, SharedFilter>
    {
        public AutoElasticSpec(
            ILogger<AutoElasticSpec> logger,
            ElasticSpecificationConfiguration configuration,
            IFilterHandlerPipeline handlerPipeline)
            : base(logger, configuration, handlerPipeline)
        {
        }
    }

    public sealed class StrictElasticSpec : XSpecification.Elasticsearch.SpecificationBase<SharedModel, SharedFilter>
    {
        public StrictElasticSpec(
            ILogger<StrictElasticSpec> logger,
            ElasticSpecificationConfiguration configuration,
            IFilterHandlerPipeline handlerPipeline)
            : base(logger, configuration, handlerPipeline)
        {
        }
    }
}

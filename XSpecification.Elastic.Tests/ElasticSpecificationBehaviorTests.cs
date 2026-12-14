using System;
using System.Linq.Expressions;
using System.Reflection;

using FluentAssertions;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using Nest;

using Newtonsoft.Json.Linq;

using NUnit.Framework;

using XSpecification.Core;
using XSpecification.Elasticsearch;
using XSpecification.Elasticsearch.Pipeline;

using Options = XSpecification.Core.Options;

namespace XSpecification.Elastic.Tests;

[TestFixture]
public class ElasticSpecificationBehaviorTests
{
    private sealed class NestedInfo
    {
        public string? Title { get; set; }
    }

    private sealed class BehaviorModel
    {
        public int Id { get; set; }

        public string? Name { get; set; }

        [Text]
        public string? Description { get; set; }

        public NestedInfo Nested { get; set; } = new();
    }

    private sealed class BehaviorFilter
    {
        public int? Id { get; set; }

        public StringFilter? Name { get; set; }

        public StringFilter? Description { get; set; }

        public string? NestedTitle { get; set; }

        public string? FilterClauseFirst { get; set; }

        public string? MustClauseSecond { get; set; }

        public string? Ignored { get; set; }
    }

    private sealed class BehaviorSpec : SpecificationBase<BehaviorModel, BehaviorFilter>
    {
        public BehaviorSpec(
            ILogger<BehaviorSpec> logger,
            IOptions<Options> options,
            IFilterHandlerPipeline handlerPipeline)
            : base(logger, options, handlerPipeline)
        {
            HandleField(f => f.NestedTitle, m => m.Nested.Title);
            HandleField(f => f.FilterClauseFirst, (_, f) =>
                f.FilterClauseFirst != null
                    ? +(QueryContainer)new TermQuery { Field = "filterField", Value = f.FilterClauseFirst }
                    : null);
            HandleField(f => f.MustClauseSecond, (_, f) =>
                f.MustClauseSecond != null
                    ? new TermQuery { Field = "mustField", Value = f.MustClauseSecond }
                    : null);
            IgnoreField(f => f.Ignored);
        }

        public string ExposeGetIndexFieldName<TProp>(Expression<Func<BehaviorModel, TProp>> expr)
            => GetIndexFieldName<TProp>(expr);

        public string ExposeGetIndexFieldName<T, TProp>(Expression<Func<T, TProp>> expr)
            => GetIndexFieldName<T, TProp>(expr);

        public QueryContainer? ExposeCreateQuery<TProp>(
            PropertyInfo filterProp,
            Expression<Func<BehaviorModel, TProp>>? modelProp,
            object? sourceValue)
            => CreateQueryFromFilterProperty(filterProp, modelProp, sourceValue);
    }

    private static ServiceProvider BuildProvider(bool disableAutoHandling = false)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddElasticSpecification(cfg => cfg.AddSpecification<BehaviorSpec>())
            .Configure(o => o.DisablePropertyAutoHandling = disableAutoHandling);
        return services.BuildServiceProvider();
    }

    [Test]
    public void EmptyFilter_ProducesConditionlessQuery()
    {
        using var provider = BuildProvider();
        var spec = provider.GetRequiredService<BehaviorSpec>();

        var query = spec.CreateFilterQuery(new BehaviorFilter());

        ((IQueryContainer)query).IsConditionless.Should().BeTrue();
    }

    [Test]
    public void MultiFieldAndNestedPropertyFilter_ProducesExpectedCamelCaseJson()
    {
        using var provider = BuildProvider();
        var spec = provider.GetRequiredService<BehaviorSpec>();

        var query = spec.CreateFilterQuery(new BehaviorFilter
        {
            Id = 7,
            Name = new StringFilter("alpha") { StartsWith = true },
            Description = new StringFilter("search term") { Contains = true },
            NestedTitle = "hello",
            Ignored = "not-used",
        });

        AssertJsonEquals(
            query,
            """
            {
              "bool": {
                "must": [
                  { "term": { "id": { "value": 7 } } },
                  { "wildcard": { "name": { "value": "alpha*" } } },
                  { "match": { "description": { "query": "search term" } } },
                  { "term": { "nested.title": { "value": "hello" } } }
                ]
              }
            }
            """);
    }

    [Test]
    public void CombineResults_OrdersNonFilterQueriesBeforeBoolFilterQueries()
    {
        using var provider = BuildProvider();
        var spec = provider.GetRequiredService<BehaviorSpec>();

        // FilterClauseFirst is declared before MustClauseSecond on BehaviorFilter,
        // but CombineResults orders by (x.Bool?.Filter?.Any() ?? false) so MustClauseSecond comes first.
        var query = spec.CreateFilterQuery(new BehaviorFilter
        {
            FilterClauseFirst = "f1",
            MustClauseSecond = "m1",
        });

        AssertJsonEquals(
            query,
            """
            {
              "bool": {
                "must": [
                  { "term": { "mustField": { "value": "m1" } } }
                ],
                "filter": [
                  { "term": { "filterField": { "value": "f1" } } }
                ]
              }
            }
            """);
    }

    [Test]
    public void DisablePropertyAutoHandling_SkipsAutoMatchedProperties_ButRunsExplicitHandlers()
    {
        using var provider = BuildProvider(disableAutoHandling: true);
        var spec = provider.GetRequiredService<BehaviorSpec>();

        var query = spec.CreateFilterQuery(new BehaviorFilter
        {
            Id = 99,
            NestedTitle = "explicit-only",
        });

        AssertJsonEquals(query, """{"term":{"nested.title":{"value":"explicit-only"}}}""");
    }

    [Test]
    public void ExplicitISpecificationInterface_CreatesEquivalentQuery()
    {
        using var provider = BuildProvider();
        ISpecification spec = provider.GetRequiredService<BehaviorSpec>();

        var query = spec.CreateFilterQuery(new BehaviorFilter { Id = 12 });

        AssertJsonEquals(query, """{"term":{"id":{"value":12}}}""");
    }

    [Test]
    public void GetIndexFieldName_SupportsBothOverloads()
    {
        using var provider = BuildProvider();
        var spec = provider.GetRequiredService<BehaviorSpec>();

        spec.ExposeGetIndexFieldName(m => m.Nested.Title).Should().Be("nested.title");
        spec.ExposeGetIndexFieldName<NestedInfo, string?>(n => n.Title).Should().Be("title");
    }

    [Test]
    public void ProtectedCreateQueryFromFilterProperty_HandlesNullGuardsAndWrapsExceptions()
    {
        using var provider = BuildProvider();
        var spec = provider.GetRequiredService<BehaviorSpec>();
        var idProp = typeof(BehaviorFilter).GetProperty(nameof(BehaviorFilter.Id))!;
        var titleProp = typeof(BehaviorFilter).GetProperty(nameof(BehaviorFilter.NestedTitle))!;

        spec.ExposeCreateQuery<int>(idProp, null, 1).Should().BeNull();
        spec.ExposeCreateQuery<int>(idProp, m => m.Id, null).Should().BeNull();
        spec.ExposeCreateQuery<string?>(titleProp, m => m.Name, string.Empty).Should().BeNull();

        var act = () => spec.ExposeCreateQuery<int>(idProp, m => m.Id, DateTime.UtcNow);
        act.Should().Throw<AggregateException>()
            .WithMessage("*Unable to create filter*Id*");
    }

    [Test]
    public void RawArrayPropertyInDefaultPipeline_IsHandledByEnumerableFilterHandler()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddElasticSpecification(cfg => cfg.AddSpecification<RawArraySpec>());
        using var provider = services.BuildServiceProvider();

        var spec = provider.GetRequiredService<RawArraySpec>();

        AssertJsonEquals(spec.CreateFilterQuery(new RawArrayFilter { Id = new[] { 1, 2 } }),
            """{"terms":{"id":[1,2]}}""");
        AssertJsonEquals(spec.CreateFilterQuery(new RawArrayFilter { Id = new[] { 7 } }),
            """{"term":{"id":{"value":7}}}""");
    }

    private sealed class RawArrayFilter
    {
        public int[]? Id { get; set; }
    }

    private sealed class RawArraySpec : SpecificationBase<BehaviorModel, RawArrayFilter>
    {
        public RawArraySpec(
            ILogger<RawArraySpec> logger,
            IOptions<Options> options,
            IFilterHandlerPipeline handlerPipeline)
            : base(logger, options, handlerPipeline)
        {
        }
    }

    private static void AssertJsonEquals(QueryContainer container, string expectedJson)
    {
        var actual = container.ToPrettyString();
        JToken.DeepEquals(JToken.Parse(actual), JToken.Parse(expectedJson))
            .Should().BeTrue($"expected {expectedJson} but got {actual}");
    }
}

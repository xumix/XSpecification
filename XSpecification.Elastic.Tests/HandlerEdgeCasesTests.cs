using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json.Nodes;

using Elastic.Clients.Elasticsearch.QueryDsl;

using FluentAssertions;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

using NUnit.Framework;

using XSpecification.Core;
using XSpecification.Core.Pipeline;
using XSpecification.Elasticsearch;
using XSpecification.Elasticsearch.Handlers;
using XSpecification.Elasticsearch.Pipeline;

namespace XSpecification.Elastic.Tests;

[TestFixture]
public class HandlerEdgeCasesTests
{
    private sealed class CustomFilter : IFilter
    {
    }

    private sealed class EdgeModel
    {
        public int Id { get; set; }

        public string? Title { get; set; }

        public string? Keyword { get; set; }

        public DateTime CreatedAt { get; set; }

        public int ListId { get; set; }

        public int EnumId { get; set; }
    }

    private sealed class EdgeFilter
    {
        public int? Id { get; set; }

        public StringFilter? Title { get; set; }

        public StringFilter? Keyword { get; set; }

        public RangeFilter<DateTime>? CreatedAt { get; set; }

        public ListFilter<int>? ListId { get; set; }

        public int[]? EnumId { get; set; }
    }

    private sealed class EdgeSpec : SpecificationBase<EdgeModel, EdgeFilter>
    {
        public EdgeSpec(
            ILogger<EdgeSpec> logger,
            ElasticSpecificationConfiguration configuration,
            IFilterHandlerPipeline handlerPipeline)
            : base(logger, configuration, handlerPipeline)
        {
            ConfigureField(m => m.Title, isFullText: true, boost: 2f, disableScoring: true);
            ConfigureField(m => m.CreatedAt, boost: 1.5f);
            ConfigureField(m => m.ListId, boost: 2.5f);
            ConfigureField(m => m.EnumId, boost: 3.0f);
        }
    }

    private sealed class AlwaysMatchAllSpec : SpecificationBase<EdgeModel, EdgeFilter>
    {
        public AlwaysMatchAllSpec(
            ILogger<AlwaysMatchAllSpec> logger,
            ElasticSpecificationConfiguration configuration,
            IFilterHandlerPipeline handlerPipeline)
            : base(logger, configuration, handlerPipeline)
        {
            IgnoreField(f => f.Id);
            IgnoreField(f => f.Title);
            IgnoreField(f => f.Keyword);
            IgnoreField(f => f.CreatedAt);
            IgnoreField(f => f.ListId);
            IgnoreField(f => f.EnumId);
        }
    }

    private sealed class IdOnlySpec : SpecificationBase<EdgeModel, EdgeFilter>
    {
        public IdOnlySpec(
            ILogger<IdOnlySpec> logger,
            ElasticSpecificationConfiguration configuration,
            IFilterHandlerPipeline handlerPipeline)
            : base(logger, configuration, handlerPipeline)
        {
            IgnoreField(f => f.Title);
            IgnoreField(f => f.Keyword);
            IgnoreField(f => f.CreatedAt);
            IgnoreField(f => f.ListId);
            IgnoreField(f => f.EnumId);
        }
    }

    [Test]
    public void BuiltIn_Handlers_CanHandle_Matches_Expected_Filter_Values()
    {
        var constant = new ConstantFilterHandler(NullLogger<ConstantFilterHandler>.Instance);
        var enumerable = new EnumerableFilterHandler(NullLogger<EnumerableFilterHandler>.Instance);
        var nullable = new NullableFilterHandler(NullLogger<NullableFilterHandler>.Instance);
        var boolHandler = new BoolFilterHandler(NullLogger<BoolFilterHandler>.Instance);
        var list = new ListFilterHandler(NullLogger<ListFilterHandler>.Instance);
        var stringHandler = new StringFilterHandler(NullLogger<StringFilterHandler>.Instance);
        var range = new RangeFilterHandler(NullLogger<RangeFilterHandler>.Instance);

        var cases = new (object? Value, bool Const, bool Enum, bool Null, bool Bool, bool List, bool Str, bool Range)[]
        {
            (null, false, false, false, false, false, false, false),
            (42, true, false, false, false, false, false, false),
            (true, true, false, false, false, false, false, false),
            ("abc", true, false, false, false, false, false, false),
            (new[] { 1, 2 }, false, true, false, false, false, false, false),
            (new BoolFilter { Value = true }, false, false, true, true, false, false, false),
            (new ListFilter<int>(1, 2), false, false, true, false, true, false, false),
            (new StringFilter("abc"), false, false, true, false, false, true, false),
            (new RangeFilter<int> { Start = 1 }, false, false, true, false, false, false, true),
            (new CustomFilter(), false, false, false, false, false, false, false),
        };

        foreach (var testCase in cases)
        {
            var ctx = new QueryContext
            {
                IndexFieldName = "field",
                FilterPropertyValue = testCase.Value,
            };

            constant.CanHandle(ctx).Should().Be(testCase.Const, "ConstantFilterHandler for {0}", testCase.Value);
            enumerable.CanHandle(ctx).Should().Be(testCase.Enum, "EnumerableFilterHandler for {0}", testCase.Value);
            nullable.CanHandle(ctx).Should().Be(testCase.Null, "NullableFilterHandler for {0}", testCase.Value);
            boolHandler.CanHandle(ctx).Should().Be(testCase.Bool, "BoolFilterHandler for {0}", testCase.Value);
            list.CanHandle(ctx).Should().Be(testCase.List, "ListFilterHandler for {0}", testCase.Value);
            stringHandler.CanHandle(ctx).Should().Be(testCase.Str, "StringFilterHandler for {0}", testCase.Value);
            range.CanHandle(ctx).Should().Be(testCase.Range, "RangeFilterHandler for {0}", testCase.Value);
        }
    }

    [Test]
    public void StringFilterHandler_Flag_Precedence_Is_Contains_Over_StartsWith_Over_EndsWith()
    {
        using var provider = BuildProvider(cfg => cfg.AddSpecification<EdgeSpec>());
        var spec = provider.GetRequiredService<EdgeSpec>();

        var allFlagsQuery = spec.CreateFilterQuery(new EdgeFilter
        {
            Keyword = new StringFilter("val") { Contains = true, StartsWith = true, EndsWith = true },
        });
        var allFlagsClause = AsClauses(ParseQuery(allFlagsQuery)["bool"]!["filter"]).Should().ContainSingle().Subject;
        allFlagsClause["wildcard"]!["keyword"]!["value"]!.GetValue<string>().Should().Be("*val*");

        var startsAndEndsQuery = spec.CreateFilterQuery(new EdgeFilter
        {
            Keyword = new StringFilter("val") { StartsWith = true, EndsWith = true },
        });
        var startsAndEndsClause = AsClauses(ParseQuery(startsAndEndsQuery)["bool"]!["filter"]).Should().ContainSingle().Subject;
        startsAndEndsClause["wildcard"]!["keyword"]!["value"]!.GetValue<string>().Should().Be("val*");
    }

    [Test]
    public void StringFilterHandler_FullText_With_DisableScoring_True_Emits_Match_And_MatchPhrase_In_BoolFilter_Without_Boost()
    {
        using var provider = BuildProvider(cfg => cfg.AddSpecification<EdgeSpec>());
        var spec = provider.GetRequiredService<EdgeSpec>();

        var containsJson = ParseQuery(spec.CreateFilterQuery(new EdgeFilter
        {
            Title = new StringFilter("hello") { Contains = true },
        }));
        var containsBool = containsJson["bool"]!.AsObject();
        containsBool.ContainsKey("must").Should().BeFalse();
        var containsClause = AsClauses(containsBool["filter"]).Should().ContainSingle().Subject;
        var matchBody = containsClause["match"]!["title"]!.AsObject();
        matchBody["query"]!.GetValue<string>().Should().Be("hello");
        matchBody.ContainsKey("boost").Should().BeFalse();

        var exactJson = ParseQuery(spec.CreateFilterQuery(new EdgeFilter
        {
            Title = new StringFilter("hello world"),
        }));
        var exactBool = exactJson["bool"]!.AsObject();
        exactBool.ContainsKey("must").Should().BeFalse();
        var exactClause = AsClauses(exactBool["filter"]).Should().ContainSingle().Subject;
        var matchPhraseBody = exactClause["match_phrase"]!["title"]!.AsObject();
        matchPhraseBody["query"]!.GetValue<string>().Should().Be("hello world");
        matchPhraseBody.ContainsKey("boost").Should().BeFalse();
    }

    [Test]
    public void RangeFilterHandler_DateTime_Covers_UseStartAsEquals_SingleBounds_And_Scored_Boost()
    {
        var d1 = new DateTime(2026, 5, 1, 0, 0, 0, DateTimeKind.Utc);
        var d2 = new DateTime(2026, 5, 10, 0, 0, 0, DateTimeKind.Utc);

        using var defaultProvider = BuildProvider(cfg => cfg.AddSpecification<EdgeSpec>());
        var defaultSpec = defaultProvider.GetRequiredService<EdgeSpec>();

        // UseStartAsEquals = true with Start != null -> term
        var equalsClause = AsClauses(ParseQuery(defaultSpec.CreateFilterQuery(new EdgeFilter
        {
            CreatedAt = new RangeFilter<DateTime> { Start = d1, End = d2, UseStartAsEquals = true },
        }))["bool"]!["filter"]).Should().ContainSingle().Subject;
        DateTime.Parse(
                equalsClause["term"]!["createdAt"]!["value"]!.GetValue<string>(),
                CultureInfo.InvariantCulture,
                DateTimeStyles.RoundtripKind)
            .Should().Be(d1);

        // UseStartAsEquals = true with Start == null, End != null -> match_all (no clause)
        var nullStartJson = ParseQuery(defaultSpec.CreateFilterQuery(new EdgeFilter
        {
            CreatedAt = new RangeFilter<DateTime> { Start = null, End = d2, UseStartAsEquals = true },
        }));
        nullStartJson.ContainsKey("match_all").Should().BeTrue();
        nullStartJson["match_all"]!.AsObject().Count.Should().Be(0);

        // Start-only date range
        var startOnlyRange = AsClauses(ParseQuery(defaultSpec.CreateFilterQuery(new EdgeFilter
        {
            CreatedAt = new RangeFilter<DateTime> { Start = d1 },
        }))["bool"]!["filter"]).Should().ContainSingle().Subject["range"]!["createdAt"]!.AsObject();
        DateTime.Parse(startOnlyRange["gte"]!.GetValue<string>(), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind)
            .Should().Be(d1);
        startOnlyRange.ContainsKey("lte").Should().BeFalse();
        startOnlyRange.ContainsKey("lt").Should().BeFalse();

        // End-only date range
        var endOnlyRange = AsClauses(ParseQuery(defaultSpec.CreateFilterQuery(new EdgeFilter
        {
            CreatedAt = new RangeFilter<DateTime> { End = d2 },
        }))["bool"]!["filter"]).Should().ContainSingle().Subject["range"]!["createdAt"]!.AsObject();
        DateTime.Parse(endOnlyRange["lte"]!.GetValue<string>(), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind)
            .Should().Be(d2);
        endOnlyRange.ContainsKey("gte").Should().BeFalse();
        endOnlyRange.ContainsKey("gt").Should().BeFalse();

        // Scored + boosted DateRangeQuery
        using var scoredProvider = BuildProvider(
            cfg => cfg.AddSpecification<EdgeSpec>(),
            cfg => cfg.DisableScoring = false);
        var scoredSpec = scoredProvider.GetRequiredService<EdgeSpec>();

        var scoredJson = ParseQuery(scoredSpec.CreateFilterQuery(new EdgeFilter
        {
            Id = 7,
            CreatedAt = new RangeFilter<DateTime> { Start = d1, End = d2 },
        }));
        var scoredBool = scoredJson["bool"]!.AsObject();
        scoredBool.ContainsKey("filter").Should().BeFalse();
        var mustClauses = AsClauses(scoredBool["must"]);
        mustClauses.Should().HaveCount(2);

        var boostedDateRange = mustClauses.Single(c => c.AsObject().ContainsKey("range"))["range"]!["createdAt"]!.AsObject();
        boostedDateRange["boost"]!.GetValue<double>().Should().BeApproximately(1.5d, 1e-6);
        DateTime.Parse(boostedDateRange["gte"]!.GetValue<string>(), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind)
            .Should().Be(d1);
        DateTime.Parse(boostedDateRange["lte"]!.GetValue<string>(), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind)
            .Should().Be(d2);
    }

    [Test]
    public void ListFilterHandler_NonInverted_With_DisableScoring_False_And_Boost_Emits_Terms_In_BoolMust_With_Boost()
    {
        using var provider = BuildProvider(
            cfg => cfg.AddSpecification<EdgeSpec>(),
            cfg => cfg.DisableScoring = false);
        var spec = provider.GetRequiredService<EdgeSpec>();

        var json = ParseQuery(spec.CreateFilterQuery(new EdgeFilter
        {
            Id = 7,
            ListId = new ListFilter<int>(10, 20),
        }));

        var boolObj = json["bool"]!.AsObject();
        boolObj.ContainsKey("filter").Should().BeFalse();
        var mustClauses = AsClauses(boolObj["must"]);
        mustClauses.Should().HaveCount(2);

        var termsObj = mustClauses.Single(c => c.AsObject().ContainsKey("terms"))["terms"]!.AsObject();
        termsObj["boost"]!.GetValue<double>().Should().BeApproximately(2.5d, 1e-6);
        termsObj["listId"]!.AsArray().Select(n => n!.GetValue<int>()).Should().Equal(10, 20);
    }

    [Test]
    public void EnumerableFilterHandler_Scored_With_Boost_And_NullElement_Against_NonNullable_Throws()
    {
        using var provider = BuildProvider(
            cfg => cfg.AddSpecification<EdgeSpec>(),
            cfg => cfg.DisableScoring = false);
        var spec = provider.GetRequiredService<EdgeSpec>();

        var json = ParseQuery(spec.CreateFilterQuery(new EdgeFilter
        {
            Id = 7,
            EnumId = [10, 20],
        }));

        var boolObj = json["bool"]!.AsObject();
        boolObj.ContainsKey("filter").Should().BeFalse();
        var mustClauses = AsClauses(boolObj["must"]);
        mustClauses.Should().HaveCount(2);

        var termsObj = mustClauses.Single(c => c.AsObject().ContainsKey("terms"))["terms"]!.AsObject();
        termsObj["boost"]!.GetValue<double>().Should().BeApproximately(3.0d, 1e-6);
        termsObj["enumId"]!.AsArray().Select(n => n!.GetValue<int>()).Should().Equal(10, 20);

        var handler = new EnumerableFilterHandler(NullLogger<EnumerableFilterHandler>.Instance);
        var ctx = new QueryContext
        {
            IndexFieldName = "enumId",
            ModelProperty = typeof(EdgeModel).GetProperty(nameof(EdgeModel.EnumId)),
            FilterPropertyValue = new int?[] { 1, null },
        };

        var act = () => handler.Handle(ctx, _ => { });
        act.Should().Throw<InvalidOperationException>();
    }

    [Test]
    public void SpecificationCompositionExtensions_Or_With_MatchAll_Returns_MatchAll()
    {
        using var provider = BuildProvider(cfg =>
        {
            cfg.AddSpecification<AlwaysMatchAllSpec>();
            cfg.AddSpecification<IdOnlySpec>();
        });

        var matchAllSpec = provider.GetRequiredService<AlwaysMatchAllSpec>();
        var idOnlySpec = provider.GetRequiredService<IdOnlySpec>();

        // Both specs produce MatchAllQuery -> {"match_all":{}}
        var bothMatchAll = ParseQuery(matchAllSpec.Or(matchAllSpec, new EdgeFilter()));
        bothMatchAll.ContainsKey("match_all").Should().BeTrue();
        bothMatchAll["match_all"]!.AsObject().Count.Should().Be(0);
        bothMatchAll.ContainsKey("bool").Should().BeFalse();

        // MatchAllQuery OR non-scoring BoolQuery -> {"match_all":{}}
        var activeFilter = new EdgeFilter { Id = 42 };
        ParseQuery(idOnlySpec.CreateFilterQuery(activeFilter)).ContainsKey("bool").Should().BeTrue();

        var matchAllLeft = ParseQuery(matchAllSpec.Or(idOnlySpec, activeFilter));
        matchAllLeft.ContainsKey("match_all").Should().BeTrue();
        matchAllLeft["match_all"]!.AsObject().Count.Should().Be(0);
        matchAllLeft.ContainsKey("bool").Should().BeFalse();

        var matchAllRight = ParseQuery(idOnlySpec.Or(matchAllSpec, activeFilter));
        matchAllRight.ContainsKey("match_all").Should().BeTrue();
        matchAllRight["match_all"]!.AsObject().Count.Should().Be(0);
        matchAllRight.ContainsKey("bool").Should().BeFalse();
    }

    private static ServiceProvider BuildProvider(
        Action<IRegistrationConfigurator<ElasticFilterHandlerCollection>> register,
        Action<ElasticSpecificationConfiguration>? configure = null)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddElasticSpecification(register, configure);
        return services.BuildServiceProvider();
    }

    private static JsonObject ParseQuery(Query query)
    {
        var node = JsonNode.Parse(query.ToPrettyString());
        return node!.AsObject();
    }

    private static IReadOnlyList<JsonNode> AsClauses(JsonNode? node)
    {
        node.Should().NotBeNull();
        return node switch
        {
            JsonArray arr => arr.Where(item => item is not null).Select(item => item!).ToArray(),
            JsonObject obj => [obj],
            _ => throw new InvalidOperationException($"Unexpected JSON node type: {node!.GetType().Name}"),
        };
    }
}

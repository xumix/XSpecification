using System;
using System.Reflection;

using FluentAssertions;

using Microsoft.Extensions.Logging.Abstractions;

using Nest;

using Newtonsoft.Json.Linq;

using NUnit.Framework;

using XSpecification.Core;
using XSpecification.Elasticsearch;
using XSpecification.Elasticsearch.Handlers;
using XSpecification.Elasticsearch.Pipeline;

namespace XSpecification.Elastic.Tests.Handlers;

[TestFixture]
public class RangeFilterHandlerTests
{
    private sealed class Model
    {
        public int Score { get; set; }

        [Number(Boost = 2.5)]
        public double BoostedScore { get; set; }

        [Date(Boost = 1.5)]
        public DateTime BoostedDate { get; set; }

        public DateTime CreatedAt { get; set; }
    }

    private sealed class Filter
    {
        public RangeFilter<int>? Score { get; set; }

        public RangeFilter<DateTime>? CreatedAt { get; set; }

        public int? PlainInt { get; set; }
    }

    private static RangeFilterHandler CreateHandler() => new(NullLogger<RangeFilterHandler>.Instance);

    [Test]
    public void CanHandle_MatchesOnlyIRangeFilterProperties()
    {
        var handler = CreateHandler();

        handler.CanHandle(new QueryContext { FilterProperty = typeof(Filter).GetProperty(nameof(Filter.Score)), IndexFieldName = "score" }).Should().BeTrue();
        handler.CanHandle(new QueryContext { FilterProperty = typeof(Filter).GetProperty(nameof(Filter.CreatedAt)), IndexFieldName = "createdAt" }).Should().BeTrue();
        handler.CanHandle(new QueryContext { FilterProperty = typeof(Filter).GetProperty(nameof(Filter.PlainInt)), IndexFieldName = "plainInt" }).Should().BeFalse();
    }

    [Test]
    public void Handle_NumericRanges_CoversStartEndBothUseStartAsEqualsIsExclusiveBoostAndDisableScoring()
    {
        var handler = CreateHandler();
        var scoreProp = typeof(Model).GetProperty(nameof(Model.Score))!;
        var boostedProp = typeof(Model).GetProperty(nameof(Model.BoostedScore))!;

        // !HasValue() -> empty
        var emptyCtx = Run(handler, scoreProp, new RangeFilter<int>(), "score");
        ((IQueryContainer)emptyCtx.QueryContainer).IsConditionless.Should().BeTrue();

        // Start only / End only / Both
        AssertJsonEquals(Run(handler, scoreProp, new RangeFilter<int> { Start = 10 }, "score").QueryContainer,
            """{"range":{"score":{"gte":10.0}}}""");
        AssertJsonEquals(Run(handler, scoreProp, new RangeFilter<int> { End = 20 }, "score").QueryContainer,
            """{"range":{"score":{"lte":20.0}}}""");
        AssertJsonEquals(Run(handler, scoreProp, new RangeFilter<int> { Start = 10, End = 20 }, "score").QueryContainer,
            """{"range":{"score":{"gte":10.0,"lte":20.0}}}""");

        // IsExclusive = true emits gt/lt for numeric ranges
        AssertJsonEquals(Run(handler, scoreProp, new RangeFilter<int> { Start = 10, End = 20, IsExclusive = true }, "score").QueryContainer,
            """{"range":{"score":{"gt":10.0,"lt":20.0}}}""");

        // UseStartAsEquals with Start != null -> TermQuery with double
        AssertJsonEquals(Run(handler, scoreProp, new RangeFilter<int> { Start = 15, End = 30, UseStartAsEquals = true }, "score").QueryContainer,
            """{"term":{"score":{"value":15.0}}}""");

        // UseStartAsEquals with Start == null, End != null -> falls back to NumericRangeQuery
        AssertJsonEquals(Run(handler, scoreProp, new RangeFilter<int> { Start = null, End = 30, UseStartAsEquals = true }, "score").QueryContainer,
            """{"range":{"score":{"lte":30.0}}}""");

        // [Number(Boost = 2.5)] propagates Boost
        AssertJsonEquals(Run(handler, boostedProp, new RangeFilter<double> { Start = 1.0, End = 5.0 }, "boostedScore").QueryContainer,
            """{"range":{"boostedScore":{"boost":2.5,"gte":1.0,"lte":5.0}}}""");

        // DisableScoring = true
        AssertJsonEquals(Run(handler, scoreProp, new RangeFilter<int> { Start = 10 }, "score", disableScoring: true).QueryContainer,
            """{"bool":{"filter":[{"range":{"score":{"gte":10.0}}}]}}""");
    }

    [Test]
    public void Handle_DateTimeRanges_CoversStartEndBothUseStartAsEqualsAndDateBoost()
    {
        var handler = CreateHandler();
        var dateProp = typeof(Model).GetProperty(nameof(Model.CreatedAt))!;
        var boostedDateProp = typeof(Model).GetProperty(nameof(Model.BoostedDate))!;
        var d1 = new DateTime(2026, 5, 1, 0, 0, 0, DateTimeKind.Utc);
        var d2 = new DateTime(2026, 5, 10, 0, 0, 0, DateTimeKind.Utc);

        AssertJsonEquals(Run(handler, dateProp, new RangeFilter<DateTime> { Start = d1 }, "createdAt").QueryContainer,
            """{"range":{"createdAt":{"gte":"2026-05-01T00:00:00Z"}}}""");
        AssertJsonEquals(Run(handler, dateProp, new RangeFilter<DateTime> { End = d2 }, "createdAt").QueryContainer,
            """{"range":{"createdAt":{"lte":"2026-05-10T00:00:00Z"}}}""");
        AssertJsonEquals(Run(handler, dateProp, new RangeFilter<DateTime> { Start = d1, End = d2 }, "createdAt").QueryContainer,
            """{"range":{"createdAt":{"gte":"2026-05-01T00:00:00Z","lte":"2026-05-10T00:00:00Z"}}}""");
        AssertJsonEquals(Run(handler, dateProp, new RangeFilter<DateTime> { Start = d1, End = d2, IsExclusive = true }, "createdAt").QueryContainer,
            """{"range":{"createdAt":{"gt":"2026-05-01T00:00:00Z","lt":"2026-05-10T00:00:00Z"}}}""");
        AssertJsonEquals(Run(handler, dateProp, new RangeFilter<DateTime> { Start = d1, End = d2, UseStartAsEquals = true }, "createdAt").QueryContainer,
            """{"term":{"createdAt":{"value":"2026-05-01T00:00:00Z"}}}""");
        AssertJsonEquals(Run(handler, dateProp, new RangeFilter<DateTime> { Start = null, End = d2, UseStartAsEquals = true }, "createdAt").QueryContainer,
            """{"range":{"createdAt":{"lte":"2026-05-10T00:00:00Z"}}}""");

        // [Date(Boost = 1.5)] propagates Boost
        AssertJsonEquals(Run(handler, boostedDateProp, new RangeFilter<DateTime> { Start = d1 }, "boostedDate").QueryContainer,
            """{"range":{"boostedDate":{"boost":1.5,"gte":"2026-05-01T00:00:00Z"}}}""");
    }

    private static QueryContext Run(
        RangeFilterHandler handler,
        PropertyInfo modelProp,
        IRangeFilter filter,
        string fieldName,
        bool disableScoring = false)
    {
        var nextCalled = false;
        var ctx = new QueryContext
        {
            FilterProperty = typeof(Filter).GetProperty(nameof(Filter.Score)),
            FilterPropertyValue = filter,
            ModelProperty = modelProp,
            IndexFieldName = fieldName,
            DisableScoring = disableScoring,
        };

        handler.Handle(ctx, _ => nextCalled = true);
        nextCalled.Should().BeTrue();
        return ctx;
    }

    private static void AssertJsonEquals(QueryContainer container, string expectedJson)
    {
        var actual = container.ToPrettyString();
        JToken.DeepEquals(JToken.Parse(actual), JToken.Parse(expectedJson))
            .Should().BeTrue($"expected {expectedJson} but got {actual}");
    }
}

using System;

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
public class ListFilterHandlerTests
{
    private sealed class Model
    {
        public int Id { get; set; }
    }

    private sealed class Filter
    {
        public ListFilter<int>? ListProp { get; set; }

        public int[]? RawArray { get; set; }
    }

    private static ListFilterHandler CreateHandler() => new(NullLogger<ListFilterHandler>.Instance);

    [Test]
    public void CanHandle_MatchesOnlyIListFilterProperties()
    {
        var handler = CreateHandler();

        handler.CanHandle(new QueryContext { FilterProperty = typeof(Filter).GetProperty(nameof(Filter.ListProp)), IndexFieldName = "id" }).Should().BeTrue();
        handler.CanHandle(new QueryContext { FilterProperty = typeof(Filter).GetProperty(nameof(Filter.RawArray)), IndexFieldName = "id" }).Should().BeFalse();
    }

    [Test]
    public void Handle_CoversNoValueEmptySingleMultipleInvertedAndDisableScoring()
    {
        var handler = CreateHandler();
        var filterProp = typeof(Filter).GetProperty(nameof(Filter.ListProp))!;
        var modelProp = typeof(Model).GetProperty(nameof(Model.Id))!;

        // !HasValue() -> empty container, calls next
        var emptyNext = false;
        var noValCtx = new QueryContext { FilterProperty = filterProp, FilterPropertyValue = new ListFilter<int>(), ModelProperty = modelProp, IndexFieldName = "id" };
        handler.Handle(noValCtx, _ => emptyNext = true);
        emptyNext.Should().BeTrue();
        ((IQueryContainer)noValCtx.QueryContainer).IsConditionless.Should().BeTrue();

        // 0 elements (non-null empty list) -> verbatim terms
        var zeroCtx = new QueryContext { FilterProperty = filterProp, FilterPropertyValue = new ListFilter<int>(Array.Empty<int>()), ModelProperty = modelProp, IndexFieldName = "id" };
        handler.Handle(zeroCtx, _ => { });
        AssertJsonEquals(zeroCtx.QueryContainer, """{"terms":{"id":[]}}""");

        // 1 element -> term
        var oneCtx = new QueryContext { FilterProperty = filterProp, FilterPropertyValue = new ListFilter<int>(5), ModelProperty = modelProp, IndexFieldName = "id" };
        handler.Handle(oneCtx, _ => { });
        AssertJsonEquals(oneCtx.QueryContainer, """{"term":{"id":{"value":5}}}""");

        // Multiple elements -> terms
        var multiCtx = new QueryContext { FilterProperty = filterProp, FilterPropertyValue = new ListFilter<int>(1, 2), ModelProperty = modelProp, IndexFieldName = "id" };
        handler.Handle(multiCtx, _ => { });
        AssertJsonEquals(multiCtx.QueryContainer, """{"terms":{"id":[1,2]}}""");

        // Inverted -> bool.must_not
        var invCtx = new QueryContext { FilterProperty = filterProp, FilterPropertyValue = new ListFilter<int>(1, 2) { IsInverted = true }, ModelProperty = modelProp, IndexFieldName = "id" };
        handler.Handle(invCtx, _ => { });
        AssertJsonEquals(invCtx.QueryContainer, """{"bool":{"must_not":[{"terms":{"id":[1,2]}}]}}""");

        // DisableScoring = true
        var noScoreCtx = new QueryContext { FilterProperty = filterProp, FilterPropertyValue = new ListFilter<int>(1, 2), ModelProperty = modelProp, IndexFieldName = "id", DisableScoring = true };
        handler.Handle(noScoreCtx, _ => { });
        AssertJsonEquals(noScoreCtx.QueryContainer, """{"bool":{"filter":[{"terms":{"id":[1,2]}}]}}""");
    }

    private static void AssertJsonEquals(QueryContainer container, string expectedJson)
    {
        var actual = container.ToPrettyString();
        JToken.DeepEquals(JToken.Parse(actual), JToken.Parse(expectedJson))
            .Should().BeTrue($"expected {expectedJson} but got {actual}");
    }
}

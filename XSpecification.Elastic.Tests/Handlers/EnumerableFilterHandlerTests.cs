using System;
using System.Collections.Generic;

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
public class EnumerableFilterHandlerTests
{
    private sealed class Model
    {
        public int Id { get; set; }
    }

    private static EnumerableFilterHandler CreateHandler() => new(NullLogger<EnumerableFilterHandler>.Instance);

    [Test]
    public void CanHandle_MatchesRawEnumerables_AndRejectsStringListFilterAndScalar()
    {
        var handler = CreateHandler();

        handler.CanHandle(new QueryContext { FilterPropertyValue = new[] { 1, 2 }, IndexFieldName = "id" }).Should().BeTrue();
        handler.CanHandle(new QueryContext { FilterPropertyValue = new List<string> { "a" }, IndexFieldName = "name" }).Should().BeTrue();

        handler.CanHandle(new QueryContext { FilterPropertyValue = "abc", IndexFieldName = "name" }).Should().BeFalse();
        handler.CanHandle(new QueryContext { FilterPropertyValue = new ListFilter<int>(1), IndexFieldName = "id" }).Should().BeFalse();
        handler.CanHandle(new QueryContext { FilterPropertyValue = 1, IndexFieldName = "id" }).Should().BeFalse();
    }

    [Test]
    public void Handle_EmitsVerbatimTermsForEmpty_TermForSingle_TermsForMultiple_AndSupportsDisableScoring()
    {
        var handler = CreateHandler();
        var idProp = typeof(Model).GetProperty(nameof(Model.Id))!;

        // 0 elements -> TermsQuery with IsVerbatim = true
        var emptyCtx = new QueryContext
        {
            FilterPropertyValue = Array.Empty<int>(),
            ModelProperty = idProp,
            IndexFieldName = "id",
        };
        var nextCalled = false;
        handler.Handle(emptyCtx, _ => nextCalled = true);
        nextCalled.Should().BeTrue();
        ((IQueryContainer)emptyCtx.QueryContainer).Terms.IsVerbatim.Should().BeTrue();
        AssertJsonEquals(emptyCtx.QueryContainer, """{"terms":{"id":[]}}""");

        // 1 element -> TermQuery optimization
        var singleCtx = new QueryContext
        {
            FilterPropertyValue = new[] { 7 },
            ModelProperty = idProp,
            IndexFieldName = "id",
        };
        handler.Handle(singleCtx, _ => { });
        ((IQueryContainer)singleCtx.QueryContainer).Term.Should().NotBeNull();
        AssertJsonEquals(singleCtx.QueryContainer, """{"term":{"id":{"value":7}}}""");

        // 2+ elements -> TermsQuery
        var multiCtx = new QueryContext
        {
            FilterPropertyValue = new[] { 1, 2, 3 },
            ModelProperty = idProp,
            IndexFieldName = "id",
        };
        handler.Handle(multiCtx, _ => { });
        ((IQueryContainer)multiCtx.QueryContainer).Terms.Should().NotBeNull();
        AssertJsonEquals(multiCtx.QueryContainer, """{"terms":{"id":[1,2,3]}}""");

        // DisableScoring = true
        var filterCtx = new QueryContext
        {
            FilterPropertyValue = new[] { 1, 2 },
            ModelProperty = idProp,
            IndexFieldName = "id",
            DisableScoring = true,
        };
        handler.Handle(filterCtx, _ => { });
        ((IQueryContainer)filterCtx.QueryContainer).Bool.Filter.Should().HaveCount(1);
        AssertJsonEquals(filterCtx.QueryContainer, """{"bool":{"filter":[{"terms":{"id":[1,2]}}]}}""");
    }

    private static void AssertJsonEquals(QueryContainer container, string expectedJson)
    {
        var actual = container.ToPrettyString();
        JToken.DeepEquals(JToken.Parse(actual), JToken.Parse(expectedJson))
            .Should().BeTrue($"expected {expectedJson} but got {actual}");
    }
}

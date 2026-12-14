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
public class NullableFilterHandlerTests
{
    private sealed class Filter
    {
        public StringFilter? Name { get; set; }

        public int? Scalar { get; set; }
    }

    private static NullableFilterHandler CreateHandler() => new(NullLogger<NullableFilterHandler>.Instance);

    [Test]
    public void CanHandle_MatchesOnlyINullableFilterProperties()
    {
        var handler = CreateHandler();

        handler.CanHandle(new QueryContext { FilterProperty = typeof(Filter).GetProperty(nameof(Filter.Name)), IndexFieldName = "name" }).Should().BeTrue();
        handler.CanHandle(new QueryContext { FilterProperty = typeof(Filter).GetProperty(nameof(Filter.Scalar)), IndexFieldName = "scalar" }).Should().BeFalse();
    }

    [Test]
    public void Handle_EmitsExistsOrMustNotExists_ShortCircuitsWhenMatched_AndCallsNextOtherwise()
    {
        var handler = CreateHandler();
        var prop = typeof(Filter).GetProperty(nameof(Filter.Name))!;

        // IsNull -> !ExistsQuery, does not call next
        var isNullNext = false;
        var isNullCtx = new QueryContext
        {
            FilterProperty = prop,
            FilterPropertyValue = new StringFilter { IsNull = true },
            IndexFieldName = "name",
        };
        handler.Handle(isNullCtx, _ => isNullNext = true);
        isNullNext.Should().BeFalse();
        AssertJsonEquals(isNullCtx.QueryContainer, """{"bool":{"must_not":[{"exists":{"field":"name"}}]}}""");

        // IsNotNull -> ExistsQuery, does not call next
        var isNotNullNext = false;
        var isNotNullCtx = new QueryContext
        {
            FilterProperty = prop,
            FilterPropertyValue = new StringFilter { IsNotNull = true },
            IndexFieldName = "name",
        };
        handler.Handle(isNotNullCtx, _ => isNotNullNext = true);
        isNotNullNext.Should().BeFalse();
        AssertJsonEquals(isNotNullCtx.QueryContainer, """{"exists":{"field":"name"}}""");

        // DisableScoring = true with IsNotNull
        var filterCtx = new QueryContext
        {
            FilterProperty = prop,
            FilterPropertyValue = new StringFilter { IsNotNull = true },
            IndexFieldName = "name",
            DisableScoring = true,
        };
        handler.Handle(filterCtx, _ => { });
        AssertJsonEquals(filterCtx.QueryContainer, """{"bool":{"filter":[{"exists":{"field":"name"}}]}}""");

        // Neither flag set -> calls next, leaves container empty
        var passthroughNext = false;
        var passthroughCtx = new QueryContext
        {
            FilterProperty = prop,
            FilterPropertyValue = new StringFilter("abc"),
            IndexFieldName = "name",
        };
        handler.Handle(passthroughCtx, _ => passthroughNext = true);
        passthroughNext.Should().BeTrue();
        ((IQueryContainer)passthroughCtx.QueryContainer).IsConditionless.Should().BeTrue();
    }

    private static void AssertJsonEquals(QueryContainer container, string expectedJson)
    {
        var actual = container.ToPrettyString();
        JToken.DeepEquals(JToken.Parse(actual), JToken.Parse(expectedJson))
            .Should().BeTrue($"expected {expectedJson} but got {actual}");
    }
}

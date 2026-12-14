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
public class ConstantFilterHandlerTests
{
    private static ConstantFilterHandler CreateHandler() => new(NullLogger<ConstantFilterHandler>.Instance);

    [Test]
    public void CanHandle_ReturnsTrueForNonIFilter_AndFalseForIFilter()
    {
        var handler = CreateHandler();

        handler.CanHandle(new QueryContext { FilterPropertyValue = 42, IndexFieldName = "id" }).Should().BeTrue();
        handler.CanHandle(new QueryContext { FilterPropertyValue = "abc", IndexFieldName = "name" }).Should().BeTrue();

        // Characterization: raw IEnumerable is not IFilter, so ConstantFilterHandler.CanHandle returns true.
        handler.CanHandle(new QueryContext { FilterPropertyValue = new[] { 1, 2 }, IndexFieldName = "id" }).Should().BeTrue();

        handler.CanHandle(new QueryContext { FilterPropertyValue = new ListFilter<int>(1), IndexFieldName = "id" }).Should().BeFalse();
        handler.CanHandle(new QueryContext { FilterPropertyValue = new StringFilter("a"), IndexFieldName = "name" }).Should().BeFalse();
        handler.CanHandle(new QueryContext { FilterPropertyValue = new RangeFilter<int> { Start = 1 }, IndexFieldName = "id" }).Should().BeFalse();
    }

    [Test]
    public void Handle_GeneratesTermQuery_AndWrapsInBoolFilterWhenDisableScoringIsTrue()
    {
        var handler = CreateHandler();

        var nextCalled = false;
        var scoredContext = new QueryContext { FilterPropertyValue = 42, IndexFieldName = "id", DisableScoring = false };
        handler.Handle(scoredContext, _ => nextCalled = true);

        nextCalled.Should().BeTrue();
        ((IQueryContainer)scoredContext.QueryContainer).Term.Should().NotBeNull();
        ((IQueryContainer)scoredContext.QueryContainer).Term.Field.Name.Should().Be("id");
        ((IQueryContainer)scoredContext.QueryContainer).Term.Value.Should().Be(42);
        AssertJsonEquals(scoredContext.QueryContainer, """{"term":{"id":{"value":42}}}""");

        var filterContext = new QueryContext { FilterPropertyValue = 42, IndexFieldName = "id", DisableScoring = true };
        handler.Handle(filterContext, _ => { });

        ((IQueryContainer)filterContext.QueryContainer).Bool.Filter.Should().HaveCount(1);
        AssertJsonEquals(filterContext.QueryContainer, """{"bool":{"filter":[{"term":{"id":{"value":42}}}]}}""");
    }

    private static void AssertJsonEquals(QueryContainer container, string expectedJson)
    {
        var actual = container.ToPrettyString();
        JToken.DeepEquals(JToken.Parse(actual), JToken.Parse(expectedJson))
            .Should().BeTrue($"expected {expectedJson} but got {actual}");
    }
}

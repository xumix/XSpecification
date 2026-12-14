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
public class StringFilterHandlerTests
{
    private sealed class Model
    {
        public string? KeywordName { get; set; }

        [Text]
        public string? FullTextName { get; set; }
    }

    private sealed class Filter
    {
        public StringFilter? Name { get; set; }

        public string? PlainString { get; set; }
    }

    private static StringFilterHandler CreateHandler() => new(NullLogger<StringFilterHandler>.Instance);

    [Test]
    public void CanHandle_MatchesOnlyStringFilterProperties()
    {
        var handler = CreateHandler();

        handler.CanHandle(new QueryContext { FilterProperty = typeof(Filter).GetProperty(nameof(Filter.Name)), IndexFieldName = "name" }).Should().BeTrue();
        handler.CanHandle(new QueryContext { FilterProperty = typeof(Filter).GetProperty(nameof(Filter.PlainString)), IndexFieldName = "name" }).Should().BeFalse();
    }

    [Test]
    public void Handle_NonFullTextProperty_EmitsTermWildcardInversionAndDisableScoring()
    {
        var handler = CreateHandler();
        var modelProp = typeof(Model).GetProperty(nameof(Model.KeywordName))!;

        // !HasValue() -> empty
        var emptyCtx = Run(handler, modelProp, new StringFilter(), "keywordName", disableScoring: false);
        ((IQueryContainer)emptyCtx.QueryContainer).IsConditionless.Should().BeTrue();

        // Exact -> TermQuery
        AssertJsonEquals(Run(handler, modelProp, new StringFilter("abc"), "keywordName").QueryContainer,
            """{"term":{"keywordName":{"value":"abc"}}}""");

        // Contains / StartsWith / EndsWith -> WildcardQuery
        AssertJsonEquals(Run(handler, modelProp, new StringFilter("abc") { Contains = true }, "keywordName").QueryContainer,
            """{"wildcard":{"keywordName":{"value":"*abc*"}}}""");
        AssertJsonEquals(Run(handler, modelProp, new StringFilter("abc") { StartsWith = true }, "keywordName").QueryContainer,
            """{"wildcard":{"keywordName":{"value":"abc*"}}}""");
        AssertJsonEquals(Run(handler, modelProp, new StringFilter("abc") { EndsWith = true }, "keywordName").QueryContainer,
            """{"wildcard":{"keywordName":{"value":"*abc"}}}""");

        // Precedence: Contains > StartsWith > EndsWith
        AssertJsonEquals(Run(handler, modelProp, new StringFilter("abc") { Contains = true, StartsWith = true, EndsWith = true }, "keywordName").QueryContainer,
            """{"wildcard":{"keywordName":{"value":"*abc*"}}}""");
        AssertJsonEquals(Run(handler, modelProp, new StringFilter("abc") { StartsWith = true, EndsWith = true }, "keywordName").QueryContainer,
            """{"wildcard":{"keywordName":{"value":"abc*"}}}""");

        // Inverted
        AssertJsonEquals(Run(handler, modelProp, new StringFilter("abc") { IsInverted = true }, "keywordName").QueryContainer,
            """{"bool":{"must_not":[{"term":{"keywordName":{"value":"abc"}}}]}}""");

        // DisableScoring = true wraps non-fulltext query in bool.filter
        AssertJsonEquals(Run(handler, modelProp, new StringFilter("abc"), "keywordName", disableScoring: true).QueryContainer,
            """{"bool":{"filter":[{"term":{"keywordName":{"value":"abc"}}}]}}""");
    }

    [Test]
    public void Handle_FullTextProperty_EmitsMatchPhraseMatchWildcard_AndSkipsDisableScoring()
    {
        var handler = CreateHandler();
        var modelProp = typeof(Model).GetProperty(nameof(Model.FullTextName))!;

        // Exact -> MatchPhraseQuery
        AssertJsonEquals(Run(handler, modelProp, new StringFilter("hello world"), "fullTextName").QueryContainer,
            """{"match_phrase":{"fullTextName":{"query":"hello world"}}}""");

        // Contains -> MatchQuery
        AssertJsonEquals(Run(handler, modelProp, new StringFilter("hello") { Contains = true }, "fullTextName").QueryContainer,
            """{"match":{"fullTextName":{"query":"hello"}}}""");

        // StartsWith / EndsWith -> still WildcardQuery even on [Text]
        AssertJsonEquals(Run(handler, modelProp, new StringFilter("hel") { StartsWith = true }, "fullTextName").QueryContainer,
            """{"wildcard":{"fullTextName":{"value":"hel*"}}}""");
        AssertJsonEquals(Run(handler, modelProp, new StringFilter("llo") { EndsWith = true }, "fullTextName").QueryContainer,
            """{"wildcard":{"fullTextName":{"value":"*llo"}}}""");

        // Inverted
        AssertJsonEquals(Run(handler, modelProp, new StringFilter("hello") { Contains = true, IsInverted = true }, "fullTextName").QueryContainer,
            """{"bool":{"must_not":[{"match":{"fullTextName":{"query":"hello"}}}]}}""");

        // Characterization: DisableScoring = true is NOT applied when [Text] attribute is present.
        AssertJsonEquals(Run(handler, modelProp, new StringFilter("hello") { Contains = true }, "fullTextName", disableScoring: true).QueryContainer,
            """{"match":{"fullTextName":{"query":"hello"}}}""");
    }

    private static QueryContext Run(
        StringFilterHandler handler,
        System.Reflection.PropertyInfo modelProp,
        StringFilter filter,
        string fieldName,
        bool disableScoring = false)
    {
        var nextCalled = false;
        var ctx = new QueryContext
        {
            FilterProperty = typeof(Filter).GetProperty(nameof(Filter.Name)),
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

using System;
using System.Linq;
using System.Linq.Expressions;

using FluentAssertions;

using Nest;

using Newtonsoft.Json.Linq;
using Newtonsoft.Json.Serialization;

using NUnit.Framework;

using XSpecification.Elasticsearch;

namespace XSpecification.Elastic.Tests;

[TestFixture]
public class QueryHelpersTests
{
    private sealed class ChildModel
    {
        public string LongPropertyName { get; set; } = string.Empty;
    }

    private sealed class ParentModel
    {
        public string Name { get; set; } = string.Empty;

        public ChildModel Child { get; set; } = new();
    }

    [Test]
    public void GetPropertyExpressionPath_HandlesNullSingleAndNestedProperties()
    {
        ((Expression?)null).GetPropertyExpressionPath().Should().BeNull();

        Expression<Func<ParentModel, string>> single = x => x.Name;
        single.GetPropertyExpressionPath()!.Select(e => e.Member.Name).Should().Equal("Name");

        Expression<Func<ParentModel, string>> nested = x => x.Child.LongPropertyName;
        nested.GetPropertyExpressionPath()!.Select(e => e.Member.Name).Should().Equal("Child", "LongPropertyName");
    }

    [Test]
    public void GetPropertyPathParts_HandlesNullSingleAndNestedProperties()
    {
        ((Expression<Func<ParentModel, string>>?)null).GetPropertyPathParts().Should().BeNull();

        Expression<Func<ParentModel, string>> single = x => x.Name;
        single.GetPropertyPathParts().Should().Equal("Name");

        Expression<Func<ParentModel, string>> nested = x => x.Child.LongPropertyName;
        nested.GetPropertyPathParts().Should().Equal("Child", "LongPropertyName");
    }

    [Test]
    public void GetPropertyPath_AppliesNamingStrategy_AndWrapsInvalidExpressionInInvalidOperationException()
    {
        QueryHelpers.GetPropertyPath<ParentModel, string>(x => x.Child.LongPropertyName, new CamelCaseNamingStrategy())
            .Should().Be("child.longPropertyName");

        QueryHelpers.GetPropertyPath<ParentModel, string>(x => x.Child.LongPropertyName, new DefaultNamingStrategy())
            .Should().Be("Child.LongPropertyName");

        var act = () => QueryHelpers.GetPropertyPath<ParentModel, string>(null!, new CamelCaseNamingStrategy());
        act.Should().Throw<InvalidOperationException>()
            .WithMessage("Unable get index property name from indexPath:*");
    }

    [Test]
    public void ToPrettyString_SerializesQueryContainerToValidJson()
    {
        QueryContainer query = new TermQuery { Field = "id", Value = 42 };

        var json = query.ToPrettyString();

        var actual = JToken.Parse(json);
        var expected = JToken.Parse("""{"term":{"id":{"value":42}}}""");
        JToken.DeepEquals(actual, expected).Should().BeTrue($"actual JSON was: {json}");
    }
}

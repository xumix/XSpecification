using System;
using System.Linq;
using System.Linq.Expressions;
using System.Text.Json;
using System.Text.Json.Serialization;

using Elastic.Clients.Elasticsearch.QueryDsl;

using FluentAssertions;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

using NUnit.Framework;

using XSpecification.Elastic.Tests.Specs;
using XSpecification.Elasticsearch;
using XSpecification.Elasticsearch.Handlers;
using XSpecification.Elasticsearch.Pipeline;

namespace XSpecification.Elastic.Tests;

[TestFixture]
public class QueryHelpersAndRegistrationTests
{
    private sealed class ChildModel
    {
        public string LongPropertyName { get; set; } = string.Empty;

        [JsonPropertyName("custom_child_field")]
        public string RenamedChildProperty { get; set; } = string.Empty;
    }

    private sealed class ParentModel
    {
        public string Name { get; set; } = string.Empty;

        [JsonPropertyName("custom_parent_field")]
        public string RenamedProperty { get; set; } = string.Empty;

        public ChildModel Child { get; set; } = new();

        [JsonPropertyName("renamed_child")]
        public ChildModel RenamedChild { get; set; } = new();
    }

    private sealed class UpperPrefixNamingPolicy : JsonNamingPolicy
    {
        public override string ConvertName(string name) => $"pfx_{name.ToUpperInvariant()}";
    }

    private sealed class NonBaseSpecification : ISpecification
    {
        public bool WasCalled { get; private set; }

        public Query CreateFilterQuery(object filter)
        {
            WasCalled = true;
            return new MatchAllQuery();
        }
    }

    private sealed class SecondUnhandledTestSpec : SpecificationBase<ElasticTestModel, ElasticTestFilter>
    {
        public SecondUnhandledTestSpec(
            ILogger<SecondUnhandledTestSpec> logger,
            ElasticSpecificationConfiguration configuration,
            IFilterHandlerPipeline handlerPipeline)
            : base(logger, configuration, handlerPipeline)
        {
        }
    }

    [Test]
    public void GetPropertyExpressionPath_Handles_Null_Single_And_Nested_Properties()
    {
        ((Expression?)null).GetPropertyExpressionPath().Should().BeNull();

        Expression<Func<ParentModel, string>> single = x => x.Name;
        single.GetPropertyExpressionPath()!.Select(e => e.Member.Name).Should().Equal("Name");

        Expression<Func<ParentModel, string>> nested = x => x.Child.LongPropertyName;
        nested.GetPropertyExpressionPath()!.Select(e => e.Member.Name).Should().Equal("Child", "LongPropertyName");
    }

    [Test]
    public void GetPropertyPathParts_Handles_Null_Single_And_Nested_Properties()
    {
        ((Expression<Func<ParentModel, string>>?)null).GetPropertyPathParts().Should().BeNull();

        Expression<Func<ParentModel, string>> single = x => x.Name;
        single.GetPropertyPathParts().Should().Equal("Name");

        Expression<Func<ParentModel, string>> nested = x => x.Child.LongPropertyName;
        nested.GetPropertyPathParts().Should().Equal("Child", "LongPropertyName");
    }

    [Test]
    public void GetPropertyPath_Handles_Null_Invalid_Raw_JsonPropertyName_And_Custom_NamingPolicy()
    {
        var nullAct = () => QueryHelpers.GetPropertyPath<ParentModel, string>(null!);
        nullAct.Should().Throw<ArgumentNullException>();

        var invalidAct = () => QueryHelpers.GetPropertyPath<ParentModel, string>(x => "constant");
        invalidAct.Should().Throw<InvalidOperationException>()
            .WithMessage("Unable to get index property name from indexPath:*");

        // namingPolicy: null preserves raw CLR property names
        QueryHelpers.GetPropertyPath<ParentModel, string>(x => x.Child.LongPropertyName, namingPolicy: null)
            .Should().Be("Child.LongPropertyName");

        // [JsonPropertyName] overrides both null and explicit naming policies
        QueryHelpers.GetPropertyPath<ParentModel, string>(x => x.RenamedProperty, namingPolicy: null)
            .Should().Be("custom_parent_field");
        QueryHelpers.GetPropertyPath<ParentModel, string>(x => x.RenamedProperty, JsonNamingPolicy.CamelCase)
            .Should().Be("custom_parent_field");
        QueryHelpers.GetPropertyPath<ParentModel, string>(x => x.RenamedChild.RenamedChildProperty, JsonNamingPolicy.CamelCase)
            .Should().Be("renamed_child.custom_child_field");
        QueryHelpers.GetPropertyPath<ParentModel, string>(x => x.RenamedChild.LongPropertyName, JsonNamingPolicy.CamelCase)
            .Should().Be("renamed_child.longPropertyName");

        // Custom JsonNamingPolicy applies to segments without [JsonPropertyName]
        var customPolicy = new UpperPrefixNamingPolicy();
        QueryHelpers.GetPropertyPath<ParentModel, string>(x => x.Child.LongPropertyName, customPolicy)
            .Should().Be("pfx_CHILD.pfx_LONGPROPERTYNAME");
        QueryHelpers.GetPropertyPath<ParentModel, string>(x => x.Child.RenamedChildProperty, customPolicy)
            .Should().Be("pfx_CHILD.custom_child_field");
    }

    [Test]
    public void AddElasticSpecification_Registers_Default_Handlers_In_Exact_Order()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddElasticSpecification(cfg => cfg.AddSpecification<ElasticTestSpec>());

        using var provider = services.BuildServiceProvider();

        var handlers = provider.GetRequiredService<ElasticFilterHandlerCollection>();
        handlers.Should().Equal(
            typeof(ConstantFilterHandler),
            typeof(EnumerableFilterHandler),
            typeof(NullableFilterHandler),
            typeof(BoolFilterHandler),
            typeof(ListFilterHandler),
            typeof(StringFilterHandler),
            typeof(RangeFilterHandler));
    }

    [Test]
    public void ValidateSpecifications_Succeeds_For_Valid_Specs_And_Skips_Non_SpecificationBase_Implementations()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<NonBaseSpecification>();
        services.AddTransient<ISpecification>(sp => sp.GetRequiredService<NonBaseSpecification>());
        services.AddElasticSpecification(cfg => cfg.AddSpecification<ElasticTestSpec>());

        using var provider = services.BuildServiceProvider();

        var act = () => provider.ValidateSpecifications();
        act.Should().NotThrow();

        provider.GetRequiredService<NonBaseSpecification>().WasCalled.Should().BeFalse();
    }

    [Test]
    public void ValidateSpecifications_Aggregates_Errors_Across_Multiple_Invalid_Specs()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddElasticSpecification(cfg =>
        {
            cfg.AddSpecification<UnhandledTestSpec>();
            cfg.AddSpecification<SecondUnhandledTestSpec>();
        });

        using var provider = services.BuildServiceProvider();

        var act = () => provider.ValidateSpecifications();
        act.Should().Throw<AggregateException>()
            .Which.InnerExceptions.Should().HaveCountGreaterThanOrEqualTo(2);
    }

    [Test]
    public void Explicit_ISpecification_CreateFilterQuery_Matches_Typed_Overload_And_Throws_On_Null()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddElasticSpecification(cfg => cfg.AddSpecification<ElasticTestSpec>());

        using var provider = services.BuildServiceProvider();

        var spec = provider.GetRequiredService<ElasticTestSpec>();
        ISpecification untypedSpec = spec;
        var filter = new ElasticTestFilter
        {
            Id = 42,
            Name = "Alice",
        };

        var typedQuery = spec.CreateFilterQuery(filter);
        var explicitQuery = untypedSpec.CreateFilterQuery(filter);

        explicitQuery.ToPrettyString().Should().Be(typedQuery.ToPrettyString());

        var nullAct = () => untypedSpec.CreateFilterQuery(null!);
        nullAct.Should().Throw<ArgumentNullException>();
    }
}

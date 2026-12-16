using System.Linq.Expressions;
using System.Text.Json;
using Elastic.Clients.Elasticsearch.QueryDsl;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using XSpecification.Core;
using XSpecification.Elasticsearch;
using XSpecification.Elasticsearch.Handlers;
using XSpecification.Elasticsearch.Pipeline;

namespace DocsExamples.Reference.Elasticsearch;

public sealed class SampleDoc
{
    public string Name { get; set; } = string.Empty;
}

public sealed class SampleFilter
{
    public StringFilter Name { get; set; } = new();
}

// --8<-- [start:SpecificationBase]
public sealed class SampleElasticSpec : SpecificationBase<SampleDoc, SampleFilter>
{
    public SampleElasticSpec(
        ILogger<SampleElasticSpec> logger,
        ElasticSpecificationConfiguration configuration,
        IFilterHandlerPipeline pipeline)
        : base(logger, configuration, pipeline)
    {
        ConfigureField(m => m.Name, isFullText: true, boost: 2.0f);
    }

    protected override JsonNamingPolicy FieldNamingPolicy => JsonNamingPolicy.CamelCase;
}
// --8<-- [end:SpecificationBase]

public static class ElasticReferenceChecks
{
    public static void ElasticFieldOptions_Check()
    {
        // --8<-- [start:ElasticFieldOptions]
        var options = new ElasticFieldOptions(IsFullText: true, Boost: 2.0f, DisableScoring: false);
        // --8<-- [end:ElasticFieldOptions]
    }

    public static void ElasticFilterHandlerCollection_Check()
    {
        // --8<-- [start:ElasticFilterHandlerCollection]
        var handlers = new ElasticFilterHandlerCollection();
        int defaultCount = handlers.Count;
        // --8<-- [end:ElasticFilterHandlerCollection]
    }

    public static void ElasticSpecificationConfiguration_Check()
    {
        // --8<-- [start:ElasticSpecificationConfiguration]
        var config = new ElasticSpecificationConfiguration
        {
            DisablePropertyAutoHandling = true,
            DisableScoring = true,
        };
        // --8<-- [end:ElasticSpecificationConfiguration]
    }

    public static void ExpressionMemberVisitor_Check()
    {
        // --8<-- [start:ExpressionMemberVisitor]
        Expression<Func<SampleDoc, string>> expr = d => d.Name;
        var visitor = new ExpressionMemberVisitor(expr);
        ICollection<MemberExpression> members = visitor.Expressions;
        // --8<-- [end:ExpressionMemberVisitor]
    }

    public static void ISpecification_Check(ISpecification spec)
    {
        // --8<-- [start:ISpecification]
        ISpecification marker = spec;
        // --8<-- [end:ISpecification]
    }

    public static void IFilterHandlerPipeline_Check(
        IFilterHandlerPipeline pipeline,
        QueryContext context)
    {
        // --8<-- [start:IFilterHandlerPipeline]
        pipeline.Execute(context);
        // --8<-- [end:IFilterHandlerPipeline]
    }

    public static void QueryContext_Check()
    {
        // --8<-- [start:QueryContext]
        var context = new QueryContext
        {
            IndexFieldName = "name",
            DisableScoring = true,
            IsFullText = false,
            Boost = null,
        };
        context.AddQuery(new TermQuery { Field = "name", Value = "Acme" });
        context.AddMustNot(new ExistsQuery { Field = "deletedAt" });
        Query? built = context.BuildQuery();
        // --8<-- [end:QueryContext]
    }

    public static void QueryHelpers_Check(Query query)
    {
        // --8<-- [start:QueryHelpers]
        string path = QueryHelpers.GetPropertyPath<SampleDoc, string>(d => d.Name);
        string[]? parts = ((Expression<Func<SampleDoc, string>>)(d => d.Name)).GetPropertyPathParts();
        MemberExpression[]? exprs = ((Expression<Func<SampleDoc, string>>)(d => d.Name)).GetPropertyExpressionPath();
        string json = query.ToPrettyString();
        // --8<-- [end:QueryHelpers]
    }

    public static void ServiceRegistrationExtensions_Check(IServiceCollection services)
    {
        // --8<-- [start:ServiceRegistrationExtensions]
        services.AddElasticSpecification(
            configureAction: cfg => cfg.AddSpecification<SampleElasticSpec>(),
            configure: c => c.DisableScoring = true);

        using var provider = services.BuildServiceProvider();
        provider.ValidateSpecifications();
        // --8<-- [end:ServiceRegistrationExtensions]
    }

    public static void SpecificationCompositionExtensions_Check(
        SampleElasticSpec first,
        SampleElasticSpec second,
        SampleFilter filter)
    {
        // --8<-- [start:SpecificationCompositionExtensions]
        Query andQuery = first.And(second, filter);
        Query orQuery = first.Or(second, filter);
        // --8<-- [end:SpecificationCompositionExtensions]
    }

    public static void IFilterHandler_Check(
        IFilterHandler handler,
        QueryContext context)
    {
        // --8<-- [start:IFilterHandler]
        if (handler.CanHandle(context))
        {
            handler.Handle(context, _ => { });
        }
        // --8<-- [end:IFilterHandler]
    }

    public static void BuiltInHandlers_Check(
        ILogger<BoolFilterHandler> boolLog,
        ILogger<ConstantFilterHandler> constLog,
        ILogger<EnumerableFilterHandler> enumLog,
        ILogger<ListFilterHandler> listLog,
        ILogger<NullableFilterHandler> nullLog,
        ILogger<RangeFilterHandler> rangeLog,
        ILogger<StringFilterHandler> strLog)
    {
        // --8<-- [start:BoolFilterHandler]
        IFilterHandler boolHandler = new BoolFilterHandler(boolLog);
        // --8<-- [end:BoolFilterHandler]

        // --8<-- [start:ConstantFilterHandler]
        IFilterHandler constantHandler = new ConstantFilterHandler(constLog);
        // --8<-- [end:ConstantFilterHandler]

        // --8<-- [start:EnumerableFilterHandler]
        IFilterHandler enumerableHandler = new EnumerableFilterHandler(enumLog);
        // --8<-- [end:EnumerableFilterHandler]

        // --8<-- [start:ListFilterHandler]
        IFilterHandler listHandler = new ListFilterHandler(listLog);
        // --8<-- [end:ListFilterHandler]

        // --8<-- [start:NullableFilterHandler]
        IFilterHandler nullableHandler = new NullableFilterHandler(nullLog);
        // --8<-- [end:NullableFilterHandler]

        // --8<-- [start:RangeFilterHandler]
        IFilterHandler rangeHandler = new RangeFilterHandler(rangeLog);
        // --8<-- [end:RangeFilterHandler]

        // --8<-- [start:StringFilterHandler]
        IFilterHandler stringHandler = new StringFilterHandler(strLog);
        // --8<-- [end:StringFilterHandler]
    }
}

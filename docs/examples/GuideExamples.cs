using System.Linq.Expressions;
using System.Text.Json;
using System.Text.Json.Serialization;
using Elastic.Clients.Elasticsearch.QueryDsl;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using XSpecification.Core;
using XSpecification.Elasticsearch;
using XSpecification.Elasticsearch.Pipeline;
using XSpecification.Linq;
using XSpecification.Linq.Handlers;
using XSpecification.Linq.Pipeline;

namespace DocsExamples.Guides;

public sealed class Product
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string Sku { get; set; } = string.Empty;

    [JsonPropertyName("product_category")]
    public string Category { get; set; } = string.Empty;
}

public sealed class ProductFilter
{
    public StringFilter Query { get; set; } = new();
    public StringFilter Category { get; set; } = new();
    public TagFilter Tag { get; set; } = new();
}

// --8<-- [start:guide_validate_startup]
public static class StartupValidationExample
{
    public static void ConfigureAndValidate(IServiceCollection services)
    {
        services.AddLogging();
        services.AddLinqSpecification(
            configureAction: cfg => cfg.AddSpecification<ProductLinqSpec>(),
            configure: c => c.DisablePropertyAutoHandling = true);

        using var provider = services.BuildServiceProvider();
        XSpecification.Linq.ServiceRegistrationExtensions.ValidateSpecifications(provider);
    }
}
// --8<-- [end:guide_validate_startup]

public sealed class ProductLinqSpec : XSpecification.Linq.SpecificationBase<Product, ProductFilter>
{
    public ProductLinqSpec(
        ILogger<ProductLinqSpec> logger,
        LinqSpecificationConfiguration configuration,
        IFilterHandlerPipeline<Product> pipeline)
        : base(logger, configuration, pipeline)
    {
        HandleField(f => f.Query, m => m.Name);
        HandleField(f => f.Category, m => m.Category);
        HandleField(f => f.Tag, m => m.Sku);
    }
}

// --8<-- [start:guide_custom_filter]
public sealed class TagFilter : IFilter
{
    public string? Prefix { get; set; }
}
// --8<-- [end:guide_custom_filter]

// --8<-- [start:guide_custom_linq_handler]
public sealed class TagLinqFilterHandler : XSpecification.Linq.Handlers.IFilterHandler
{
    public bool CanHandle<TModel>(LinqFilterContext<TModel> context) =>
        context.FilterPropertyValue is TagFilter;

    public void Handle<TModel>(
        LinqFilterContext<TModel> context,
        Action<LinqFilterContext<TModel>> next)
    {
        if (context.FilterPropertyValue is TagFilter { Prefix: { Length: > 0 } prefix }
            && context.ModelPropertyExpression is Expression<Func<TModel, string>> selector)
        {
            var param = selector.Parameters[0];
            var startsWith = typeof(string).GetMethod(nameof(string.StartsWith), [typeof(string)])!;
            var valueExpr = ExpressionExtensions.CreateClosure(prefix, typeof(string));
            var call = Expression.Call(selector.Body, startsWith, valueExpr);
            context.And(Expression.Lambda<Func<TModel, bool>>(call, param));
            return;
        }

        next(context);
    }
}
// --8<-- [end:guide_custom_linq_handler]

// --8<-- [start:guide_custom_elastic_handler]
public sealed class TagElasticFilterHandler : XSpecification.Elasticsearch.Handlers.IFilterHandler
{
    public bool CanHandle(QueryContext context) =>
        context.FilterPropertyValue is TagFilter;

    public void Handle(QueryContext context, Action<QueryContext> next)
    {
        if (context.FilterPropertyValue is TagFilter { Prefix: { Length: > 0 } prefix })
        {
            context.AddQuery(new PrefixQuery { Field = context.IndexFieldName, Value = prefix });
            return;
        }

        next(context);
    }
}
// --8<-- [end:guide_custom_elastic_handler]

// --8<-- [start:guide_custom_register]
public static class CustomHandlerRegistration
{
    public static void Register(IServiceCollection services)
    {
        services.AddLinqSpecification(cfg =>
        {
            cfg.AddSpecification<ProductLinqSpec>();
            cfg.FilterHandlers.AddBefore<XSpecification.Linq.Handlers.StringFilterHandler>(
                typeof(TagLinqFilterHandler));
        });

        services.AddElasticSpecification(cfg =>
        {
            cfg.AddSpecification<ProductElasticSpec>();
            cfg.FilterHandlers.AddBefore<XSpecification.Elasticsearch.Handlers.StringFilterHandler>(
                typeof(TagElasticFilterHandler));
        });
    }
}
// --8<-- [end:guide_custom_register]

// --8<-- [start:guide_elastic_full_text]
public sealed class ProductElasticSpec
    : XSpecification.Elasticsearch.SpecificationBase<Product, ProductFilter>
{
    public ProductElasticSpec(
        ILogger<ProductElasticSpec> logger,
        ElasticSpecificationConfiguration configuration,
        IFilterHandlerPipeline pipeline)
        : base(logger, configuration, pipeline)
    {
        OrGroup(f => f.Query, m => m.Name, m => m.Description);
        HandleField(f => f.Category, m => m.Category);
        HandleField(f => f.Tag, m => m.Sku);

        ConfigureField(m => m.Name, isFullText: true, boost: 3.0f);
        ConfigureField(m => m.Description, isFullText: true, boost: 1.0f);
        ConfigureField(m => m.Category, disableScoring: true);
    }

    protected override JsonNamingPolicy FieldNamingPolicy => JsonNamingPolicy.SnakeCaseLower;
}
// --8<-- [end:guide_elastic_full_text]

public static class MigrationExamples
{
    // --8<-- [start:guide_migrate_di]
    public static void RegisterV2(IServiceCollection services)
    {
        services.AddLinqSpecification(
            configureAction: cfg => cfg.AddSpecification<ProductLinqSpec>(),
            configure: c => c.DisablePropertyAutoHandling = true);

        services.AddElasticSpecification(
            configureAction: cfg => cfg.AddSpecification<ProductElasticSpec>(),
            configure: c =>
            {
                c.DisablePropertyAutoHandling = true;
                c.DisableScoring = true;
            });
    }
    // --8<-- [end:guide_migrate_di]
}

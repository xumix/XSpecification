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

namespace DocsExamples.Learn;

public sealed class Order
{
    public int Id { get; set; }
    public string BuyerName { get; set; } = string.Empty;
    public string BuyerEmail { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public int Status { get; set; }
    public bool IsPaid { get; set; }
    public string? Notes { get; set; }
    public Address Address { get; set; } = new();
}

public sealed class Address
{
    public string PostalCode { get; set; } = string.Empty;
}

public sealed class OrderFilter
{
    public StringFilter Buyer { get; set; } = new();
    public StringFilter Search { get; set; } = new();
    public RangeFilter<DateTime> CreatedAt { get; set; } = new();
    public ListFilter<int> StatusIn { get; set; } = new();
    public BoolFilter IsPaid { get; set; } = new();
    public string? InternalNote { get; set; }
}

public static class ProblemWithoutXSpec
{
    // --8<-- [start:problem_if_soup]
    public static IQueryable<Order> ApplyManualFilter(
        IQueryable<Order> query,
        string? buyer,
        DateTime? from,
        DateTime? to,
        int[]? statuses,
        bool? isPaid)
    {
        if (!string.IsNullOrEmpty(buyer))
            query = query.Where(o => o.BuyerName.Contains(buyer));
        if (from.HasValue)
            query = query.Where(o => o.CreatedAt >= from.Value);
        if (to.HasValue)
            query = query.Where(o => o.CreatedAt <= to.Value);
        if (statuses is { Length: > 0 })
            query = query.Where(o => statuses.Contains(o.Status));
        if (isPaid.HasValue)
            query = query.Where(o => o.IsPaid == isPaid.Value);

        return query;
    }
    // --8<-- [end:problem_if_soup]
}

// --8<-- [start:why_solution]
public sealed class OrderSpec : XSpecification.Linq.SpecificationBase<Order, OrderFilter>
{
    public OrderSpec(
        ILogger<OrderSpec> logger,
        LinqSpecificationConfiguration configuration,
        IFilterHandlerPipeline<Order> pipeline)
        : base(logger, configuration, pipeline)
    {
        HandleField(f => f.Buyer, m => m.BuyerName);
        HandleField(f => f.StatusIn, m => m.Status);
        OrGroup(f => f.Search, m => m.BuyerName, m => m.BuyerEmail);
        IgnoreField(f => f.InternalNote);
    }
}
// --8<-- [end:why_solution]

public sealed class PaidOrderSpec : XSpecification.Linq.SpecificationBase<Order, OrderFilter>
{
    public PaidOrderSpec(
        ILogger<PaidOrderSpec> logger,
        LinqSpecificationConfiguration configuration,
        IFilterHandlerPipeline<Order> pipeline)
        : base(logger, configuration, pipeline)
    {
        IgnoreField(f => f.Buyer);
        IgnoreField(f => f.Search);
        IgnoreField(f => f.CreatedAt);
        IgnoreField(f => f.StatusIn);
        IgnoreField(f => f.InternalNote);
    }
}

public static class FilterPrimitiveExamples
{
    public static void StringFilterUsage()
    {
        var filter = new OrderFilter();
        // --8<-- [start:string_filter]
        filter.Buyer = "Acme";                                             // exact match
        filter.Buyer = new StringFilter("cme") { Contains = true };        // substring
        filter.Buyer = new StringFilter("Acm") { StartsWith = true };      // prefix
        filter.Buyer = new StringFilter("me") { EndsWith = true };         // suffix
        filter.Buyer = new StringFilter("Acme") { IsInverted = true };     // negated
        // --8<-- [end:string_filter]
    }

    public static void RangeFilterUsage()
    {
        var filter = new OrderFilter();
        // --8<-- [start:range_filter]
        filter.CreatedAt.Start = DateTime.UtcNow.AddDays(-7);
        filter.CreatedAt.End = DateTime.UtcNow;
        filter.CreatedAt.IsExclusive = false;      // >= and <= (true for > and <)
        filter.CreatedAt.UseStartAsEquals = false; // true compares == Start and ignores End
        filter.CreatedAt.IsNotNull = true;         // also assert non-null (AND)
        // --8<-- [end:range_filter]
    }

    public static void ListFilterUsage()
    {
        var filter = new OrderFilter();
        // --8<-- [start:list_filter]
        filter.StatusIn.Values = [1, 2, 3];
        filter.StatusIn = new[] { 1, 2, 3 };
        filter.StatusIn = new ListFilter<int>(1, 2, 3) { IsInverted = true };
        // --8<-- [end:list_filter]
    }

    public static void BoolFilterUsage()
    {
        var filter = new OrderFilter();
        // --8<-- [start:bool_filter]
        filter.IsPaid = true;             // implicit conversion: Value = true
        bool active = filter.IsPaid.HasValue();
        filter.IsPaid = new BoolFilter(); // unset — no clause emitted
        // --8<-- [end:bool_filter]
    }
}

public static class CompositionAndValidationExamples
{
    public static Expression<Func<Order, bool>> ComposeLinq(
        OrderSpec orderSpec,
        PaidOrderSpec paidSpec,
        OrderFilter filter)
    {
        // --8<-- [start:compose_linq]
        var andPredicate = orderSpec.And(paidSpec, filter);
        var orPredicate = orderSpec.Or(paidSpec, filter);
        // --8<-- [end:compose_linq]
        return andPredicate ?? orPredicate;
    }

    public static void StrictModeAndValidation(IServiceCollection services)
    {
        // --8<-- [start:strict_mode]
        services.AddLinqSpecification(
            configureAction: cfg => cfg.AddSpecification<OrderSpec>(),
            configure: c => c.DisablePropertyAutoHandling = true);
        // --8<-- [end:strict_mode]
    }
}

public sealed class ElasticOrderDoc
{
    public string BuyerName { get; set; } = string.Empty;
    public string Bio { get; set; } = string.Empty;

    [JsonPropertyName("account_tier")]
    public string Tier { get; set; } = string.Empty;
}

public sealed class ElasticOrderFilter
{
    public StringFilter Search { get; set; } = new();
    public StringFilter Tier { get; set; } = new();
}

// --8<-- [start:elastic_spec_config]
public sealed class ElasticOrderSpec : XSpecification.Elasticsearch.SpecificationBase<ElasticOrderDoc, ElasticOrderFilter>
{
    public ElasticOrderSpec(
        ILogger<ElasticOrderSpec> logger,
        ElasticSpecificationConfiguration configuration,
        IFilterHandlerPipeline pipeline)
        : base(logger, configuration, pipeline)
    {
        OrGroup(f => f.Search, m => m.BuyerName, m => m.Bio);
        ConfigureField(m => m.BuyerName, isFullText: true, boost: 2.0f);
        ConfigureField(m => m.Bio, isFullText: true);
    }

    protected override JsonNamingPolicy FieldNamingPolicy => JsonNamingPolicy.SnakeCaseLower;
}
// --8<-- [end:elastic_spec_config]

public static class PipelineExamples
{
    public static void RegisterCustomHandler(IServiceCollection services)
    {
        // --8<-- [start:pipeline_register]
        services.AddLinqSpecification(cfg =>
        {
            cfg.AddSpecification<OrderSpec>();
            cfg.FilterHandlers.AddBefore<XSpecification.Linq.Handlers.StringFilterHandler>(
                typeof(CaseInsensitiveStringHandler));
        });
        // --8<-- [end:pipeline_register]
    }
}

public sealed class CaseInsensitiveStringHandler : XSpecification.Linq.Handlers.IFilterHandler
{
    public bool CanHandle<TModel>(LinqFilterContext<TModel> context) =>
        context.FilterPropertyValue is StringFilter;

    public void Handle<TModel>(
        LinqFilterContext<TModel> context,
        Action<LinqFilterContext<TModel>> next)
    {
        next(context);
    }
}

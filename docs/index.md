# XSpecification

XSpecification is a small, opinionated implementation of the Specification pattern for .NET 8 / .NET 10.

It lets you describe a query as a strongly-typed *filter* DTO and reuse the same specification model for two backends:

- **LINQ** — produces `Expression<Func<TModel, bool>>` for `IQueryable<T>` (EF Core, in-memory, etc.) without `LinqKit`.
- **Elasticsearch** — produces a flat `Elastic.Clients.Elasticsearch.QueryDsl.Query` for `Elastic.Clients.Elasticsearch` 9.x.

```csharp
using Microsoft.Extensions.Logging;
using XSpecification.Core;
using XSpecification.Linq;
using XSpecification.Linq.Pipeline;

public sealed class OrderFilter
{
    public StringFilter Buyer { get; set; } = new();
    public RangeFilter<DateTime> CreatedAt { get; set; } = new();
    public ListFilter<int> StatusIn { get; set; } = new();
    public BoolFilter IsPaid { get; set; } = new();
}

public sealed class OrderSpec : SpecificationBase<Order, OrderFilter>
{
    public OrderSpec(
        ILogger<OrderSpec> logger,
        LinqSpecificationConfiguration configuration,
        IFilterHandlerPipeline<Order> pipeline)
        : base(logger, configuration, pipeline)
    {
        HandleField(f => f.Buyer, m => m.BuyerName);
        HandleField(f => f.StatusIn, m => m.Status);
    }
}
```

## Why

- Single canonical place to describe filtering rules — instead of a soup of `if (filter.X != null)` checks.
- Consistent filter contract across LINQ and Elasticsearch backends.
- Strong typing: filter properties are bound to model properties via expressions at compile time.
- Performance: pipelines and compiled generic dispatchers are cached once for thread-safe reuse.

Continue with [Getting started](getting-started.md) or read the
[Migration guide](https://github.com/xumix/XSpecification/blob/master/MIGRATION.md) if you are upgrading from 1.x.

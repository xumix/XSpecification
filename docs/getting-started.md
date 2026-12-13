# Getting started

## Install

=== "LINQ backend"

    ```bash
    dotnet add package XSpecification.Linq
    ```

=== "Elasticsearch (9.x) backend"

    ```bash
    dotnet add package XSpecification.Elasticsearch
    ```

## Define a filter

```csharp
using XSpecification.Core;

public sealed class CustomerFilter
{
    public StringFilter Name { get; set; } = new();
    public StringFilter Search { get; set; } = new();
    public RangeFilter<DateTime> RegisteredAt { get; set; } = new();
    public ListFilter<int> StatusIn { get; set; } = new();
    public BoolFilter IsVip { get; set; } = new();
}
```

The primitives in `XSpecification.Core` cover the most common filter shapes:

| Primitive          | Use case                                                |
|--------------------|---------------------------------------------------------|
| `StringFilter`     | equals / contains / starts-with / ends-with / inverted  |
| `RangeFilter<T>`   | inclusive/exclusive numeric or date ranges, null checks |
| `ListFilter<T>`    | "value is in this set" (`IN` / `terms`, `IsInverted`)   |
| `BoolFilter`       | tri-state boolean: unset, `true`, `false`               |
| `INullableFilter`  | explicit `IsNull` / `IsNotNull` checks across filters   |

## Define a specification

```csharp
using Microsoft.Extensions.Logging;
using XSpecification.Linq;
using XSpecification.Linq.Pipeline;

public sealed class CustomerSpec : SpecificationBase<Customer, CustomerFilter>
{
    public CustomerSpec(
        ILogger<CustomerSpec> logger,
        LinqSpecificationConfiguration configuration,
        IFilterHandlerPipeline<Customer> pipeline)
        : base(logger, configuration, pipeline)
    {
        // Filter properties with the same name as a model property (such as IsVip)
        // are auto-mapped when DisablePropertyAutoHandling is false.
        // Use HandleField to map differently-named properties:
        HandleField(f => f.Name, m => m.FullName);
        HandleField(f => f.RegisteredAt, m => m.CreatedAt);
        HandleField(f => f.StatusIn, m => m.Status);

        // Use OrGroup / AndGroup to match a separate filter property against multiple model properties:
        OrGroup(f => f.Search, m => m.FullName, m => m.Nickname);
    }
}
```

> Each filter property can only have one explicit mapping (`HandleField`, `IgnoreField`, `OrGroup`, or `AndGroup`). Registering two handlers for the same filter property throws `InvalidOperationException`.

## Wire up DI

```csharp
services.AddLinqSpecification(cfg =>
{
    cfg.AddSpecification<CustomerSpec>();
});

// Optionally validate every registered specification at startup:
serviceProvider.ValidateSpecifications();
```

For the Elasticsearch backend, register with `services.AddElasticSpecification(...)` and inject
`ElasticSpecificationConfiguration` and `IFilterHandlerPipeline` from `XSpecification.Elasticsearch`.

## Use the specification

```csharp
public sealed class CustomerQueries
{
    private readonly CustomerSpec _spec;
    private readonly DbContext _db;

    public CustomerQueries(CustomerSpec spec, DbContext db)
    {
        _spec = spec;
        _db = db;
    }

    public Task<List<Customer>> Search(CustomerFilter filter, CancellationToken ct = default)
    {
        var predicate = _spec.CreateFilterExpression(filter);
        return _db.Set<Customer>().Where(predicate).ToListAsync(ct);
    }
}
```

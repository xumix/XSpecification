# LINQ backend

`XSpecification.Linq` produces `Expression<Func<TModel, bool>>` predicates that work directly with
any `IQueryable<T>` (EF Core, in-memory `AsQueryable()`, etc.) without `LinqKit`, `Expression.Invoke`,
or third-party expression optimizers. Sub-expressions are merged directly with
`XSpecification.Core.ParameterVisitor` so LINQ providers translate queries natively.

## Registering

```csharp
services.AddLinqSpecification(cfg =>
{
    cfg.AddSpecification<CustomerSpec>();
});

// Optional second parameter: customize LinqSpecificationConfiguration.
services.AddLinqSpecification(
    configureAction: cfg => cfg.AddSpecification<CustomerSpec>(),
    configure: c => c.DisablePropertyAutoHandling = true);
```

## Defining a specification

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
        HandleField(f => f.Search, m => m.FullName);
        OrGroup(f => f.AnyName, m => m.FirstName, m => m.LastName);
    }
}
```

## Building and executing a predicate

```csharp
var predicate = spec.CreateFilterExpression(filter);
var customers = await dbContext.Customers
    .Where(predicate)
    .ToListAsync(cancellationToken);
```

When no filter properties produce a condition, `CreateFilterExpression(filter)` returns
`static _ => true`.

## Composing specifications

Two LINQ specifications sharing the same `TModel` and `TFilter` can be composed with `And` or `Or`
via `SpecificationCompositionExtensions`:

```csharp
var combined = activeSpec.And(vipSpec, filter);
var customers = await dbContext.Customers
    .Where(combined)
    .ToListAsync(cancellationToken);
```

## Custom handlers and `LinqFilterContext<TModel>`

Custom `IFilterHandler` implementations combine predicates onto `LinqFilterContext<TModel>` using
`context.And(predicate)` or `context.Or(predicate)` (which rebind parameters via `ParameterVisitor`)
or by setting `context.Expression` directly.

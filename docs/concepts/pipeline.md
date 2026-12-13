# Pipeline

When `SpecificationBase` evaluates a filter property, it builds a backend-specific context
(`LinqFilterContext<TModel>` or `QueryContext`) and executes a chain-of-responsibility pipeline.
Both backends register the same 7 default handlers in the same order:

```text
1. ConstantFilterHandler    → non-IFilter scalars (primitives, enums, string)
2. EnumerableFilterHandler  → non-IFilter, non-string IEnumerable (e.g. T[], List<T>)
3. NullableFilterHandler    → INullableFilter (IsNull / IsNotNull)
4. BoolFilterHandler        → BoolFilter
5. ListFilterHandler        → IListFilter (ListFilter<T>)
6. StringFilterHandler      → StringFilter
7. RangeFilterHandler       → IRangeFilter (RangeFilter<T>)
```

Every built-in handler checks the **runtime type** of `context.FilterPropertyValue` in `CanHandle`,
so `HandleField` mappings that transform or substitute a filter value dispatch cleanly through the
same pipeline.

## `NullableFilterHandler` contract

The order above is intentional because `NullableFilterHandler` runs immediately before `Bool`, `List`,
`String`, and `Range`:

- When `IsNull == true`: emits the null check and **does not call `next(context)`** — subsequent
  value handlers are short-circuited because a field cannot both be `NULL` and match a concrete value.
- When `IsNotNull == true`: emits the non-null check (when applicable) and **calls `next(context)`**,
  so any active value rule (`RangeFilter`, `StringFilter`, `ListFilter`, `BoolFilter`) is also
  evaluated and combined via `AND`.
- When neither `IsNull` nor `IsNotNull` is set: immediately calls `next(context)`.

## Customising the pipeline

```csharp
services.AddLinqSpecification(cfg =>
{
    cfg.AddSpecification<CustomerSpec>();

    // Inject your own handler before the built-in StringFilterHandler.
    cfg.FilterHandlers.AddBefore<StringFilterHandler>(typeof(MyCustomHandler));
});
```

Handlers are registered as singletons. `FilterHandlerPipelineBase` resolves them once on first use
and caches the compiled chain behind a `Lazy<Action<TContext>>` with
`LazyThreadSafetyMode.ExecutionAndPublication`, making pipeline execution thread-safe after setup.

## Implementing a handler

For LINQ, implement `XSpecification.Linq.Handlers.IFilterHandler` (for Elasticsearch, implement
`XSpecification.Elasticsearch.Handlers.IFilterHandler` over `QueryContext`):

```csharp
using System.Linq.Expressions;
using XSpecification.Linq.Handlers;
using XSpecification.Linq.Pipeline;

public sealed class MyHandler : IFilterHandler
{
    public bool CanHandle<TModel>(LinqFilterContext<TModel> context) =>
        context.FilterPropertyValue is MyFilter;

    public void Handle<TModel>(
        LinqFilterContext<TModel> context,
        Action<LinqFilterContext<TModel>> next)
    {
        if (context.FilterPropertyValue is MyFilter mf && mf.HasValue())
        {
            Expression<Func<TModel, bool>> predicate = BuildExpression<TModel>(context, mf);
            context.And(predicate);
            return; // short-circuit remaining handlers
        }

        next(context);
    }
}
```

Always either short-circuit intentionally (like `NullableFilterHandler` when `IsNull == true`) or
call `next(context)` so downstream handlers can run.

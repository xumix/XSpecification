# Handler pipeline

## Handler order { #handler-order }

Hard-coding `if`/`else` chains for every filter type inside a specification makes adding custom filter types impossible without modifying the library.

When [`SpecificationBase`](../reference/core.md#SpecificationBase) evaluates a filter property, it executes a **handler pipeline** ([`FilterHandlerPipelineBase`](../reference/core.md#FilterHandlerPipelineBase), exposed per backend as [`IFilterHandlerPipeline`](../reference/linq.md#IFilterHandlerPipeline) or [`IFilterHandlerPipeline`](../reference/elasticsearch.md#IFilterHandlerPipeline)). Each **handler** in the chain inspects the runtime value of `FilterPropertyValue` in `CanHandle` and either appends a query fragment, calls `next(context)`, or **short-circuits** by returning without calling `next(context)`.

Both [`LinqFilterHandlerCollection`](../reference/linq.md#LinqFilterHandlerCollection) and [`ElasticFilterHandlerCollection`](../reference/elasticsearch.md#ElasticFilterHandlerCollection) register seven built-in handlers in the same order:

1. [`ConstantFilterHandler`](../reference/linq.md#ConstantFilterHandler) / [`ConstantFilterHandler`](../reference/elasticsearch.md#ConstantFilterHandler) — non-[`IFilter`](../reference/core.md#IFilter) scalars
2. [`EnumerableFilterHandler`](../reference/linq.md#EnumerableFilterHandler) / [`EnumerableFilterHandler`](../reference/elasticsearch.md#EnumerableFilterHandler) — non-[`IFilter`](../reference/core.md#IFilter), non-`string` `IEnumerable`
3. [`NullableFilterHandler`](../reference/linq.md#NullableFilterHandler) / [`NullableFilterHandler`](../reference/elasticsearch.md#NullableFilterHandler) — [`INullableFilter`](../reference/core.md#INullableFilter) (`IsNull` short-circuits; `IsNotNull` calls `next(context)`)
4. [`BoolFilterHandler`](../reference/linq.md#BoolFilterHandler) / [`BoolFilterHandler`](../reference/elasticsearch.md#BoolFilterHandler) — [`BoolFilter`](../reference/core.md#BoolFilter)
5. [`ListFilterHandler`](../reference/linq.md#ListFilterHandler) / [`ListFilterHandler`](../reference/elasticsearch.md#ListFilterHandler) — [`IListFilter`](../reference/core.md#IListFilter)
6. [`StringFilterHandler`](../reference/linq.md#StringFilterHandler) / [`StringFilterHandler`](../reference/elasticsearch.md#StringFilterHandler) — [`StringFilter`](../reference/core.md#StringFilter)
7. [`RangeFilterHandler`](../reference/linq.md#RangeFilterHandler) / [`RangeFilterHandler`](../reference/elasticsearch.md#RangeFilterHandler) — [`IRangeFilter`](../reference/core.md#IRangeFilter)

[`NullableFilterHandler`](../reference/linq.md#NullableFilterHandler) runs immediately before the four value handlers so `IsNull = true` prevents contradictory value clauses while `IsNotNull = true` composes with them via AND.

??? note "Thread safety, caching, and Native AOT"
    [`FilterHandlerPipelineBase`](../reference/core.md#FilterHandlerPipelineBase) resolves singleton handlers once on first use and caches the compiled chain behind `Lazy<Action<TContext>>` (`LazyThreadSafetyMode.ExecutionAndPublication`). [`SpecificationBase`](../reference/core.md#SpecificationBase) caches compiled property dispatchers in a `ConcurrentDictionary`. Specifications are thread-safe as long as custom handlers are stateless.

    Because the 2.0 runtime uses reflection and compiled expressions, [`SpecificationBase`](../reference/core.md#SpecificationBase) is annotated with `[RequiresUnreferencedCode]` and `[RequiresDynamicCode]`.

## Handler context { #handler-context }

Each backend passes a **handler context** derived from [`Context`](../reference/core.md#Context) through the pipeline:

- LINQ: [`LinqFilterContext`](../reference/linq.md#LinqFilterContext) accumulates predicates through `And(predicate)`, `Or(predicate)`, or `Expression`.
- Elasticsearch: [`QueryContext`](../reference/elasticsearch.md#QueryContext) carries `IndexFieldName`, `DisableScoring`, `IsFullText`, and `Boost`, and accumulates clauses through `AddQuery` and `AddMustNot`.

## Customizing the pipeline { #customizing-the-pipeline }

When your domain needs a custom filter type or custom matching rules, implement [`IFilterHandler`](../reference/linq.md#IFilterHandler) (LINQ) or [`IFilterHandler`](../reference/elasticsearch.md#IFilterHandler) (Elasticsearch) and insert it into `cfg.FilterHandlers` (an [`IFilterHandlerCollection`](../reference/core.md#IFilterHandlerCollection) / [`FilterHandlerCollection`](../reference/core.md#FilterHandlerCollection)):

```csharp
--8<-- "LearnExamples.cs:pipeline_register"
```

## What it unlocks

You now have the full XSpecification model. Follow the task-focused [Guides](../guides/custom-filter-handler.md) or browse the [Reference](../reference/core.md) for exact signatures.

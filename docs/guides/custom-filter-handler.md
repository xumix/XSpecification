# Write a custom filter handler

Add a custom [filter primitive](../learn/filter-primitives.md#filter-primitives) (`TagFilter`) and register a custom [handler](../learn/pipeline.md#customizing-the-pipeline) in both the LINQ and Elasticsearch [handler pipelines](../learn/pipeline.md#handler-order).

## What this guide assumes

- [Filter primitives](../learn/filter-primitives.md#filter-primitives)
- [Handler pipeline](../learn/pipeline.md#handler-order)

## Steps

### 1. Define the filter type

Implement [`IFilter`](../reference/core.md#IFilter) so built-in scalar handlers skip the custom type.

```csharp
--8<-- "GuideExamples.cs:guide_custom_filter"
```

### 2. Implement the LINQ handler

Implement [`IFilterHandler`](../reference/linq.md#IFilterHandler) over [`LinqFilterContext`](../reference/linq.md#LinqFilterContext), parameterizing values with [`ExpressionExtensions`](../reference/linq.md#ExpressionExtensions).`CreateClosure`.

```csharp
--8<-- "GuideExamples.cs:guide_custom_linq_handler"
```

### 3. Implement the Elasticsearch handler

Implement [`IFilterHandler`](../reference/elasticsearch.md#IFilterHandler) over [`QueryContext`](../reference/elasticsearch.md#QueryContext).

```csharp
--8<-- "GuideExamples.cs:guide_custom_elastic_handler"
```

### 4. Register both handlers in DI

Insert each handler into `cfg.FilterHandlers` ([`IFilterHandlerCollection`](../reference/core.md#IFilterHandlerCollection)) before [`StringFilterHandler`](../reference/linq.md#StringFilterHandler) / [`StringFilterHandler`](../reference/elasticsearch.md#StringFilterHandler).

```csharp
--8<-- "GuideExamples.cs:guide_custom_register"
```

## Complete result

??? example "Full compilable example (`GuideExamples.cs`)"
    ```csharp
    --8<-- "GuideExamples.cs"
    ```

# LINQ quick start

Filter an `IQueryable<T>` with a strongly typed [filter](../learn/filters-and-specifications.md#filters) and [specification](../learn/filters-and-specifications.md#specifications) in four steps.

## 1. Install the package

```bash
dotnet add package XSpecification.Linq
```

## 2. Define a filter

Declare a [filter](../learn/filters-and-specifications.md#filters) using [filter primitives](../learn/filter-primitives.md#filter-primitives): [`StringFilter`](../reference/core.md#StringFilter), [`RangeFilter`](../reference/core.md#RangeFilter), [`ListFilter`](../reference/core.md#ListFilter), and [`BoolFilter`](../reference/core.md#BoolFilter).

```csharp
--8<-- "QuickStartLinq.cs:filter"
```

## 3. Define a specification

Subclass [`SpecificationBase`](../reference/linq.md#SpecificationBase) and declare [explicit mappings](../learn/filters-and-specifications.md#mapping-filter-properties) with [`LinqSpecificationConfiguration`](../reference/linq.md#LinqSpecificationConfiguration) and [`IFilterHandlerPipeline`](../reference/linq.md#IFilterHandlerPipeline). Same-name properties (`IsVip`) are wired automatically via [auto-handling](../learn/filters-and-specifications.md#auto-handling-and-strict-mode).

```csharp
--8<-- "QuickStartLinq.cs:spec"
```

## 4. Register in DI and query

Register the specification with [`ServiceRegistrationExtensions`](../reference/linq.md#ServiceRegistrationExtensions) (`AddLinqSpecification`), run [startup validation](../learn/composing-and-validating.md#startup-validation), and apply the resulting expression to `IQueryable<T>`.

```csharp
--8<-- "QuickStartLinq.cs:di"
```

```csharp
--8<-- "QuickStartLinq.cs:query"
```

## Complete result

??? example "Full compilable example (`QuickStartLinq.cs`)"
    ```csharp
    --8<-- "QuickStartLinq.cs:full"
    ```

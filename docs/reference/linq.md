# XSpecification.Linq Reference

Hand-written reference for every public type exported by `XSpecification.Linq`.

## BoolFilterHandler { #BoolFilterHandler }

`XSpecification.Linq.Handlers.BoolFilterHandler : IFilterHandler`

```csharp
--8<-- "ReferenceLinq.cs:BoolFilterHandler"
```

Handles `BoolFilter` values in the LINQ handler pipeline, emitting an equality expression against `BoolFilter.Value`.

Concept: [Handler pipeline — Handler order](../learn/pipeline.md#handler-order).

## ConstantFilterHandler { #ConstantFilterHandler }

`XSpecification.Linq.Handlers.ConstantFilterHandler : IFilterHandler`

```csharp
--8<-- "ReferenceLinq.cs:ConstantFilterHandler"
```

Handles non-`IFilter` scalar values (primitives, enums, `string`, `DateTime`, `Guid`). Skips `null` values and empty strings; emits an equality expression for non-null scalars.

Concept: [Handler pipeline — Handler order](../learn/pipeline.md#handler-order).

## EnumerableFilterHandler { #EnumerableFilterHandler }

`XSpecification.Linq.Handlers.EnumerableFilterHandler : IFilterHandler`

```csharp
--8<-- "ReferenceLinq.cs:EnumerableFilterHandler"
```

Handles non-`IFilter`, non-`string` `IEnumerable` values. Emits a `Contains` call expression (or constant `false` for an empty collection). Throws `InvalidOperationException` if the element type cannot be resolved.

Concept: [Handler pipeline — Handler order](../learn/pipeline.md#handler-order).

## ExpressionExtensions { #ExpressionExtensions }

`XSpecification.Linq.Handlers.ExpressionExtensions` (static)

```csharp
--8<-- "ReferenceLinq.cs:ExpressionExtensions"
```

- `CreateClosure(object? value, Type targetType)`: wraps `value` in a typed closure member expression so EF Core parameterizes the SQL query instead of inlining constants.
- `CreateClousre(object?, Type)` (`[Obsolete]`): deprecated typo alias forwarding to `CreateClosure`.

Concept: [Backends — LINQ backend](../learn/backends.md#linq-backend).

## IFilterHandler { #IFilterHandler }

`XSpecification.Linq.Handlers.IFilterHandler`

```csharp
--8<-- "ReferenceLinq.cs:IFilterHandler"
```

- `CanHandle<TModel>(LinqFilterContext<TModel> context)`: returns `true` when this handler applies to `context.FilterPropertyValue`.
- `Handle<TModel>(LinqFilterContext<TModel> context, Action<LinqFilterContext<TModel>> next)`: appends predicates to `context` and either calls `next(context)` or short-circuits.

Concept: [Handler pipeline — Customizing the pipeline](../learn/pipeline.md#customizing-the-pipeline).

## IFilterHandlerPipeline { #IFilterHandlerPipeline }

`XSpecification.Linq.Pipeline.IFilterHandlerPipeline<TModel>`

```csharp
--8<-- "ReferenceLinq.cs:IFilterHandlerPipeline"
```

- `Execute(LinqFilterContext<TModel> context)`: runs the configured LINQ handler chain against `context`.

Concept: [Handler pipeline](../learn/pipeline.md#handler-order).

## ISpecification { #ISpecification }

`XSpecification.Linq.ISpecification`

```csharp
--8<-- "ReferenceLinq.cs:ISpecification"
```

Marker interface implemented by `XSpecification.Linq.SpecificationBase<TModel, TFilter>` for DI discovery and startup validation.

Concept: [Filters and specifications](../learn/filters-and-specifications.md#specifications).

## LinqFilterContext { #LinqFilterContext }

`XSpecification.Linq.Pipeline.LinqFilterContext<TModel> : Context`

```csharp
--8<-- "ReferenceLinq.cs:LinqFilterContext"
```

- `Expression` (`Expression<Func<TModel, bool>>?`): accumulated predicate for the current filter property.
- `And(Expression<Func<TModel, bool>>)`: combines `predicate` with `Expression` using logical AND via `ParameterVisitor`.
- `Or(Expression<Func<TModel, bool>>)`: combines `predicate` with `Expression` using logical OR via `ParameterVisitor`.

Concept: [Handler pipeline — Handler context](../learn/pipeline.md#handler-context).

## LinqFilterHandlerCollection { #LinqFilterHandlerCollection }

`XSpecification.Linq.LinqFilterHandlerCollection : FilterHandlerCollection`

```csharp
--8<-- "ReferenceLinq.cs:LinqFilterHandlerCollection"
```

Pre-populated handler collection registering the 7 built-in LINQ handlers in canonical order: `ConstantFilterHandler`, `EnumerableFilterHandler`, `NullableFilterHandler`, `BoolFilterHandler`, `ListFilterHandler`, `StringFilterHandler`, `RangeFilterHandler`.

Concept: [Handler pipeline — Handler order](../learn/pipeline.md#handler-order).

## LinqSpecificationConfiguration { #LinqSpecificationConfiguration }

`XSpecification.Linq.LinqSpecificationConfiguration : SpecificationConfiguration`

```csharp
--8<-- "ReferenceLinq.cs:LinqSpecificationConfiguration"
```

Configuration singleton registered by `AddLinqSpecification`. Inherits `DisablePropertyAutoHandling` from `SpecificationConfiguration`.

Concept: [Filters and specifications — Auto-handling and strict mode](../learn/filters-and-specifications.md#auto-handling-and-strict-mode).

## ListFilterHandler { #ListFilterHandler }

`XSpecification.Linq.Handlers.ListFilterHandler : IFilterHandler`

```csharp
--8<-- "ReferenceLinq.cs:ListFilterHandler"
```

Handles `IListFilter` (`ListFilter<T>`). Emits no clause when `Values` is `null`, `false` (or `true` if `IsInverted`) when `Values` is empty, and `Contains` (negated when `IsInverted`) otherwise.

Concept: [Filter primitives — ListFilter](../learn/filter-primitives.md#listfilter).

## NullableFilterHandler { #NullableFilterHandler }

`XSpecification.Linq.Handlers.NullableFilterHandler : IFilterHandler`

```csharp
--8<-- "ReferenceLinq.cs:NullableFilterHandler"
```

Handles `INullableFilter`. When `IsNull` is `true`, emits a null check and short-circuits. When `IsNotNull` is `true`, emits a non-null check (for nullable CLR types) and calls `next(context)`.

Concept: [Filter primitives — Null checks](../learn/filter-primitives.md#null-checks).

## RangeFilterHandler { #RangeFilterHandler }

`XSpecification.Linq.Handlers.RangeFilterHandler : IFilterHandler`

```csharp
--8<-- "ReferenceLinq.cs:RangeFilterHandler"
```

Handles `IRangeFilter` (`RangeFilter<T>`). Emits equality when `UseStartAsEquals` is `true` and `Start` is non-null; otherwise emits `>=`/`<=` (or `>`/`<` when `IsExclusive`) bounds.

Concept: [Filter primitives — RangeFilter](../learn/filter-primitives.md#rangefilter).

## ServiceRegistrationExtensions { #ServiceRegistrationExtensions }

`XSpecification.Linq.ServiceRegistrationExtensions` (static)

```csharp
--8<-- "ReferenceLinq.cs:ServiceRegistrationExtensions"
```

- `AddLinqSpecification(IServiceCollection, Action<IRegistrationConfigurator<LinqFilterHandlerCollection>>, Action<LinqSpecificationConfiguration>? = null)`: registers configuration, default handlers, pipeline, and specifications.
- `ValidateSpecifications(this IServiceProvider)`: validates every registered LINQ specification; throws `AggregateException` on failure.

Concept: [Composing and validating — Startup validation](../learn/composing-and-validating.md#startup-validation).

## SpecificationBase { #SpecificationBase }

`XSpecification.Linq.SpecificationBase<TModel, TFilter> : XSpecification.Core.SpecificationBase<TModel, TFilter, Expression<Func<TModel, bool>>>, ISpecification` (abstract)

```csharp
--8<-- "ReferenceLinq.cs:SpecificationBase"
```

- Constructor: `(ILogger, LinqSpecificationConfiguration, IFilterHandlerPipeline<TModel>)`. An `[Obsolete]` `Options` overload exists for 1.x compatibility.
- `CreateFilterExpression(TFilter filter)`: returns `Expression<Func<TModel, bool>>` (or `static _ => true` when no filter rules are active). Wraps per-property handler failures in `AggregateException`.

Concept: [Backends — LINQ backend](../learn/backends.md#linq-backend).

## SpecificationCompositionExtensions { #SpecificationCompositionExtensions }

`XSpecification.Linq.SpecificationCompositionExtensions` (static)

```csharp
--8<-- "ReferenceLinq.cs:SpecificationCompositionExtensions"
```

- `And<TModel, TFilter>(first, second, filter)`: returns the logical AND of both specifications' predicates.
- `Or<TModel, TFilter>(first, second, filter)`: returns the logical OR of both specifications' predicates.

Concept: [Composing and validating — Composing specifications](../learn/composing-and-validating.md#composing-specifications).

## StringFilterHandler { #StringFilterHandler }

`XSpecification.Linq.Handlers.StringFilterHandler : IFilterHandler`

```csharp
--8<-- "ReferenceLinq.cs:StringFilterHandler"
```

Handles `StringFilter`. Evaluates `Contains`, `StartsWith`, `EndsWith`, or exact equality in priority order, negating the expression when `IsInverted` is `true`.

Concept: [Filter primitives — StringFilter](../learn/filter-primitives.md#stringfilter).

# XSpecification.Core Reference

Hand-written reference for every public type exported by `XSpecification.Core`.

## BoolFilter { #BoolFilter }

`XSpecification.Core.BoolFilter : NullableFilterBase, ICloneable`

```csharp
--8<-- "ReferenceCore.cs:BoolFilter"
```

- `Value` (`bool?`): boolean value to match; `null` leaves the filter unset.
- `HasValue()`: returns `true` when `Value.HasValue` or a null check is set.
- `Reset()`: clears `Value`, `IsNull`, and `IsNotNull`.
- `Clone()`: returns a shallow copy of the filter.
- Implicit operator `BoolFilter(bool)`: creates a `BoolFilter` with `Value` set.

Concept: [Filter primitives — BoolFilter](../learn/filter-primitives.md#boolfilter).

## Context { #Context }

`XSpecification.Core.Pipeline.Context` (abstract)

```csharp
--8<-- "ReferenceCore.cs:Context"
```

- `FilterProperty` (`PropertyInfo?`): reflected property on `TFilter`.
- `FilterPropertyValue` (`object?`): runtime value of the filter property.
- `ModelProperty` (`PropertyInfo?`): reflected leaf property on `TModel`.
- `ModelPropertyExpression` (`LambdaExpression?`): selector expression targeting `TModel`.

Concept: [Handler pipeline](../learn/pipeline.md#handler-context).

## FilterHandlerCollection { #FilterHandlerCollection }

`XSpecification.Core.Pipeline.FilterHandlerCollection : IFilterHandlerCollection` (abstract)

```csharp
--8<-- "ReferenceCore.cs:FilterHandlerCollection"
```

Base ordered list of handler `Type` registrations. Implements `Count`, `AddFirst`, `AddLast`, `AddBefore<TFilter>`, `AddAfter<TFilter>`, `Contains`, `Clear`, `EnumerateReversed`, and `GetEnumerator`.

Concept: [Handler pipeline — Customizing the pipeline](../learn/pipeline.md#customizing-the-pipeline).

## FilterHandlerPipelineBase { #FilterHandlerPipelineBase }

`XSpecification.Core.Pipeline.FilterHandlerPipelineBase<TContext>` (abstract)

```csharp
--8<-- "ReferenceCore.cs:FilterHandlerPipelineBase"
```

- `Execute(TContext context)`: executes the cached handler delegate chain for `context`.
- `CanHandle(object handler, TContext context)` (protected abstract): checks whether `handler` applies to `context`.
- `Handle(object handler, TContext context, Action<TContext> next)` (protected abstract): invokes `handler` with the continuation delegate.

Concept: [Handler pipeline](../learn/pipeline.md#handler-order).

## IFilter { #IFilter }

`XSpecification.Core.IFilter`

```csharp
--8<-- "ReferenceCore.cs:IFilter"
```

Marker interface for filter primitives. Handlers such as `ConstantFilterHandler` and `EnumerableFilterHandler` skip values implementing `IFilter`.

Concept: [Filter primitives](../learn/filter-primitives.md#filter-primitives).

## IFilterHandlerCollection { #IFilterHandlerCollection }

`XSpecification.Core.Pipeline.IFilterHandlerCollection : IEnumerable<Type>`

```csharp
--8<-- "ReferenceCore.cs:IFilterHandlerCollection"
```

- `Count` (`int`): number of registered handler types.
- `AddFirst(Type)` / `AddLast(Type)`: inserts a handler at the start or end.
- `AddBefore<TFilter>(Type)` / `AddAfter<TFilter>(Type)`: inserts a handler relative to `TFilter`.
- `Contains(Type)` / `Clear()` / `EnumerateReversed()`: inspection and mutation operations.

Concept: [Handler pipeline — Customizing the pipeline](../learn/pipeline.md#customizing-the-pipeline).

## IListFilter { #IListFilter }

`XSpecification.Core.IListFilter : ICloneable, IEnumerable, INullableFilter`

```csharp
--8<-- "ReferenceCore.cs:IListFilter"
```

Non-generic contract implemented by `ListFilter<T>`:

- `ElementType` (`Type`): CLR element type `T`.
- `Values` (`IEnumerable?`): values to match; `null` means unset.
- `IsInverted` (`bool`): negates the membership check when `true`.
- `HasValue()` / `IsEmpty()`: inspect whether rules or values are present.

Concept: [Filter primitives — ListFilter](../learn/filter-primitives.md#listfilter).

## INullableFilter { #INullableFilter }

`XSpecification.Core.INullableFilter : IFilter`

```csharp
--8<-- "ReferenceCore.cs:INullableFilter"
```

- `IsNull` (`bool`): asserts the model property is null.
- `IsNotNull` (`bool`): asserts the model property is not null.

Concept: [Filter primitives — Null checks](../learn/filter-primitives.md#null-checks).

## IRangeFilter { #IRangeFilter }

`XSpecification.Core.IRangeFilter : INullableFilter`

```csharp
--8<-- "ReferenceCore.cs:IRangeFilter"
```

Non-generic contract implemented by `RangeFilter<T>`:

- `ElementType` (`Type`): CLR struct element type `T`.
- `Start` / `End` (`object?`): boxed range bounds.
- `IsExclusive` (`bool`): switches bounds from inclusive (`>=`/`<=`) to exclusive (`>`/`<`).
- `UseStartAsEquals` (`bool`): matches equality against `Start` and ignores `End` when `Start` is non-null.
- `HasValue()`: returns `true` when a bound or null check is set.

Concept: [Filter primitives — RangeFilter](../learn/filter-primitives.md#rangefilter).

## IRegistrationConfigurator { #IRegistrationConfigurator }

`XSpecification.Core.Pipeline.IRegistrationConfigurator<out TFilterCollection>`

```csharp
--8<-- "ReferenceCore.cs:IRegistrationConfigurator"
```

- `FilterHandlers` (`TFilterCollection`): handler collection for the backend.
- `Specifications` (`IEnumerable<Type>`): registered specification types.
- `Services` (`IServiceCollection`): underlying DI service collection.
- `AddSpecification<TSpecification>()` / `AddSpecifications(params Type[])`: register specification types.
- `Configure()`: commits registered handlers and specifications to DI.

Concept: [Filters and specifications](../learn/filters-and-specifications.md#registering-specifications).

## ListFilter { #ListFilter }

`XSpecification.Core.ListFilter<T> : NullableFilterBase, IListFilter, IReadOnlyCollection<T>`

```csharp
--8<-- "ReferenceCore.cs:ListFilter"
```

- Constructors: `ListFilter()`, `ListFilter(params T[]? values)`, `ListFilter(IEnumerable<T>? values)`.
- `Values` (`List<T>?`): `null` means unset; an empty non-null list matches zero rows (or all rows when `IsInverted` is `true`).
- `IsInverted` (`bool`): negates the membership check.
- `Add(params T[])` / `Remove(params T[])`: mutate `Values`; throws `ArgumentNullException` when `values` is `null`.
- `ClearValues()` / `Reset()` / `Clone()` / `HasValue()` / `IsEmpty()` / `Count` / `ElementType`.
- Implicit operators from `T`, `T[]?`, and `List<T>?`.

Concept: [Filter primitives — ListFilter](../learn/filter-primitives.md#listfilter).

## NullableFilterBase { #NullableFilterBase }

`XSpecification.Core.NullableFilterBase : INullableFilter` (abstract)

```csharp
--8<-- "ReferenceCore.cs:NullableFilterBase"
```

Base class for `BoolFilter`, `ListFilter<T>`, `RangeFilter<T>`, and `StringFilter`. Setting `IsNull = true` resets `IsNotNull` to `false`; setting `IsNotNull = true` resets `IsNull` to `false`. Exposes protected `HasNullCheck` and `ResetNullChecks()`.

Concept: [Filter primitives — Null checks](../learn/filter-primitives.md#null-checks).

## Options { #Options }

`XSpecification.Core.Options` (`[Obsolete]`)

```csharp
--8<-- "ReferenceCore.cs:Options"
```

Legacy 1.x configuration class retained for binary compatibility and scheduled for removal in 3.0.

- `DisablePropertyAutoHandling` (`bool`): disables auto-handling.
- `ToConfiguration()`: converts to `SpecificationConfiguration`.

Concept: [Filters and specifications — Auto-handling and strict mode](../learn/filters-and-specifications.md#auto-handling-and-strict-mode).

## ParameterVisitor { #ParameterVisitor }

`XSpecification.Core.ParameterVisitor : ExpressionVisitor`

```csharp
--8<-- "ReferenceCore.cs:ParameterVisitor"
```

Rebinds `ParameterExpression` nodes so two lambda expressions share one parameter without `Expression.Invoke`.

- `ParameterVisitor(IEnumerable<ParameterExpression> from, IEnumerable<ParameterExpression> to)`: throws `InvalidOperationException` when sequence lengths differ.
- `AndAlso` / `OrElse` / `Merge`: combine two lambda expressions into a single expression tree.

Concept: [Backends — LINQ backend](../learn/backends.md#linq-backend).

## RangeFilter { #RangeFilter }

`XSpecification.Core.RangeFilter<T> : NullableFilterBase, ICloneable, IRangeFilter where T : struct`

```csharp
--8<-- "ReferenceCore.cs:RangeFilter"
```

- `Start` / `End` (`T?`): lower and upper bounds.
- `IsExclusive` (`bool`): uses `>`/`<` instead of `>=`/`<=`.
- `UseStartAsEquals` (`bool`): emits equality against `Start` when `Start` is non-null; ignored when `Start` is `null`.
- `ElementType` (`Type`), `HasValue()`, `Reset()`, `Clone()`.

Concept: [Filter primitives — RangeFilter](../learn/filter-primitives.md#rangefilter).

## ReflectionHelper { #ReflectionHelper }

`XSpecification.Core.ReflectionHelper` (static)

```csharp
--8<-- "ReferenceCore.cs:ReflectionHelper"
```

Reflection helpers used by specifications and handlers:

- `GetPropertyInfo<TObject, TProperty>(expr)`: extracts `PropertyInfo`; throws `ArgumentNullException` or `InvalidCastException` if not a property.
- `GetMemberInfo<TObject, TMember>(instance, expr)`: extracts `MemberInfo`; throws `ArgumentException` if not a member access.
- `IsNullable(Type)`, `GetClosedOfOpenGeneric(Type?, Type)`, `GetGenericElementType(Type)`, `TryGetEnumerableElementType(Type, out Type?)`, `ToArray(IEnumerable?, Type)`, `CheckModelCompatibility(object, Type)`.

Concept: [Filters and specifications — Mapping filter properties](../learn/filters-and-specifications.md#mapping-filter-properties).

## RegistrationConfigurator { #RegistrationConfigurator }

`XSpecification.Core.Pipeline.RegistrationConfigurator<TSpec, TFilterCollection> : IRegistrationConfigurator<TFilterCollection>`

```csharp
--8<-- "ReferenceCore.cs:RegistrationConfigurator"
```

Default `IRegistrationConfigurator<TFilterCollection>` implementation used by `AddLinqSpecification` and `AddElasticSpecification`.

- `AddSpecifications(params Type[] specTypes)`: throws `ArgumentException` if any type is `null` or does not implement `TSpec`.
- `Configure()`: registers handlers and specifications as singletons in `IServiceCollection`.

Concept: [Filters and specifications — Registering specifications](../learn/filters-and-specifications.md#registering-specifications).

## SpecificationBase { #SpecificationBase }

`XSpecification.Core.SpecificationBase<TModel, TFilter, TResult>` (abstract)

```csharp
--8<-- "ReferenceCore.cs:SpecificationBase_Core"
```

Core base class shared by both backends. Requires `TModel : class, new()` and `TFilter : class, new()`.

- `HandleField` / `IgnoreField` / `OrGroup` / `AndGroup`: register an explicit mapping; duplicate mappings for the same filter property throw `InvalidOperationException`; empty `modelProps` throws `ArgumentException`.
- `CreateFilterResult(TFilter)`: evaluates every mapped filter property and combines results; throws `InvalidOperationException` if any filter property is unhandled.
- `CombineResults` / `CombineAnd` / `CombineOr` / `CreateResultFromFilterProperty`: backend extension points.

Concept: [Filters and specifications](../learn/filters-and-specifications.md#specifications).

## SpecificationConfiguration { #SpecificationConfiguration }

`XSpecification.Core.SpecificationConfiguration`

```csharp
--8<-- "ReferenceCore.cs:SpecificationConfiguration"
```

- `Default`: shared default instance (`DisablePropertyAutoHandling = false`).
- `DisablePropertyAutoHandling` (`bool`): enables strict mode when `true`.

Concept: [Filters and specifications — Auto-handling and strict mode](../learn/filters-and-specifications.md#auto-handling-and-strict-mode).

## SpecificationValidator { #SpecificationValidator }

`XSpecification.Core.SpecificationValidator` (static)

```csharp
--8<-- "ReferenceCore.cs:SpecificationValidator"
```

- `Validate<TSpecification>(IServiceProvider, Action<TSpecification, object>)`: resolves all `TSpecification` services, constructs a default `TFilter` for each, and invokes the projection delegate. Aggregates all failures into a single `AggregateException`. Throws `ArgumentNullException` if either argument is `null`.

Concept: [Composing and validating — Startup validation](../learn/composing-and-validating.md#startup-validation).

## StringFilter { #StringFilter }

`XSpecification.Core.StringFilter : NullableFilterBase, ICloneable`

```csharp
--8<-- "ReferenceCore.cs:StringFilter"
```

- Constructors: `StringFilter()`, `StringFilter(string value)`.
- `Value` (`string?`): text value to match.
- `Contains`, `StartsWith`, `EndsWith` (`bool`): match mode flags evaluated in that priority order; all `false` produces exact match.
- `IsInverted` (`bool`): negates the match.
- `HasValue()`, `IsEmpty()`, `Reset()`, `Clone()`, implicit operator `StringFilter(string)`.

Concept: [Filter primitives — StringFilter](../learn/filter-primitives.md#stringfilter).

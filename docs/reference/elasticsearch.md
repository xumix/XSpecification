# XSpecification.Elasticsearch Reference

Hand-written reference for every public type exported by `XSpecification.Elasticsearch`.

## BoolFilterHandler { #BoolFilterHandler }

`XSpecification.Elasticsearch.Handlers.BoolFilterHandler : IFilterHandler`

```csharp
--8<-- "ReferenceElasticsearch.cs:BoolFilterHandler"
```

Handles `BoolFilter` values in the Elasticsearch handler pipeline, emitting a `TermQuery` with `FieldValue.Boolean(...)`.

Concept: [Handler pipeline — Handler order](../learn/pipeline.md#handler-order).

## ConstantFilterHandler { #ConstantFilterHandler }

`XSpecification.Elasticsearch.Handlers.ConstantFilterHandler : IFilterHandler`

```csharp
--8<-- "ReferenceElasticsearch.cs:ConstantFilterHandler"
```

Handles non-`IFilter` scalar values, emitting a `TermQuery` with an invariant `FieldValue`. Skips `null` values and empty strings.

Concept: [Handler pipeline — Handler order](../learn/pipeline.md#handler-order).

## ElasticFieldOptions { #ElasticFieldOptions }

`XSpecification.Elasticsearch.ElasticFieldOptions(bool IsFullText = false, float? Boost = null, bool? DisableScoring = null)` (sealed record)

```csharp
--8<-- "ReferenceElasticsearch.cs:ElasticFieldOptions"
```

Per-field options configured via `ConfigureField`:

- `IsFullText` (`bool`): switches `StringFilterHandler` from keyword queries (`TermQuery`/`WildcardQuery`) to full-text queries (`MatchPhraseQuery`/`MatchQuery`).
- `Boost` (`float?`): query boost applied when scoring is enabled and the clause is not negated.
- `DisableScoring` (`bool?`): overrides `ElasticSpecificationConfiguration.DisableScoring` for this field.

Concept: [Backends — Elasticsearch backend](../learn/backends.md#elasticsearch-backend).

## ElasticFilterHandlerCollection { #ElasticFilterHandlerCollection }

`XSpecification.Elasticsearch.ElasticFilterHandlerCollection : FilterHandlerCollection`

```csharp
--8<-- "ReferenceElasticsearch.cs:ElasticFilterHandlerCollection"
```

Pre-populated handler collection registering the 7 built-in Elasticsearch handlers in canonical order: `ConstantFilterHandler`, `EnumerableFilterHandler`, `NullableFilterHandler`, `BoolFilterHandler`, `ListFilterHandler`, `StringFilterHandler`, `RangeFilterHandler`.

Concept: [Handler pipeline — Handler order](../learn/pipeline.md#handler-order).

## ElasticSpecificationConfiguration { #ElasticSpecificationConfiguration }

`XSpecification.Elasticsearch.ElasticSpecificationConfiguration : SpecificationConfiguration`

```csharp
--8<-- "ReferenceElasticsearch.cs:ElasticSpecificationConfiguration"
```

- `DisableScoring` (`bool`, default `true`): routes structured clauses into cacheable `bool.filter` instead of `bool.must`.
- Inherits `DisablePropertyAutoHandling` from `SpecificationConfiguration`.

Concept: [Backends — Elasticsearch backend](../learn/backends.md#elasticsearch-backend).

## EnumerableFilterHandler { #EnumerableFilterHandler }

`XSpecification.Elasticsearch.Handlers.EnumerableFilterHandler : IFilterHandler`

```csharp
--8<-- "ReferenceElasticsearch.cs:EnumerableFilterHandler"
```

Handles non-`IFilter`, non-`string` `IEnumerable` values. Emits `MatchNoneQuery` (0 items), `TermQuery` (1 item), or `TermsQuery` (2+ items). Throws `InvalidOperationException` if the element type cannot be resolved.

Concept: [Handler pipeline — Handler order](../learn/pipeline.md#handler-order).

## ExpressionMemberVisitor { #ExpressionMemberVisitor }

`XSpecification.Elasticsearch.ExpressionMemberVisitor : ExpressionVisitor`

```csharp
--8<-- "ReferenceElasticsearch.cs:ExpressionMemberVisitor"
```

Walks a member-access expression tree and collects ordered `MemberExpression` segments in `Expressions` for dotted field path resolution.

Concept: [Backends — Field naming](../learn/backends.md#field-naming).

## IFilterHandler { #IFilterHandler }

`XSpecification.Elasticsearch.Handlers.IFilterHandler`

```csharp
--8<-- "ReferenceElasticsearch.cs:IFilterHandler"
```

- `CanHandle(QueryContext context)`: returns `true` when this handler applies to `context.FilterPropertyValue`.
- `Handle(QueryContext context, Action<QueryContext> next)`: adds clauses to `context` and either calls `next(context)` or short-circuits.

Concept: [Handler pipeline — Customizing the pipeline](../learn/pipeline.md#customizing-the-pipeline).

## IFilterHandlerPipeline { #IFilterHandlerPipeline }

`XSpecification.Elasticsearch.Pipeline.IFilterHandlerPipeline`

```csharp
--8<-- "ReferenceElasticsearch.cs:IFilterHandlerPipeline"
```

- `Execute(QueryContext context)`: runs the configured Elasticsearch handler chain against `context`.

Concept: [Handler pipeline](../learn/pipeline.md#handler-order).

## ISpecification { #ISpecification }

`XSpecification.Elasticsearch.ISpecification`

```csharp
--8<-- "ReferenceElasticsearch.cs:ISpecification"
```

Marker interface implemented by `XSpecification.Elasticsearch.SpecificationBase<TModel, TFilter>` for DI discovery and startup validation.

Concept: [Filters and specifications](../learn/filters-and-specifications.md#specifications).

## ListFilterHandler { #ListFilterHandler }

`XSpecification.Elasticsearch.Handlers.ListFilterHandler : IFilterHandler`

```csharp
--8<-- "ReferenceElasticsearch.cs:ListFilterHandler"
```

Handles `IListFilter` (`ListFilter<T>`). Delegates to `EnumerableFilterHandler`, emitting `MatchNoneQuery` for an empty non-null list (or omitting the clause when `IsInverted` is `true`), and routing inverted clauses to `must_not`.

Concept: [Filter primitives — ListFilter](../learn/filter-primitives.md#listfilter).

## NullableFilterHandler { #NullableFilterHandler }

`XSpecification.Elasticsearch.Handlers.NullableFilterHandler : IFilterHandler`

```csharp
--8<-- "ReferenceElasticsearch.cs:NullableFilterHandler"
```

Handles `INullableFilter`. When `IsNull` is `true`, adds `ExistsQuery` to `must_not` and short-circuits. When `IsNotNull` is `true`, adds `ExistsQuery` to `bool.filter` and calls `next(context)`.

Concept: [Filter primitives — Null checks](../learn/filter-primitives.md#null-checks).

## QueryContext { #QueryContext }

`XSpecification.Elasticsearch.Pipeline.QueryContext : Context`

```csharp
--8<-- "ReferenceElasticsearch.cs:QueryContext"
```

- `IndexFieldName` (`required string`): resolved Elasticsearch field path.
- `DisableScoring` (`bool`), `IsFullText` (`bool`), `Boost` (`float?`): effective field options.
- `AddQuery(Query, bool? disableScoring = null)`: adds a clause to `filter` or `must`, applying `Boost` when scored.
- `AddMustNot(Query)`: adds a negated clause to `must_not`.
- `BuildQuery()`: returns the flat `Query?` combining all clauses, or `null` when empty.

Concept: [Handler pipeline — Handler context](../learn/pipeline.md#handler-context).

## QueryHelpers { #QueryHelpers }

`XSpecification.Elasticsearch.QueryHelpers` (static)

```csharp
--8<-- "ReferenceElasticsearch.cs:QueryHelpers"
```

- `GetPropertyPath<T, TProp>(expr, namingPolicy?)`: resolves a dotted index field path using `[JsonPropertyName]` and `JsonNamingPolicy`; throws `InvalidOperationException` when no member path exists.
- `GetPropertyPathParts` / `GetPropertyExpressionPath`: low-level member path helpers.
- `ToPrettyString(this Query)`: serializes a `Query` to indented JSON DSL using a cached serializer.

Concept: [Backends — Field naming](../learn/backends.md#field-naming).

## RangeFilterHandler { #RangeFilterHandler }

`XSpecification.Elasticsearch.Handlers.RangeFilterHandler : IFilterHandler`

```csharp
--8<-- "ReferenceElasticsearch.cs:RangeFilterHandler"
```

Handles `IRangeFilter` (`RangeFilter<T>`). Emits `DateRangeQuery` (`DateTime`, `DateTimeOffset`, `DateOnly`) or `NumberRangeQuery` with `Gte`/`Lte` (or `Gt`/`Lt` when `IsExclusive`), or `TermQuery` when `UseStartAsEquals` is `true` and `Start` is non-null.

Concept: [Filter primitives — RangeFilter](../learn/filter-primitives.md#rangefilter).

## ServiceRegistrationExtensions { #ServiceRegistrationExtensions }

`XSpecification.Elasticsearch.ServiceRegistrationExtensions` (static)

```csharp
--8<-- "ReferenceElasticsearch.cs:ServiceRegistrationExtensions"
```

- `AddElasticSpecification(IServiceCollection, Action<IRegistrationConfigurator<ElasticFilterHandlerCollection>>, Action<ElasticSpecificationConfiguration>? = null)`: registers configuration, default handlers, pipeline, and specifications.
- `ValidateSpecifications(this IServiceProvider)`: validates every registered Elasticsearch specification; throws `AggregateException` on failure.

Concept: [Composing and validating — Startup validation](../learn/composing-and-validating.md#startup-validation).

## SpecificationBase { #SpecificationBase }

`XSpecification.Elasticsearch.SpecificationBase<TModel, TFilter> : XSpecification.Core.SpecificationBase<TModel, TFilter, Query>, ISpecification` (abstract)

```csharp
--8<-- "ReferenceElasticsearch.cs:SpecificationBase"
```

- Constructor: `(ILogger, ElasticSpecificationConfiguration, IFilterHandlerPipeline)`. An `[Obsolete]` `Options` overload exists for 1.x compatibility.
- `FieldNamingPolicy` (protected virtual): defaults to `JsonNamingPolicy.CamelCase`.
- `ConfigureField<TModelProp>(modelProp, isFullText, boost, disableScoring)`: sets per-field `ElasticFieldOptions`.
- `CreateFilterQuery(TFilter filter)`: returns a flat `Query` (or `MatchAllQuery` when no filter rules are active). Wraps per-property handler failures in `AggregateException`.

Concept: [Backends — Elasticsearch backend](../learn/backends.md#elasticsearch-backend).

## SpecificationCompositionExtensions { #SpecificationCompositionExtensions }

`XSpecification.Elasticsearch.SpecificationCompositionExtensions` (static)

```csharp
--8<-- "ReferenceElasticsearch.cs:SpecificationCompositionExtensions"
```

- `And<TModel, TFilter>(first, second, filter)`: flattens both specifications into a single `BoolQuery`.
- `Or<TModel, TFilter>(first, second, filter)`: combines both specifications under `bool.should` with `minimum_should_match: 1`.

Concept: [Composing and validating — Composing specifications](../learn/composing-and-validating.md#composing-specifications).

## StringFilterHandler { #StringFilterHandler }

`XSpecification.Elasticsearch.Handlers.StringFilterHandler : IFilterHandler`

```csharp
--8<-- "ReferenceElasticsearch.cs:StringFilterHandler"
```

Handles `StringFilter`. Emits `TermQuery` or escaped `WildcardQuery` (`Contains`, `StartsWith`, `EndsWith`) for keyword fields, or `MatchPhraseQuery`/`MatchQuery` when `IsFullText` is `true`. Routes `IsInverted` clauses to `must_not`.

Concept: [Filter primitives — StringFilter](../learn/filter-primitives.md#stringfilter).

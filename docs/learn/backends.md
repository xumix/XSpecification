# Backends

A **backend** translates a [specification](filters-and-specifications.md#specifications) into a target query representation. Both backends consume the same [filter primitives](filter-primitives.md#filter-primitives).

## LINQ backend { #linq-backend }

Combining separate lambda expressions with `Expression.Invoke` breaks SQL translation in EF Core unless you add runtime expression-rewriting middleware.

`XSpecification.Linq` produces `Expression<Func<TModel, bool>>` predicates from [`SpecificationBase`](../reference/linq.md#SpecificationBase).`CreateFilterExpression` and merges sub-expressions directly with [`ParameterVisitor`](../reference/core.md#ParameterVisitor). Handlers wrap runtime filter values with [`ExpressionExtensions`](../reference/linq.md#ExpressionExtensions).`CreateClosure` so EF Core parameterizes queries.

```csharp
--8<-- "QuickStartLinq.cs:query"
```

When no filter properties produce a condition, `CreateFilterExpression` returns `static _ => true`.

## Elasticsearch backend { #elasticsearch-backend }

Nesting `bool.must` wrappers inside `bool.filter` produces verbose Query DSL and prevents filter caching on structured fields.

`XSpecification.Elasticsearch` builds a flat `Elastic.Clients.Elasticsearch.QueryDsl.Query` from [`SpecificationBase`](../reference/elasticsearch.md#SpecificationBase).`CreateFilterQuery`:

- Empty filter: returns `MatchAllQuery`.
- Non-scoring clauses (`DisableScoring = true`, the default on [`ElasticSpecificationConfiguration`](../reference/elasticsearch.md#ElasticSpecificationConfiguration)): placed in `bool.filter`.
- Scored clauses (`DisableScoring = false` or `isFullText: true`): placed in `bool.must` (or returned directly when a single `must` clause is the only clause).
- Negated and `IsNull` clauses: placed in `bool.must_not`.
- `OrGroup` and `Or` composition: placed in `bool.should` with `minimum_should_match: 1`.

Configure per-field full-text search, relevance boosting, and scoring with `ConfigureField` (backed by [`ElasticFieldOptions`](../reference/elasticsearch.md#ElasticFieldOptions)):

```csharp
--8<-- "LearnExamples.cs:elastic_spec_config"
```

??? note "Effective `DisableScoring` and `Boost` precedence"
    1. Explicit `disableScoring` passed to `ConfigureField` when non-null.
    2. Otherwise `false` when `isFullText` is `true`.
    3. Otherwise [`ElasticSpecificationConfiguration`](../reference/elasticsearch.md#ElasticSpecificationConfiguration).`DisableScoring` (defaults to `true`).

    `Boost` is applied only when effective `DisableScoring` is `false` and the clause is not negated (`must_not` never carries `boost`).

??? note "Diagnostics with `ToPrettyString`"
    Call [`QueryHelpers`](../reference/elasticsearch.md#QueryHelpers).`ToPrettyString` to format any `Query` as indented JSON DSL using a single cached serializer.

## Field naming { #field-naming }

Elasticsearch index field names often use `camelCase` or `snake_case`, while C# model properties use `PascalCase`.

The Elasticsearch backend resolves model member expressions (via [`ExpressionMemberVisitor`](../reference/elasticsearch.md#ExpressionMemberVisitor) and [`QueryHelpers`](../reference/elasticsearch.md#QueryHelpers).`GetPropertyPath`) using `System.Text.Json` conventions:

1. `[JsonPropertyName("...")]` on any property segment takes priority.
2. Otherwise the specification's **field naming policy** (`FieldNamingPolicy`, defaulting to `JsonNamingPolicy.CamelCase`) converts each segment.

Nested expressions such as `m => m.Address.PostalCode` resolve to dotted paths (`"address.postalCode"` by default, or `"address.postal_code"` with `JsonNamingPolicy.SnakeCaseLower`).

## What it unlocks

Next, learn how the [Handler pipeline](pipeline.md) dispatches each filter property and how to extend it with custom handlers.

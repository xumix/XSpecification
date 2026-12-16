# Composing and validating

## Composing specifications { #composing-specifications }

Duplicating mapping rules across related specifications causes filtering logic to drift.

**Composition** combines two [specifications](filters-and-specifications.md#specifications) that share the same `TModel` and `TFilter` with logical `And` or `Or` using [`SpecificationCompositionExtensions`](../reference/linq.md#SpecificationCompositionExtensions) (for LINQ) or [`SpecificationCompositionExtensions`](../reference/elasticsearch.md#SpecificationCompositionExtensions) (for Elasticsearch).

```csharp
--8<-- "LearnExamples.cs:compose_linq"
```

In LINQ, composition merges expression trees with [`ParameterVisitor`](../reference/core.md#ParameterVisitor). In Elasticsearch, `And` flattens clauses into a single `BoolQuery`, and `Or` emits `bool.should` with `minimum_should_match: 1`.

## Startup validation { #startup-validation }

An unmapped filter property normally fails only when a request hits that specification at runtime.

**Startup validation** calls `ValidateSpecifications()` on `IServiceProvider` (via [`ServiceRegistrationExtensions`](../reference/linq.md#ServiceRegistrationExtensions) or [`ServiceRegistrationExtensions`](../reference/elasticsearch.md#ServiceRegistrationExtensions), both delegating to [`SpecificationValidator`](../reference/core.md#SpecificationValidator)) immediately after building the DI container. It resolves every registered specification, runs it against a default filter instance, and aggregates all failures into a single `AggregateException`.

```csharp
--8<-- "QuickStartLinq.cs:di"
```

## What it unlocks

Next, see how each backend translates specifications in [Backends](backends.md).

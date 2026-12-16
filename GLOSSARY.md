# Glossary

Canonical terms used across the XSpecification documentation. Use each term with the exact spelling, casing, and meaning defined here.

## auto-handling
Convention-based property binding where a filter property is automatically mapped to a model property with the same name. Enabled by default when `DisablePropertyAutoHandling` is `false`.

## backend
A query-translation target implemented by a NuGet package: **LINQ** (`XSpecification.Linq`) or **Elasticsearch** (`XSpecification.Elasticsearch`).

## composition
Combining two specifications that share the same `TModel` and `TFilter` with logical `And` or `Or` via `SpecificationCompositionExtensions`.

## explicit mapping
A manual binding declared in a specification constructor using `HandleField`, `IgnoreField`, `OrGroup`, or `AndGroup`.

## field naming policy
The `JsonNamingPolicy` used by the Elasticsearch backend to convert CLR property names into index field paths when no `[JsonPropertyName]` attribute is present.

## filter
A plain C# DTO class whose public readable non-indexer properties carry query criteria supplied by a caller.

## filter primitive
A built-in filter type in `XSpecification.Core` (`StringFilter`, `RangeFilter<T>`, `ListFilter<T>`, `BoolFilter`) that implements `IFilter` and `INullableFilter`.

## group mapping
An explicit mapping created by `OrGroup` or `AndGroup` that evaluates one filter property against multiple model properties.

## handler
A singleton service implementing a backend's `IFilterHandler` interface that inspects a handler context and translates one filter value type into a backend query fragment.

## handler context
The per-property execution state passed through the handler pipeline: `LinqFilterContext<TModel>` for LINQ or `QueryContext` for Elasticsearch.

## handler pipeline
The ordered chain of handlers executed for each filter property to produce a backend query fragment.

## mode
One distinct way to use XSpecification: the **LINQ** mode (`XSpecification.Linq`) or the **Elasticsearch** mode (`XSpecification.Elasticsearch`).

## model
The target C# type being queried, such as an EF Core entity or an Elasticsearch document class.

## short-circuit
Stopping handler pipeline execution for the current filter property by returning without calling `next(context)`.

## specification
A class inheriting from a backend's `SpecificationBase<TModel, TFilter>` that defines how a filter translates into a query against a model.

## startup validation
Running `ValidateSpecifications()` after building the DI container to verify that every registered specification maps all of its filter properties and builds cleanly against a default filter instance.

## strict mode
The configuration (`DisablePropertyAutoHandling = true`) that disables auto-handling for all filter properties, requiring an explicit mapping for every property on `TFilter`.

# Filters and specifications

## Filters { #filters }

Without a dedicated filter type, query methods accept long parameter lists where every parameter must be checked for null or empty values before building a query.

A **filter** is a plain C# DTO class whose public readable non-indexer properties carry query criteria supplied by a caller. A **model** is the target C# type being queried, such as an EF Core entity or an Elasticsearch document class.

```csharp
--8<-- "QuickStartLinq.cs:filter"
```

A filter is backend-agnostic. You can pass the same filter class to both the LINQ and Elasticsearch backends.

## Specifications { #specifications }

A filter alone does not know which model property each criterion targets.

A **specification** is a class inheriting from a backend's base class (LINQ [`SpecificationBase`](../reference/linq.md#SpecificationBase) or Elasticsearch [`SpecificationBase`](../reference/elasticsearch.md#SpecificationBase), both derived from [`SpecificationBase`](../reference/core.md#SpecificationBase) and marked with [`ISpecification`](../reference/linq.md#ISpecification) or [`ISpecification`](../reference/elasticsearch.md#ISpecification)). It inspects every public readable non-indexer property on `TFilter` and translates active criteria into a backend query.

```csharp
--8<-- "QuickStartLinq.cs:spec"
```

## Mapping filter properties { #mapping-filter-properties }

Filter property names often differ from model property names, or a single search box must match multiple model fields.

Declare an **explicit mapping** in the specification constructor using four methods on [`SpecificationBase`](../reference/core.md#SpecificationBase):

- `HandleField(f => f.FilterProp, m => m.ModelProp)`: binds one filter property to one model property (or transforms the filter value).
- `IgnoreField(f => f.FilterProp)`: excludes a filter property from query generation.
- `OrGroup(f => f.FilterProp, m => m.A, m => m.B)`: creates a **group mapping** that matches when any listed model property satisfies the filter.
- `AndGroup(f => f.FilterProp, m => m.A, m => m.B)`: creates a **group mapping** that matches when all listed model properties satisfy the filter.

Each filter property accepts at most one explicit mapping. Registering two explicit mappings for the same filter property throws `InvalidOperationException`.

## Auto-handling and strict mode { #auto-handling-and-strict-mode }

Mapping every identically named property by hand adds boilerplate, while silent convention mismatches can hide typos.

XSpecification supports two modes controlled by [`SpecificationConfiguration`](../reference/core.md#SpecificationConfiguration).`DisablePropertyAutoHandling` (inherited by [`LinqSpecificationConfiguration`](../reference/linq.md#LinqSpecificationConfiguration) and [`ElasticSpecificationConfiguration`](../reference/elasticsearch.md#ElasticSpecificationConfiguration)):

- **Auto-handling** (`DisablePropertyAutoHandling = false`, default): filter properties whose name matches a property on `TModel` are mapped automatically. Properties without a matching model property require an explicit mapping.
- **Strict mode** (`DisablePropertyAutoHandling = true`): auto-handling is disabled for all properties. Every filter property must have an explicit mapping in the constructor.

```csharp
--8<-- "LearnExamples.cs:strict_mode"
```

An unhandled filter property throws `InvalidOperationException` on first use (and during [startup validation](composing-and-validating.md#startup-validation)).

??? note "Legacy Options class"
    Version 1.x used [`Options`](../reference/core.md#Options) (`[Obsolete]`) instead of [`SpecificationConfiguration`](../reference/core.md#SpecificationConfiguration). Call `ToConfiguration()` only when bridging legacy code.

## Registering specifications { #registering-specifications }

Specifications depend on backend configuration and a handler pipeline resolved from dependency injection.

Register specifications through [`ServiceRegistrationExtensions`](../reference/linq.md#ServiceRegistrationExtensions) (`AddLinqSpecification`) or [`ServiceRegistrationExtensions`](../reference/elasticsearch.md#ServiceRegistrationExtensions) (`AddElasticSpecification`), which configure an [`IRegistrationConfigurator`](../reference/core.md#IRegistrationConfigurator) (backed by [`RegistrationConfigurator`](../reference/core.md#RegistrationConfigurator)).

```csharp
--8<-- "QuickStartLinq.cs:di"
```

## What it unlocks

Next, learn how built-in [filter primitives](filter-primitives.md) express strings, ranges, lists, booleans, and null checks consistently across backends.

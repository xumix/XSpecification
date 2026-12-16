# Migrate from 1.x to 2.0

Upgrade an XSpecification 1.x codebase to 2.0 across `XSpecification.Core`, `XSpecification.Linq`, and `XSpecification.Elasticsearch`.

## What this guide assumes

- [Filters and specifications](../learn/filters-and-specifications.md#specifications)
- [Backends](../learn/backends.md#elasticsearch-backend)

## Steps

### 1. Update target framework and packages

Target `.NET 8` or `.NET 10` and upgrade `XSpecification.Linq` and `XSpecification.Elasticsearch` to 2.0. Remove any direct `LinqKit.Core`, `NEST`, or `Elasticsearch.Net` packages that were only needed for 1.x.

### 2. Replace `Options` with typed configuration

Replace [`Options`](../reference/core.md#Options) in specification constructors with [`LinqSpecificationConfiguration`](../reference/linq.md#LinqSpecificationConfiguration) or [`ElasticSpecificationConfiguration`](../reference/elasticsearch.md#ElasticSpecificationConfiguration). Pass configuration through [`ServiceRegistrationExtensions`](../reference/linq.md#ServiceRegistrationExtensions) (`AddLinqSpecification`) or [`ServiceRegistrationExtensions`](../reference/elasticsearch.md#ServiceRegistrationExtensions) (`AddElasticSpecification`).

### 3. Replace NEST attributes with `System.Text.Json`

Replace `[PropertyName]` / `[Text]` / `[Keyword]` NEST attributes on Elasticsearch models with `[JsonPropertyName]` and `ConfigureField` ([`ElasticFieldOptions`](../reference/elasticsearch.md#ElasticFieldOptions)).

## Complete result

```csharp
--8<-- "GuideExamples.cs:guide_migrate_di"
```

For the full breaking-change checklist, see [MIGRATION.md](https://github.com/xumix/XSpecification/blob/master/MIGRATION.md).

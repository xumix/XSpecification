# Validate specifications at startup

Fail fast at application startup if any registered [specification](../learn/filters-and-specifications.md#specifications) leaves a [filter](../learn/filters-and-specifications.md#filters) property unmapped or throws when building a query.

## What this guide assumes

- [Auto-handling and strict mode](../learn/filters-and-specifications.md#auto-handling-and-strict-mode)
- [Startup validation](../learn/composing-and-validating.md#startup-validation)

## Steps

### 1. Enable strict mode and register specifications

Configure [`LinqSpecificationConfiguration`](../reference/linq.md#LinqSpecificationConfiguration) or [`ElasticSpecificationConfiguration`](../reference/elasticsearch.md#ElasticSpecificationConfiguration) with `DisablePropertyAutoHandling = true`, and register each specification via [`ServiceRegistrationExtensions`](../reference/linq.md#ServiceRegistrationExtensions) (`AddLinqSpecification`) or [`ServiceRegistrationExtensions`](../reference/elasticsearch.md#ServiceRegistrationExtensions) (`AddElasticSpecification`).

### 2. Call `ValidateSpecifications` after building the service provider

Invoke `ValidateSpecifications()` (which delegates to [`SpecificationValidator`](../reference/core.md#SpecificationValidator)) during application startup before accepting traffic. When both `XSpecification.Linq` and `XSpecification.Elasticsearch` namespaces are imported in the same file, qualify the extension class explicitly.

## Complete result

```csharp
--8<-- "GuideExamples.cs:guide_validate_startup"
```

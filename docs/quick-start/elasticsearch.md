# Elasticsearch quick start

Build a flat `Elastic.Clients.Elasticsearch` 9.x `Query` from a strongly typed [filter](../learn/filters-and-specifications.md#filters) and [specification](../learn/filters-and-specifications.md#specifications) in four steps.

## 1. Install the package

```bash
dotnet add package XSpecification.Elasticsearch
```

## 2. Define a filter

Declare a [filter](../learn/filters-and-specifications.md#filters) using [`StringFilter`](../reference/core.md#StringFilter).

```csharp
--8<-- "QuickStartElasticsearch.cs:filter"
```

## 3. Define a specification

Subclass [`SpecificationBase`](../reference/elasticsearch.md#SpecificationBase) with [`ElasticSpecificationConfiguration`](../reference/elasticsearch.md#ElasticSpecificationConfiguration) and [`IFilterHandlerPipeline`](../reference/elasticsearch.md#IFilterHandlerPipeline), then configure [Elasticsearch fields](../learn/backends.md#elasticsearch-backend). Same-name properties (`Tier`) are wired automatically via [auto-handling](../learn/filters-and-specifications.md#auto-handling-and-strict-mode).

```csharp
--8<-- "QuickStartElasticsearch.cs:spec"
```

## 4. Register in DI and search

Register the specification with [`ServiceRegistrationExtensions`](../reference/elasticsearch.md#ServiceRegistrationExtensions) (`AddElasticSpecification`), run [startup validation](../learn/composing-and-validating.md#startup-validation), and pass the generated `Query` to `ElasticsearchClient.SearchAsync`.

```csharp
--8<-- "QuickStartElasticsearch.cs:di"
```

```csharp
--8<-- "QuickStartElasticsearch.cs:query"
```

## Complete result

??? example "Full compilable example (`QuickStartElasticsearch.cs`)"
    ```csharp
    --8<-- "QuickStartElasticsearch.cs:full"
    ```

# Configure Elasticsearch full-text search

Configure per-field full-text search, relevance boosting, non-scoring filters, and `snake_case` [field naming](../learn/backends.md#field-naming) in an Elasticsearch [specification](../learn/filters-and-specifications.md#specifications).

## What this guide assumes

- [Mapping filter properties](../learn/filters-and-specifications.md#mapping-filter-properties)
- [Elasticsearch backend](../learn/backends.md#elasticsearch-backend)
- [Field naming](../learn/backends.md#field-naming)

## Steps

### 1. Override `FieldNamingPolicy` and call `ConfigureField`

Subclass [`SpecificationBase`](../reference/elasticsearch.md#SpecificationBase) with [`ElasticSpecificationConfiguration`](../reference/elasticsearch.md#ElasticSpecificationConfiguration) and [`IFilterHandlerPipeline`](../reference/elasticsearch.md#IFilterHandlerPipeline). Call `ConfigureField` (creating [`ElasticFieldOptions`](../reference/elasticsearch.md#ElasticFieldOptions)) to enable `isFullText` and `boost` on searchable text fields while keeping structured fields in non-scoring `bool.filter`.

### 2. Annotate exceptions with `[JsonPropertyName]`

Add `[JsonPropertyName("...")]` on any model property whose index field name differs from `FieldNamingPolicy`.

## Complete result

```csharp
--8<-- "GuideExamples.cs:guide_elastic_full_text"
```

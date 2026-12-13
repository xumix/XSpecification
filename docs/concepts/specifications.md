# Specifications

A *specification* owns the rules for translating a *filter* (a plain DTO) into a query against a
*model* (an EF Core entity or an Elasticsearch document).

```mermaid
flowchart LR
    Filter[Filter DTO] --> Spec["SpecificationBase&lt;TModel, TFilter&gt;"]
    Spec --> Pipeline[Filter Handler Pipeline]
    Pipeline -->|LINQ backend| LinqExpr["Expression&lt;Func&lt;TModel, bool&gt;&gt;"]
    Pipeline -->|Elasticsearch backend| EsQuery["Elastic.Clients.Elasticsearch.QueryDsl.Query"]
```

The base class `XSpecification.Core.SpecificationBase<TModel, TFilter, TResult>` inspects public
readable non-indexer properties on `TFilter` and dispatches them through the backend handler
pipeline. Each backend provides a typed base class:

- `XSpecification.Linq.SpecificationBase<TModel, TFilter>` (accepts `LinqSpecificationConfiguration`)
- `XSpecification.Elasticsearch.SpecificationBase<TModel, TFilter>` (accepts `ElasticSpecificationConfiguration`)

## Conventions & explicit mappings

- **Auto-handling (`DisablePropertyAutoHandling = false`, default):** filter properties whose name
  matches a property on `TModel` are automatically mapped; properties without a matching model
  property must be handled with `HandleField`, `IgnoreField`, `OrGroup`, or `AndGroup`.
- **Strict mode (`DisablePropertyAutoHandling = true`):** auto-handling is disabled for **all**
  filter properties (including those with the same name on `TModel`). Every filter property must be
  explicitly mapped or ignored in the constructor.
- **Multi-property groups:** `OrGroup<TFilterProp, TModelProp>` and `AndGroup<TFilterProp, TModelProp>`
  evaluate one filter property against multiple model properties (e.g., searching `Name` OR `Email`).
- Unhandled filter properties throw `InvalidOperationException` on first use (and during startup
  validation).

## Composing specifications

Two specifications that share `TModel` and `TFilter` can be composed with `.And` or `.Or`:

```csharp
var predicate = customerSpec.And(loyaltySpec, filter);
var combinedQuery = elasticCustomerSpec.Or(elasticVipSpec, filter);
```

These extension methods live in `XSpecification.Linq.SpecificationCompositionExtensions` and
`XSpecification.Elasticsearch.SpecificationCompositionExtensions`.

## Validating at startup

Call `serviceProvider.ValidateSpecifications()` after building your DI container to verify that
every registered specification covers all of its filter properties and builds cleanly against a
default filter instance. Any failures are aggregated into a single `AggregateException`.

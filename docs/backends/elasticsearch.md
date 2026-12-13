# Elasticsearch backend (`Elastic.Clients.Elasticsearch` 9.x)

`XSpecification.Elasticsearch` builds `Elastic.Clients.Elasticsearch.QueryDsl.Query` instances
directly against the official **`Elastic.Clients.Elasticsearch` 9.x** client — with no `NEST`,
`Elasticsearch.Net`, or `Newtonsoft.Json` dependencies.

## Registering

```csharp
services.AddElasticSpecification(cfg =>
{
    cfg.AddSpecification<CustomerSpec>();
});

// Optional second parameter: customize ElasticSpecificationConfiguration
services.AddElasticSpecification(
    configureAction: cfg => cfg.AddSpecification<CustomerSpec>(),
    configure: c =>
    {
        c.DisablePropertyAutoHandling = true;
        c.DisableScoring = true; // true by default
    });
```

## Defining a specification & `ConfigureField`

```csharp
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Logging;
using XSpecification.Core;
using XSpecification.Elasticsearch;
using XSpecification.Elasticsearch.Pipeline;

public sealed class CustomerDoc
{
    public int Id { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string Bio { get; set; } = string.Empty;

    [JsonPropertyName("account_tier")]
    public string Tier { get; set; } = string.Empty;
}

public sealed class CustomerSpec : SpecificationBase<CustomerDoc, CustomerFilter>
{
    public CustomerSpec(
        ILogger<CustomerSpec> logger,
        ElasticSpecificationConfiguration configuration,
        IFilterHandlerPipeline handlerPipeline)
        : base(logger, configuration, handlerPipeline)
    {
        OrGroup(f => f.Search, m => m.FullName, m => m.Bio);

        // Configure per-field full-text mode, boost, and scoring behavior
        ConfigureField(m => m.FullName, isFullText: true, boost: 2.0f);
        ConfigureField(m => m.Bio, isFullText: true);
    }
}
```

### How scoring & `ConfigureField` work

`ElasticFieldOptions` controls per-field query generation via
`ConfigureField(modelProp, isFullText: ..., boost: ..., disableScoring: ...)`:

1. **Effective `DisableScoring`** is resolved in order:
   1. Explicit `disableScoring` passed to `ConfigureField` (when non-null).
   2. Otherwise `false` when `isFullText: true` (full-text queries participate in relevance scoring).
   3. Otherwise `ElasticSpecificationConfiguration.DisableScoring` (defaults to `true`, placing structured
      filters in non-scoring, cacheable `bool.filter` clauses).
2. **`Boost`** (`float?`) is applied to the generated query only when `!effectiveDisableScoring` and
   the clause is not negated (`must_not` clauses never carry `boost`).

## Field naming (`FieldNamingPolicy` & `[JsonPropertyName]`)

Field paths are resolved using `System.Text.Json` conventions — no NEST attributes required:

- `[JsonPropertyName("...")]` on any property segment in the expression takes priority.
- Otherwise `FieldNamingPolicy.ConvertName(property.Name)` is applied per segment.
- `FieldNamingPolicy` defaults to `JsonNamingPolicy.CamelCase` and can be overridden per
  specification:

```csharp
protected override JsonNamingPolicy FieldNamingPolicy => JsonNamingPolicy.SnakeCaseLower;
```

Nested member expressions such as `m => m.Address.PostalCode` resolve to dotted paths
(`"address.postalCode"` by default, or `"address.postal_code"` with `SnakeCaseLower`).

## Building and executing a query

```csharp
public sealed class CustomerSearch
{
    private readonly CustomerSpec _spec;
    private readonly ElasticsearchClient _client;

    public CustomerSearch(CustomerSpec spec, ElasticsearchClient client)
    {
        _spec = spec;
        _client = client;
    }

    public async Task<IReadOnlyCollection<CustomerDoc>> Search(
        CustomerFilter filter,
        CancellationToken ct)
    {
        Query query = _spec.CreateFilterQuery(filter);

        var response = await _client.SearchAsync<CustomerDoc>(
            s => s.Query(query).Size(100),
            ct);

        return response.Documents;
    }
}
```

For diagnostics, `query.ToPrettyString()` serializes any `Query` to JSON DSL using a single lazy,
cached `ElasticsearchClient` serializer (`LogLevel.Debug` handler logging guards `ToPrettyString()`
behind `_logger.IsEnabled(LogLevel.Debug)`).

## Flat `BoolQuery` structure & handler mapping

`SpecificationBase` and `SpecificationCompositionExtensions` flatten clauses into a single `BoolQuery`
instead of nesting `bool.must -> bool.filter` wrappers:

- **Empty filter:** returns `MatchAllQuery` (`match_all`).
- **Non-scoring clauses** (`DisableScoring = true`): added to `bool.filter`.
- **Scored clauses** (`DisableScoring = false` / `isFullText: true`): added to `bool.must` (or
  returned directly when there is only one `must` clause and no `filter`/`must_not` clauses).
- **Negated / null checks** (`IsInverted`, `IsNull`): added to `bool.must_not`.
- **`OrGroup` / `SpecificationCompositionExtensions.Or`:** produces `bool.should` with
  `minimum_should_match: 1` (placed inside `bool.filter` when all branches are non-scoring).

| Filter / Handler | Elasticsearch 9.x Query DSL |
| --- | --- |
| `ConstantFilterHandler` | `TermQuery` using invariant `FieldValueConverter` (numbers, ISO-8601 dates, numeric enums, booleans, strings) |
| `EnumerableFilterHandler` | `MatchNoneQuery` (0 items), `TermQuery` (1 item), or `TermsQuery` (2+ items) |
| `NullableFilterHandler` | `IsNull`: `must_not` `ExistsQuery` (short-circuits); `IsNotNull`: `filter` `ExistsQuery` + continues |
| `BoolFilterHandler` | `TermQuery` with `FieldValue.Boolean(...)` |
| `ListFilterHandler` | Delegates to `EnumerableFilterHandler`; `Values = []` emits `MatchNoneQuery` (or omitted when `IsInverted`); `IsInverted` routes to `must_not` |
| `StringFilterHandler` | Keyword: `TermQuery` / `WildcardQuery` (`Contains`, `StartsWith`, `EndsWith`) with `\`, `*`, `?` escaping; Full-text: `MatchPhraseQuery` / `MatchQuery` (`Contains`); `IsInverted` routes to `must_not` |
| `RangeFilterHandler` | `DateRangeQuery` (`DateTime`, `DateTimeOffset`, `DateOnly`) or `NumberRangeQuery` with `Gte`/`Lte` (or `Gt`/`Lt` when `IsExclusive`), or `TermQuery` when `UseStartAsEquals && Start != null` |

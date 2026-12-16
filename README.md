# XSpecification

[![CI](https://github.com/xumix/XSpecification/actions/workflows/dotnet.yml/badge.svg)](https://github.com/xumix/XSpecification/actions/workflows/dotnet.yml)
[![CodeQL](https://github.com/xumix/XSpecification/actions/workflows/codeql-analysis.yml/badge.svg)](https://github.com/xumix/XSpecification/actions/workflows/codeql-analysis.yml)
[![NuGet (Linq)](https://img.shields.io/nuget/v/XSpecification.Linq.svg?label=XSpecification.Linq)](https://www.nuget.org/packages/XSpecification.Linq)
[![NuGet (Elasticsearch)](https://img.shields.io/nuget/v/XSpecification.Elasticsearch.svg?label=XSpecification.Elasticsearch)](https://www.nuget.org/packages/XSpecification.Elasticsearch)
[![codecov](https://codecov.io/gh/xumix/XSpecification/branch/master/graph/badge.svg)](https://codecov.io/gh/xumix/XSpecification)
[![License: Apache-2.0](https://img.shields.io/badge/License-Apache%202.0-blue.svg)](LICENSE)

XSpecification is an implementation of the Specification pattern for both LINQ (EF Core / `IQueryable<T>`) and Elasticsearch (`Elastic.Clients.Elasticsearch` 9.x).

> Full reference, concepts, and API guides are available in the [docs](docs/index.md). Upgrading from 1.x? Read the [migration guide](MIGRATION.md).

It removes the boilerplate of "if has value then where ..." chains and standardises the most common filter shapes:

- **`RangeFilter<T>`** — `BETWEEN x AND y` (inclusive / exclusive, with start-as-equals shortcut and null checks).
- **`ListFilter<T>`** — `IN (x, y, z)` (with `IsInverted` for `NOT IN`, empty-set `[]` vs unset `null` semantics, and null checks).
- **`StringFilter`** — `=`, `LIKE '%x%'`, `LIKE 'x%'`, `LIKE '%x'`, `IsInverted`, `IS NULL`, `IS NOT NULL`.
- **`BoolFilter`** — tri-state boolean (`null` unset / `true` / `false`) plus `IS NULL` / `IS NOT NULL`.
- Direct primitive comparison (`T`, `T?`, `IEnumerable<T>`) and composable `OrGroup` / `AndGroup` / spec composition.

Useful when you have many list / report screens with similar filtering, or in query-heavy apps where you find yourself writing this kind of code:

```csharp
public class SomeApiFilter
{
    public DateTime? Date { get; set; }
    public string? Name { get; set; }
    public string? NameContains { get; set; }
    public int? IdFrom { get; set; }
    public int? IdTo { get; set; }
}

IQueryable<DbModel> query = dbcontext.Set<DbModel>();
if (filter.Date.HasValue)
    query = query.Where(f => f.Date == filter.Date.Value);
if (!string.IsNullOrEmpty(filter.Name))
    query = query.Where(f => f.Name == filter.Name);
if (!string.IsNullOrEmpty(filter.NameContains))
    query = query.Where(f => f.Name.Contains(filter.NameContains));
if (filter.IdFrom.HasValue)
    query = query.Where(f => f.Id >= filter.IdFrom);
if (filter.IdTo.HasValue)
    query = query.Where(f => f.Id <= filter.IdTo);
```

With XSpecification it becomes:

```csharp
var expression = spec.CreateFilterExpression(filter);
var data = dbcontext.Set<DbModel>().Where(expression);
```

---

## Setup — LINQ backend

Install `XSpecification.Linq`:

```bash
dotnet add package XSpecification.Linq
```

Define your model and filter using plain types and the canonical filter primitives:

```csharp
public class LinqTestModel
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public DateTime Date { get; set; }
    public bool IsActive { get; set; }
    public int UnmatchingProperty { get; set; }
}

public class LinqTestFilter
{
    public int? Id { get; set; }
    public StringFilter Name { get; set; } = new();
    public StringFilter Search { get; set; } = new();
    public RangeFilter<int> RangeId { get; set; } = new();
    public RangeFilter<DateTime> RangeDate { get; set; } = new();
    public ListFilter<int> ListId { get; set; } = new();
    public ListFilter<string> ListName { get; set; } = new();
    public BoolFilter IsActive { get; set; } = new();
    public int? Explicit { get; set; }
    public bool Conditional { get; set; }
    public string? Ignored { get; set; }
}
```

Define your specification. **If a filter property has the same name as a model property, it is mapped automatically.** Use `HandleField`, `OrGroup`, `AndGroup`, and `IgnoreField` for explicit mappings, multi-field groups, conditional logic, or ignored properties:

```csharp
using System.Linq.Expressions;
using Microsoft.Extensions.Logging;
using XSpecification.Core;
using XSpecification.Linq;
using XSpecification.Linq.Pipeline;

public class LinqTestSpec : SpecificationBase<LinqTestModel, LinqTestFilter>
{
    public LinqTestSpec(
        ILogger<LinqTestSpec> logger,
        LinqSpecificationConfiguration configuration,
        IFilterHandlerPipeline<LinqTestModel> handlerPipeline)
        : base(logger, configuration, handlerPipeline)
    {
        IgnoreField(f => f.Ignored);

        // Map filter properties to differently-named model properties
        HandleField(f => f.Explicit, m => m.UnmatchingProperty);
        HandleField(f => f.RangeId, m => m.Id);
        HandleField(f => f.RangeDate, m => m.Date);
        HandleField(f => f.ListId, m => m.Id);
        HandleField(f => f.ListName, m => m.Name);

        // Match one filter property against multiple model properties with OR
        OrGroup(f => f.Search, m => m.Name, m => m.Description);

        // Conditional / custom expression building
        HandleField(f => f.Conditional, (prop, filter) =>
        {
            if (filter.Conditional)
                return CreateExpressionFromFilterProperty(prop, m => m.Name, filter.Conditional.ToString());

            if (!filter.Conditional && filter.Id == 312)
                return ParameterVisitor.AndAlso<Func<LinqTestModel, bool>>(
                    m => m.Date.Hour == 1,
                    m => m.UnmatchingProperty == 123);

            return null;
        });
    }
}
```

Wire it up in DI:

```csharp
services.AddLinqSpecification(cfg =>
{
    cfg.AddSpecification<LinqTestSpec>();
    // Optionally tweak the pipeline:
    // cfg.FilterHandlers.AddBefore<ConstantFilterHandler>(typeof(MyCustomHandler));
});

// Optionally validate every registered specification at app start (catches misconfigurations early):
provider.ValidateSpecifications();
```

If you want strict mode where convention-based auto-handling is completely disabled (so **every** filter property — even one with the same name on the model — must be explicitly covered via `HandleField`, `IgnoreField`, `OrGroup`, or `AndGroup`), pass the `configure` callback:

```csharp
services.AddLinqSpecification(
    configureAction: cfg => cfg.AddSpecification<LinqTestSpec>(),
    configure: c => c.DisablePropertyAutoHandling = true);
```

Use the spec directly with EF Core or any `IQueryable<T>`:

```csharp
var spec = serviceProvider.GetRequiredService<LinqTestSpec>();

var filter = new LinqTestFilter
{
    Id        = 123,
    Name      = new StringFilter("complex") { Contains = true },
    Search    = new StringFilter("widget") { StartsWith = true },
    IsActive  = true,
    Explicit  = 42,
    ListId    = new[] { 1, 2, 3 },
    ListName  = new ListFilter<string>("a", "b", "z") { IsInverted = true },
    RangeDate = new RangeFilter<DateTime> { Start = DateTime.Today, End = DateTime.Today.AddDays(1) },
    RangeId   = new RangeFilter<int> { Start = 0, End = 5 },
};

var expression = spec.CreateFilterExpression(filter);
var data = await dbContext.Set<LinqTestModel>().Where(expression).ToListAsync(ct);

/* roughly translates to:
SELECT ... FROM LinqTestModel
WHERE Id = 123
  AND Name LIKE '%complex%'
  AND (Name LIKE 'widget%' OR Description LIKE 'widget%')
  AND IsActive = 1
  AND UnmatchingProperty = 42
  AND Id IN (1, 2, 3)
  AND Name NOT IN ('a', 'b', 'z')
  AND Date >= @rds AND Date <= @rde
  AND Id >= 0 AND Id <= 5
*/
```

---

## Setup — Elasticsearch (`Elastic.Clients.Elasticsearch` 9.x) backend

Install `XSpecification.Elasticsearch`:

```bash
dotnet add package XSpecification.Elasticsearch
```

Define your document model, filter, and specification:

```csharp
using System.Text.Json.Serialization;
using Elastic.Clients.Elasticsearch;
using Elastic.Clients.Elasticsearch.QueryDsl;
using Microsoft.Extensions.Logging;
using XSpecification.Core;
using XSpecification.Elasticsearch;
using XSpecification.Elasticsearch.Pipeline;

public class ProductDoc
{
    public int Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;

    [JsonPropertyName("unit_price")]
    public decimal Price { get; set; }

    public bool IsActive { get; set; }
}

public class ProductFilter
{
    public StringFilter Title { get; set; } = new();
    public StringFilter Search { get; set; } = new();
    public RangeFilter<decimal> Price { get; set; } = new();
    public BoolFilter IsActive { get; set; } = new();
    public string? Ignored { get; set; }
}

public class ProductSpec : SpecificationBase<ProductDoc, ProductFilter>
{
    public ProductSpec(
        ILogger<ProductSpec> logger,
        ElasticSpecificationConfiguration configuration,
        IFilterHandlerPipeline handlerPipeline)
        : base(logger, configuration, handlerPipeline)
    {
        IgnoreField(f => f.Ignored);
        OrGroup(f => f.Search, m => m.Title, m => m.Description);

        // Opt fields into full-text Match/MatchPhrase queries and relevance scoring with Boost
        ConfigureField(m => m.Title, isFullText: true, boost: 2.0f);
        ConfigureField(m => m.Description, isFullText: true);
    }
}
```

Wire it up in DI and build queries:

```csharp
services.AddElasticSpecification(
    configureAction: cfg => cfg.AddSpecification<ProductSpec>(),
    configure: c => c.DisableScoring = true); // true by default for structured filters

var spec = sp.GetRequiredService<ProductSpec>();
Query query = spec.CreateFilterQuery(filter);

var response = await elasticClient.SearchAsync<ProductDoc>(s => s.Query(query), ct);
```

By default `XSpecification.Elasticsearch` resolves index field names via `[JsonPropertyName]` and `FieldNamingPolicy` (`JsonNamingPolicy.CamelCase` by default), places structured filters into non-scoring cacheable `bool.filter` clauses (`DisableScoring = true`), routes negated/null filters to `bool.must_not`, routes full-text `ConfigureField(..., isFullText: true)` fields to scoring `bool.must`, and flattens combined clauses into a single `BoolQuery`.

---

## Filter primitives reference

| Type | Behaviour |
| --- | --- |
| `StringFilter` | Equality, `Contains`, `StartsWith`, `EndsWith`, `IsInverted`, null checks. |
| `RangeFilter<T>` | `[start, end]` with optional `IsExclusive`, `UseStartAsEquals` shortcut, null checks. |
| `ListFilter<T>` | `IN (...)` with optional `IsInverted`, null checks (`null` = unset, `[]` = empty set). |
| `BoolFilter` | Tri-state boolean (`null` unset / `true` / `false`) and null checks. |
| `NullableFilterBase` / `INullableFilter` | Shared `IsNull` / `IsNotNull` support (`IsNull` short-circuits; `IsNotNull` combines with value rules). |
| Plain primitives & `IEnumerable<T>` | Direct equality for scalars and `Contains` / `terms` for `T[]` / `List<T>` (`null` / `""` == no filter). |

You can also compose two specifications with the same `TModel` and `TFilter` via `specA.And(specB, filter)` and `specA.Or(specB, filter)`, or add custom handlers by implementing `IFilterHandler` and registering them via `cfg.FilterHandlers.AddBefore<...>` / `AddAfter<...>` / `AddFirst` / `AddLast`.

---

## Roadmap

- [x] Extension points for custom filter types (`IFilterHandler`).
- [x] Chain-of-Responsibility pipeline (`FilterHandlerPipeline`) with thread-safe `Lazy` initialization and compiled property dispatchers.
- [x] `net8.0;net10.0` multi-targeting, `BoolFilter`, `NullableFilterBase`, `OrGroup`/`AndGroup`, and specification composition (`And`/`Or`).
- [x] `LinqKit`-free `XSpecification.Linq` expressions via `ParameterVisitor`.
- [x] `XSpecification.Elasticsearch` 2.0 rewrite directly on `Elastic.Clients.Elasticsearch` 9.x with flat `BoolQuery` builder, `ConfigureField`, `FieldNamingPolicy`, and `[JsonPropertyName]` resolution.
- [ ] **2.1+** — Roslyn source generator for reflection-free property accessors, compile-time unmapped-property diagnostics, and Native AOT compatibility.

---

## Building and contributing

See [`CONTRIBUTING.md`](CONTRIBUTING.md). The TL;DR:

```powershell
dotnet build XSpecification.slnx -c Release
dotnet test  XSpecification.slnx -c Release
```

The build uses Central Package Management ([`Directory.Packages.props`](Directory.Packages.props)) and runs SourceLink, `.NET` Analyzers (`AnalysisMode=AllEnabledByDefault`), and Roslynator analyzers with `TreatWarningsAsErrors`.

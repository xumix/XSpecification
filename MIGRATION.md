# Migration guide — XSpecification 1.x → 2.0

XSpecification 2.0 is a major release with **breaking changes**. This guide walks you through the
upgrade with diff-style examples.

> **TL;DR** — replace `IOptions<Options>` with `LinqSpecificationConfiguration` (LINQ) or
> `ElasticSpecificationConfiguration` (Elasticsearch), update custom LINQ handlers for
> `Expression<Func<TModel, bool>>?` (no `LinqKit` / `.AsExpandable()`), and migrate Elasticsearch
> specifications from NEST 7.x to `Elastic.Clients.Elasticsearch` 9.x (the package ID stays
> `XSpecification.Elasticsearch`).

## 1. Target framework

XSpecification 2.0 multi-targets **`net8.0`** and **`net10.0`**. If you still build for `net6.0`,
stay on the 1.x line.

## 2. `IOptions<Options>` → `LinqSpecificationConfiguration` / `ElasticSpecificationConfiguration`

The 1.x base classes accepted `IOptions<Options>`. 2.0 introduces a shared
`SpecificationConfiguration` base class and backend-specific configurations
(`LinqSpecificationConfiguration` and `ElasticSpecificationConfiguration`), removing the dependency on
`Microsoft.Extensions.Options.ConfigurationExtensions`.

```diff
+// LINQ specification
 public sealed class CustomerSpec : SpecificationBase<Customer, CustomerFilter>
 {
     public CustomerSpec(
         ILogger<CustomerSpec> logger,
-        IOptions<Options> options,
+        LinqSpecificationConfiguration configuration,
         IFilterHandlerPipeline<Customer> pipeline)
-        : base(logger, options, pipeline)
+        : base(logger, configuration, pipeline)
     {
     }
 }
```

```diff
+// Elasticsearch specification
 public sealed class CustomerElasticSpec : SpecificationBase<CustomerDoc, CustomerFilter>
 {
     public CustomerElasticSpec(
         ILogger<CustomerElasticSpec> logger,
-        IOptions<Options> options,
+        ElasticSpecificationConfiguration configuration,
         IFilterHandlerPipeline pipeline)
-        : base(logger, options, pipeline)
+        : base(logger, configuration, pipeline)
     {
     }
 }
```

The legacy `IOptions<Options>` constructor overloads are still available behind `[Obsolete]` and
are automatically wired in DI via `TryAddSingleton` until 3.0.

The DI registration signature changed as well (no more `.Configure(...)` on `OptionsBuilder`):

```diff
 services
-    .AddLinqSpecification(cfg => cfg.AddSpecification<CustomerSpec>())
-    .Configure(o => o.DisablePropertyAutoHandling = false);
+    .AddLinqSpecification(
+        cfg => cfg.AddSpecification<CustomerSpec>(),
+        configure: c => c.DisablePropertyAutoHandling = false);
```

### Strict `DisablePropertyAutoHandling = true`

In 2.0, setting `DisablePropertyAutoHandling = true` enforces strict explicit coverage of **every**
filter property (including properties whose name matches a property on `TModel`). Any property not
explicitly registered with `HandleField`, `IgnoreField`, `OrGroup`, or `AndGroup` throws
`InvalidOperationException` on first use or during `ValidateSpecifications()`.

### Eager DI validation

`cfg.AddSpecification<TSpec>()` and `cfg.AddSpecifications(...)` now validate each type immediately
at registration time and throw `ArgumentException` if a type is `null`, abstract, open-generic, or
does not implement the backend's `ISpecification`.

## 3. `XSpecification.Linq` — `LinqKit` & `Linq.Expression.Optimizer` removed

`XSpecification.Linq` no longer depends on `LinqKit.Core` or `Linq.Expression.Optimizer` (or
transitive `FSharp.Core`). Expressions are combined directly using `XSpecification.Core.ParameterVisitor`,
so EF Core queries no longer require `.AsExpandable()`:

```diff
 var predicate = spec.CreateFilterExpression(filter);
 var customers = await dbContext.Customers
-    .AsExpandable()
     .Where(predicate)
     .ToListAsync(ct);
```

If you wrote custom `XSpecification.Linq.Handlers.IFilterHandler` implementations, note that
`LinqFilterContext<TModel>.Expression` changed from `LinqKit.ExpressionStarter<TModel>` to
`Expression<Func<TModel, bool>>?`, and `KnownExpressions<TModel>` was removed:

```diff
 public void Handle<TModel>(LinqFilterContext<TModel> ctx, Action<LinqFilterContext<TModel>> next)
 {
-    ctx.Expression.And(predicate);
+    ctx.And(predicate);
     next(ctx);
 }
```

All built-in handlers now dispatch on the runtime type of `context.FilterPropertyValue` (rather than
the static property type) in a unified order: `Constant`, `Enumerable`, `Nullable`, `Bool`, `List`,
`String`, `Range`.

## 4. `XSpecification.Elasticsearch` — rewritten on `Elastic.Clients.Elasticsearch` 9.x

`XSpecification.Elasticsearch` keeps its `PackageId` (`XSpecification.Elasticsearch`) and is fully
rewritten directly on `Elastic.Clients.Elasticsearch` 9.x (`NEST`, `Elasticsearch.Net`, and
`Newtonsoft.Json` have been removed). If you must remain on NEST 7.x, stay on `XSpecification.Elasticsearch` 1.x.

Key changes:

- **Query return type:** `CreateFilterQuery` now returns `Elastic.Clients.Elasticsearch.QueryDsl.Query`
  instead of `Nest.QueryContainer`.
- **Search execution:** pass the query directly to `SearchAsync`:

```diff
-QueryContainer query = _spec.CreateFilterQuery(filter);
-var response = await _nestClient.SearchAsync<CustomerDoc>(s => s.Query(_ => query), ct);
+Query query = _spec.CreateFilterQuery(filter);
+var response = await _elasticClient.SearchAsync<CustomerDoc>(s => s.Query(query), ct);
```

- **Field naming (`Newtonsoft.Json` → `System.Text.Json`):** NEST attributes (`[Text]`, `[Number]`,
  `[Date]`, `[Keyword]`) and `SpecificationBase.NamingStrategy` are replaced by `[JsonPropertyName]`
  and `protected virtual JsonNamingPolicy FieldNamingPolicy => JsonNamingPolicy.CamelCase;` (override
  `FieldNamingPolicy` on your specification if your indices use e.g. `JsonNamingPolicy.SnakeCaseLower`).
- **Full-text, boost, and scoring (`ConfigureField`):** replace NEST model attributes with
  `ConfigureField` in your specification constructor:

```csharp
ConfigureField(m => m.Title, isFullText: true, boost: 2.0f);
```

- **Default non-scoring filters:** `ElasticSpecificationConfiguration.DisableScoring` defaults to
  `true`, placing structured filters into cacheable `bool.filter` clauses and full-text fields
  (`isFullText: true`) into scoring `bool.must` clauses inside a single flat `BoolQuery`.
- **Custom ES handlers:** `QueryContext` provides `IndexFieldName`, `DisableScoring`, `IsFullText`,
  `Boost`, `AddQuery(Query, bool? disableScoring = null)`, `AddMustNot(Query)`, and `BuildQuery()`.

## 5. `FilterHandlerCollection` no longer inherits from `LinkedList<Type>`

`IFilterHandlerCollection` no longer exposes `LinkedListNode<Type>`-based members. If you walked
the collection manually using `First`/`Last`/`Next`, switch to `EnumerateReversed()` or plain
`IEnumerable<Type>`:

```diff
-foreach (var node = collection.First; node != null; node = node.Next)
-    Use(node.Value);
+foreach (var type in collection)
+    Use(type);
```

## 6. `UnmatchedProps` is read-only via `UnhandledFilterProperties`

`SpecificationBase.UnmatchedProps` is `[Obsolete]` and points at the same backing list. New code
should read `UnhandledFilterProperties` (`IReadOnlyCollection<string>`) and let the base class manage
registration through `HandleField`, `IgnoreField`, `OrGroup`, and `AndGroup`.

## 7. Typo fixes

- `ExpressionExtensions.CreateClousre` → `CreateClosure` (`CreateClousre` is kept as `[Obsolete]`
  until 3.0).

## 8. New primitives, helpers, and behavioral fixes

- **`BoolFilter` & `BoolFilterHandler`** — tri-state boolean filter (`null` unset / `true` / `false`)
  with `IsNull` / `IsNotNull` support.
- **`NullableFilterBase`** — shared base for `BoolFilter`, `StringFilter`, `ListFilter<T>`, and
  `RangeFilter<T>` with mutually exclusive `IsNull` and `IsNotNull`.
  - `IsNull = true` short-circuits subsequent value checks.
  - `IsNotNull = true` combines with value rules (`RangeFilter`, `StringFilter`, `ListFilter`, `BoolFilter`)
    using `AND`.
- **`ListFilter<T>` empty-set contract** — `Values == null` is unset (no clause emitted), while a
  non-null empty collection `Values = []` filters for an empty set (matches nothing, or matches
  everything when `IsInverted = true`).
- **`OrGroup<TFilterProp, TModelProp>` / `AndGroup<TFilterProp, TModelProp>`** — fluent helpers on
  `Core.SpecificationBase` that work across differing filter and model property types:

```diff
 // Before
 HandleField(f => f.Search, (prop, filter) =>
 {
     var n = CreateExpressionFromFilterProperty(prop, m => m.Name, filter.Search);
     var l = CreateExpressionFromFilterProperty(prop, m => m.ListName, filter.Search);
     return n != null && l != null
         ? ParameterVisitor.OrElse(n, l)
         : (n ?? l);
 });

 // After
 OrGroup(f => f.Search, m => m.Name, m => m.ListName);
```

- **`SpecificationCompositionExtensions.And` / `.Or`** — compose two LINQ or Elasticsearch
  specifications sharing the same `TModel` and `TFilter`.

## 9. Additional behavioral & API differences (1.2 → 2.0)

- **DI & pipeline lifecycle:**
  - `ISpecification` is now registered as a `Singleton` (resolving the same instance as the concrete specification type) rather than `Transient`.
  - `FilterHandlerPipelineBase` resolves all pipeline handlers once lazily on the first `Execute()` call instead of on every call. Register custom handlers as `Singleton` (avoid `Scoped`/`Transient` handlers).
  - The `[Obsolete]` `IOptions<Options>` constructor on `Elasticsearch.SpecificationBase` only forwards `DisablePropertyAutoHandling` and always uses `DisableScoring = true`. Switch to `ElasticSpecificationConfiguration` to customize `DisableScoring`.
- **`XSpecification.Core` API & helper changes:**
  - `SpecificationBase.CreateFilterResult` validates unhandled properties fail-fast before invoking handlers and caches the validation result.
  - `Core.SpecificationBase<TModel, TFilter, TResult>` adds a new `protected abstract CombineOr` method (only affects direct subclasses of `Core.SpecificationBase`).
  - `ReflectionHelper.CallGenericMethod`, `SpecificationBase.GetPropertyFilterType`, and `SpecificationBase.CheckTypeCompatibility` were removed in favor of `ReflectionHelper.CheckModelCompatibility`, which is now invoked inside built-in handlers so custom handlers registered earlier can map cross-type properties.
  - `IListFilter.Values` setter copies the supplied `IEnumerable` into a new `List<T>` (accepts arrays and non-generic sequences, no longer preserves reference identity).
  - `RangeFilter<T>.ToString()` now includes `IsExclusive`.
  - `FilterHandlerCollection.GetEnumerator()` delegates to `LinkedList<Type>.GetEnumerator()` (generic `IEnumerator<Type>.Current` returns `null` out-of-bounds instead of throwing).
- **`XSpecification.Linq` handler nuances:**
  - `ConstantFilterHandler` comparing a non-nullable value type against `null` returns `static _ => false` (preventing runtime `NullReferenceException` when `RangeFilterHandler` delegates `UseStartAsEquals = true` with `Start == null`); `NullableFilterHandler` on a non-nullable value type returns `static _ => false` for `IsNull = true` and `static _ => true` for `IsNotNull = true`.
  - `StringFilterHandler` delegates `IsNull`/`IsNotNull` exclusively to `NullableFilterHandler` (only relevant if calling `StringFilterHandler` directly outside the default pipeline).
  - `EnumerableFilterHandler.CanHandle` excludes all `IFilter` implementations (not only `IListFilter`).
- **`XSpecification.Elasticsearch` query DSL nuances:**
  - Empty filters return `MatchAllQuery` (`{"match_all":{}}`) instead of an empty/conditionless `QueryContainer` (`{}`).
  - `RangeFilterHandler` with `UseStartAsEquals = true` and `Start == null` emits no clause (analogous to `ConstantFilterHandler` on `null`); integer bounds preserve 64-bit integer precision (instead of casting to `double`), and `DateTimeOffset` / `DateOnly` are supported.
  - `NullableFilterHandler` (`IsNotNull`) wraps `ExistsQuery` in `bool.filter` even when `DisableScoring = false`.
  - Empty collections (`[]`) emit `match_none` (or no clause when inverted) instead of verbatim `terms: []`; `null` elements in collections emit `exists` / `must_not: [exists]` clauses (and De Morgan's law when inverted).
  - `Boost` is suppressed when `DisableScoring = true` across all built-in handlers.
  - `QueryHelpers.GetPropertyPath(null)` throws `ArgumentNullException` instead of `InvalidOperationException`.

## 10. Quick checklist

- [ ] Target `net8.0` or `net10.0`.
- [ ] Switch `IOptions<Options>` to `LinqSpecificationConfiguration` / `ElasticSpecificationConfiguration` in spec constructors (or rely temporarily on the `[Obsolete]` bridge).
- [ ] Replace `.Configure(...)` chains on `Add*Specification` with the `configure:` parameter.
- [ ] Remove `.AsExpandable()`, `LinqKit`, and `ExpressionOptimizer` references; update custom LINQ `IFilterHandler` implementations to use `Expression<Func<TModel, bool>>?` and `ctx.And(...)` / `ctx.Or(...)`.
- [ ] Migrate `XSpecification.Elasticsearch` callers from `QueryContainer` / NEST attributes to `Elastic.Clients.Elasticsearch.QueryDsl.Query`, `ConfigureField(...)`, `[JsonPropertyName]`, and `FieldNamingPolicy`.
- [ ] Replace `LinkedListNode<Type>` walks of `IFilterHandlerCollection` and references to `UnmatchedProps`.
- [ ] If using `DisablePropertyAutoHandling = true`, verify all filter properties are explicitly handled or ignored (`serviceProvider.ValidateSpecifications()`).

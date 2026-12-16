---
last_mapped_commit: 79e6de614388894212d61ab03e156abaf737a436
last_mapped_at: 2026-12-14
---
<!-- refreshed: 2026-12-14 -->
# Architecture

**Analysis Date:** 2026-12-14

## System Overview

```text
┌────────────────────────────────────────────────────────────────────────────┐
│                      Application / Consumer Layer                          │
│   Custom Filter DTOs + Custom Specifications (subclass SpecificationBase)  │
├─────────────────────────────────────┬──────────────────────────────────────┤
│          LINQ Backend               │        Elasticsearch Backend         │
│       `XSpecification.Linq/`        │    `XSpecification.Elasticsearch/`   │
│  `SpecificationBase<TModel,TFilter>`│  `SpecificationBase<TModel,TFilter>` │
│  `FilterHandlerPipeline<TModel>`    │  `FilterHandlerPipeline`             │
│  `Handlers/*FilterHandler.cs` (x7)  │  `Handlers/*FilterHandler.cs` (x7)   │
└──────────────────┬──────────────────┴──────────────────┬───────────────────┘
                   │                                     │
                   ▼                                     ▼
┌────────────────────────────────────────────────────────────────────────────┐
│                     Shared Core & Pipeline Engine                          │
│                         `XSpecification.Core/`                             │
│  `SpecificationBase<TModel,TFilter,TResult>`  `FilterHandlerPipelineBase`  │
│  Filter Primitives (`StringFilter`, `RangeFilter<T>`, `ListFilter<T>`,     │
│  `BoolFilter`, `NullableFilterBase`) · `ParameterVisitor` ·                │
│  `ReflectionHelper` · `RegistrationConfigurator` · `SpecificationValidator`│
└──────────────────┬─────────────────────────────────────┬───────────────────┘
                   │                                     │
                   ▼                                     ▼
┌─────────────────────────────────────┐ ┌────────────────────────────────────┐
│  `Expression<Func<TModel, bool>>`   │ │  `Elastic.Clients.Elasticsearch`   │
│  (EF Core / `IQueryable<TModel>`)   │ │  `Query` / `BoolQuery` (ES 9.x)    │
└─────────────────────────────────────┘ └────────────────────────────────────┘
```

## Component Responsibilities

| Component | Responsibility | File |
|-----------|----------------|------|
| Core Specification Engine | Reflection-based property discovery, auto-mapping, explicit `HandleField`/`IgnoreField`/`OrGroup`/`AndGroup`, compiled generic dispatch cache, unhandled-property validation | `XSpecification.Core/SpecificationBase.cs` |
| Core Pipeline Engine | Thread-safe `Lazy<Action<TContext>>` Chain-of-Responsibility builder and executor over DI-resolved singleton handlers | `XSpecification.Core/Pipeline/FilterHandlerPipelineBase.cs` |
| Handler Registry | Encapsulated `LinkedList<Type>` supporting ordered insertion (`AddFirst`, `AddLast`, `AddBefore<T>`, `AddAfter<T>`) and reverse enumeration | `XSpecification.Core/Pipeline/FilterHandlerCollection.cs` |
| DI Configurator | Validates and registers handler types and specifications as singletons (both concrete type and backend `ISpecification` interface) | `XSpecification.Core/Pipeline/RegistrationConfigurator.cs` |
| Startup Validator | Resolves all registered `ISpecification` instances, constructs default filters, and aggregates mapping/configuration errors | `XSpecification.Core/SpecificationValidator.cs` |
| Expression Rewriter | Rebinds `ParameterExpression`s to combine `Expression<Func<TModel, bool>>` with `AndAlso`/`OrElse`/`Merge` without `LinqKit` | `XSpecification.Core/ParameterVisitor.cs` |
| Reflection & Compatibility | Extracts `PropertyInfo` from member expressions, resolves open generics, validates filter-to-model type compatibility | `XSpecification.Core/ReflectionHelper.cs` |
| Filter Primitives | Canonical DTO filter types (`StringFilter`, `RangeFilter<T>`, `ListFilter<T>`, `BoolFilter`) sharing `NullableFilterBase` (`IsNull`/`IsNotNull`) | `XSpecification.Core/NullableFilterBase.cs` |
| LINQ Specification | Specializes core engine to `Expression<Func<TModel, bool>>`, builds `LinqFilterContext<TModel>`, executes `IFilterHandlerPipeline<TModel>`, merges with `ParameterVisitor` | `XSpecification.Linq/SpecificationBase.cs` |
| LINQ Handlers | 7 Chain-of-Responsibility handlers translating filter values into parameterized `Expression<Func<TModel, bool>>` closures | `XSpecification.Linq/Handlers/` |
| LINQ Composition & DI | `And`/`Or` spec composition and `AddLinqSpecification` / `ValidateSpecifications` DI extensions | `XSpecification.Linq/ServiceRegistrationExtensions.cs` |
| Elasticsearch Specification | Specializes core engine to `Query`, resolves index field names via `[JsonPropertyName]`/`FieldNamingPolicy`, tracks per-field `ConfigureField` options | `XSpecification.Elasticsearch/SpecificationBase.cs` |
| Elasticsearch Query Context | Accumulates `must`, `filter`, and `must_not` clauses per property, flattens `must_not`-only `BoolQuery`s, and emits `Query?` | `XSpecification.Elasticsearch/Pipeline/QueryContext.cs` |
| Elasticsearch Handlers | 7 Chain-of-Responsibility handlers translating filter values into ES 9.x `QueryDsl` queries (`TermQuery`, `MatchQuery`, `WildcardQuery`, `RangeQuery`, `TermsQuery`, `ExistsQuery`) | `XSpecification.Elasticsearch/Handlers/` |
| Elasticsearch Composition & DI | Flat `BoolQuery` `CombineAnd`/`CombineOr`, `And`/`Or` spec composition, `AddElasticSpecification` / `ValidateSpecifications` | `XSpecification.Elasticsearch/SpecificationCompositionExtensions.cs` |

## Pattern Overview

**Overall:** Template Method Specification Engine + Chain-of-Responsibility Filter Pipeline, split into a backend-agnostic core (`XSpecification.Core`) and two parallel backend implementations (`XSpecification.Linq`, `XSpecification.Elasticsearch`).

**Key Characteristics:**
- **Dual-Backend Symmetry:** Both `XSpecification.Linq` and `XSpecification.Elasticsearch` mirror the exact same 7-handler pipeline order, `SpecificationBase<TModel, TFilter>` subclassing contract, DI registration API (`AddLinqSpecification` / `AddElasticSpecification`), and `And`/`Or` composition extensions. Both backends can coexist in the same DI container because each registers its own `ISpecification`, `*FilterHandlerCollection`, `*SpecificationConfiguration`, and `IFilterHandlerPipeline`.
- **Convention Over Configuration with Strict Fail-Fast Validation:** Filter properties matching model property names are mapped automatically unless `DisablePropertyAutoHandling = true`. Any filter property not mapped by convention or explicitly handled (`HandleField`, `IgnoreField`, `OrGroup`, `AndGroup`) throws `InvalidOperationException` on first execution (or at startup via `ValidateSpecifications()`).
- **Compiled Generic Dispatch + Lazy Pipeline Construction:** Static reflection metadata (`FilterProperties`, `ModelProperties`, `ModelPropertyExpressions`) and compiled per-property-type dispatchers (`CreateResultDispatcherCache`) avoid per-call `MakeGenericMethod`/`Invoke` overhead. The handler chain is compiled once per pipeline instance via `Lazy<Action<TContext>>` with `LazyThreadSafetyMode.ExecutionAndPublication`.

## Layers

**Core Abstraction & Engine Layer (`XSpecification.Core`):**
- Purpose: Provides the backend-agnostic specification base class, filter primitive DTOs, Chain-of-Responsibility pipeline infrastructure, expression parameter rebinding, reflection/type compatibility checks, and DI registration/validation helpers.
- Location: `XSpecification.Core/` and `XSpecification.Core/Pipeline/`
- Contains: `SpecificationBase<TModel, TFilter, TResult>`, `FilterHandlerPipelineBase<TContext>`, `FilterHandlerCollection`, `RegistrationConfigurator<TSpec, TFilterCollection>`, `SpecificationConfiguration`, `SpecificationValidator`, `ParameterVisitor`, `ReflectionHelper`, `StringFilter`, `RangeFilter<T>`, `ListFilter<T>`, `BoolFilter`, `NullableFilterBase`.
- Depends on: `Microsoft.Extensions.DependencyInjection.Abstractions` only.
- Used by: `XSpecification.Linq`, `XSpecification.Elasticsearch`, and consumer applications.

**LINQ Backend Layer (`XSpecification.Linq`):**
- Purpose: Translates specifications and filter DTOs into EF Core / `IQueryable<TModel>`-compatible `Expression<Func<TModel, bool>>` trees without `LinqKit`.
- Location: `XSpecification.Linq/`, `XSpecification.Linq/Pipeline/`, `XSpecification.Linq/Handlers/`
- Contains: `SpecificationBase<TModel, TFilter>`, `ISpecification`, `LinqSpecificationConfiguration`, `LinqFilterHandlerCollection`, `LinqFilterContext<TModel>`, `FilterHandlerPipeline<TModel>`, `IFilterHandler`, 7 built-in handlers, `ExpressionExtensions`, `SpecificationCompositionExtensions`, `ServiceRegistrationExtensions`.
- Depends on: `XSpecification.Core`, `Microsoft.Extensions.Logging.Abstractions`, `Microsoft.Extensions.Options`.
- Used by: Consumer applications querying EF Core / LINQ providers, `XSpecification.Benchmarks`.

**Elasticsearch Backend Layer (`XSpecification.Elasticsearch`):**
- Purpose: Translates specifications and filter DTOs directly into `Elastic.Clients.Elasticsearch` 9.x `Query` / flat `BoolQuery` DSL trees with scoring control (`DisableScoring`, `IsFullText`, `Boost`) and `[JsonPropertyName]` / `JsonNamingPolicy` field resolution.
- Location: `XSpecification.Elasticsearch/`, `XSpecification.Elasticsearch/Pipeline/`, `XSpecification.Elasticsearch/Handlers/`
- Contains: `SpecificationBase<TModel, TFilter>`, `ISpecification`, `ElasticSpecificationConfiguration`, `ElasticFieldOptions`, `ElasticFilterHandlerCollection`, `QueryContext`, `FilterHandlerPipeline`, `IFilterHandler`, 7 built-in handlers, `QueryHelpers`, `ExpressionMemberVisitor`, `FieldValueConverter`, `SpecificationCompositionExtensions`, `ServiceRegistrationExtensions`.
- Depends on: `XSpecification.Core`, `Elastic.Clients.Elasticsearch` 9.x, `Microsoft.Extensions.Logging.Abstractions`, `Microsoft.Extensions.Options`.
- Used by: Consumer applications querying Elasticsearch 9.x, `XSpecification.Benchmarks`.

## Data Flow

### Primary Request Path — LINQ Specification Evaluation

1. Consumer calls `spec.CreateFilterExpression(filter)` (`XSpecification.Linq/SpecificationBase.cs:53`).
2. `SpecificationBase<TModel, TFilter, TResult>.CreateFilterResult(filter)` validates unhandled properties once (`_unhandledPropertiesChecked`), then iterates static `FilterProperties` (`XSpecification.Core/SpecificationBase.cs:88-127`).
3. For each property:
   - If registered in `_explicitHandlers` (`HandleField`, `IgnoreField`, `OrGroup`, `AndGroup`), invokes the compiled handler delegate (`XSpecification.Core/SpecificationBase.cs:103-112`).
   - Otherwise, if `!_disablePropertyAutoHandling`, reads the value via `PropertyInfo.GetValue`, looks up the cached `ModelPropertyExpressions[name]`, and invokes a cached compiled `GenericDispatcher` thunk (`XSpecification.Core/SpecificationBase.cs:187-205`).
4. `XSpecification.Linq.SpecificationBase.CreateResultFromFilterProperty<TProperty>` builds a `LinqFilterContext<TModel>` and calls `_handlerPipeline.Execute(context)` (`XSpecification.Linq/SpecificationBase.cs:75-111`).
5. `FilterHandlerPipelineBase<TContext>.Execute` runs the lazily built delegate chain in registration order: `ConstantFilterHandler` → `EnumerableFilterHandler` → `NullableFilterHandler` → `BoolFilterHandler` → `ListFilterHandler` → `StringFilterHandler` → `RangeFilterHandler` (`XSpecification.Linq/ServiceRegistrationExtensions.cs:38-44`).
   - Each handler checks `CanHandle(context)`. If true, validates type compatibility via `ReflectionHelper.CheckModelCompatibility`, builds an expression using closure variables (`ExpressionExtensions.CreateClosure`) for SQL parameterization, appends it via `context.And(predicate)`, and calls `next(context)`.
   - `NullableFilterHandler` short-circuits (does not call `next`) when `INullableFilter.IsNull == true`, and calls `next(context)` when `IsNotNull == true` so value handlers combine with the non-null predicate (`XSpecification.Linq/Handlers/NullableFilterHandler.cs:37-40`).
6. `CombineResults` folds all non-null property predicates with `ParameterVisitor.AndAlso` (defaulting to `static _ => true` if empty) (`XSpecification.Linq/SpecificationBase.cs:67-69,120-140`).

### Secondary Request Path — Elasticsearch Specification Evaluation

1. Consumer calls `spec.CreateFilterQuery(filter)` (`XSpecification.Elasticsearch/SpecificationBase.cs:67`).
2. Core `CreateFilterResult(filter)` dispatches each filter property identically to the LINQ path (`XSpecification.Core/SpecificationBase.cs:88-127`).
3. `XSpecification.Elasticsearch.SpecificationBase.CreateResultFromFilterProperty<TProperty>` resolves the dotted index field name via `QueryHelpers.GetPropertyPath(modelProp, FieldNamingPolicy)` (honoring `[JsonPropertyName]`), looks up any per-field `ElasticFieldOptions` from `ConfigureField`, populates a `QueryContext`, and executes `_handlerPipeline.Execute(context)` (`XSpecification.Elasticsearch/SpecificationBase.cs:104-143`).
4. Handlers route positive clauses to `context.AddQuery(query)` (`bool.filter` when `DisableScoring` is true, `bool.must` when false) and negated/null clauses to `context.AddMustNot(query)` (`bool.must_not`). `QueryContext.BuildQuery()` emits a single `Query` or `BoolQuery` (`XSpecification.Elasticsearch/Pipeline/QueryContext.cs:27-94`).
5. `SpecificationCompositionExtensions.CombineAnd` flattens nested `BoolQuery` clauses into a single flat `BoolQuery` (or `MatchAllQuery` when empty), while `CombineOr` produces a `BoolQuery` with `Should` + `MinimumShouldMatch = 1` wrapped in `Filter` when all branches are non-scoring (`XSpecification.Elasticsearch/SpecificationCompositionExtensions.cs:41-129`).

**State Management:**
- Specifications and filter handlers are stateless singletons during query execution; specification configuration (`_explicitHandlers`, `_unmatchedProps`, `_fieldOptions`) is mutated only in the specification constructor.
- Per-call mutable state is isolated to stack/request-scoped `LinqFilterContext<TModel>` or `QueryContext` instances and the `results` list in `CreateFilterResult`.

## Key Abstractions

**`SpecificationBase<TModel, TFilter, TResult>`:**
- Purpose: Template-method base class encapsulating property reflection, explicit/convention mapping, `OrGroup`/`AndGroup`, and unhandled-property enforcement.
- Examples: `XSpecification.Core/SpecificationBase.cs`, `XSpecification.Linq/SpecificationBase.cs`, `XSpecification.Elasticsearch/SpecificationBase.cs`
- Pattern: Template Method (`CreateResultFromFilterProperty<TProperty>`, `CombineResults`, `CombineOr` implemented by each backend).

**`FilterHandlerPipelineBase<TContext>` & `IFilterHandler`:**
- Purpose: Extensible Chain-of-Responsibility pipeline where each handler inspects a filter value on `Context`, appends clauses, and optionally invokes `next(context)`.
- Examples: `XSpecification.Core/Pipeline/FilterHandlerPipelineBase.cs`, `XSpecification.Linq/Pipeline/FilterHandlerPipeline.cs`, `XSpecification.Elasticsearch/Pipeline/FilterHandlerPipeline.cs`
- Pattern: Chain of Responsibility with pre-bound `Action<TContext>` closures compiled lazily on first execution.

**`NullableFilterBase` / `INullableFilter` & Filter Primitives:**
- Purpose: Standardized filter DTOs supporting mutually exclusive `IsNull`/`IsNotNull` checks plus typed value semantics (`StringFilter`, `RangeFilter<T>`, `ListFilter<T>`, `BoolFilter`).
- Examples: `XSpecification.Core/NullableFilterBase.cs`, `XSpecification.Core/StringFilter.cs`, `XSpecification.Core/RangeFilter.cs`, `XSpecification.Core/ListFilter.cs`, `XSpecification.Core/BoolFilter.cs`
- Pattern: Shared base class + marker/contract interfaces (`IFilter`, `INullableFilter`, `IRangeFilter`, `IListFilter`) enabling non-generic handler dispatch and `ReflectionHelper.CheckModelCompatibility`.

**`IRegistrationConfigurator<TFilterCollection>`:**
- Purpose: Fluent DI setup surface allowing consumers to register specifications and customize handler pipeline ordering (`AddBefore<T>`, `AddAfter<T>`, `AddFirst`, `AddLast`).
- Examples: `XSpecification.Core/Pipeline/IRegistrationConfigurator.cs`, `XSpecification.Core/Pipeline/RegistrationConfigurator.cs`
- Pattern: Builder / Configurator passed to `AddLinqSpecification` and `AddElasticSpecification`.

## Entry Points

**LINQ DI Registration & Validation:**
- Location: `XSpecification.Linq/ServiceRegistrationExtensions.cs`
- Triggers: `services.AddLinqSpecification(cfg => ..., configure: c => ...)` and `serviceProvider.ValidateSpecifications()`.
- Responsibilities: Registers `LinqSpecificationConfiguration`, `IFilterHandlerPipeline<>`, `LinqFilterHandlerCollection` with 7 default handlers, and consumer specifications as singletons.

**Elasticsearch DI Registration & Validation:**
- Location: `XSpecification.Elasticsearch/ServiceRegistrationExtensions.cs`
- Triggers: `services.AddElasticSpecification(cfg => ..., configure: c => ...)` and `serviceProvider.ValidateSpecifications()`.
- Responsibilities: Registers `ElasticSpecificationConfiguration`, `IFilterHandlerPipeline`, `ElasticFilterHandlerCollection` with 7 default handlers, and consumer specifications as singletons.

**Consumer Query Creation:**
- Location: `XSpecification.Linq/SpecificationBase.cs` (`CreateFilterExpression`), `XSpecification.Elasticsearch/SpecificationBase.cs` (`CreateFilterQuery`)
- Triggers: Application service / repository code passing a populated `TFilter` DTO.
- Responsibilities: Produces an EF Core-translatable `Expression<Func<TModel, bool>>` or an Elasticsearch 9.x `Query`.

**Benchmark Runner:**
- Location: `XSpecification.Benchmarks/Program.cs`
- Triggers: `dotnet run -c Release --project XSpecification.Benchmarks`
- Responsibilities: Invokes `BenchmarkSwitcher.FromAssembly` for LINQ and Elasticsearch hot-path benchmarks.

## Architectural Constraints

- **Threading:** Specifications, handlers, and pipelines are registered as singletons and designed for concurrent read/execute access after DI construction. `FilterHandlerPipelineBase<TContext>` uses `LazyThreadSafetyMode.ExecutionAndPublication`; `SpecificationBase` uses `ConcurrentDictionary<Type, GenericDispatcher>` and a `volatile bool _unhandledPropertiesChecked`. Mutating a specification via `HandleField`/`ConfigureField` after construction is not thread-safe.
- **Global / Static State:**
  - Per-closed-generic static caches in `XSpecification.Core/SpecificationBase.cs` (`FilterProperties`, `ModelProperties`, `ModelPropertyExpressions`, `CreateResultDispatcherCache`, `OpenGenericCreateResultMethod`).
  - Static `FrozenDictionary` reflection caches in `XSpecification.Core/ReflectionHelper.cs` and `XSpecification.Linq/Handlers/StringFilterHandler.cs` (and other LINQ handlers).
  - Static `Lazy<ElasticsearchClient> SerializerClient` in `XSpecification.Elasticsearch/QueryHelpers.cs` used solely for `Query.ToPrettyString()` debug serialization.
- **AOT / Trimming:** Not AOT- or trim-compatible (`IsTrimmable` and `IsAotCompatible` are intentionally omitted in `XSpecification.Core/XSpecification.Core.csproj`). `SpecificationBase<TModel, TFilter, TResult>` is annotated with `[RequiresUnreferencedCode]` and `[RequiresDynamicCode]` because it uses `GetProperties`, `MakeGenericMethod`, and `Expression.Compile()`.
- **Circular Imports:** None. Dependency DAG is strictly `XSpecification.Core` ← (`XSpecification.Linq`, `XSpecification.Elasticsearch`) ← `XSpecification.Benchmarks` / test projects.
- **Multi-Targeting:** All three library packages target `net8.0;net10.0`; `XSpecification.Benchmarks` targets `net10.0`.

## Anti-Patterns

### Registering Handlers as Scoped or Transient

**What happens:** A custom `IFilterHandler` registered as scoped or transient is resolved once inside `FilterHandlerPipelineBase<TContext>.BuildPipeline()` (`XSpecification.Core/Pipeline/FilterHandlerPipelineBase.cs:43-47`) from the root `IServiceProvider` and captured in the singleton pipeline's `Lazy<Action<TContext>>`.
**Why it's wrong:** Captive dependency — scoped services fail under DI scope validation or leak across requests; transient handlers are never re-instantiated per call.
**Do this instead:** Keep all `IFilterHandler` implementations stateless and register them through `cfg.FilterHandlers.Add...(...)` so `RegistrationConfigurator.Configure()` (`XSpecification.Core/Pipeline/RegistrationConfigurator.cs:55-58`) registers them as singletons.

### Mutating Specification Mappings After Construction

**What happens:** Calling `HandleField`, `IgnoreField`, `OrGroup`, `AndGroup`, or `ConfigureField` after a singleton specification has been published to concurrent callers.
**Why it's wrong:** `_explicitHandlers`, `_unmatchedProps` (`XSpecification.Core/SpecificationBase.cs:51-52`), and `_fieldOptions` (`XSpecification.Elasticsearch/SpecificationBase.cs:24`) are non-concurrent `Dictionary`/`List` instances.
**Do this instead:** Perform all `HandleField`, `IgnoreField`, `OrGroup`, `AndGroup`, and `ConfigureField` calls exclusively inside the specification's constructor.

### Embedding Raw Constants in LINQ Expressions

**What happens:** Using `Expression.Constant(filterValue)` instead of `ExpressionExtensions.CreateClosure(filterValue, targetType)` in custom LINQ `IFilterHandler` implementations.
**Why it's wrong:** EF Core embeds constants as SQL literals instead of query parameters, causing SQL plan cache bloat.
**Do this instead:** Wrap scalar filter values with `ExpressionExtensions.CreateClosure` (`XSpecification.Linq/Handlers/ExpressionExtensions.cs:16-22`), matching `StringFilterHandler` (`XSpecification.Linq/Handlers/StringFilterHandler.cs:80`).

### Calling `next(context)` When `INullableFilter.IsNull` Is True

**What happens:** A handler or custom pipeline step placed before `NullableFilterHandler` continues executing value handlers when `IsNull == true`.
**Why it's wrong:** Combining `field IS NULL` with `field = value` produces a contradictory predicate.
**Do this instead:** Preserve `NullableFilterHandler`'s short-circuit contract (`XSpecification.Linq/Handlers/NullableFilterHandler.cs:37-40`, `XSpecification.Elasticsearch/Handlers/NullableFilterHandler.cs:35-45`): stop the chain on `IsNull == true`, continue via `next(context)` on `IsNotNull == true`.

## Error Handling

**Strategy:** Fail-fast configuration validation + contextual `AggregateException` wrapping on per-property execution failures.

**Patterns:**
- **Argument Guards:** Public/protected entry points validate non-null inputs with `ArgumentNullException.ThrowIfNull(...)`.
- **Configuration Validation:** Duplicate `HandleField` registrations and unmapped filter properties throw `InvalidOperationException` (`XSpecification.Core/SpecificationBase.cs:239,329`). `SpecificationValidator.Validate<TSpecification>` runs all registered specs with default filters and throws `AggregateException` collecting every failure (`XSpecification.Core/SpecificationValidator.cs:20-65`).
- **Type Compatibility:** Handlers call `ReflectionHelper.CheckModelCompatibility(...)` (with `unwrapModelCollection: true` on Elasticsearch for multi-value fields) and throw `InvalidOperationException` on incompatible filter/model types (`XSpecification.Core/ReflectionHelper.cs:189-291`).
- **Property Execution Wrapping:** Both `XSpecification.Linq/SpecificationBase.cs:104-110` and `XSpecification.Elasticsearch/SpecificationBase.cs:144-160` catch exceptions during per-property pipeline execution, log via `ILogger.LogError`, and rethrow an `AggregateException` containing the specification type, filter property name, and model expression.

## Cross-Cutting Concerns

**Logging:** `Microsoft.Extensions.Logging.Abstractions` (`ILogger<T>`). Handlers use compile-time `[LoggerMessage(LogLevel.Debug, ...)]` source-generated partial methods (e.g., `XSpecification.Linq/Handlers/StringFilterHandler.cs:108-109`, `XSpecification.Elasticsearch/Handlers/StringFilterHandler.cs:99-100`). Elasticsearch handlers guard `ToPrettyString()` calls with `_logger.IsEnabled(LogLevel.Debug)` to avoid JSON serialization overhead when debug logging is off.
**Validation:** Startup specification validation via `IServiceProvider.ValidateSpecifications()` (`XSpecification.Core/SpecificationValidator.cs`), plus runtime per-property compatibility checks via `ReflectionHelper.CheckModelCompatibility` (`XSpecification.Core/ReflectionHelper.cs`).
**Authentication:** Not applicable (in-process query-building library; no network, HTTP, or identity layer).

---

*Architecture analysis: 2026-12-14*

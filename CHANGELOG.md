# Changelog

All notable changes to this project will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

### Added

- Multi-targeting `net8.0;net10.0` across all libraries and test projects (`XSpecification.Benchmarks` targets `net10.0`).
- `XSpecification.Elasticsearch` 2.0 rewritten directly on `Elastic.Clients.Elasticsearch` 9.6.1:
  - Flat `BoolQuery` builder (`QueryContext` + `SpecificationCompositionExtensions.CombineAnd` / `CombineOr`) separating non-scoring `bool.filter`, scoring `bool.must`, `bool.must_not`, and `bool.should`.
  - `ElasticSpecificationConfiguration` with `DisableScoring` (`true` by default) and `DisablePropertyAutoHandling`.
  - `ConfigureField` and `ElasticFieldOptions` for per-field `isFullText`, `boost`, and `disableScoring` metadata.
  - `FieldNamingPolicy` (`JsonNamingPolicy.CamelCase` by default) and `[JsonPropertyName]` path resolution for `System.Text.Json`.
  - `FieldValueConverter` (invariant culture formatting, enum numeric serialization, `DateOnly`, `DateTimeOffset`, `DateTime`, `Guid`, numeric types) and wildcard escaping (`\`, `*`, `?`) in `StringFilterHandler`.
  - `DateRangeQuery` / `NumberRangeQuery` support for `IsExclusive`, `UseStartAsEquals`, `DateTime`, `DateTimeOffset`, and `DateOnly`.
- `LinqSpecificationConfiguration` inheriting from `SpecificationConfiguration`.
- `BoolFilter` (`XSpecification.Core`) and `BoolFilterHandler` in both LINQ and Elasticsearch backends.
- `NullableFilterBase` (`XSpecification.Core`) unifying mutually exclusive `IsNull` / `IsNotNull` across `BoolFilter`, `StringFilter`, `ListFilter<T>`, and `RangeFilter<T>`.
- `OrGroup<TFilterProp, TModelProp>` and `AndGroup<TFilterProp, TModelProp>` fluent helpers in `XSpecification.Core.SpecificationBase`.
- `SpecificationCompositionExtensions.And` and `.Or` in both `XSpecification.Linq` and `XSpecification.Elasticsearch`.
- Eager validation in `RegistrationConfigurator.AddSpecification` / `AddSpecifications` (rejects null, abstract, open-generic, or incompatible types immediately with `ArgumentException`).
- Hot-path optimizations: compiled `Expression.Lambda` generic dispatchers cached in `ConcurrentDictionary`, `LazyThreadSafetyMode.ExecutionAndPublication` pipeline initialization, one-shot `volatile` unhandled-property validation, and `FrozenDictionary` method lookups.
- Central Package Management (`Directory.Packages.props`), SourceLink, `.NET` Analyzers (`AnalysisMode=AllEnabledByDefault`) + `Roslynator.Analyzers` with `TreatWarningsAsErrors=true`, `XSpecification.Benchmarks` (BenchmarkDotNet), MkDocs documentation under `docs/`, CI/release workflows, Dependabot config, `CONTRIBUTING.md`, and `MIGRATION.md`.

### Changed

- `XSpecification.Linq` removed `LinqKit.Core` and `Linq.Expression.Optimizer` (and transitive `FSharp.Core`); `LinqFilterContext<TModel>.Expression` is now `Expression<Func<TModel, bool>>?`, combined via `ParameterVisitor` without `Expression.Invoke` or `.AsExpandable()`.
- `XSpecification.Elasticsearch` keeps `PackageId = XSpecification.Elasticsearch` and removes `NEST`, `Elasticsearch.Net`, and `Newtonsoft.Json`.
- LINQ and Elasticsearch `SpecificationBase` primary constructors now accept `LinqSpecificationConfiguration` and `ElasticSpecificationConfiguration`; `[Obsolete]` `IOptions<Options>` overloads remain available and wired via `TryAddSingleton`.
- `AddLinqSpecification` and `AddElasticSpecification` accept an optional `Action<...SpecificationConfiguration>` callback instead of returning `OptionsBuilder<Options>`, removing the dependency on `Microsoft.Extensions.Options.ConfigurationExtensions`.
- `DisablePropertyAutoHandling = true` now strictly requires explicit coverage (`HandleField`, `IgnoreField`, `OrGroup`, `AndGroup`) for **all** `TFilter` properties, including same-named ones.
- `IFilterHandlerCollection` / `FilterHandlerCollection` encapsulate `LinkedList<Type>` instead of inheriting from it and expose `EnumerateReversed()`.
- `SpecificationBase.UnmatchedProps` is `[Obsolete]` in favor of read-only `UnhandledFilterProperties`.
- Built-in handlers in both backends match by runtime `FilterPropertyValue` in a unified 7-handler order: `Constant`, `Enumerable`, `Nullable`, `Bool`, `List`, `String`, `Range`.
- `NullableFilterHandler` short-circuits on `IsNull = true` and continues (`next`) on `IsNotNull = true` so `IsNotNull` combines cleanly with value filters.
- `ListFilter<T>` distinguishes `Values == null` (unset, no clause) from `Values = []` (empty set: match nothing, or match all when `IsInverted = true`).
- `RegistrationConfigurator.Configure()` registers `ISpecification` as a forwarding delegate to the concrete specification singleton so `ValidateSpecifications()` validates and warms the real singleton.
- `QueryHelpers.ToPrettyString` uses a single lazy static `ElasticsearchClient` serializer, and handler debug logging is guarded by `_logger.IsEnabled(LogLevel.Debug)`.
- Removed `CopyProjectReferencesToPackage` from `.csproj` files so `XSpecification.Core` is referenced as a NuGet dependency rather than duplicated inside `XSpecification.Linq` / `XSpecification.Elasticsearch`.
- Rewrote `XSpecification.Linq.Tests` (EF Core SQLite behavioral tests) and `XSpecification.Elastic.Tests` (ES Query JSON behavioral tests and cross-backend DI tests) with nullable reference types enabled.

### Fixed

- `BoolFilter` pipeline registration and execution across both backends.
- `ConstantFilterHandler` vs `EnumerableFilterHandler` conflict for `T[]` / `List<T>` / `IEnumerable<T>` properties.
- `OrGroup` / `AndGroup` compilation and runtime compatibility across differing filter/model property types.
- `ListFilter<T>.Clone()` (deep copy), `Reset()` (resets `IsInverted`/`IsNull`/`IsNotNull`/`Values`), and `IListFilter.Values` setter for arrays and untyped `IEnumerable`.
- `RangeFilter<T>.Clone()`, `Reset()`, and `ToString()` handling of `IsExclusive`, plus `UseStartAsEquals` guard when `Start == null`.
- Reflection safety for indexer properties and `new`-shadowed properties in `TModel`/`TFilter`, `UnaryExpression` unwrapping in `ReflectionHelper.GetMemberInfo`, `volatile _unhandledPropertiesChecked`, and error logging (`modelProp.Body` instead of `modelProp.Name`).

### Deprecated

- `XSpecification.Core.Options` — use `LinqSpecificationConfiguration` or `ElasticSpecificationConfiguration` instead.
- `IOptions<Options>` constructor overloads on `XSpecification.Linq.SpecificationBase<,>` and `XSpecification.Elasticsearch.SpecificationBase<,>`.
- `SpecificationBase.UnmatchedProps` — read `UnhandledFilterProperties` instead.
- `ExpressionExtensions.CreateClousre` — use `ExpressionExtensions.CreateClosure`.

[Unreleased]: https://github.com/xumix/XSpecification/compare/1.1.0...HEAD

---
last_mapped_commit: 79e6de614388894212d61ab03e156abaf737a436
last_mapped_at: 2026-12-14
---
# Codebase Structure

**Analysis Date:** 2026-12-14

## Directory Layout

```
XSpecification/
├── XSpecification.slnx                 # Solution file referencing all 7 projects
├── Directory.Build.props               # Shared build settings, analyzers, SourceLink, NuGet metadata
├── Directory.Packages.props            # Central Package Management (CPM) versions
├── global.json                         # .NET SDK version pin (10.0.100, rollForward: latestMajor)
├── .editorconfig                       # Code style and formatting rules
├── mkdocs.yml                          # MkDocs documentation site configuration
├── README.md                           # Package README (also packed into NuGet packages)
├── CHANGELOG.md                        # Release history
├── CONTRIBUTING.md                     # Contributor guidelines
├── MIGRATION.md                        # 1.x to 2.x upgrade guide
├── .github/
│   ├── dependabot.yml                  # Automated dependency update config
│   ├── PULL_REQUEST_TEMPLATE.md        # PR checklist template
│   └── workflows/                      # GitHub Actions CI, CodeQL, and NuGet release workflows
├── docs/                               # MkDocs documentation (concepts, backends, performance)
│   ├── backends/                       # Backend-specific guides (`linq.md`, `elasticsearch.md`)
│   ├── concepts/                       # Core concepts (`filter-primitives.md`, `pipeline.md`, `specifications.md`)
│   └── superpowers/                    # Internal design specs and implementation plans
├── XSpecification.Core/                # Core NuGet package: base spec engine, filter primitives, pipeline
│   └── Pipeline/                       # Core pipeline base, context, collection, DI configurator
├── XSpecification.Linq/                # LINQ NuGet package: EF Core / IQueryable<T> backend
│   ├── Handlers/                       # 7 built-in LINQ filter handlers + `ExpressionExtensions`
│   └── Pipeline/                       # `FilterHandlerPipeline<TModel>`, `LinqFilterContext<TModel>`
├── XSpecification.Elasticsearch/       # Elasticsearch 9.x NuGet package: QueryDSL backend
│   ├── Handlers/                       # 7 built-in Elasticsearch filter handlers
│   └── Pipeline/                       # `FilterHandlerPipeline`, `QueryContext`
├── XSpecification.Core.Tests/          # NUnit unit tests for `XSpecification.Core`
│   └── Pipeline/                       # Core pipeline and configurator tests
├── XSpecification.Linq.Tests/          # NUnit unit + EF Core SQLite integration tests for `XSpecification.Linq`
│   └── Specs/                          # Test specification fixtures
├── XSpecification.Elastic.Tests/       # NUnit unit + JSON serialization tests for `XSpecification.Elasticsearch`
│   └── Specs/                          # Test specification fixtures
└── XSpecification.Benchmarks/          # BenchmarkDotNet console runner for LINQ & Elasticsearch
    ├── Benchmarks/                     # Benchmark suites (`LinqBenchmarks.cs`, `ElasticBenchmarks.cs`)
    ├── Models/                         # Benchmark DTOs and models
    └── Specs/                          # Benchmark specifications
```

## Directory Purposes

**`XSpecification.Core/`:**
- Purpose: Backend-agnostic core library defining the specification base engine, canonical filter primitives, reflection/type-compatibility utilities, and expression parameter visitor.
- Contains: Filter DTOs (`StringFilter.cs`, `RangeFilter.cs`, `ListFilter.cs`, `BoolFilter.cs`, `NullableFilterBase.cs`) and interfaces (`IFilter.cs`, `INullableFilter.cs`, `IRangeFilter.cs`, `IListFilter.cs`), `SpecificationBase.cs`, `SpecificationConfiguration.cs`, `SpecificationValidator.cs`, `ParameterVisitor.cs`, `ReflectionHelper.cs`, legacy `Options.cs`.
- Key files: `XSpecification.Core/SpecificationBase.cs`, `XSpecification.Core/ReflectionHelper.cs`, `XSpecification.Core/ParameterVisitor.cs`, `XSpecification.Core/NullableFilterBase.cs`.

**`XSpecification.Core/Pipeline/`:**
- Purpose: Shared Chain-of-Responsibility pipeline infrastructure and DI registration configurator.
- Contains: `Context.cs`, `FilterHandlerPipelineBase.cs`, `FilterHandlerCollection.cs`, `IFilterHandlerCollection.cs`, `IRegistrationConfigurator.cs`, `RegistrationConfigurator.cs`.
- Key files: `XSpecification.Core/Pipeline/FilterHandlerPipelineBase.cs`, `XSpecification.Core/Pipeline/RegistrationConfigurator.cs`.

**`XSpecification.Linq/`:**
- Purpose: LINQ / EF Core specification backend producing `Expression<Func<TModel, bool>>` trees.
- Contains: `SpecificationBase.cs`, `ISpecification.cs`, `LinqSpecificationConfiguration.cs`, `LinqFilterHandlerCollection.cs`, `ServiceRegistrationExtensions.cs`, `SpecificationCompositionExtensions.cs`, plus `Handlers/` and `Pipeline/`.
- Key files: `XSpecification.Linq/SpecificationBase.cs`, `XSpecification.Linq/ServiceRegistrationExtensions.cs`, `XSpecification.Linq/Handlers/ExpressionExtensions.cs`.

**`XSpecification.Linq/Handlers/`:**
- Purpose: Built-in LINQ filter handlers implementing `XSpecification.Linq.Handlers.IFilterHandler`.
- Contains: `IFilterHandler.cs`, `ConstantFilterHandler.cs`, `EnumerableFilterHandler.cs`, `NullableFilterHandler.cs`, `BoolFilterHandler.cs`, `ListFilterHandler.cs`, `StringFilterHandler.cs`, `RangeFilterHandler.cs`, `ExpressionExtensions.cs`.
- Key files: `XSpecification.Linq/Handlers/IFilterHandler.cs`, `XSpecification.Linq/Handlers/NullableFilterHandler.cs`, `XSpecification.Linq/Handlers/StringFilterHandler.cs`.

**`XSpecification.Linq/Pipeline/`:**
- Purpose: LINQ-specific pipeline and per-property context.
- Contains: `IFilterHandlerPipeline.cs`, `FilterHandlerPipeline.cs`, `LinqFilterContext.cs`.
- Key files: `XSpecification.Linq/Pipeline/FilterHandlerPipeline.cs`, `XSpecification.Linq/Pipeline/LinqFilterContext.cs`.

**`XSpecification.Elasticsearch/`:**
- Purpose: Elasticsearch 9.x specification backend producing `Elastic.Clients.Elasticsearch.QueryDsl.Query` trees.
- Contains: `SpecificationBase.cs`, `ISpecification.cs`, `ElasticSpecificationConfiguration.cs`, `ElasticFieldOptions.cs`, `ElasticFilterHandlerCollection.cs`, `ServiceRegistrationExtensions.cs`, `SpecificationCompositionExtensions.cs`, `QueryHelpers.cs`, `ExpressionMemberVisitor.cs`, `FieldValueConverter.cs`, plus `Handlers/` and `Pipeline/`.
- Key files: `XSpecification.Elasticsearch/SpecificationBase.cs`, `XSpecification.Elasticsearch/SpecificationCompositionExtensions.cs`, `XSpecification.Elasticsearch/QueryHelpers.cs`, `XSpecification.Elasticsearch/FieldValueConverter.cs`.

**`XSpecification.Elasticsearch/Handlers/`:**
- Purpose: Built-in Elasticsearch filter handlers implementing `XSpecification.Elasticsearch.Handlers.IFilterHandler`.
- Contains: `IFilterHandler.cs`, `ConstantFilterHandler.cs`, `EnumerableFilterHandler.cs`, `NullableFilterHandler.cs`, `BoolFilterHandler.cs`, `ListFilterHandler.cs`, `StringFilterHandler.cs`, `RangeFilterHandler.cs`.
- Key files: `XSpecification.Elasticsearch/Handlers/IFilterHandler.cs`, `XSpecification.Elasticsearch/Handlers/NullableFilterHandler.cs`, `XSpecification.Elasticsearch/Handlers/StringFilterHandler.cs`.

**`XSpecification.Elasticsearch/Pipeline/`:**
- Purpose: Elasticsearch-specific pipeline and `QueryContext` clause accumulator.
- Contains: `IFilterHandlerPipeline.cs`, `FilterHandlerPipeline.cs`, `QueryContext.cs`.
- Key files: `XSpecification.Elasticsearch/Pipeline/FilterHandlerPipeline.cs`, `XSpecification.Elasticsearch/Pipeline/QueryContext.cs`.

**`XSpecification.Core.Tests/`, `XSpecification.Linq.Tests/`, `XSpecification.Elastic.Tests/`:**
- Purpose: NUnit 4 test suites targeting `net8.0;net10.0`, each with a local `Directory.Build.props` suppressing `CA1707` (underscores in test method names).
- Contains: Unit tests, edge-case handler tests, DI registration/validation tests, EF Core SQLite execution tests (`XSpecification.Linq.Tests/TestContext.cs`), cross-backend DI coexistence tests (`XSpecification.Elastic.Tests/CrossBackendDiTests.cs`), and test specs under `Specs/`.
- Key files: `XSpecification.Core.Tests/SpecificationBaseTests.cs`, `XSpecification.Linq.Tests/LinqBehaviorTests.cs`, `XSpecification.Elastic.Tests/ElasticBehaviorTests.cs`.

**`XSpecification.Benchmarks/`:**
- Purpose: BenchmarkDotNet suite measuring expression/query creation latency and memory allocation.
- Contains: `Program.cs`, `Benchmarks/LinqBenchmarks.cs`, `Benchmarks/ElasticBenchmarks.cs`, `Models/BenchModel.cs`, `Specs/BenchLinqSmallSpec.cs`, `Specs/BenchElasticSpecs.cs`.
- Key files: `XSpecification.Benchmarks/Program.cs`, `XSpecification.Benchmarks/Benchmarks/LinqBenchmarks.cs`, `XSpecification.Benchmarks/Benchmarks/ElasticBenchmarks.cs`.

**`docs/`:**
- Purpose: User-facing MkDocs documentation plus internal design specs/plans under `docs/superpowers/`.
- Contains: `index.md`, `getting-started.md`, `performance.md`, `concepts/*.md`, `backends/*.md`, `superpowers/specs/*.md`, `superpowers/plans/*.md`.
- Key files: `docs/index.md`, `docs/concepts/pipeline.md`, `docs/backends/elasticsearch.md`, `docs/backends/linq.md`.

## Key File Locations

**Entry Points:**
- `XSpecification.Linq/ServiceRegistrationExtensions.cs`: LINQ DI registration (`AddLinqSpecification`) and startup validation (`ValidateSpecifications`).
- `XSpecification.Elasticsearch/ServiceRegistrationExtensions.cs`: Elasticsearch DI registration (`AddElasticSpecification`) and startup validation (`ValidateSpecifications`).
- `XSpecification.Benchmarks/Program.cs`: BenchmarkDotNet CLI entry point.

**Configuration:**
- `XSpecification.slnx`: Solution project manifest.
- `Directory.Build.props`: Solution-wide compiler, analyzer (`AnalysisMode=AllEnabledByDefault`, `TreatWarningsAsErrors=true`, Roslynator), SourceLink, and NuGet metadata settings.
- `Directory.Packages.props`: Central package versions for all 7 projects.
- `global.json`: .NET SDK version specification.
- `.editorconfig`: C# code style and analyzer severity rules.

**Core Logic:**
- `XSpecification.Core/SpecificationBase.cs`: Reflection discovery, mapping registration, generic dispatch caching, and unhandled-property enforcement.
- `XSpecification.Core/Pipeline/FilterHandlerPipelineBase.cs`: Thread-safe lazy Chain-of-Responsibility pipeline.
- `XSpecification.Core/ReflectionHelper.cs`: Member extraction and filter-to-model compatibility validation.
- `XSpecification.Core/ParameterVisitor.cs`: Parameter-rebinding expression combinator (`AndAlso`/`OrElse`/`Merge`).
- `XSpecification.Linq/SpecificationBase.cs`: LINQ expression generation and combining.
- `XSpecification.Elasticsearch/SpecificationBase.cs`: Elasticsearch query generation, field naming, and `ConfigureField` metadata.
- `XSpecification.Elasticsearch/SpecificationCompositionExtensions.cs`: Flat `BoolQuery` `CombineAnd`/`CombineOr` and `And`/`Or` spec composition.

**Testing:**
- `XSpecification.Core.Tests/`: Core engine, filter primitive, and pipeline unit tests.
- `XSpecification.Linq.Tests/`: LINQ handler, EF Core SQLite, and DI registration tests.
- `XSpecification.Elastic.Tests/`: Elasticsearch handler, QueryDSL serialization, and cross-backend DI tests.

## Naming Conventions

**Files:**
- One public type per file, matching the C# type name in `PascalCase.cs` (e.g., `StringFilterHandler.cs`, `FilterHandlerPipelineBase.cs`).
- Interfaces prefixed with `I`: `IFilter.cs`, `IFilterHandler.cs`, `ISpecification.cs`, `IRegistrationConfigurator.cs`.
- Filter handlers suffixed with `FilterHandler.cs`: `BoolFilterHandler.cs`, `RangeFilterHandler.cs`.
- Configuration classes suffixed with `SpecificationConfiguration.cs`: `SpecificationConfiguration.cs`, `LinqSpecificationConfiguration.cs`, `ElasticSpecificationConfiguration.cs`.
- Test classes suffixed with `Tests.cs`: `StringFilterTests.cs`, `ElasticBehaviorTests.cs`, `PipelineHandlerTests.cs`.
- Test specifications placed under `Specs/` and suffixed with `Spec.cs`: `LinqTestSpec.cs`, `ElasticTestSpec.cs`.

**Directories:**
- Projects use dot-separated `XSpecification.<Area>` naming (`XSpecification.Core`, `XSpecification.Linq`, `XSpecification.Elasticsearch`, `XSpecification.Benchmarks`).
- Test projects mirror their target library with `.Tests` suffix (`XSpecification.Core.Tests`, `XSpecification.Linq.Tests`, `XSpecification.Elastic.Tests`).
- Sub-namespaces map 1:1 to PascalCase subdirectories (`Handlers/`, `Pipeline/`, `Specs/`, `Benchmarks/`, `Models/`).

## Where to Add New Code

**New Filter Primitive (e.g., `GeoFilter`, `RegexFilter`):**
- Core DTO & interface: `XSpecification.Core/<Name>Filter.cs` (inherit `NullableFilterBase` if null checks apply; implement `IFilter` / `I<Name>Filter`).
- Type compatibility check: Add a `case` branch in `ReflectionHelper.CheckModelCompatibility` (`XSpecification.Core/ReflectionHelper.cs`).
- LINQ handler: `XSpecification.Linq/Handlers/<Name>FilterHandler.cs` and register in `XSpecification.Linq/ServiceRegistrationExtensions.cs`.
- Elasticsearch handler: `XSpecification.Elasticsearch/Handlers/<Name>FilterHandler.cs` and register in `XSpecification.Elasticsearch/ServiceRegistrationExtensions.cs`.
- Tests: Add primitive unit tests in `XSpecification.Core.Tests/<Name>FilterTests.cs`, LINQ behavior tests in `XSpecification.Linq.Tests/`, and Elasticsearch query tests in `XSpecification.Elastic.Tests/`.

**New Backend-Specific Feature / Configuration Option:**
- LINQ configuration: `XSpecification.Linq/LinqSpecificationConfiguration.cs` and `XSpecification.Linq/SpecificationBase.cs`.
- Elasticsearch configuration: `XSpecification.Elasticsearch/ElasticSpecificationConfiguration.cs`, `XSpecification.Elasticsearch/ElasticFieldOptions.cs`, and `XSpecification.Elasticsearch/SpecificationBase.cs`.

**New Specification Helper / Composition Method:**
- Core (shared across backends): `XSpecification.Core/SpecificationBase.cs`.
- LINQ-only composition: `XSpecification.Linq/SpecificationCompositionExtensions.cs`.
- Elasticsearch-only composition: `XSpecification.Elasticsearch/SpecificationCompositionExtensions.cs`.

**New Shared Utility:**
- Expression utilities: `XSpecification.Core/ParameterVisitor.cs` or `XSpecification.Linq/Handlers/ExpressionExtensions.cs`.
- Reflection utilities: `XSpecification.Core/ReflectionHelper.cs`.
- Elasticsearch field/value utilities: `XSpecification.Elasticsearch/QueryHelpers.cs` or `XSpecification.Elasticsearch/FieldValueConverter.cs`.

**New Benchmark:**
- Implementation: `XSpecification.Benchmarks/Benchmarks/<Area>Benchmarks.cs` with supporting specs in `XSpecification.Benchmarks/Specs/`.

## Special Directories

**`.github/workflows/`:**
- Purpose: CI build/test (`dotnet.yml`), security analysis (`codeql-analysis.yml`), and NuGet release automation (`release.yml`).
- Generated: No
- Committed: Yes

**`docs/superpowers/`:**
- Purpose: Historical design specs (`specs/`) and implementation plans (`plans/`) for major features and refactors.
- Generated: No
- Committed: Yes

**`bin/` and `obj/` (inside each project):**
- Purpose: MSBuild compilation outputs, NuGet restore assets, and `.nuspec` artifacts.
- Generated: Yes
- Committed: No (gitignored)

**`.agents/` and `.planning/`:**
- Purpose: Local GSD tooling/skills and planning metadata (not part of the shipped .NET solution).
- Generated: Yes / tooling-managed
- Committed: Tooling-dependent (excluded from NuGet packages and solution build)

---

*Structure analysis: 2026-12-14*

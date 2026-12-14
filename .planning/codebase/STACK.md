---
last_mapped_commit: 79e6de614388894212d61ab03e156abaf737a436
last_mapped_at: 2026-12-14
---
# Technology Stack

**Analysis Date:** 2026-12-14

## Languages

**Primary:**
- C# (`LangVersion=latest`, targeting .NET 8.0 and .NET 10.0) - All library projects (`XSpecification.Core/`, `XSpecification.Linq/`, `XSpecification.Elasticsearch/`), test suites (`XSpecification.Core.Tests/`, `XSpecification.Linq.Tests/`, `XSpecification.Elastic.Tests/`), and benchmarks (`XSpecification.Benchmarks/`). Nullable reference types (`<Nullable>enable</Nullable>`) are enabled across every project; `<ImplicitUsings>enable</ImplicitUsings>` is enabled in library, core test, and benchmark projects.

**Secondary:**
- XML / MSBuild - Solution and build configuration (`XSpecification.slnx`, `Directory.Build.props`, `Directory.Packages.props`, `*.csproj`).
- YAML - GitHub Actions CI/CD workflows (`.github/workflows/dotnet.yml`, `.github/workflows/release.yml`, `.github/workflows/codeql-analysis.yml`), Dependabot (`.github/dependabot.yml`), and MkDocs documentation config (`mkdocs.yml`).
- Markdown - User and developer documentation (`README.md`, `MIGRATION.md`, `CHANGELOG.md`, `CONTRIBUTING.md`, `docs/`).

## Runtime

**Environment:**
- .NET SDK `10.0.100` pinned via `global.json` (`rollForward: latestMajor`, `allowPrerelease: false`).
- Multi-targeted libraries and test suites: `net8.0` and `net10.0` (declared in `XSpecification.Core/XSpecification.Core.csproj`, `XSpecification.Linq/XSpecification.Linq.csproj`, `XSpecification.Elasticsearch/XSpecification.Elasticsearch.csproj`, and all three `*.Tests.csproj` files).
- Benchmarks executable (`XSpecification.Benchmarks/XSpecification.Benchmarks.csproj`) targets `net10.0` with `<ServerGarbageCollection>true</ServerGarbageCollection>` and `<ConcurrentGarbageCollection>true</ConcurrentGarbageCollection>`.
- Test projects set `<RollForward>LatestMajor</RollForward>` so `net8.0` test targets can execute on machines with only the .NET 10 runtime installed.

**Package Manager:**
- NuGet with Central Package Management (`<ManagePackageVersionsCentrally>true</ManagePackageVersionsCentrally>` and `<CentralPackageTransitivePinningEnabled>true</CentralPackageTransitivePinningEnabled>` in `Directory.Packages.props`).
- Lockfile: Missing (no `packages.lock.json` files committed; dependency versions are centrally pinned in `Directory.Packages.props`).

## Frameworks

**Core:**
- .NET Base Class Library (`System.Linq.Expressions`, `System.Reflection`, `System.Collections.Frozen`, `System.Text.Json`) - Expression tree construction, reflection-based filter property discovery, frozen handler dispatch tables, and JSON property naming resolution.
- `Microsoft.Extensions.DependencyInjection.Abstractions` `10.0.16` - DI registration contracts in `XSpecification.Core/XSpecification.Core.csproj`.
- `Microsoft.Extensions.Logging.Abstractions` `10.0.16` - Structured logging abstractions in `XSpecification.Linq/XSpecification.Linq.csproj` and `XSpecification.Elasticsearch/XSpecification.Elasticsearch.csproj`.
- `Microsoft.Extensions.Options` `10.0.16` - Legacy `IOptions<Options>` backward-compatibility registration in `XSpecification.Linq/ServiceRegistrationExtensions.cs` and `XSpecification.Elasticsearch/ServiceRegistrationExtensions.cs`.
- `Elastic.Clients.Elasticsearch` `9.6.1` - Official Elasticsearch 9.x client Query DSL types (`Query`, `BoolQuery`, `TermQuery`, `RangeQuery`, etc.) in `XSpecification.Elasticsearch/XSpecification.Elasticsearch.csproj`.

**Testing:**
- `NUnit` `4.6.1` + `NUnit3TestAdapter` `6.4.0` + `Microsoft.NET.Test.Sdk` `18.13.0` - Primary unit and behavior test runner across `XSpecification.Core.Tests/`, `XSpecification.Linq.Tests/`, and `XSpecification.Elastic.Tests/`.
- `FluentAssertions` `8.11.0` + `FluentAssertions.Analyzers` `0.34.1` - Assertion library and analyzer rules.
- `AutoFixture.NUnit4` `4.19.0` - Randomized test data generation in `XSpecification.Linq.Tests/` and `XSpecification.Elastic.Tests/`.
- `Microsoft.EntityFrameworkCore.Sqlite` `9.0.23` - In-memory SQLite EF Core provider used in `XSpecification.Linq.Tests/TestContext.cs` and `XSpecification.Linq.Tests/` to verify LINQ expression translation against a real relational query provider.
- `coverlet.collector` `10.1.1` - Cross-platform Cobertura code coverage collection.

**Build/Dev:**
- `Microsoft.SourceLink.GitHub` `11.0.101` - Reproducible builds, deterministic PDBs, and GitHub SourceLink embedding (applied to all projects via `Directory.Build.props`).
- `Roslynator.Analyzers` `5.1.0` - Static code analysis (applied to all projects via `Directory.Build.props`).
- Built-in .NET Analyzers (`<EnableNETAnalyzers>true</EnableNETAnalyzers>`, `<AnalysisMode>AllEnabledByDefault</AnalysisMode>`, `<EnforceCodeStyleInBuild>true</EnforceCodeStyleInBuild>`, `<TreatWarningsAsErrors>true</TreatWarningsAsErrors>` in `Directory.Build.props`).
- `BenchmarkDotNet` `0.15.8` - Microbenchmark suite in `XSpecification.Benchmarks/XSpecification.Benchmarks.csproj`.
- MkDocs with Material theme (`mkdocs.yml`) - Documentation site configuration for `docs/`.

## Key Dependencies

**Critical:**
- `Elastic.Clients.Elasticsearch` `9.6.1` - Provides the strongly-typed Query DSL model (`Elastic.Clients.Elasticsearch.QueryDsl.Query`) and JSON serializer (`RequestResponseSerializer`) used by `XSpecification.Elasticsearch/`.
- `Microsoft.Extensions.DependencyInjection.Abstractions` `10.0.16` - Powers `AddLinqSpecification` and `AddElasticSpecification` service registration and specification discovery.
- `Microsoft.Extensions.Logging.Abstractions` `10.0.16` - Pipeline diagnostics and handler execution logging in `XSpecification.Linq/Pipeline/FilterHandlerPipeline.cs` and `XSpecification.Elasticsearch/Pipeline/FilterHandlerPipeline.cs`.

**Infrastructure:**
- `Microsoft.Extensions.DependencyInjection` `10.0.16` - Concrete DI container used in tests and benchmarks.
- `Microsoft.Extensions.Logging`, `Microsoft.Extensions.Logging.Console`, `Microsoft.Extensions.Logging.Debug` `10.0.16` - Concrete logging providers for test and benchmark harnesses.
- `System.Text.Json` `10.0.16` - Pinned in `Directory.Packages.props` for JSON naming policies (`JsonNamingPolicy`, `JsonPropertyNameAttribute`) in `XSpecification.Elasticsearch/QueryHelpers.cs` and JSON assertion parsing in `XSpecification.Elastic.Tests/`.
- `Microsoft.Extensions.Options.ConfigurationExtensions` `10.0.16` - Pinned in `Directory.Packages.props` (not directly referenced by library `.csproj` files; `SpecificationConfiguration` replaces `IOptions<Options>`).

## Configuration

**Environment:**
- No `.env` or `appsettings.json` files are used. Libraries are configured purely in code via DI callbacks:
  - `AddLinqSpecification(cfg => ..., options => ...)` configuring `LinqSpecificationConfiguration` (`XSpecification.Linq/ServiceRegistrationExtensions.cs`).
  - `AddElasticSpecification(cfg => ..., options => ...)` configuring `ElasticSpecificationConfiguration` (`XSpecification.Elasticsearch/ServiceRegistrationExtensions.cs`).
  - Shared base configuration in `XSpecification.Core/SpecificationConfiguration.cs` (`DisablePropertyAutoHandling`) and legacy compatibility wrapper in `XSpecification.Core/Options.cs`.
- CI detects build environment via `GITHUB_ACTIONS` / `TF_BUILD` in `Directory.Build.props` to enable `<ContinuousIntegrationBuild>true</ContinuousIntegrationBuild>`.

**Build:**
- `XSpecification.slnx` - XML solution file listing all 7 projects and root solution files.
- `Directory.Build.props` - Global NuGet package metadata (Apache-2.0 license, README packing, symbol packages `.snupkg`), compiler/analyzer strictness (`TreatWarningsAsErrors`, curated `NoWarn` list), and SourceLink settings.
- `Directory.Packages.props` - Central NuGet version catalog.
- `global.json` - Pins .NET SDK `10.0.100`.
- `.editorconfig` - Formatting (4-space C#, 2-space XML/JSON, CRLF) and Roslyn code-style rules enforced at build time.
- `XSpecification.Core.Tests/Directory.Build.props`, `XSpecification.Linq.Tests/Directory.Build.props`, `XSpecification.Elastic.Tests/Directory.Build.props` - Suppress `CA1707` (underscores in test method names) in test assemblies.
- `XSpecification.sln.DotSettings` - JetBrains Rider / ReSharper team settings.

## Platform Requirements

**Development:**
- .NET 10 SDK (`10.0.100` or later major) and optionally .NET 8 runtime (test projects roll forward to .NET 10 if .NET 8 is absent).
- Cross-platform: builds and tests on Linux (`ubuntu-latest` in GitHub Actions), macOS, and Windows.
- Note on AOT/Trimming: `IsTrimmable` and `IsAotCompatible` are intentionally not enabled in `XSpecification.Core/XSpecification.Core.csproj` because runtime specification setup uses reflection (`MakeGenericMethod`, `GetProperties`); public APIs carry `[RequiresDynamicCode]` / `[RequiresUnreferencedCode]` annotations.

**Production:**
- Distributed as three NuGet packages on NuGet.org (with `.snupkg` symbol packages):
  - `XSpecification.Core` (`XSpecification.Core/XSpecification.Core.csproj`)
  - `XSpecification.Linq` (`XSpecification.Linq/XSpecification.Linq.csproj`)
  - `XSpecification.Elasticsearch` (`XSpecification.Elasticsearch/XSpecification.Elasticsearch.csproj`)
- Consumer target frameworks: `.NET 8.0` or `.NET 10.0` (and compatible higher TFMs).

---

*Stack analysis: 2026-12-14*

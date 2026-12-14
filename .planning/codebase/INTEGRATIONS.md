---
last_mapped_commit: 79e6de614388894212d61ab03e156abaf737a436
last_mapped_at: 2026-12-14
---
# External Integrations

**Analysis Date:** 2026-12-14

## APIs & External Services

**Search / Query DSL (Elasticsearch):**
- Elasticsearch 9.x Query DSL - `XSpecification.Elasticsearch` translates strongly-typed filter DTOs into `Elastic.Clients.Elasticsearch.QueryDsl.Query` trees that consumers pass to their own `ElasticsearchClient`.
  - SDK/Client: `Elastic.Clients.Elasticsearch` `9.6.1` (`XSpecification.Elasticsearch/XSpecification.Elasticsearch.csproj`).
  - Auth: Not applicable at the library layer. The library never opens network connections or manages Elasticsearch credentials; consumers execute the generated `Query` using their own configured `ElasticsearchClient`.
  - Offline Serialization Helper: `XSpecification.Elasticsearch/QueryHelpers.cs` lazily instantiates a single static `ElasticsearchClient(new ElasticsearchClientSettings(new Uri("http://localhost:9200")))` solely to access `RequestResponseSerializer.SerializeToString(self)` for `Query.ToPrettyString()`. No HTTP requests are sent.

**LINQ / ORM Query Providers:**
- Entity Framework Core (and any `IQueryable<T>` provider) - `XSpecification.Linq` compiles filter DTOs into `Expression<Func<TModel, bool>>` predicates compatible with EF Core SQL translation and in-memory LINQ-to-Objects.
  - SDK/Client: None in `XSpecification.Linq/XSpecification.Linq.csproj` (pure `System.Linq.Expressions`, zero ORM dependency).
  - Test Verification: `Microsoft.EntityFrameworkCore.Sqlite` `9.0.23` is used in `XSpecification.Linq.Tests/TestContext.cs` and `XSpecification.Linq.Tests/` against an in-memory SQLite database to verify real SQL translation.

## Data Storage

**Databases:**
- Production libraries: None directly — `XSpecification.Core`, `XSpecification.Linq`, and `XSpecification.Elasticsearch` are stateless query/expression builders with no database connections.
- Test database: In-memory SQLite via `Microsoft.Data.Sqlite` and `Microsoft.EntityFrameworkCore.Sqlite` `9.0.23` (`XSpecification.Linq.Tests/TestContext.cs`).
  - Connection: In-memory SQLite connection created per test fixture (no external DB server or connection string env var).
  - Client: Entity Framework Core `DbContext` (`TestContext`).

**File Storage:**
- Local filesystem only (build outputs, test TRX results, Cobertura coverage XML, and packed `.nupkg`/`.snupkg` artifacts).

**Caching:**
- In-process memory caches only (no Redis or external cache). Reflection metadata and compiled handler delegates are cached in process using `ConcurrentDictionary` / `FrozenDictionary` inside `XSpecification.Core/` and backend pipelines.

## Authentication & Identity

**Auth Provider:**
- None in library code.
- CI Release Publishing uses NuGet Trusted Publishing (OIDC) via `NuGet/login@v1` with `id-token: write` permission in `.github/workflows/release.yml`.

## Monitoring & Observability

**Error Tracking:**
- None (class library; exceptions propagate to caller, with startup validation via `ValidateSpecifications()` throwing `AggregateException` in `XSpecification.Linq/ServiceRegistrationExtensions.cs` and `XSpecification.Elasticsearch/ServiceRegistrationExtensions.cs`).

**Logs:**
- `Microsoft.Extensions.Logging.Abstractions` (`ILogger<T>`) injected into `FilterHandlerPipeline` in `XSpecification.Linq/Pipeline/FilterHandlerPipeline.cs` and `XSpecification.Elasticsearch/Pipeline/FilterHandlerPipeline.cs`.
- Consumers supply their own logging provider; tests use `Microsoft.Extensions.Logging.Console` and `Microsoft.Extensions.Logging.Debug`.

## CI/CD & Deployment

**Hosting:**
- Package Registry: NuGet.org (`https://api.nuget.org/v3/index.json`) for `.nupkg` and `.snupkg` releases.
- Source & Releases: GitHub (`https://github.com/xumix/XSpecification`), with GitHub Releases created automatically by `softprops/action-gh-release@v3` in `.github/workflows/release.yml`.
- Documentation: MkDocs Material configuration in `mkdocs.yml` (source in `docs/`; no automated Pages deploy workflow currently present in `.github/workflows/`).

**CI Pipeline:**
- GitHub Actions:
  - `.github/workflows/dotnet.yml` (`CI`) - Runs on push/PR to `master`/`main` on `ubuntu-latest` with .NET `8.0.x` and `10.0.x`: restores, builds (`Release`), runs tests with TRX logger and `XPlat Code Coverage`, uploads test/coverage artifacts, uploads coverage to Codecov (`codecov/codecov-action@v7`, `fail_ci_if_error: false`), and packs preview `.nupkg` artifacts on pushes to `master`.
  - `.github/workflows/release.yml` (`Release`) - Triggered on `v*` tags or manual `workflow_dispatch`: builds, tests, packs `.nupkg`/`.snupkg`, authenticates to NuGet.org via OIDC (`NuGet/login@v1`), pushes packages and symbols, and creates a GitHub Release with attached packages.
  - `.github/workflows/codeql-analysis.yml` (`CodeQL`) - Runs C# static security analysis on push/PR to `master`/`main` and weekly schedule (`cron: '39 12 * * 4'`).
- Dependency Automation:
  - `.github/dependabot.yml` - Weekly Dependabot updates for `nuget` (grouped into `microsoft-extensions`, `test-stack`, `analyzers`) and `github-actions`.

## Environment Configuration

**Required env vars:**
- Local development / library runtime: None required.
- CI/CD (`.github/workflows/release.yml`):
  - `NUGET_USER` (GitHub Actions secret) - NuGet.org username for OIDC Trusted Publishing via `NuGet/login@v1`.
  - `NUGET_API_KEY` (ephemeral output from `NuGet/login@v1`, not stored as a static secret).
- CI build determinism (`Directory.Build.props`):
  - `GITHUB_ACTIONS` or `TF_BUILD` - Automatically set by CI runners to enable `ContinuousIntegrationBuild`.

**Secrets location:**
- GitHub Actions repository secrets (for `NUGET_USER` in `.github/workflows/release.yml`). No secret files or `.env` files exist in the repository.

## Webhooks & Callbacks

**Incoming:**
- None.

**Outgoing:**
- None.

---

*Integration audit: 2026-12-14*

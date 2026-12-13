# Contributing to XSpecification

Thanks for your interest in contributing! This guide explains how to set up your environment, the conventions we follow, and the contribution workflow.

## Quick start

```powershell
# Clone
git clone https://github.com/xumix/XSpecification.git
cd XSpecification

# Restore + build (uses Central Package Management; SDK roll-forward picks up .NET 10+)
dotnet restore XSpecification.slnx
dotnet build XSpecification.slnx -c Release

# Run the full test suite
dotnet test XSpecification.slnx -c Release
```

> .NET SDK requirements come from [`global.json`](global.json). `rollForward: latestMajor` accepts `10.0.100` and newer SDK releases. `net8.0` and `net10.0` are targeted by the libraries and test projects; CI builds and tests against both runtimes.

## Repository layout

| Path | Purpose |
| --- | --- |
| `XSpecification.Core/` | Filter primitives (`StringFilter`, `RangeFilter<T>`, `ListFilter<T>`, `BoolFilter`, `NullableFilterBase`), abstract `SpecificationBase<,,>`, pipeline infrastructure. |
| `XSpecification.Linq/` | LINQ implementation that produces `Expression<Func<TModel, bool>>`. |
| `XSpecification.Elasticsearch/` | Elasticsearch (`Elastic.Clients.Elasticsearch` 9.x) implementation that produces `Query`. |
| `XSpecification.Linq.Tests/` | NUnit tests for core primitives, DI, and the LINQ backend (uses EF Core SQLite). |
| `XSpecification.Elastic.Tests/` | NUnit tests for the Elasticsearch backend (JSON DSL assertions) and cross-backend DI. |
| `XSpecification.Benchmarks/` | BenchmarkDotNet benchmarks for LINQ and Elasticsearch specification evaluation. |
| `Directory.Build.props` | Centralised compiler settings, analyzers, SourceLink, packaging metadata. |
| `Directory.Packages.props` | Centralised NuGet package versions. **Do not put `Version=` on `<PackageReference>` in csproj files.** |

## Coding conventions

- C# `LangVersion=latest`, nullable reference types **enabled** across all projects (including tests).
- Static analysis: `.NET Analyzers` (`AnalysisMode=AllEnabledByDefault`, `EnforceCodeStyleInBuild=true`) and `Roslynator.Analyzers`.
- The build is configured with `TreatWarningsAsErrors=true`. New warnings will fail the build.
- Intentional suppressions live in [`Directory.Build.props`](Directory.Build.props) under `<NoWarn>`; new contributions should not add to that list without explicit justification.
- Public API changes are documented in [`CHANGELOG.md`](CHANGELOG.md) (Keep a Changelog format).

## Adding or upgrading a NuGet package

1. Edit [`Directory.Packages.props`](Directory.Packages.props) — add a `<PackageVersion Include="..." Version="..." />` entry.
2. In the consuming `*.csproj`, add `<PackageReference Include="..." />` **without** a `Version=` attribute.

Dependabot ([`.github/dependabot.yml`](.github/dependabot.yml)) opens grouped PRs weekly for NuGet and GitHub Actions.

## Tests

- All non-trivial changes must include or update unit tests.
- Tests use NUnit + AutoFixture + FluentAssertions.
- Coverage is collected via `coverlet.collector` and uploaded by CI.

## Pull request workflow

1. Fork the repo (or create a branch in the upstream if you have access).
2. Open a PR against `master`. The [pull request template](.github/PULL_REQUEST_TEMPLATE.md) lists the required checklist.
3. CI must be green: build, test, CodeQL.
4. Update [`CHANGELOG.md`](CHANGELOG.md) under `## [Unreleased]` for any user-visible change.
5. Squash + merge once approved.

## Releasing

Releases are produced by [`.github/workflows/release.yml`](.github/workflows/release.yml) when a tag matching `v*` is pushed:

```powershell
git tag v2.0.0
git push origin v2.0.0
```

The workflow builds, tests, packs (`*.nupkg` + `*.snupkg`), pushes to NuGet.org and creates a GitHub Release with auto-generated notes. The NuGet API key lives in the `NUGET_API_KEY` repository secret.

## Reporting issues

Please include:

- Minimal repro (filter type + spec + expected vs actual expression / query).
- Target framework, package versions, EF Core / `Elastic.Clients.Elasticsearch` version (where relevant).
- Stack trace if any.

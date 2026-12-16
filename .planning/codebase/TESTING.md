---
last_mapped_commit: 79e6de614388894212d61ab03e156abaf737a436
last_mapped_at: 2026-12-14
---
# Testing Patterns

**Analysis Date:** 2026-12-14

## Test Framework

**Runner:**
- `NUnit` 4.6.1 with `NUnit3TestAdapter` 6.4.0 and `Microsoft.NET.Test.Sdk` 18.13.0 (versions pinned centrally in `Directory.Packages.props`).
- Targets both `net8.0` and `net10.0` (`<TargetFrameworks>net8.0;net10.0</TargetFrameworks>` with `<RollForward>LatestMajor</RollForward>`).
- Config: Per-project `Directory.Build.props` in each test project (`XSpecification.Core.Tests/Directory.Build.props`, `XSpecification.Linq.Tests/Directory.Build.props`, `XSpecification.Elastic.Tests/Directory.Build.props`) suppresses `CA1707` so test method names may contain underscores.

**Assertion Library:**
- `FluentAssertions` 8.11.0 with `FluentAssertions.Analyzers` 0.34.1 enforced at build time.
- Prefer FluentAssertions (`result.Should().Equal(...)`, `act.Should().Throw<...>()`) over raw NUnit `Assert.That(...)` (a few legacy tests in `XSpecification.Elastic.Tests/ElasticFilterConverterTests.cs` still use `Assert.That`).

**Run Commands:**
```bash
dotnet test XSpecification.slnx -c Release                                                      # Run all tests (net8.0 + net10.0)
dotnet test XSpecification.Core.Tests/XSpecification.Core.Tests.csproj                          # Run a single test project
dotnet test XSpecification.slnx --filter "FullyQualifiedName~LinqBehaviorTests"                 # Run filtered tests
dotnet watch test --project XSpecification.Core.Tests/XSpecification.Core.Tests.csproj          # Watch mode
dotnet test XSpecification.slnx -c Release --collect:"XPlat Code Coverage" --results-directory ./TestResults  # Coverage
```

## Test File Organization

**Location:**
- Separate test projects mirroring the three library projects:
  - `XSpecification.Core.Tests/` → tests `XSpecification.Core` (77 `[Test]` methods across 11 files)
  - `XSpecification.Linq.Tests/` → tests `XSpecification.Linq` + EF Core SQLite translation (51 `[Test]` methods across 8 files)
  - `XSpecification.Elastic.Tests/` → tests `XSpecification.Elasticsearch` + cross-backend DI (44 `[Test]` methods across 6 files)
- `XSpecification.Benchmarks/` is a separate `BenchmarkDotNet` project for performance benchmarks (not run during `dotnet test`).

**Naming:**
- Test files end with `Tests.cs`: `StringFilterTests.cs`, `LinqBehaviorTests.cs`, `ElasticBehaviorTests.cs`, `HandlerUnitTests.cs`, `CrossBackendDiTests.cs`.
- Test methods use `Subject_Scenario_ExpectedOutcome` or `Feature_Behavior_Description` with underscores (enabled by `CA1707` suppression):
  - `Constructor_ThrowsOnNullArguments`
  - `ConstantFilter_Matches_Int_String_Bool_DateTime_And_NoOp_NullOrEmpty`
  - `Empty_Filter_Produces_MatchAll`

**Structure:**
```
XSpecification.Core.Tests/
├── Directory.Build.props                # Suppresses CA1707
├── XSpecification.Core.Tests.csproj
├── *FilterTests.cs                      # Unit tests per filter primitive
├── SpecificationBaseTests.cs
├── ReflectionHelperTests.cs
├── ParameterVisitorTests.cs
├── OptionsTests.cs
└── Pipeline/                            # Mirrors XSpecification.Core/Pipeline/
    ├── FilterHandlerCollectionTests.cs
    ├── FilterHandlerPipelineBaseTests.cs
    └── RegistrationConfiguratorTests.cs

XSpecification.Linq.Tests/
├── Directory.Build.props
├── XSpecification.Linq.Tests.csproj
├── LinqBehaviorTests.cs                 # Behavioral + dual LINQ-to-Objects / EF Core SQLite tests
├── HandlerUnitTests.cs                  # Direct unit tests for handlers and ExpressionExtensions
├── PipelineHandlerTests.cs              # Custom handler ordering & concurrency
├── CoreSpecificationTests.cs
├── CoreFilterPrimitivesTests.cs
├── NewFiltersTests.cs
├── ServiceRegistrationAndValidationTests.cs
├── LinqFilterConverterTests.cs          # AutoFixture fuzz / smoke tests
├── TestContext.cs                       # EF Core DbContext for smoke tests
├── LinqTestModel.cs / LinqTestFilter.cs # Shared test models/filters
└── Specs/                               # Shared test specifications (LinqTestSpec, etc.)

XSpecification.Elastic.Tests/
├── Directory.Build.props
├── XSpecification.Elastic.Tests.csproj
├── ElasticBehaviorTests.cs              # Comprehensive JSON DSL behavioral assertions
├── HandlerEdgeCasesTests.cs             # Handler null/boundary edge cases
├── QueryHelpersAndRegistrationTests.cs  # Field path resolution & DI registration
├── PipelineHandlerTests.cs              # Custom handler ordering & concurrency
├── CrossBackendDiTests.cs               # LINQ + Elasticsearch coexistence in one ServiceCollection
├── ElasticFilterConverterTests.cs       # AutoFixture fuzz / smoke tests
└── Specs/                               # Shared test specifications
```

## Test Structure

**Suite Organization:**
Mark every test class with `[TestFixture]` and every test method with `[Test]`. Do not use `[TestCase]` unless necessary; the codebase favors self-contained `[Test]` methods with grouped assertions and helper methods.

Example (`XSpecification.Core.Tests/StringFilterTests.cs`):
```csharp
using FluentAssertions;

using NUnit.Framework;

namespace XSpecification.Core.Tests;

[TestFixture]
public class StringFilterTests
{
    [Test]
    public void Reset_ClearsAllProperties()
    {
        var filter = new StringFilter("hello")
        {
            Contains = true,
            StartsWith = true,
            EndsWith = true,
            IsInverted = true,
            IsNull = true,
        };

        filter.Reset();

        filter.Value.Should().BeNull();
        filter.Contains.Should().BeFalse();
        filter.HasValue().Should().BeFalse();
    }
}
```

**Patterns:**
- **Setup & Teardown:**
  - For lightweight or per-test DI configurations, build and dispose a `ServiceProvider` inside each test via a local `BuildProvider(...)` helper with `using var provider = BuildProvider(...);` (see `XSpecification.Elastic.Tests/ElasticBehaviorTests.cs:1231`, `XSpecification.Linq.Tests/PipelineHandlerTests.cs:25`).
  - For heavier fixtures (e.g., in-memory SQLite `DbContext` seeded once), use `[OneTimeSetUp]` and `[OneTimeTearDown]` and always dispose `_dbContext`, `_provider`, and `_connection` (`XSpecification.Linq.Tests/LinqBehaviorTests.cs:142-176`).
- **Dual-Engine LINQ Assertions:**
  - In `XSpecification.Linq.Tests/LinqBehaviorTests.cs:427-458`, validate every generated expression against BOTH in-memory LINQ-to-Objects AND EF Core SQLite, and verify no `InvocationExpression` nodes exist (which break EF Core translation):
    ```csharp
    private void AssertMatches(BehaviorFilter filter, int[] expectedIds)
    {
        var expression = _spec.CreateFilterExpression(filter);
        AssertNoInvocationNodes(expression);
        AssertExpressionMatches(expression, expectedIds);
    }

    private void AssertExpressionMatches(Expression<Func<BehaviorModel, bool>> expression, int[] expectedIds)
    {
        var inMemoryIds = SeedRows.AsQueryable()
            .Where(expression).Select(m => m.Id).OrderBy(id => id).ToArray();
        var sqliteIds = _dbContext.Models.AsNoTracking()
            .Where(expression).Select(m => m.Id).OrderBy(id => id).ToArray();

        inMemoryIds.Should().Equal(expectedIds);
        sqliteIds.Should().Equal(expectedIds);
    }
    ```
- **Elasticsearch JSON DSL Assertions:**
  - In `XSpecification.Elastic.Tests/ElasticBehaviorTests.cs:1241-1256`, serialize `Query` via `query.ToPrettyString()` and parse with `System.Text.Json.Nodes.JsonNode.Parse(...)` to assert exact Elasticsearch 9.x query JSON structure without requiring a live cluster:
    ```csharp
    private static JsonObject ParseQuery(Query query)
    {
        var node = JsonNode.Parse(query.ToPrettyString());
        return node!.AsObject();
    }
    ```

## Mocking

**Framework:** None (no Moq, NSubstitute, or FakeItEasy).

**Patterns:**
- Use `NullLogger<T>.Instance` (from `Microsoft.Extensions.Logging.Abstractions`) when instantiating handlers directly in unit tests (`XSpecification.Linq.Tests/HandlerUnitTests.cs:97`):
  ```csharp
  var handler = new StringFilterHandler(NullLogger<StringFilterHandler>.Instance);
  ```
- Use real `Microsoft.Extensions.DependencyInjection.ServiceCollection` containers wired with `AddLinqSpecification(...)` / `AddElasticSpecification(...)` and `AddLogging(c => c.AddDebug())`.
- Write small `private sealed class` stubs/fakes nested inside the test fixture for custom handlers, models, filters, and probe specifications (`XSpecification.Core.Tests/Pipeline/FilterHandlerPipelineBaseTests.cs:16-91`, `XSpecification.Linq.Tests/LinqBehaviorTests.cs:667-766`).

**What to Mock / Stub:**
- External loggers (`NullLogger<T>.Instance` or `AddDebug()`).
- Custom `IFilterHandler` implementations to test pipeline ordering, skipping, and short-circuiting.
- Minimal domain models/filters/specs tailored to the scenario under test.

**What NOT to Mock:**
- Do not mock `IServiceProvider`, `IFilterHandlerPipeline`, `DbContext`, or Elasticsearch `Query` serialization — test against real DI containers, real in-memory SQLite EF Core, and real `Elastic.Clients.Elasticsearch` serialization.

## Fixtures and Factories

**Test Data:**
- Prefer deterministic `private static readonly` seed arrays using C# collection expressions (`[...]`) for behavioral tests (`XSpecification.Linq.Tests/LinqBehaviorTests.cs:27-135`).
- For randomized fuzz/smoke tests, use `AutoFixture` (`AutoFixture.NUnit4` 4.19.0) with `OmitOnRecursionBehavior(2)` and `INullableFilter` customization (`XSpecification.Linq.Tests/LinqFilterConverterTests.cs:74-85`, `XSpecification.Elastic.Tests/ElasticFilterConverterTests.cs:67-79`):
  ```csharp
  var fixture = new Fixture();
  fixture.Behaviors.OfType<ThrowingRecursionBehavior>().ToList()
         .ForEach(b => fixture.Behaviors.Remove(b));
  fixture.Behaviors.Add(new OmitOnRecursionBehavior(2));
  fixture.Customize<INullableFilter>(c => c.With(f => f.IsNull, false).With(f => f.IsNotNull, false));

  var context = new SpecimenContext(fixture);
  var filter = context.Create<LinqTestFilter>();
  ```

**Location:**
- Keep scenario-specific models, filters, and specifications nested as `private sealed class` or `public sealed class` inside the test fixture file (`LinqBehaviorTests.cs`, `ElasticBehaviorTests.cs`, `CrossBackendDiTests.cs`).
- Place shared smoke-test specifications in `Specs/` folders (`XSpecification.Linq.Tests/Specs/`, `XSpecification.Elastic.Tests/Specs/`).

## Coverage

**Requirements:** No hard threshold enforced locally or in CI, though CI collects and uploads coverage on every push and PR.

**Collection & CI Integration:**
- `coverlet.collector` 10.1.1 is referenced in all three test projects.
- `.github/workflows/dotnet.yml` runs:
  ```bash
  dotnet test XSpecification.slnx -c Release --no-build --logger "trx;LogFileName=test-results.trx" --collect:"XPlat Code Coverage" --results-directory ./TestResults
  ```
- Cobertura XML reports (`./TestResults/**/coverage.cobertura.xml`) are uploaded as GitHub Actions artifacts and sent to Codecov (`fail_ci_if_error: false`).

## Test Types

**Unit Tests:**
- Core filter primitives, `ReflectionHelper`, `ParameterVisitor`, `SpecificationBase`, `FilterHandlerCollection`, `FilterHandlerPipelineBase`, `RegistrationConfigurator` (`XSpecification.Core.Tests/`).
- Direct handler edge cases and `ExpressionExtensions` (`XSpecification.Linq.Tests/HandlerUnitTests.cs`, `XSpecification.Elastic.Tests/HandlerEdgeCasesTests.cs`).

**Integration Tests:**
- Full DI container + pipeline + specification + EF Core SQLite query translation (`XSpecification.Linq.Tests/LinqBehaviorTests.cs`, `ServiceRegistrationAndValidationTests.cs`).
- Full DI container + pipeline + specification + Elasticsearch 9.x JSON DSL serialization (`XSpecification.Elastic.Tests/ElasticBehaviorTests.cs`, `QueryHelpersAndRegistrationTests.cs`).
- Cross-backend DI isolation ensuring LINQ and Elasticsearch backends coexist in the same `IServiceCollection` without configuration collisions (`XSpecification.Elastic.Tests/CrossBackendDiTests.cs`).

**E2E Tests:**
- Not used (no live Elasticsearch cluster or external database server required; all tests run fully in-process).

## Common Patterns

**Concurrency / Thread-Safety Testing:**
- Use `Barrier` + `Parallel.For` + `ConcurrentBag<Exception>` to stress-test lazy pipeline initialization and cached reflection dispatchers under simultaneous first-use (`XSpecification.Linq.Tests/LinqBehaviorTests.cs:370-393`, `XSpecification.Elastic.Tests/ElasticBehaviorTests.cs:550-565`):
  ```csharp
  const int threadCount = 32;
  using var barrier = new Barrier(threadCount);
  var exceptions = new ConcurrentBag<Exception>();
  var results = new int[threadCount][];

  Parallel.For(0, threadCount, index =>
  {
      try
      {
          barrier.SignalAndWait();
          var expr = spec.CreateFilterExpression(filter);
          results[index] = SeedRows.AsQueryable().Where(expr).Select(m => m.Id).OrderBy(id => id).ToArray();
      }
      catch (Exception ex)
      {
          exceptions.Add(ex);
      }
  });

  exceptions.Should().BeEmpty();
  ```
- Note: The library API is synchronous; there are currently no `async Task` test methods.

**Error Testing:**
- Capture the throwing call in a lambda `var act = () => ...;` and assert with FluentAssertions (`XSpecification.Elastic.Tests/CrossBackendDiTests.cs:47-55`):
  ```csharp
  var linqAct = () => linqSpec.CreateFilterExpression(filter);
  linqAct.Should().Throw<InvalidOperationException>()
      .Which.Message.Should().Contain(nameof(SharedFilter.Name));

  var linqValidateAct = () => XSpecification.Linq.ServiceRegistrationExtensions.ValidateSpecifications(provider);
  linqValidateAct.Should().Throw<AggregateException>()
      .Which.InnerExceptions.Should().ContainSingle()
      .Which.Should().BeOfType<InvalidOperationException>()
      .Which.Message.Should().Contain(nameof(SharedFilter.Name));
  ```

---

*Testing analysis: 2026-12-14*

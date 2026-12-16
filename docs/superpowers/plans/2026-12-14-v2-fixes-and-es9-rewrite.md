# XSpecification 2.0 Fixes & Elasticsearch 9.6.1 Rewrite Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Stabilize XSpecification 2.0 into three clean, well-tested NuGet packages (`XSpecification.Core`, `XSpecification.Linq`, `XSpecification.Elasticsearch`), removing unwired 2.0 stubs and `LinqKit`/`Linq.Expression.Optimizer`, fixing all core/pipeline bugs, and rewriting `XSpecification.Elasticsearch` directly on `Elastic.Clients.Elasticsearch 9.6.1`.

**Architecture:** Extract shared filter nullability (`NullableFilterBase`) and generic `OrGroup`/`AndGroup` into `XSpecification.Core`, enforce a single runtime-type-driven handler pipeline contract across both backends (`Constant`, `Enumerable`, `Nullable`, `Bool`, `List`, `String`, `Range`), replace `LinqKit` with `ParameterVisitor` in `XSpecification.Linq`, and build `XSpecification.Elasticsearch` natively on `Elastic.Clients.Elasticsearch.QueryDsl.Query` with `System.Text.Json` naming, fluent `ConfigureField`, active `DisableScoring`, and a flat `BoolQuery` combiner.

**Tech Stack:** .NET 8 / .NET 10 (`net8.0;net10.0`), C# latest, Central Package Management (`Directory.Packages.props`), `Elastic.Clients.Elasticsearch 9.6.1`, `Microsoft.Extensions.DependencyInjection` / `Logging` / `Options 10.0.16`, NUnit 4 + FluentAssertions 8 + EF Core SQLite 9.0.23, Roslynator + .NET Analyzers (`TreatWarningsAsErrors=true`).

**Spec:** [docs/superpowers/specs/2026-12-14-v2-fixes-and-es9-rewrite-design.md](../specs/2026-12-14-v2-fixes-and-es9-rewrite-design.md)

## Global Constraints

- Multi-target `net8.0;net10.0` for all library and test projects; `Nullable=enable` (including test projects — remove all `#nullable disable`); `TreatWarningsAsErrors=true`.
- Central Package Management (`Directory.Packages.props`): no `Version=` attributes in any `.csproj`.
- Exactly 3 production packages: `XSpecification.Core`, `XSpecification.Linq`, `XSpecification.Elasticsearch` (`PackageId=XSpecification.Elasticsearch`, no `.Nest`, no `CopyProjectReferencesToPackage`).
- Removed projects/packages: `XSpecification.Elasticsearch.Abstractions`, `XSpecification.Elasticsearch.V8`, `XSpecification.SourceGenerator`, `LinqKit.Core`, `Linq.Expression.Optimizer`, `NEST`, `Elasticsearch.Net`, `Newtonsoft.Json`, `Microsoft.CodeAnalysis.*`, `StyleCop.Analyzers`, `NSubstitute`.
- Keep `[Obsolete]` `XSpecification.Core.Options`, `[Obsolete]` `IOptions<Options>` constructors on both `SpecificationBase`s (resolvable via DI), `[Obsolete]` `ExpressionExtensions.CreateClousre`, and unchanged `IRegistrationConfigurator<out TFilterCollection>` arity.
- Strict `DisablePropertyAutoHandling = true`: every filter property must be explicitly covered (`HandleField`/`IgnoreField`/`OrGroup`/`AndGroup`) or `CheckUnhandledProperties()` / `ValidateSpecifications()` throws `InvalidOperationException`.
- Elasticsearch 9.6.1: pure POCO models (no custom model attributes), `[JsonPropertyName]` + `virtual JsonNamingPolicy FieldNamingPolicy => JsonNamingPolicy.CamelCase`, fluent `ConfigureField(...)`, `ElasticSpecificationConfiguration.DisableScoring = true` default (`false` when `isFullText: true` unless explicitly overridden), `Boost` applied only when `!effectiveDisableScoring`, flat `BoolQuery`, escaped wildcards (`\`, `*`, `?`), and lazy `ToPrettyString()` guarded by `_logger.IsEnabled(LogLevel.Debug)`.

## Review Focus

- **Nullable model property conversions in LINQ & ES:** `BoolFilter` against `bool?`, `RangeFilter<int>` against `int?`, `ListFilter<int>` against `int?` (must not throw `InvalidCastException` or `Expression.Equal` type mismatch). Pinned in Task 4 & Task 6.
- **Custom `HandleField` interop with auto-handled fields:** transforming `bool` → `string` or `string` → `StringFilter` via `CreateExpressionFromFilterProperty`/`CreateQueryFromFilterProperty`, and mixing a raw custom `Query` (e.g., `TermQuery` or `BoolQuery { Should = [...] }`) with `DisableScoring = true` auto-handled fields in flat `CombineResults`. Pinned in Task 3, Task 4 & Task 5.
- **Concurrent first-time execution of singleton specs and pipelines:** parallel threads calling `CreateFilterExpression` / `CreateFilterQuery` on a cold singleton spec (exercises `volatile _unhandledPropertiesChecked`, dispatcher cache, `Lazy` pipeline, and static cached ES serializer). Pinned in Task 4 & Task 6.
- **Culture-invariant serialization & wildcard escaping in ES 9.6.1:** executing `FieldValueConverter` and `RangeFilterHandler` under `CultureInfo("ru-RU")` / `CultureInfo("de-DE")` for `decimal`, `double`, `DateTime`, `DateTimeOffset`, `DateOnly`, plus user input containing `a*b?c\d` in `StringFilterHandler`. Pinned in Task 5 & Task 6.
- **Mixed scored + non-scored `OrGroup` and empty-value `OrGroup`:** empty filter value returns `null` (so `CombineResults` yields `MatchAllQuery` / `_ => true`); all-non-scored `OrGroup` lands in `bool.filter`; `OrGroup` containing a `isFullText: true` field lands in `bool.must` with `minimum_should_match: 1`. Pinned in Task 4, Task 5 & Task 6.

---

## File Map

| Area | Create | Modify | Delete |
| --- | --- | --- | --- |
| Solution & Build | — | `XSpecification.slnx`, `Directory.Build.props`, `Directory.Packages.props`, `XSpecification.Linq/XSpecification.Linq.csproj`, `XSpecification.Elasticsearch/XSpecification.Elasticsearch.csproj`, `XSpecification.Linq.Tests/XSpecification.Linq.Tests.csproj`, `XSpecification.Elastic.Tests/XSpecification.Elastic.Tests.csproj` | `XSpecification.Elasticsearch.Abstractions/`, `XSpecification.Elasticsearch.V8/`, `XSpecification.SourceGenerator/`, `XSpecification.Elasticsearch/NestQueryBackend.cs`, `StyleCop.Analyzers.ruleset`, `stylecop.json` |
| Core | `XSpecification.Core/NullableFilterBase.cs` | `BoolFilter.cs`, `StringFilter.cs`, `ListFilter.cs`, `RangeFilter.cs`, `SpecificationConfiguration.cs`, `SpecificationBase.cs`, `ReflectionHelper.cs`, `Pipeline/RegistrationConfigurator.cs` | — |
| LINQ | `XSpecification.Linq/LinqSpecificationConfiguration.cs`, `XSpecification.Linq/Handlers/BoolFilterHandler.cs`, `XSpecification.Linq.Tests/CoreFilterPrimitivesTests.cs`, `XSpecification.Linq.Tests/LinqBehaviorTests.cs` | `LinqFilterContext.cs`, `SpecificationBase.cs`, `SpecificationCompositionExtensions.cs`, `ServiceRegistrationExtensions.cs`, `Handlers/{Constant,Enumerable,Nullable,List,String,Range}FilterHandler.cs`, `XSpecification.Linq.Tests/*` | `XSpecification.Linq/KnownExpressions.cs` |
| Elasticsearch | `XSpecification.Elasticsearch/ElasticSpecificationConfiguration.cs`, `ElasticFieldOptions.cs`, `FieldValueConverter.cs`, `Handlers/BoolFilterHandler.cs`, `XSpecification.Elastic.Tests/ElasticBehaviorTests.cs`, `XSpecification.Elastic.Tests/CrossBackendDiTests.cs` | `ISpecification.cs`, `SpecificationBase.cs`, `SpecificationCompositionExtensions.cs`, `ServiceRegistrationExtensions.cs`, `QueryHelpers.cs`, `ExpressionMemberVisitor.cs`, `Pipeline/QueryContext.cs`, `Handlers/{Constant,Enumerable,Nullable,List,String,Range}FilterHandler.cs`, `XSpecification.Elastic.Tests/*` | `XSpecification.Elasticsearch/NestQueryBackend.cs`, `XSpecification.Elastic.Tests/Specs/{LinqTestSpec,IncompatibleLinqTestSpec}.cs` (renamed to `Elastic*`) |
| Benchmarks & Docs | `docs/backends/elasticsearch.md` | `XSpecification.Benchmarks/**/*`, `README.md`, `MIGRATION.md`, `CHANGELOG.md`, `CONTRIBUTING.md`, `mkdocs.yml`, `docs/**/*` | `docs/backends/elasticsearch-nest.md`, `docs/backends/elasticsearch-v8.md`, `docs/source-generator.md` |

---

### Task 1: Solution Cleanup, StyleCop Removal & NuGet Packaging Fix

**Files:**
- Delete: `XSpecification.Elasticsearch.Abstractions/`, `XSpecification.Elasticsearch.V8/`, `XSpecification.SourceGenerator/`, `XSpecification.Elasticsearch/NestQueryBackend.cs`, `StyleCop.Analyzers.ruleset`, `stylecop.json`
- Modify: `XSpecification.slnx`, `Directory.Build.props`, `Directory.Packages.props`, `XSpecification.Linq/XSpecification.Linq.csproj`, `XSpecification.Elasticsearch/XSpecification.Elasticsearch.csproj`, `XSpecification.Linq.Tests/XSpecification.Linq.Tests.csproj`, `XSpecification.Elastic.Tests/XSpecification.Elastic.Tests.csproj`, `XSpecification.Elastic.Tests/ElasticFilterConverterTests.cs`

**Interfaces:**
- Consumes: current `2.0` branch state (commit `9b152b7`)
- Produces: clean buildable 5-project solution (`Core`, `Linq`, `Elasticsearch`, `Linq.Tests`, `Elastic.Tests`, `Benchmarks`), StyleCop removed, `CopyProjectReferencesToPackage` removed, `NSubstitute` removed

- [ ] **Step 1: Delete obsolete projects, `NestQueryBackend.cs`, and StyleCop config files**

Remove directories `XSpecification.Elasticsearch.Abstractions`, `XSpecification.Elasticsearch.V8`, `XSpecification.SourceGenerator`, and files `XSpecification.Elasticsearch/NestQueryBackend.cs`, `StyleCop.Analyzers.ruleset`, `stylecop.json`.

- [ ] **Step 2: Clean `XSpecification.slnx`, `Directory.Build.props`, `Directory.Packages.props`, and `.csproj` files**

  - `XSpecification.slnx`: remove `<Project>` entries for the 3 deleted projects and `<File>` entries for `StyleCop.Analyzers.ruleset` and `stylecop.json`.
  - `Directory.Build.props`: remove `<PackageReference Include="StyleCop.Analyzers" ... />`, the `<ItemGroup Label="StyleCop config">` block, and all `SA*` codes from `<NoWarn>` (keep `CS8618`, `CA1873`, `CA1852`, `CA1859`, `CA1860` until Task 7 so Tasks 1–6 stay green under `TreatWarningsAsErrors=true`).
  - `Directory.Packages.props`: remove `Microsoft.CodeAnalysis.Analyzers`, `Microsoft.CodeAnalysis.CSharp`, `StyleCop.Analyzers`, `NSubstitute`.
  - `XSpecification.Linq.Tests/XSpecification.Linq.Tests.csproj` and `XSpecification.Elastic.Tests/XSpecification.Elastic.Tests.csproj`: remove `<PackageReference Include="NSubstitute" />`.
  - `XSpecification.Linq/XSpecification.Linq.csproj` and `XSpecification.Elasticsearch/XSpecification.Elasticsearch.csproj`: remove `<TargetsForTfmSpecificContentInPackage>` and `<Target Name="CopyProjectReferencesToPackage">...</Target>`.
  - `XSpecification.Elastic.Tests/ElasticFilterConverterTests.cs`: replace `ElsaticTestFilter` → `ElasticTestFilter` and `IncompatibleElsaticTestFilter` → `IncompatibleElasticTestFilter`.

- [ ] **Step 3: Build and run tests to confirm clean baseline**

Run: `dotnet build XSpecification.slnx -c Release && dotnet test XSpecification.slnx -c Release --no-build`  
Expected: 0 warnings, 0 errors, all existing LINQ and Elastic tests pass on `net8.0` and `net10.0`.

- [ ] **Step 4: Commit**

```bash
git add -A
git commit -m "chore: remove unwired 2.0 stubs, StyleCop, NSubstitute, and broken NuGet copy target"
```

---

### Task 2: `XSpecification.Core` Filter Primitives (`NullableFilterBase`, `ListFilter<T>`, `RangeFilter<T>`, `BoolFilter`, `StringFilter`)

**Files:**
- Create: `XSpecification.Core/NullableFilterBase.cs`
- Modify: `XSpecification.Core/BoolFilter.cs`, `XSpecification.Core/StringFilter.cs`, `XSpecification.Core/ListFilter.cs`, `XSpecification.Core/RangeFilter.cs`
- Test: `XSpecification.Linq.Tests/CoreFilterPrimitivesTests.cs` (Create)

**Interfaces:**
- Consumes: `XSpecification.Core.INullableFilter`, `IListFilter`, `IRangeFilter`
- Produces:
  - `public abstract class NullableFilterBase : INullableFilter` (`IsNull`, `IsNotNull`, `protected bool HasNullCheck`, `protected void ResetNullChecks()`)
  - `ListFilter<T> : NullableFilterBase, IListFilter, IReadOnlyCollection<T>` (deep `Clone()` preserving `IsInverted`, `Reset()` clearing `IsInverted`, `IListFilter.Values` setter accepting any `IEnumerable`, `IsEmpty() => Values == null`)
  - `RangeFilter<T> : NullableFilterBase, ICloneable, IRangeFilter` (`Clone()`/`Reset()`/`ToString()` including `IsExclusive`)
  - `BoolFilter : NullableFilterBase, ICloneable`, `StringFilter : NullableFilterBase, ICloneable`

- [ ] **Step 1: Write failing unit tests in `XSpecification.Linq.Tests/CoreFilterPrimitivesTests.cs`**

```csharp
using System.Collections;
using FluentAssertions;
using NUnit.Framework;
using XSpecification.Core;

namespace XSpecification.Linq.Tests;

[TestFixture]
public class CoreFilterPrimitivesTests
{
    [Test]
    public void ListFilter_Clone_DeepCopiesValues_And_PreservesIsInverted()
    {
        var original = new ListFilter<int>(1, 2) { IsInverted = true, IsNotNull = true };
        var clone = original.Clone();

        clone.IsInverted.Should().BeTrue();
        clone.IsNotNull.Should().BeTrue();
        clone.Values.Should().Equal(1, 2);

        clone.Add(3);
        original.Values.Should().Equal(1, 2);
    }

    [Test]
    public void ListFilter_Reset_ClearsIsInverted_NullFlags_And_Values()
    {
        var filter = new ListFilter<int>(1, 2) { IsInverted = true, IsNull = true };
        filter.Reset();

        filter.IsInverted.Should().BeFalse();
        filter.IsNull.Should().BeFalse();
        filter.IsNotNull.Should().BeFalse();
        filter.Values.Should().BeNull();
        filter.IsEmpty().Should().BeTrue();
        filter.HasValue().Should().BeFalse();
    }

    [Test]
    public void ListFilter_InterfaceValuesSetter_AcceptsArrays_And_UntypedEnumerable()
    {
        IListFilter filter = new ListFilter<int>();
        filter.Values = new[] { 10, 20 };
        ((ListFilter<int>)filter).Values.Should().Equal(10, 20);

        filter.Values = new ArrayList { 30, 40 };
        ((ListFilter<int>)filter).Values.Should().Equal(30, 40);

        filter.Values = null;
        filter.IsEmpty().Should().BeTrue();
    }

    [Test]
    public void ListFilter_Distinguishes_NullValues_From_ExplicitEmptyList()
    {
        var unset = new ListFilter<int>();
        unset.IsEmpty().Should().BeTrue();
        unset.HasValue().Should().BeFalse();

        var explicitEmpty = new ListFilter<int>(Array.Empty<int>());
        explicitEmpty.IsEmpty().Should().BeFalse();
        explicitEmpty.Count.Should().Be(0);
        explicitEmpty.HasValue().Should().BeTrue();
    }

    [Test]
    public void RangeFilter_Clone_Reset_And_ToString_IncludeIsExclusive()
    {
        var original = new RangeFilter<int> { Start = 1, End = 10, IsExclusive = true, UseStartAsEquals = true, IsNotNull = true };
        var clone = (RangeFilter<int>)original.Clone();

        clone.IsExclusive.Should().BeTrue();
        clone.Start.Should().Be(1);
        clone.End.Should().Be(10);
        clone.UseStartAsEquals.Should().BeTrue();
        clone.IsNotNull.Should().BeTrue();
        original.ToString().Should().Contain("IsExclusive: True");

        original.Reset();
        original.IsExclusive.Should().BeFalse();
        original.Start.Should().BeNull();
        original.End.Should().BeNull();
        original.HasValue().Should().BeFalse();
    }

    [Test]
    public void AllNullableFilters_Inherit_NullableFilterBase_And_EnforceMutualExclusion()
    {
        INullableFilter[] filters = [new BoolFilter(), new StringFilter(), new ListFilter<int>(), new RangeFilter<int>()];
        foreach (var filter in filters)
        {
            filter.Should().BeAssignableTo<NullableFilterBase>();
            filter.IsNull = true;
            filter.IsNull.Should().BeTrue();
            filter.IsNotNull.Should().BeFalse();

            filter.IsNotNull = true;
            filter.IsNotNull.Should().BeTrue();
            filter.IsNull.Should().BeFalse();
        }
    }
}
```

- [ ] **Step 2: Run tests to verify they fail**

Run: `dotnet test XSpecification.Linq.Tests/XSpecification.Linq.Tests.csproj --filter FullyQualifiedName~CoreFilterPrimitivesTests`  
Expected: FAIL (missing `NullableFilterBase`, `ListFilter.Clone`/`Reset`/`Values` setter failures, `RangeFilter.Clone`/`Reset`/`ToString` failures).

- [ ] **Step 3: Create `XSpecification.Core/NullableFilterBase.cs` and update the 4 filter classes**

  - `XSpecification.Core/NullableFilterBase.cs`: `public abstract class NullableFilterBase : INullableFilter` with mutually exclusive `IsNull`/`IsNotNull`, `protected bool HasNullCheck => IsNull || IsNotNull;`, `protected void ResetNullChecks()`.
  - `XSpecification.Core/BoolFilter.cs`: inherit `NullableFilterBase`, remove duplicated `_isNull`/`_isNotNull` fields & properties, use `HasNullCheck` and `ResetNullChecks()`.
  - `XSpecification.Core/StringFilter.cs`: inherit `NullableFilterBase`, remove duplicated fields/properties.
  - `XSpecification.Core/ListFilter.cs`: inherit `NullableFilterBase`; in `Reset()` set `IsInverted = false`, `Values = null`, call `ResetNullChecks()`; in `Clone()` copy `IsInverted` and `Values = Values != null ? new List<T>(Values) : null`; in `IListFilter.Values` setter handle `null`, `IEnumerable<T>` (`.ToList()`), and non-generic `IEnumerable` (`.Cast<T>().ToList()`).
  - `XSpecification.Core/RangeFilter.cs`: inherit `NullableFilterBase`; include `IsExclusive` in `Clone()`, `Reset()`, and `ToString()`.

- [ ] **Step 4: Run tests to verify they pass**

Run: `dotnet test XSpecification.Linq.Tests/XSpecification.Linq.Tests.csproj --filter FullyQualifiedName~CoreFilterPrimitivesTests`  
Expected: PASS on both `net8.0` and `net10.0`.

- [ ] **Step 5: Commit**

```bash
git add XSpecification.Core/ XSpecification.Linq.Tests/CoreFilterPrimitivesTests.cs
git commit -m "fix(core): extract NullableFilterBase and fix Clone/Reset/Values in ListFilter and RangeFilter"
```

---

### Task 3: `XSpecification.Core` `SpecificationBase`, `SpecificationConfiguration`, `RegistrationConfigurator` & `ReflectionHelper`

**Files:**
- Modify: `XSpecification.Core/SpecificationConfiguration.cs`, `XSpecification.Core/SpecificationBase.cs`, `XSpecification.Core/ReflectionHelper.cs`, `XSpecification.Core/Pipeline/RegistrationConfigurator.cs`, `XSpecification.Linq/SpecificationBase.cs`, `XSpecification.Elasticsearch/SpecificationBase.cs`
- Test: `XSpecification.Linq.Tests/CoreSpecificationTests.cs` (Create)

**Interfaces:**
- Consumes: `XSpecification.Core.NullableFilterBase`, `ReflectionHelper.GetPropertyInfo`
- Produces:
  - `public class SpecificationConfiguration` (non-sealed)
  - `SpecificationBase<TModel, TFilter, TResult>`:
    - safe `FilterProperties` / `ModelProperties` (skip indexers, prefer most-derived property on `new` shadowing)
    - `ArgumentNullException.ThrowIfNull(filter)` in `CreateFilterResult`, `volatile bool _unhandledPropertiesChecked`
    - strict `disablePropertyAutoHandling == true` initializes `_unmatchedProps` with all `FilterProperties`
    - `protected abstract TResult CombineOr(IReadOnlyCollection<TResult> results)` and `protected virtual TResult CombineAnd(IReadOnlyCollection<TResult> results) => CombineResults(results)`
    - `protected void OrGroup<TFilterProp, TModelProp>(Expression<Func<TFilter, TFilterProp>> filterProp, params Expression<Func<TModel, TModelProp>>[] modelProps)`
    - `protected void AndGroup<TFilterProp, TModelProp>(Expression<Func<TFilter, TFilterProp>> filterProp, params Expression<Func<TModel, TModelProp>>[] modelProps)`
    - `protected static void CheckModelCompatibility(object sourceValue, Type modelPropertyType)` (or fixed `CheckTypeCompatibility` validating against target model property type, allowing transformed values from `HandleField` and plain `IEnumerable<T>` while still rejecting incompatible `ListFilter<int>` → `DateTime?`)
  - `RegistrationConfigurator<TSpec, TFilterCollection>`: keeps `IRegistrationConfigurator<out TFilterCollection>` unchanged; validates non-abstract class assignable to `TSpec` in `AddSpecifications` (throws `ArgumentException`); registers `TSpec` via `sp => sp.GetRequiredService(specification)`.

- [ ] **Step 1: Write failing tests in `XSpecification.Linq.Tests/CoreSpecificationTests.cs`**

Cover with explicit assertions:
  1. `DisablePropertyAutoHandling_True_Throws_When_NameMatchedProperty_IsNotExplicitlyHandled` (both `CreateFilterExpression` and `ValidateSpecifications()` throw with the unmapped property name).
  2. `DisablePropertyAutoHandling_True_Succeeds_When_AllProperties_HandledOrIgnored` (only handled property filters; ignored property skipped).
  3. `Model_WithIndexer_And_ShadowedProperty_DoesNotThrow_TypeInitializationException` (model with `public string this[int i] => ...;` and derived model with `public new string Name { get; set; }` works cleanly).
  4. `OrGroup_And_AndGroup_AcceptDifferentFilterAndModelTypes` (`StringFilter` → `string` properties and `RangeFilter<int>` → `int` properties compile and filter accurately; empty `StringFilter` returns `true` / matches all).
  5. `AddSpecification_WithInvalidType_ThrowsArgumentException_Immediately` (`cfg.AddSpecification<string>()` and abstract spec type throw `ArgumentException`).
  6. `ISpecification_ResolvesSameSingletonInstance_AsConcreteSpec` (`ReferenceEquals(sp.GetRequiredService<ISpecification>(), sp.GetRequiredService<ConcreteSpec>())` is `true`).
  7. `HandleField_WithTransformedValue_And_UnaryExpressionModelProp_Succeeds` (`Conditional` (`bool`) transformed to `filter.Conditional.ToString()` against `m => m.Name`, and `HandleField(f => f.Id, m => (int?)m.Id)` with `UnaryExpression` do not throw NRE or false type mismatch).

- [ ] **Step 2: Run tests to verify they fail**

Run: `dotnet test XSpecification.Linq.Tests/XSpecification.Linq.Tests.csproj --filter FullyQualifiedName~CoreSpecificationTests`  
Expected: FAIL (compile error on `OrGroup<StringFilter, string>` or runtime failures on strict `DisablePropertyAutoHandling`, `AddSpecification<string>`, singleton reference equality, indexer model).

- [ ] **Step 3: Implement Core changes and minimal sync in `Linq`/`Elasticsearch` `SpecificationBase`**

  - `XSpecification.Core/SpecificationConfiguration.cs`: remove `sealed`, fix XML docs (class, not record).
  - `XSpecification.Core/ReflectionHelper.cs`: delete `CallGenericMethod`, `GetMethodInfo`, and unused `Enumerable.Contains` entry from `TypeMethods`.
  - `XSpecification.Core/SpecificationBase.cs`:
    - `FilterProperties`: `typeof(TFilter).GetProperties(BindingFlags.Public | BindingFlags.Instance).Where(p => p.GetIndexParameters().Length == 0 && p.CanRead).ToArray()`.
    - `ModelProperties`: group public instance non-indexer properties by `Name` and select the most-derived declaration (`DeclaringType` furthest down inheritance chain).
    - `_unhandledPropertiesChecked`: `private volatile bool _unhandledPropertiesChecked;`.
    - Constructor: when `disablePropertyAutoHandling == true`, `_unmatchedProps = FilterProperties.Select(p => p.Name).ToList()`; otherwise `.Where(f => !ModelProperties.ContainsKey(f)).ToList()`.
    - `CreateFilterResult`: `ArgumentNullException.ThrowIfNull(filter);`.
    - Add `protected virtual TResult CombineAnd(IReadOnlyCollection<TResult> results) => CombineResults(results);` and `protected abstract TResult CombineOr(IReadOnlyCollection<TResult> results);`.
    - Add `OrGroup<TFilterProp, TModelProp>` and `AndGroup<TFilterProp, TModelProp>` (validate non-null args, non-empty `modelProps`, no null items; return `default` when 0 non-null branch results, single item when 1, `CombineOr`/`CombineAnd` when >1).
    - Replace broken `GetPropertyFilterType` / `CheckTypeCompatibility` check: unwrap `var targetType = Nullable.GetUnderlyingType(modelPropertyType) ?? modelPropertyType;` and validate `sourceValue` against `targetType`:
      - `StringFilter` requires `modelType == typeof(string)`;
      - `BoolFilter` requires `modelType == typeof(bool)`;
      - `IRangeFilter rf` requires `rf.ElementType == modelType` (or `modelType.IsAssignableFrom(rf.ElementType)`);
      - `IListFilter lf` requires `modelType.IsAssignableFrom(lf.ElementType)`;
      - non-string `IEnumerable` (plain collections) requires element type assignable to `modelType` (or validated on cast);
      - other `IFilter` (custom user filters) skip strict check so custom handlers work freely;
      - plain non-`IFilter` scalar requires `modelType.IsAssignableFrom(sourceValue.GetType())`.
      (Note: keep `CheckTypeCompatibility` removed/replaced or delegate cleanly; `IncompatibleLinqTestSpec` with `ListFilter<int>` → `DateTime?` throws `InvalidOperationException` wrapped in `AggregateException` containing `"Incompatible"`.)
  - `XSpecification.Core/Pipeline/RegistrationConfigurator.cs`: in `AddSpecifications`, validate each `specType` is non-null, `specType.IsClass && !specType.IsAbstract && typeof(TSpec).IsAssignableFrom(specType)` else throw `ArgumentException`; in `Configure()`, register `_services.AddSingleton(specification); _services.AddSingleton(typeof(TSpec), sp => sp.GetRequiredService(specification));`.
  - `XSpecification.Linq/SpecificationBase.cs` & `XSpecification.Elasticsearch/SpecificationBase.cs`:
    - Remove their old 1-type-arg `OrGroup`/`AndGroup` methods (now inherited from Core).
    - Implement temporary/current `CombineOr` (will be upgraded in Tasks 4 & 5).
    - Replace `(modelProp.Body as MemberExpression)!.Member as PropertyInfo` with `ReflectionHelper.GetPropertyInfo(modelProp)`.
    - Replace `modelProp.Name` with `modelProp.Body` in `_logger.LogError(...)`.
    - Call the new compatibility check against `modelProperty.PropertyType`.

- [ ] **Step 4: Run full test suite to verify pass**

Run: `dotnet test XSpecification.slnx -c Release`  
Expected: PASS on all tests (`CoreSpecificationTests` + existing tests) for `net8.0` and `net10.0`.

- [ ] **Step 5: Commit**

```bash
git add XSpecification.Core/ XSpecification.Linq/SpecificationBase.cs XSpecification.Elasticsearch/SpecificationBase.cs XSpecification.Linq.Tests/CoreSpecificationTests.cs
git commit -m "fix(core): harden SpecificationBase, move OrGroup/AndGroup to Core, fix DI registration and strict auto-handling"
```

---

### Task 4: `XSpecification.Linq` — Drop `LinqKit`/`Optimizer`, Fix Handlers & Add `BoolFilterHandler`, Deterministic EF Core SQLite Tests

**Files:**
- Create: `XSpecification.Linq/LinqSpecificationConfiguration.cs`, `XSpecification.Linq/Handlers/BoolFilterHandler.cs`, `XSpecification.Linq.Tests/LinqBehaviorTests.cs`
- Delete: `XSpecification.Linq/KnownExpressions.cs`
- Modify: `XSpecification.Linq/XSpecification.Linq.csproj`, `Directory.Packages.props`, `XSpecification.Linq/Pipeline/LinqFilterContext.cs`, `XSpecification.Linq/SpecificationBase.cs`, `XSpecification.Linq/SpecificationCompositionExtensions.cs`, `XSpecification.Linq/ServiceRegistrationExtensions.cs`, `XSpecification.Linq/Handlers/{Constant,Enumerable,Nullable,List,String,Range}FilterHandler.cs`, `XSpecification.Benchmarks/Specs/BenchLinqSmallSpec.cs`, `XSpecification.Linq.Tests/{LinqFilterConverterTests,NewFiltersTests,PipelineHandlerTests,ParameterVisitorTests,TestContext,LinqTestFilter,LinqTestModel,IncompatibleLinqTestFilter,TestFilterHandler,TestFilterHandler2}.cs`, `XSpecification.Linq.Tests/Specs/{LinqTestSpec,IncompatibleLinqTestSpec,UnhandledLinqTestSpec}.cs`

**Interfaces:**
- Consumes: `XSpecification.Core.SpecificationBase`, `ParameterVisitor`, `NullableFilterBase`, `BoolFilter`, `SpecificationConfiguration`
- Produces:
  - `public sealed class LinqSpecificationConfiguration : SpecificationConfiguration`
  - `LinqFilterContext<TModel>` with `Expression<Func<TModel, bool>>? Expression { get; set; }`, `void And(Expression<Func<TModel, bool>>)`, `void Or(Expression<Func<TModel, bool>>)`
  - `XSpecification.Linq.SpecificationBase<TModel, TFilter>` accepting `LinqSpecificationConfiguration` (and `[Obsolete]` `IOptions<Options>`), no `CreateFilterExpressionAsync`, pure `ParameterVisitor` `CombineResults`/`CombineOr`
  - `AddLinqSpecification(..., Action<LinqSpecificationConfiguration>? configure = null)` registering `LinqSpecificationConfiguration`, `TryAddSingleton` for `IOptions<Options>`, and 7 handlers (`Constant`, `Enumerable`, `Nullable`, `Bool`, `List`, `String`, `Range`)
  - Zero references to `LinqKit.Core` or `Linq.Expression.Optimizer`

- [ ] **Step 1: Write failing deterministic EF Core SQLite & in-memory tests in `XSpecification.Linq.Tests/LinqBehaviorTests.cs`**

Seed a fixed deterministic dataset (6–8 rows with known IDs covering `null` vs non-null `NullableDate`, `NullableBool`, `NullableInt`, `Name` variants, boundary dates/ints) in SQLite in-memory DB + in-memory `AsQueryable()`, and assert **exact matching ID sets** (executed BOTH in-memory AND via `dbContext.Set<...>().Where(expr).ToList()` **without `.AsExpandable()`**) for:
  1. `ConstantFilterHandler`: `int?`, `string`, `bool`, `DateTime?` (and `null` / `""` = no-op).
  2. `EnumerableFilterHandler`: plain `int[]` and `List<string>` filter properties (verifying `ConstantFilterHandler` does NOT collide!).
  3. `BoolFilter`: unset (all rows), `true`, `false`, `IsNull` on `bool?` and on non-nullable `bool` (`AlwaysFalse`), `IsNotNull` on `bool?`, `Value = true` + `IsNotNull = true` on `bool?`.
  4. `ListFilter<T>`: values, `IsInverted = true`, `Values == null` (all rows), `Values = []` (0 rows), `Values = []` + `IsInverted = true` (all rows), `IsNull = true`, `IsNotNull = true` on nullable property AND on non-nullable `int` property (must return all rows, NOT 0 rows!), `IsNotNull = true` + `Values = [1, 2]` (both applied), `ListFilter<int>` on `int?` model property.
  5. `RangeFilter<T>`: inclusive `[start, end]`, `IsExclusive = true` (excludes boundaries), start-only, end-only, `UseStartAsEquals = true`, `UseStartAsEquals = true` with `Start = null` + `End = 5` (no crash), `Start` + `IsNotNull = true` on `DateTime?` (both applied), `RangeFilter<int>` on `int?` model property.
  6. `StringFilter`: exact, `Contains`, `StartsWith`, `EndsWith`, `IsInverted` on each, `IsNull`, `IsNotNull`, `Value = "abc"` + `IsNotNull = true`.
  7. `OrGroup<StringFilter, string>` and `AndGroup<RangeFilter<int>, int>` (including empty filter → matches all).
  8. `SpecificationCompositionExtensions.And` and `.Or` across **two distinct spec classes** executed directly on EF Core SQLite without `.AsExpandable()`.
  9. `[Obsolete]` `IOptions<Options>` constructor resolved cleanly through `AddLinqSpecification` DI (with `DisablePropertyAutoHandling` propagated).
  10. Concurrent first-time `CreateFilterExpression` across 32 threads on a fresh singleton spec (no exceptions, identical results).

- [ ] **Step 2: Remove `LinqKit.Core` & `Linq.Expression.Optimizer` and implement `XSpecification.Linq` changes**

  - Remove `LinqKit.Core` and `Linq.Expression.Optimizer` from `XSpecification.Linq/XSpecification.Linq.csproj` and `Directory.Packages.props`.
  - Delete `XSpecification.Linq/KnownExpressions.cs`.
  - Create `XSpecification.Linq/LinqSpecificationConfiguration.cs` (`public sealed class LinqSpecificationConfiguration : SpecificationConfiguration`).
  - Update `XSpecification.Linq/Pipeline/LinqFilterContext.cs` to `Expression<Func<TModel, bool>>? Expression { get; set; }` with `And(...)` / `Or(...)` using `ParameterVisitor.AndAlso` / `ParameterVisitor.OrElse`.
  - Update `XSpecification.Linq/SpecificationBase.cs`:
    - main ctor takes `LinqSpecificationConfiguration`; `[Obsolete]` ctor takes `IOptions<Options>` and maps `DisablePropertyAutoHandling` to `LinqSpecificationConfiguration`.
    - remove `CreateFilterExpressionAsync`.
    - `CombineResults`: 0 items → `static _ => true`; 1 item → single element; >1 → `Aggregate(ParameterVisitor.AndAlso)`.
    - `CombineOr`: `Aggregate(ParameterVisitor.OrElse)`.
  - Update `XSpecification.Linq/SpecificationCompositionExtensions.cs`: use `ParameterVisitor.AndAlso` and `ParameterVisitor.OrElse`.
  - Update `XSpecification.Linq/ServiceRegistrationExtensions.cs`:
    - `Action<LinqSpecificationConfiguration>? configure = null`, register `LinqSpecificationConfiguration` singleton.
    - `services.TryAddSingleton(Microsoft.Extensions.Options.Options.Create(new Options { DisablePropertyAutoHandling = configuration.DisablePropertyAutoHandling }));`.
    - register handlers in order: `ConstantFilterHandler`, `EnumerableFilterHandler`, `NullableFilterHandler`, `BoolFilterHandler`, `ListFilterHandler`, `StringFilterHandler`, `RangeFilterHandler`.
  - Update all LINQ handlers (`CanHandle` inspects `context.FilterPropertyValue`):
    - `ConstantFilterHandler`: `CanHandle` returns `context.FilterPropertyValue is not IFilter && (context.FilterPropertyValue is string || context.FilterPropertyValue is not IEnumerable)`; call `context.And(ret)`.
    - `EnumerableFilterHandler`: replace 1-entry `FrozenDictionary` with `private static readonly MethodInfo ContainsMethod = ...`; `CanHandle` returns `context.FilterPropertyValue is IEnumerable && context.FilterPropertyValue is not string && context.FilterPropertyValue is not IFilter`; handle empty enumerable (`Count == 0` → `static _ => false`); handle `Nullable<T>` model property cleanly when converting array elements (`ToArray` / element conversion); call `context.And(ret)`.
    - `NullableFilterHandler`: `CanHandle` returns `context.FilterPropertyValue is INullableFilter`; on `IsNull == true`: emit `m.Prop == null` (or `static _ => false` for non-nullable) via `context.And(ret)` and **do NOT call `next(context)`**; on `IsNotNull == true`: if `propertyType.IsNullable()` emit `m.Prop != null` via `context.And(ret)` and **always call `next(context)`**; otherwise call `next(context)`.
    - Create `XSpecification.Linq/Handlers/BoolFilterHandler.cs`: `CanHandle` returns `context.FilterPropertyValue is BoolFilter`; if `boolFilter.Value is bool boolValue`, build `Expression.Equal(propAccessor.Body, ExpressionExtensions.CreateClosure(boolValue, propAccessor.Body.Type))` via `ConstantFilterHandler.GetExpression` and `context.And(ret)`; always call `next(context)`.
    - `ListFilterHandler`: `CanHandle` returns `context.FilterPropertyValue is IListFilter`; if `value.IsEmpty()` return `null`; if `value.Cast<object>().Any()` is false (explicit empty list), return `value.IsInverted ? (Expression<Func<TModel, bool>>)(static _ => true) : (static _ => false)`; else delegate to `EnumerableFilterHandler.GetExpression<TModel>(context)` and invert if `value.IsInverted`.
    - `StringFilterHandler`: `CanHandle` returns `context.FilterPropertyValue is StringFilter`; if `filter.IsEmpty()` return `null`; remove dead `IsNull`/`IsNotNull` switch arms; keep `Contains`/`StartsWith`/`EndsWith`/equality + `IsInverted`.
    - `RangeFilterHandler`: `CanHandle` returns `context.FilterPropertyValue is IRangeFilter`; if `rangeFilter.Start == null && rangeFilter.End == null` return `null`; only enter `UseStartAsEquals` when `rangeFilter.UseStartAsEquals && rangeFilter.Start != null`; preserve `IsExclusive` (`GreaterThan`/`LessThan` vs `GreaterThanOrEqual`/`LessThanOrEqual`) and `Nullable<T>` conversion.
  - Update `XSpecification.Benchmarks/Specs/BenchLinqSmallSpec.cs` to `LinqSpecificationConfiguration`.
  - Update all files in `XSpecification.Linq.Tests`: remove `#nullable disable`, drop `LinqKit` usages (replace `PredicateBuilder.New<LinqTestModel>().And(...)` in `LinqTestSpec` with `ParameterVisitor.AndAlso`), update specs to `LinqSpecificationConfiguration`.

- [ ] **Step 3: Run build and tests to verify LINQ passes completely**

Run: `dotnet build XSpecification.slnx -c Release && dotnet test XSpecification.Linq.Tests/XSpecification.Linq.Tests.csproj -c Release --no-build`  
Expected: 0 warnings, 0 errors, all `XSpecification.Linq.Tests` (including `LinqBehaviorTests`, `CoreFilterPrimitivesTests`, `CoreSpecificationTests`, `PipelineHandlerTests`, `ParameterVisitorTests`, `NewFiltersTests`, `LinqFilterConverterTests`) pass on `net8.0` and `net10.0`.

- [ ] **Step 4: Commit**

```bash
git add Directory.Packages.props XSpecification.Linq/ XSpecification.Linq.Tests/ XSpecification.Benchmarks/Specs/BenchLinqSmallSpec.cs
git commit -m "feat(linq): drop LinqKit/Optimizer, add BoolFilterHandler, fix pipeline handlers and add EF Core behavior tests"
```

---

### Task 5: `XSpecification.Elasticsearch` Rewrite on `Elastic.Clients.Elasticsearch 9.6.1` — Core, Naming, Flat `BoolQuery` & `Constant`/`Enumerable`/`Nullable`/`Bool` Handlers

**Files:**
- Create: `XSpecification.Elasticsearch/ElasticSpecificationConfiguration.cs`, `XSpecification.Elasticsearch/ElasticFieldOptions.cs`, `XSpecification.Elasticsearch/FieldValueConverter.cs`, `XSpecification.Elasticsearch/Handlers/BoolFilterHandler.cs`, `XSpecification.Elastic.Tests/ElasticBehaviorTests.cs`, `XSpecification.Elastic.Tests/Specs/ElasticTestSpec.cs`, `XSpecification.Elastic.Tests/Specs/IncompatibleElasticTestSpec.cs`
- Delete: `XSpecification.Elastic.Tests/Specs/LinqTestSpec.cs`, `XSpecification.Elastic.Tests/Specs/IncompatibleLinqTestSpec.cs`, and legacy NEST versions of `XSpecification.Elasticsearch/Handlers/{List,String,Range}FilterHandler.cs` (re-added on ES 9.6.1 in Task 6)
- Modify: `XSpecification.Elasticsearch/XSpecification.Elasticsearch.csproj`, `Directory.Packages.props`, `XSpecification.Elasticsearch/ISpecification.cs`, `XSpecification.Elasticsearch/SpecificationBase.cs`, `XSpecification.Elasticsearch/SpecificationCompositionExtensions.cs`, `XSpecification.Elasticsearch/ServiceRegistrationExtensions.cs`, `XSpecification.Elasticsearch/QueryHelpers.cs`, `XSpecification.Elasticsearch/ExpressionMemberVisitor.cs`, `XSpecification.Elasticsearch/Pipeline/QueryContext.cs`, `XSpecification.Elasticsearch/Handlers/{Constant,Enumerable,Nullable}FilterHandler.cs`, `XSpecification.Benchmarks/Specs/BenchElasticSpecs.cs`, `XSpecification.Benchmarks/Benchmarks/ElasticBenchmarks.cs`, `XSpecification.Elastic.Tests/{ElasticFilterConverterTests,PipelineHandlerTests,ElasticTestModel,ElasticTestFilter,IncompatibleElasticTestFilter,TestFilterHandler,TestFilterHandler2}.cs`, `XSpecification.Elastic.Tests/Specs/UnhandledTestSpec.cs`

**Interfaces:**
- Consumes: `Elastic.Clients.Elasticsearch 9.6.1`, `XSpecification.Core.SpecificationBase`, `NullableFilterBase`, `BoolFilter`
- Produces:
  - `PackageId = XSpecification.Elasticsearch` referencing `Elastic.Clients.Elasticsearch` (zero `NEST`/`Elasticsearch.Net`/`Newtonsoft.Json`)
  - `public sealed class ElasticSpecificationConfiguration : SpecificationConfiguration { public bool DisableScoring { get; set; } = true; }`
  - `public sealed record ElasticFieldOptions(bool IsFullText = false, float? Boost = null, bool? DisableScoring = null);`
  - `internal static class FieldValueConverter { public static FieldValue Convert(object? value); }`
  - `QueryHelpers.GetPropertyPath<T, TProp>(Expression<Func<T, TProp>> indexPath, JsonNamingPolicy? namingPolicy)` (respects `[JsonPropertyName]`) and `ToPrettyString(this Query query)` (single lazy static `ElasticsearchClient` serializer)
  - `QueryContext`: `required string IndexFieldName`, `bool DisableScoring`, `bool IsFullText`, `float? Boost`, `AddQuery(Query, bool? disableScoring = null)`, `AddMustNot(Query)`, `BuildQuery()`
  - `XSpecification.Elasticsearch.SpecificationBase<TModel, TFilter>` returning `Elastic.Clients.Elasticsearch.QueryDsl.Query`: `virtual JsonNamingPolicy FieldNamingPolicy => JsonNamingPolicy.CamelCase`, `ConfigureField(...)`, flat `BoolQuery` `CombineResults`/`CombineOr`, `[Obsolete]` `IOptions<Options>` ctor
  - `ConstantFilterHandler`, `EnumerableFilterHandler`, `NullableFilterHandler`, `BoolFilterHandler` on ES 9.6.1 with `if (_logger.IsEnabled(LogLevel.Debug))` guard

- [ ] **Step 1: Update `XSpecification.Elasticsearch.csproj` & `Directory.Packages.props` and implement ES 9.6.1 core + `Constant`/`Enumerable`/`Nullable`/`Bool` handlers**

  - `XSpecification.Elasticsearch/XSpecification.Elasticsearch.csproj`: set `<PackageId>XSpecification.Elasticsearch</PackageId>`, update `<Description>` for `Elastic.Clients.Elasticsearch`, replace `NEST`/`Elasticsearch.Net`/`Newtonsoft.Json` with `<PackageReference Include="Elastic.Clients.Elasticsearch" />`.
  - `Directory.Packages.props`: remove `Elasticsearch.Net`, `NEST`, `Newtonsoft.Json`.
  - Remove legacy NEST `ListFilterHandler.cs`, `StringFilterHandler.cs`, `RangeFilterHandler.cs` (they are rewritten cleanly in Task 6).
  - Create `ElasticSpecificationConfiguration.cs`, `ElasticFieldOptions.cs`, `FieldValueConverter.cs` (handling `null`, `bool`, `string`, integer types, `float`/`double`/`decimal`, `DateTime`/`DateTimeOffset` ISO-8601 `"O"` `InvariantCulture`, `DateOnly` `"yyyy-MM-dd"` `InvariantCulture`, `Guid` `"D"`, `Enum` via `Convert.ToInt64`, invariant fallback).
  - Rewrite `QueryHelpers.cs` (`[JsonPropertyName]` + `JsonNamingPolicy` segment resolution; `Lazy<ElasticsearchClient>` with `new ElasticsearchClientSettings(new Uri("http://localhost:9200"))` for `ToPrettyString(this Query)`), clean `ExpressionMemberVisitor.cs` XML doc.
  - Rewrite `Pipeline/QueryContext.cs` (`required string IndexFieldName`, `DisableScoring`, `IsFullText`, `Boost`, internal lists for `Must`, `Filter`, `MustNot`, `AddQuery`, `AddMustNot`, `BuildQuery()`).
  - Rewrite `ISpecification.cs` (`Query CreateFilterQuery(object filter)`), `SpecificationBase.cs` (main ctor with `ElasticSpecificationConfiguration`, `[Obsolete]` ctor with `IOptions<Options>`, remove `CreateFilterQueryAsync`, `FieldNamingPolicy`, `ConfigureField`, effective `DisableScoring` resolution, flat `BoolQuery` `CombineResults`/`CombineAnd` & `CombineOr` per spec §5.5), `SpecificationCompositionExtensions.cs` (using shared static flat `CombineAnd`/`CombineOr`), `ServiceRegistrationExtensions.cs` (`ElasticSpecificationConfiguration`, `TryAddSingleton` `IOptions<Options>`, registering `ConstantFilterHandler`, `EnumerableFilterHandler`, `NullableFilterHandler`, `BoolFilterHandler` for Task 5).
  - Implement ES 9.6.1 `ConstantFilterHandler`, `EnumerableFilterHandler`, `NullableFilterHandler`, `BoolFilterHandler`:
    - `CanHandle` inspects `context.FilterPropertyValue`;
    - `Boost = context.DisableScoring ? null : context.Boost`;
    - `EnumerableFilterHandler`: 0 items → `MatchNoneQuery`, 1 item → `TermQuery`, >1 → `TermsQuery`;
    - `NullableFilterHandler`: `IsNull` → `context.AddMustNot(new ExistsQuery(field))` (short-circuit, do NOT call `next`); `IsNotNull` → `context.AddQuery(new ExistsQuery(field), disableScoring: true)` + `next(context)`;
    - guard `ToPrettyString()` with `if (_logger.IsEnabled(LogLevel.Debug))`.
  - Update `XSpecification.Benchmarks/Specs/BenchElasticSpecs.cs` and `XSpecification.Benchmarks/Benchmarks/ElasticBenchmarks.cs` to ES 9.6.1 + `ElasticSpecificationConfiguration`.
  - Update `XSpecification.Elastic.Tests` fixtures: remove `#nullable disable`, drop `using Nest;` attributes from `ElasticTestModel.cs` (use clean POCO + `[JsonPropertyName]` test cases), rename `LinqTestSpec` → `ElasticTestSpec` and `IncompatibleLinqTestSpec` → `IncompatibleElasticTestSpec`.

- [ ] **Step 2: Write JSON-asserting tests in `XSpecification.Elastic.Tests/ElasticBehaviorTests.cs`**

Parse `query.ToPrettyString()` with `JsonNode.Parse(...)` and assert exact JSON structure for:
  1. Empty filter → `{"match_all": {}}`.
  2. `ConstantFilterHandler` with default `DisableScoring = true` → flat `bool.filter` containing `term` query (no `must`, no nested `bool.filter` inside `bool.must`).
  3. `DisableScoring = false` (config-level and per-field `ConfigureField(..., boost: 2.5f, disableScoring: false)`) → placed in `must` with `"boost": 2.5`; when `disableScoring: true` + `boost: 2.5f` → placed in `filter` and `"boost"` is NOT emitted.
  4. `FieldNamingPolicy` (default camelCase, `[JsonPropertyName("custom_col")]`, nested path `Nested.ChildName`, custom `JsonNamingPolicy.SnakeCaseLower` override).
  5. `BoolFilter`: unset → `match_all`; `true` / `false` → `term` in `bool.filter`; `IsNull = true` → `bool.must_not: [{ "exists": ... }]` (short-circuits even if `Value = true`); `IsNotNull = true` + `Value = true` → BOTH `exists` and `term` in `bool.filter`.
  6. `EnumerableFilterHandler` on plain `int[]`: 0 items → `match_none`; 1 item → `term`; multiple items → `terms` (verifying `ConstantFilterHandler` does NOT collide).
  7. `FieldValueConverter` under `CultureInfo("ru-RU")` (comma decimal separator): `decimal`, `double`, `DateTime`, `DateTimeOffset`, `DateOnly`, `Guid`, `enum` all serialize cleanly with invariant JSON formatting.
  8. `OrGroup` (all non-scored → wrapped in `bool.filter` with `bool.should` + `minimum_should_match: 1`; mixed scored/non-scored → in `bool.must`; empty filter → `match_all`), `AndGroup`, `SpecificationCompositionExtensions.And`/`.Or`, and custom `HandleField` returning raw `TermQuery` mixed with auto-handled `filter` fields produces a single flat `BoolQuery`.
  9. `[Obsolete]` `IOptions<Options>` constructor resolves cleanly through `AddElasticSpecification`.
  10. Debug-log guard: with `ILogger` having `IsEnabled(LogLevel.Debug) == false`, `Log` is never called and no exception/serialization occurs.

- [ ] **Step 3: Build and run all tests**

Run: `dotnet build XSpecification.slnx -c Release && dotnet test XSpecification.slnx -c Release --no-build`  
Expected: 0 warnings, 0 errors, all tests in `XSpecification.Linq.Tests` and `XSpecification.Elastic.Tests` pass on `net8.0` and `net10.0`.

- [ ] **Step 4: Commit**

```bash
git add Directory.Packages.props XSpecification.Elasticsearch/ XSpecification.Elastic.Tests/ XSpecification.Benchmarks/
git commit -m "feat(elasticsearch): rewrite core, DI, naming, flat BoolQuery, and Constant/Enumerable/Nullable/Bool handlers on ES 9.6.1"
```

---

### Task 6: `XSpecification.Elasticsearch` — `List`, `String` & `Range` Handlers + Full ES & Cross-Backend Test Suite

**Files:**
- Create: `XSpecification.Elasticsearch/Handlers/ListFilterHandler.cs`, `XSpecification.Elasticsearch/Handlers/StringFilterHandler.cs`, `XSpecification.Elasticsearch/Handlers/RangeFilterHandler.cs`, `XSpecification.Elastic.Tests/CrossBackendDiTests.cs`
- Modify: `XSpecification.Elasticsearch/ServiceRegistrationExtensions.cs`, `XSpecification.Elastic.Tests/XSpecification.Elastic.Tests.csproj` (add `ProjectReference` to `XSpecification.Linq` for cross-backend DI isolation test), `XSpecification.Elastic.Tests/ElasticBehaviorTests.cs`, `XSpecification.Elastic.Tests/ElasticFilterConverterTests.cs`

**Interfaces:**
- Consumes: `QueryContext`, `FieldValueConverter`, `EnumerableFilterHandler.BuildQuery`, `NullableFilterHandler`, `ElasticFieldOptions`
- Produces: complete 7-handler ES 9.6.1 pipeline (`Constant`, `Enumerable`, `Nullable`, `Bool`, `List`, `String`, `Range`) with full parity with LINQ

- [ ] **Step 1: Write failing JSON-asserting tests in `XSpecification.Elastic.Tests/ElasticBehaviorTests.cs` and `CrossBackendDiTests.cs`**

Assert exact serialized ES JSON for:
  1. `NullableFilterHandler` combined with `Range`/`List`/`String`:
     - `IsNull = true` (with `Start`/`Value` also set) → `bool.must_not: [{ "exists": { "field": "..." } }]` and short-circuits.
     - `IsNotNull = true` + `RangeFilter { Start = 1, End = 5 }` → BOTH `exists` AND `range` present in flat `bool.filter`.
     - `IsNotNull = true` + `ListFilter { Values = null }` → ONLY `exists` in `bool.filter` (no `match_none` / empty `terms`).
  2. `ListFilterHandler`:
     - `Values = [1, 2, 3]` → `terms` in `filter`; `Values = [1]` → `term` in `filter`.
     - `IsInverted = true` → `terms` in `bool.must_not` (no `boost`).
     - `Values == null` → `match_all`.
     - `Values = []` → `match_none` in `filter`; `Values = []` + `IsInverted = true` → `match_all`.
     - `ListFilter<int>` on `int?` model property works cleanly.
  3. `StringFilterHandler`:
     - Keyword field (default): Equal → `term` in `filter`; `Contains` → `wildcard` `*val*`; `StartsWith` → `wildcard` `val*`; `EndsWith` → `wildcard` `*val`.
     - Wildcard escaping: `new StringFilter("a*b?c\\d") { Contains = true }` produces `wildcard` value `"*a\\*b\\?c\\\\d*"`.
     - Full-text field (`ConfigureField(m => m.Title, isFullText: true, boost: 3f)`): Equal → `match_phrase` in `bool.must` with `"boost": 3`; `Contains` → `match` in `bool.must` with `"boost": 3`; `StartsWith`/`EndsWith` → `wildcard` in `bool.must` with `"boost": 3`.
     - `IsInverted = true` → clause placed in `bool.must_not` (no `boost`).
     - `StringFilter` with `Value = ""` or `null` → `match_all`.
     - `OrGroup<StringFilter, string>` with one `isFullText: true` field and one keyword field → `bool.must` containing `bool.should` + `minimum_should_match: 1`.
  4. `RangeFilterHandler`:
     - Numeric `int` & `decimal` (under `CultureInfo("ru-RU")`): inclusive → `gte`/`lte`; `IsExclusive = true` → `gt`/`lt`; start-only / end-only; `UseStartAsEquals = true` → `term`; `UseStartAsEquals = true` with `Start = null, End = 5` → `lte: 5` (no crash).
     - Dates: `RangeFilter<DateTime>`, `RangeFilter<DateTimeOffset>` (preserves offset, `IsExclusive` → `gt`/`lt`), `RangeFilter<DateOnly>` (`"yyyy-MM-dd"`).
     - `RangeFilter<int>` on `int?` model property works cleanly.
  5. Concurrency: 32 parallel threads invoking `CreateFilterQuery` on a fresh singleton spec with all 7 filter types simultaneously (zero exceptions, identical JSON).
  6. `CrossBackendDiTests.cs`: register BOTH `AddLinqSpecification(..., c => c.DisablePropertyAutoHandling = true)` and `AddElasticSpecification(..., c => c.DisablePropertyAutoHandling = false)` in the same `ServiceCollection`; verify LINQ enforces strict mode while ES keeps auto-handling enabled without overwriting each other.

- [ ] **Step 2: Run tests to verify they fail**

Run: `dotnet test XSpecification.Elastic.Tests/XSpecification.Elastic.Tests.csproj`  
Expected: FAIL (`List`, `String`, `Range` handlers not yet implemented/registered).

- [ ] **Step 3: Implement the 3 remaining ES 9.6.1 handlers and wire them in `ServiceRegistrationExtensions`**

  - `XSpecification.Elasticsearch/Handlers/ListFilterHandler.cs`: `CanHandle` checks `context.FilterPropertyValue is IListFilter`; `IsEmpty()` → no-op; explicit empty list (`Count == 0`) → `MatchNoneQuery` (or no-op if `IsInverted`); else build via `EnumerableFilterHandler.BuildQuery(context)` (without `Boost` when `IsInverted`), add via `AddMustNot` if `IsInverted` else `AddQuery`; guarded Debug logging.
  - `XSpecification.Elasticsearch/Handlers/StringFilterHandler.cs`: `CanHandle` checks `context.FilterPropertyValue is StringFilter`; `IsEmpty()` → no-op; `EscapeWildcard` escapes `\`, `*`, `?`; keyword vs `context.IsFullText` mapping per spec §5.5; `Boost` only when `!context.DisableScoring && !stringFilter.IsInverted`; `AddMustNot` if `IsInverted` else `AddQuery`; guarded Debug logging.
  - `XSpecification.Elasticsearch/Handlers/RangeFilterHandler.cs`: `CanHandle` checks `context.FilterPropertyValue is IRangeFilter`; `Start == null && End == null` → no-op; `UseStartAsEquals && Start != null` → `TermQuery` via `FieldValueConverter`; `DateTime`/`DateTimeOffset`/`DateOnly` → `DateRangeQuery` with `Gt`/`Lt` when `IsExclusive` else `Gte`/`Lte`; numeric → `NumberRangeQuery` (`Convert.ToDouble(..., CultureInfo.InvariantCulture)`) with `Gt`/`Lt` when `IsExclusive` else `Gte`/`Lte`; apply `Boost` when `!context.DisableScoring`; guarded Debug logging.
  - `XSpecification.Elasticsearch/ServiceRegistrationExtensions.cs`: register all 7 handlers in canonical order (`Constant`, `Enumerable`, `Nullable`, `Bool`, `List`, `String`, `Range`).
  - Clean up `XSpecification.Elastic.Tests/ElasticFilterConverterTests.cs` (remove 60-line commented-out block, verify all assertions pass cleanly).

- [ ] **Step 4: Run full solution build & test suite**

Run: `dotnet build XSpecification.slnx -c Release && dotnet test XSpecification.slnx -c Release --no-build`  
Expected: 0 warnings, 0 errors, all tests pass on `net8.0` and `net10.0`.

- [ ] **Step 5: Commit**

```bash
git add XSpecification.Elasticsearch/ XSpecification.Elastic.Tests/
git commit -m "feat(elasticsearch): add List/String/Range ES 9.6.1 handlers, JSON behavior tests, and cross-backend DI tests"
```

---

### Task 7: Analyzer Hardening (`CS8618`, `CA1873`, `CA1852`, `CA1859`, `CA1860`), Documentation Sync & NuGet Package Verification

**Files:**
- Create: `docs/backends/elasticsearch.md`
- Delete: `docs/backends/elasticsearch-nest.md`, `docs/backends/elasticsearch-v8.md`, `docs/source-generator.md`
- Modify: `Directory.Build.props`, `README.md`, `MIGRATION.md`, `CHANGELOG.md`, `CONTRIBUTING.md`, `mkdocs.yml`, `docs/index.md`, `docs/getting-started.md`, `docs/concepts/{filter-primitives,pipeline,specifications}.md`, `docs/backends/linq.md`, `docs/performance.md` (plus any code files flagged by newly enabled analyzers)

**Interfaces:**
- Consumes: completed `Core`, `Linq`, `Elasticsearch`, `Tests`, `Benchmarks`
- Produces: hardened `Directory.Build.props`, 100% accurate docs matching actual 2.0 API, verified `.nupkg` artifacts

- [ ] **Step 1: Re-enable `CS8618`, `CA1873`, `CA1852`, `CA1859`, `CA1860` in `Directory.Build.props` and fix any flagged warnings**

Remove `CS8618`, `CA1873`, `CA1852`, `CA1859`, `CA1860` from `<NoWarn>` in `Directory.Build.props` and update its XML comment block to match the actual remaining suppressions.  
Run: `dotnet build XSpecification.slnx -c Release`  
Fix any warnings surfaced by those 5 analyzers (e.g., seal internal types, concrete collection locals, `Count > 0` vs `Any()`, etc.) until `dotnet build XSpecification.slnx -c Release` succeeds with 0 warnings and 0 errors.

- [ ] **Step 2: Synchronize all documentation with the implemented 2.0 API**

  - `README.md`: update LINQ & Elasticsearch 9.x setup examples (`LinqSpecificationConfiguration`, `ElasticSpecificationConfiguration`, `ConfigureField`, `BoolFilter`, `OrGroup`, `DisablePropertyAutoHandling` strict mode), remove `IOptions<Options>`/`.Configure(...)`, remove `StyleCop` mention, update Roadmap checkboxes.
  - `MIGRATION.md`: document 1.x → 2.0 migration accurately (`LinqSpecificationConfiguration`/`ElasticSpecificationConfiguration`, preserved `[Obsolete]` `IOptions<Options>` bridge, removal of `LinqKit`/`ExpressionOptimizer` and `LinqFilterContext.Expression` change, full rewrite of `XSpecification.Elasticsearch` onto `Elastic.Clients.Elasticsearch 9.x` keeping `PackageId = XSpecification.Elasticsearch`, replacing NEST attributes with `ConfigureField` + `[JsonPropertyName]`/`FieldNamingPolicy`, strict `DisablePropertyAutoHandling = true`); remove all sections mentioning `SourceGenerator`, `Elasticsearch.Nest`, `Elasticsearch.V8`, `Abstractions`, `*Async`.
  - `CHANGELOG.md`: update `[Unreleased]` / `2.0.0` section to match actual changes only.
  - `CONTRIBUTING.md`: update repository layout table, `global.json` (`latestMajor`), remove `NSubstitute` and `StyleCop`.
  - `docs/concepts/filter-primitives.md`: fix `StringFilter` examples (`Value`, `Contains = true`, `StartsWith = true`, `EndsWith = true`, `IsInverted = true`), document `BoolFilter`, `ListFilter` `null` vs `[]` semantics, and `IsNotNull` combination behavior.
  - `docs/getting-started.md`: fix conflicting `HandleField` + `OrGroup` example on same property, use `LinqSpecificationConfiguration` / `ElasticSpecificationConfiguration`, remove `.AsExpandable()` and `*Async`.
  - `docs/concepts/pipeline.md` & `docs/concepts/specifications.md`: list all 7 handlers including `BoolFilterHandler`, document `NullableFilterHandler` `IsNull` vs `IsNotNull` contract, remove ES v7/v8 split and `*Async`.
  - `docs/backends/linq.md`: remove `LinqKit`/`.AsExpandable()`/`ExpressionOptimizer`/`CreateFilterExpressionAsync`.
  - Replace `docs/backends/elasticsearch-nest.md` and `docs/backends/elasticsearch-v8.md` with `docs/backends/elasticsearch.md` (covering `Elastic.Clients.Elasticsearch 9.x`, `ElasticSpecificationConfiguration.DisableScoring`, `FieldNamingPolicy`, `[JsonPropertyName]`, `ConfigureField`, flat `BoolQuery`).
  - Delete `docs/source-generator.md`; update `docs/performance.md` (remove false source-generator/AOT claims, note guarded `ToPrettyString()` and zero `LinqKit`/`FSharp.Core` overhead).
  - Fix `mkdocs.yml` and `docs/index.md` navigation/links (remove `source-generator.md`, point to `backends/elasticsearch.md`, remove broken `migration.md` link or link cleanly to `https://github.com/xumix/XSpecification/blob/master/MIGRATION.md`).

- [ ] **Step 3: Run full build, test, and NuGet pack verification**

Run:
```bash
dotnet build XSpecification.slnx -c Release
dotnet test XSpecification.slnx -c Release --no-build
dotnet pack XSpecification.slnx -c Release -o ./artifacts-verify
```
Verify:
- Build: 0 warnings, 0 errors.
- Tests: 100% pass across `net8.0` and `net10.0`.
- `./artifacts-verify` contains ONLY `XSpecification.Core.*.nupkg`, `XSpecification.Linq.*.nupkg`, `XSpecification.Elasticsearch.*.nupkg` (plus `.snupkg`).
- Inspect `XSpecification.Linq.*.nupkg` and `XSpecification.Elasticsearch.*.nupkg` (`unzip -l`) to confirm `XSpecification.Core.dll` is **NOT** bundled inside `lib/` and `XSpecification.Core` IS listed as a `<dependency>` in their `.nuspec`, and `XSpecification.Linq.nuspec` has NO `LinqKit.Core` / `Linq.Expression.Optimizer` dependency.
- Delete temporary `./artifacts-verify` directory after inspection.

- [ ] **Step 4: Commit**

```bash
git add -A
git commit -m "docs: harden analyzers, align 2.0 documentation, and verify NuGet packaging"
```

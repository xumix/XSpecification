# Full Characterization Test Coverage Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Achieve full line and branch characterization test coverage across `XSpecification.Core`, `XSpecification.Linq`, and `XSpecification.Elasticsearch` on `net8.0` and `net10.0` without modifying production code.

**Architecture:** Create a dedicated `XSpecification.Core.Tests` project (added to `XSpecification.slnx`) and systematically expand `XSpecification.Linq.Tests` and `XSpecification.Elastic.Tests` with deterministic per-component tests, in-memory + EF Core SQLite LINQ assertions, and NEST `QueryContainer` + `QueryHelpers.ToPrettyString()` JSON assertions. Finish with a Cobertura coverage audit via `coverlet.collector` and a catalog of discovered anomalies.

**Tech Stack:** .NET 8 / .NET 10, NUnit 4, FluentAssertions 8, NSubstitute 6, EF Core SQLite 9, NEST 7.17.5, Newtonsoft.Json, coverlet.collector.

**Spec:** `docs/superpowers/specs/2026-12-14-full-test-coverage-design.md`

## Global Constraints

- Zero edits to production code in `XSpecification.Core`, `XSpecification.Linq`, or `XSpecification.Elasticsearch`.
- Zero new NuGet packages; use only versions already declared in `Directory.Packages.props`.
- Every test project targets `net8.0;net10.0` with `<Nullable>enable</Nullable>`, `<IsPackable>false</IsPackable>`, `<RollForward>LatestMajor</RollForward>`.
- `Directory.Build.props` enforces `<TreatWarningsAsErrors>true</TreatWarningsAsErrors>`; all test projects must build with zero warnings on both `net8.0` and `net10.0`.
- Every characterization test that pins a bug or surprising quirk must include a `// Characterization:` comment explaining the current behavior.

## Review Focus

1. **Raw `IEnumerable` filter property in default pipeline:** `ConstantFilterHandler` is registered before `EnumerableFilterHandler` and checks `is not IFilter`, so raw arrays/lists hit `ConstantFilterHandler` first (pinned in Tasks 4 and 6).
2. **`StringFilter` with `IsInverted = true` and `Contains`/`StartsWith`/`EndsWith` on `null` model strings:** `!(x.Name != null && x.Name.Contains(v))` evaluates to `true` for `null` in-memory (and check SQLite SQL translation) (pinned in Tasks 4 and 5).
3. **`RangeFilter<T>.IsExclusive = true` in Elasticsearch:** `IsExclusive` is ignored and `gte`/`lte` are emitted instead of `gt`/`lt` (pinned in Task 6).
4. **`ListFilter<T>` with empty non-null list (`Array.Empty<int>()`):** `IsEmpty()` is `false` and `HasValue()` is `true`, generating a zero-match `Contains` in LINQ and `TermsQuery` with `IsVerbatim = true` in Elasticsearch (pinned in Tasks 1, 4, 6).
5. **`SpecificationBase.HandleField(filterProp, entityProp)` duplicate/already-matched call:** silently overwrites instead of throwing, unlike `HandleField(filterProp, delegate)` (pinned in Task 3).

---

## File Structure

- **Solution:** Modify `XSpecification.slnx` to register `XSpecification.Core.Tests/XSpecification.Core.Tests.csproj`.
- **`XSpecification.Core.Tests/` (new project):**
  - `XSpecification.Core.Tests.csproj`, `Directory.Build.props`
  - `ListFilterTests.cs`, `RangeFilterTests.cs`, `StringFilterTests.cs`, `OptionsTests.cs`
  - `ParameterVisitorTests.cs`, `ReflectionHelperTests.cs`
  - `Pipeline/FilterHandlerCollectionTests.cs`, `Pipeline/FilterHandlerPipelineBaseTests.cs`, `Pipeline/RegistrationConfiguratorTests.cs`
  - `SpecificationBaseTests.cs`
- **`XSpecification.Linq.Tests/` (expand existing):**
  - Remove `ParameterVisitorTests.cs` (migrated to `XSpecification.Core.Tests`)
  - `Handlers/ConstantFilterHandlerTests.cs`, `Handlers/EnumerableFilterHandlerTests.cs`, `Handlers/NullableFilterHandlerTests.cs`, `Handlers/ListFilterHandlerTests.cs`, `Handlers/StringFilterHandlerTests.cs`, `Handlers/RangeFilterHandlerTests.cs`
  - `Handlers/ExpressionExtensionsTests.cs`, `KnownExpressionsTests.cs`
  - `LinqSpecificationBehaviorTests.cs`, `ServiceRegistrationTests.cs`
- **`XSpecification.Elastic.Tests/` (expand existing):**
  - `QueryHelpersTests.cs`
  - `Handlers/ConstantFilterHandlerTests.cs`, `Handlers/EnumerableFilterHandlerTests.cs`, `Handlers/NullableFilterHandlerTests.cs`, `Handlers/ListFilterHandlerTests.cs`, `Handlers/StringFilterHandlerTests.cs`, `Handlers/RangeFilterHandlerTests.cs`
  - `ElasticSpecificationBehaviorTests.cs`, `ServiceRegistrationTests.cs`
- **Documentation:** `docs/superpowers/specs/2026-12-14-discovered-anomalies.md`

---

### Task 1: Scaffold `XSpecification.Core.Tests` & Core Filter Primitives

**Files:**
- Create: `XSpecification.Core.Tests/XSpecification.Core.Tests.csproj`
- Create: `XSpecification.Core.Tests/Directory.Build.props`
- Modify: `XSpecification.slnx`
- Create: `XSpecification.Core.Tests/ListFilterTests.cs`
- Create: `XSpecification.Core.Tests/RangeFilterTests.cs`
- Create: `XSpecification.Core.Tests/StringFilterTests.cs`
- Create: `XSpecification.Core.Tests/OptionsTests.cs`

**Interfaces:**
- Consumes: `XSpecification.Core` (`ListFilter<T>`, `IListFilter`, `RangeFilter<T>`, `IRangeFilter`, `StringFilter`, `INullableFilter`, `Options`).
- Produces: `XSpecification.Core.Tests` test project registered in `XSpecification.slnx`.

- [ ] **Step 1: Create `XSpecification.Core.Tests` project and register in `XSpecification.slnx`**

Create `XSpecification.Core.Tests/Directory.Build.props` matching `XSpecification.Linq.Tests/Directory.Build.props` (`<NoWarn>$(NoWarn);CA1707</NoWarn>`).
Create `XSpecification.Core.Tests/XSpecification.Core.Tests.csproj` targeting `net8.0;net10.0` referencing `XSpecification.Core.csproj` and packages: `FluentAssertions`, `FluentAssertions.Analyzers`, `Microsoft.Extensions.DependencyInjection`, `Microsoft.NET.Test.Sdk`, `NSubstitute`, `NUnit`, `NUnit3TestAdapter`, `coverlet.collector`.
Add `<Project Path="XSpecification.Core.Tests/XSpecification.Core.Tests.csproj" />` to `XSpecification.slnx`.

- [ ] **Step 2: Write `ListFilterTests.cs`**

Cover:
- Constructors: `new ListFilter<int>()` (`Values == null`, `Count == 0`, `IsEmpty() == true`, `HasValue() == false`), `new ListFilter<int>(1, 2)`, `new ListFilter<int>((int[]?)null)`, `new ListFilter<int>((IEnumerable<int>)new[] { 3, 4 })`, `new ListFilter<int>(Array.Empty<int>())` (`// Characterization: IsEmpty() is false and HasValue() is true for empty non-null list`).
- `ElementType == typeof(int)`, explicit `IListFilter.Values` getter/setter.
- Mutual exclusion of `IsNull` and `IsNotNull` (setting one `true` clears the other; setting `false` leaves the other untouched).
- Implicit conversions: `int -> ListFilter<int>`, `int[]? -> ListFilter<int>`, `List<int>? -> ListFilter<int>`.
- `Add` (null throws `ArgumentNullException`, lazy-initializes `Values`, appends multiple items), `Remove` (null throws `ArgumentNullException`, lazy-initializes `Values` when null, removes matching items, ignores missing items), `ClearValues` (no-op when null, clears items while keeping `Values` non-null).
- `Reset` (`Values == null`, `IsNull == false`, `IsNotNull == false`, `// Characterization: IsInverted is NOT reset`).
- `Clone` and `((ICloneable)filter).Clone()` (`// Characterization: shallow-copies Values reference and does NOT copy IsInverted`).
- `GetEnumerator` and `((IEnumerable)filter).GetEnumerator` for both `Values == null` (empty sequence) and populated `Values`.
- `ToString` returns `"Empty"` when `!HasValue()`, and formatted string with all properties when `HasValue()` (both `Values == null` with `IsNull = true` and populated `Values`).

- [ ] **Step 3: Write `RangeFilterTests.cs`**

Cover:
- `ElementType == typeof(int)`, `Start`, `End`, `IsExclusive`, `UseStartAsEquals`, explicit `IRangeFilter.Start`/`End` getter/setter.
- `IsNull`/`IsNotNull` mutual exclusion.
- `HasValue()` truth table: none (`false`), `Start` only, `End` only, `IsNull`, `IsNotNull`.
- `Clone()` copies `Start`, `End`, `IsNotNull`, `IsNull`, `UseStartAsEquals` (`// Characterization: does NOT copy IsExclusive`).
- `Reset()` resets `Start`, `End`, `IsNotNull`, `IsNull`, `UseStartAsEquals` (`// Characterization: does NOT reset IsExclusive`).
- `ToString()` returns `"Empty"` when `!HasValue()` and formatted string when `HasValue()`.

- [ ] **Step 4: Write `StringFilterTests.cs` & `OptionsTests.cs`**

`StringFilterTests`:
- Default ctor, `StringFilter(string)` ctor, implicit conversion `string -> StringFilter`.
- `IsInverted`, `Contains`, `StartsWith`, `EndsWith`, `Value`, `IsNull`/`IsNotNull` mutual exclusion.
- `IsEmpty()` (`null` -> `true`, `""` -> `true`, `"abc"` -> `false`), `HasValue()` combinations.
- `Clone()` & `((ICloneable)f).Clone()` copies all 7 properties.
- `Reset()` resets all 7 properties.
- `ToString()` returns `"Empty"` when `!HasValue()` and formatted string when `HasValue()`.

`OptionsTests`:
- `new Options().DisablePropertyAutoHandling` defaults to `false` and can be toggled to `true`.

- [ ] **Step 5: Run tests and verify zero warnings**

Run: `dotnet test XSpecification.Core.Tests/XSpecification.Core.Tests.csproj`
Expected: PASS on both `net8.0` and `net10.0`, 0 warnings.

- [ ] **Step 6: Commit**

```bash
git add XSpecification.slnx XSpecification.Core.Tests
git commit -m "test(core): scaffold XSpecification.Core.Tests and cover filter primitives"
```

---

### Task 2: Core Expression & Reflection Utilities (`ParameterVisitor`, `ReflectionHelper`)

**Files:**
- Create: `XSpecification.Core.Tests/ParameterVisitorTests.cs`
- Create: `XSpecification.Core.Tests/ReflectionHelperTests.cs`
- Delete: `XSpecification.Linq.Tests/ParameterVisitorTests.cs`

**Interfaces:**
- Consumes: `XSpecification.Core.ParameterVisitor`, `XSpecification.Core.ReflectionHelper`.

- [ ] **Step 1: Migrate and expand `ParameterVisitorTests.cs` in `XSpecification.Core.Tests`**

Remove `XSpecification.Linq.Tests/ParameterVisitorTests.cs`.
Create `XSpecification.Core.Tests/ParameterVisitorTests.cs` covering:
- Ctor guards: `from == null` (`ArgumentNullException`), `to == null` (`ArgumentNullException`), mismatched lengths (`InvalidOperationException` with `"Parameter lengths must match"`), non-array `IEnumerable<ParameterExpression>` inputs.
- `AndAlso<Func<Model, bool>>` and non-generic `AndAlso(LambdaExpression, LambdaExpression)`: merges distinct parameters and evaluates truth table.
- `OrElse<Func<Model, bool>>` and non-generic `OrElse(LambdaExpression, LambdaExpression)`: evaluates truth table.
- `Merge<Func<Model, int, bool>>` and non-generic `Merge`: multi-parameter expressions with custom merge delegate (e.g., `Expression.ExclusiveOr`).
- Unmatched parameter in expression body is returned unchanged by `VisitParameter`.

- [ ] **Step 2: Write `ReflectionHelperTests.cs`**

Cover every public method and branch:
- `GetClosedOfOpenGeneric`: direct closed generic (`List<int>` vs `List<>`), multi-level subclass (`CustomList : List<int>`), non-matching type returns `null`, `null` returns `null`, `typeof(object)` returns `null`.
- `GetPropertyInfo`: normal property (`x => x.Name`), value-type boxed to `object` (`UnaryExpression` `Convert`: `x => (object)x.Id`), `null` expression throws `ArgumentNullException`, field expression throws `InvalidCastException`, method call expression throws `InvalidCastException`.
- `GetMemberInfo`: property, field, method call (`x => x.ToString()`), unary expression, constant expression (`x => 42`) throws `ArgumentException`.
- `IsNullable`: `typeof(string)` (`true`), `typeof(int?)` (`true`), `typeof(int)` (`false`), `typeof(DateTime)` (`false`), `typeof(DateTime?)` (`true`).
- `ToArray`: `null` returns `null`, `IEnumerable` of `int` cast to `int[]`, `IEnumerable` of `int` cast to `int?[]`.
- `CallGenericMethod`: `null` instance throws `ArgumentNullException`, calls private/public instance generic method and static generic method, missing method throws `MissingMethodException`, ambiguous generic method with same arg count throws `AmbiguousMatchException`.
- `GetGenericElementType`: `int[]` -> `int`, `IEnumerable<string>` -> `string`, `List<Guid>` -> `Guid`, custom derived class `class MyList : List<decimal>` -> `decimal`, non-generic `int` / `object` -> returns itself.

- [ ] **Step 3: Run tests**

Run: `dotnet test XSpecification.Core.Tests/XSpecification.Core.Tests.csproj && dotnet test XSpecification.Linq.Tests/XSpecification.Linq.Tests.csproj`
Expected: PASS on both `net8.0` and `net10.0`.

- [ ] **Step 4: Commit**

```bash
git add XSpecification.Core.Tests XSpecification.Linq.Tests
git commit -m "test(core): cover ParameterVisitor and ReflectionHelper"
```

---

### Task 3: Core Pipeline & Base Specification

**Files:**
- Create: `XSpecification.Core.Tests/Pipeline/FilterHandlerCollectionTests.cs`
- Create: `XSpecification.Core.Tests/Pipeline/FilterHandlerPipelineBaseTests.cs`
- Create: `XSpecification.Core.Tests/Pipeline/RegistrationConfiguratorTests.cs`
- Create: `XSpecification.Core.Tests/SpecificationBaseTests.cs`

**Interfaces:**
- Consumes: `FilterHandlerCollection`, `FilterHandlerCollectionEnumerator`, `FilterHandlerPipelineBase<TContext>`, `RegistrationConfigurator<TSpec, TFilterCollection>`, `SpecificationBase<TModel, TFilter, TResult>`, `Context`.

- [ ] **Step 1: Write `FilterHandlerCollectionTests.cs`**

Create a concrete test subclass of `FilterHandlerCollection`. Cover:
- `AddBefore<T>` inserts immediately before anchor; throws `ArgumentException` when anchor missing.
- `AddAfter<T>` inserts immediately after anchor; throws `ArgumentException` when anchor missing.
- `GetEnumerator()` (both generic and `IEnumerable.GetEnumerator()`):
  - Empty collection: `MoveNext()` returns `false`, repeated `MoveNext()` returns `false`, `Current` (generic and non-generic) throws `InvalidOperationException`.
  - Populated collection: iterates in order, `Current` before first `MoveNext()` and after end throws `InvalidOperationException`, `Reset()` restarts iteration from first element, `Dispose()` does not throw.

- [ ] **Step 2: Write `FilterHandlerPipelineBaseTests.cs`**

Create concrete `TestContext : Context` and `TestPipeline : FilterHandlerPipelineBase<TestContext>`. Cover:
- Empty handler collection executes without error.
- Multiple handlers execute in registered order; handlers where `CanHandle == false` are skipped and `next` is still invoked.
- Handler that omits `next(context)` short-circuits remaining handlers.
- Second `Execute(context)` reuses cached `_entryPoint` and invokes handlers again for the new context.
- Unregistered handler type throws `InvalidOperationException` from `GetRequiredService`.

- [ ] **Step 3: Write `RegistrationConfiguratorTests.cs`**

Cover:
- `AddSpecification<T>()` and `AddSpecifications(params Type[])` populate `Specifications` snapshot; `Services` and `FilterHandlers` expose expected instances.
- `Configure()` registers every handler in `FilterHandlers` as singleton, and every specification as transient `TSpec` AND singleton concrete type (verify via `IServiceCollection` descriptors and `ServiceProvider` resolution).

- [ ] **Step 4: Write `SpecificationBaseTests.cs`**

Create concrete test subclass exposing protected methods (`CreateFilterResult`, `HandleField` both overloads, `IgnoreField`, `GetPropertyFilterType`, `CheckTypeCompatibility`, `UnmatchedProps`). Cover:
- Auto-handling matches same-named filter/model properties, skips `null` and `""` (empty string), skips properties without matching model property.
- `DisablePropertyAutoHandling = true` skips auto-handling while still running `ExplicitHandlers` and still checking `UnmatchedProps`.
- `HandleField(filterProp, delegate)` removes property from `UnmatchedProps`, invokes delegate, adds non-null result, ignores null result; calling twice (or on already-matched property) throws `InvalidOperationException` with `"property already handled"`.
- `HandleField(filterProp, entityProp)` maps differently-named filter property to model property and passes compiled getter value to `CreateResultFromFilterProperty`; `// Characterization:` calling twice on the same property silently overwrites without throwing because `List<string>.Remove` returns `false`.
- `IgnoreField(filterProp)` removes from `UnmatchedProps` and produces no result.
- `CheckUnhandledProperties()` throws `InvalidOperationException` naming the filter type, all unmatched property names, and the model type.
- `GetPropertyFilterType`: returns element type for non-string/non-`IFilter` `IEnumerable`, returns `filterProp.PropertyType` for `string`, `IFilter` (including `ListFilter<T>`), and scalar values.
- `CheckTypeCompatibility`: passes for direct instance, passes for `IEnumerable` matching element type, throws `InvalidOperationException` on mismatch.

- [ ] **Step 5: Run tests**

Run: `dotnet test XSpecification.Core.Tests/XSpecification.Core.Tests.csproj`
Expected: PASS on both `net8.0` and `net10.0`.

- [ ] **Step 6: Commit**

```bash
git add XSpecification.Core.Tests
git commit -m "test(core): cover pipeline infrastructure and SpecificationBase"
```

---

### Task 4: `XSpecification.Linq` Handler & Helper Characterization

**Files:**
- Create: `XSpecification.Linq.Tests/Handlers/ConstantFilterHandlerTests.cs`
- Create: `XSpecification.Linq.Tests/Handlers/EnumerableFilterHandlerTests.cs`
- Create: `XSpecification.Linq.Tests/Handlers/NullableFilterHandlerTests.cs`
- Create: `XSpecification.Linq.Tests/Handlers/ListFilterHandlerTests.cs`
- Create: `XSpecification.Linq.Tests/Handlers/StringFilterHandlerTests.cs`
- Create: `XSpecification.Linq.Tests/Handlers/RangeFilterHandlerTests.cs`
- Create: `XSpecification.Linq.Tests/Handlers/ExpressionExtensionsTests.cs`
- Create: `XSpecification.Linq.Tests/KnownExpressionsTests.cs`

**Interfaces:**
- Consumes: `XSpecification.Linq.Handlers.*`, `XSpecification.Linq.KnownExpressions<TModel>`, `XSpecification.Linq.Pipeline.LinqFilterContext<TModel>`.

- [ ] **Step 1: Write `ExpressionExtensionsTests.cs` and `KnownExpressionsTests.cs`**

- `ExpressionExtensionsTests`: `CreateClousre(val, typeof(object))` returns member/closure without `Convert`; `CreateClousre(42, typeof(int))`, `CreateClousre(null, typeof(int?))`, `CreateClousre("a", typeof(string))` wrap with `Expression.Convert` and evaluate to expected values when compiled.
- `KnownExpressionsTests`: `AlwaysFalseExpression` evaluates to `false`; `DoNothing` evaluates to `true`.

- [ ] **Step 2: Write `ConstantFilterHandlerTests.cs` and `EnumerableFilterHandlerTests.cs`**

- `ConstantFilterHandlerTests`:
  - `CanHandle`: `true` for `int`, `string`, `DateTime`, `// Characterization: also true for raw int[] because it is not IFilter`; `false` for `ListFilter<int>`, `StringFilter`, `RangeFilter<int>`.
  - `Handle`: filters exact matches on `int`, `int?`, `string`, `DateTime`, invokes `next`.
- `EnumerableFilterHandlerTests`:
  - `CanHandle`: `true` for `int[]`, `List<string>`; `false` for `string`, `ListFilter<int>`, `int`.
  - `Handle`: filters matching items for empty array (matches none), single element, multiple elements, nullable model property (`int?`), invokes `next`.

- [ ] **Step 3: Write `NullableFilterHandlerTests.cs` and `ListFilterHandlerTests.cs`**

- `NullableFilterHandlerTests`:
  - `CanHandle`: `true` for `StringFilter`, `ListFilter<int>`, `RangeFilter<int>`; `false` for `int`, `string`, plain `IFilter`.
  - `Handle`:
    - Nullable reference (`string?`) & nullable value (`int?`): `IsNull = true` matches only nulls and does NOT call `next`; `IsNotNull = true` matches only non-nulls and does NOT call `next`; both `false` leaves expression unchanged and DOES call `next`.
    - Non-nullable value (`int`): `IsNull = true` returns `AlwaysFalseExpression` (matches none) and does NOT call `next`; `IsNotNull = true` produces `null` and DOES call `next` (`// Characterization: IsNotNull on non-nullable value type falls through to next`).
- `ListFilterHandlerTests`:
  - `CanHandle`: `true` for `ListFilter<int>`, `false` for `int[]`, `StringFilter`.
  - `Handle`: `!HasValue()` (`Values == null`, flags false) adds no predicate and calls `next`; empty non-null `ListFilter<int>(Array.Empty<int>())` matches 0 items; populated values match only contained items; `IsInverted = true` excludes contained items (and matches non-contained / null items); calls `next`.

- [ ] **Step 4: Write `StringFilterHandlerTests.cs` and `RangeFilterHandlerTests.cs`**

- `StringFilterHandlerTests`:
  - `CanHandle`: `true` for `StringFilter`, `false` for `string` / `ListFilter<string>`.
  - `Handle`:
    - `!HasValue()` adds no predicate and calls `next`.
    - Exact match (`Value = "foo"`), `Contains = true`, `StartsWith = true`, `EndsWith = true`.
    - Flag precedence: `Contains = true, StartsWith = true, EndsWith = true` uses `Contains`; `StartsWith = true, EndsWith = true` uses `StartsWith`.
    - Null model property with `Contains`/`StartsWith`/`EndsWith` returns `false` without throwing `NullReferenceException`.
    - `IsInverted = true`: exact (`!=`), and with `Contains`/`StartsWith`/`EndsWith` (`// Characterization: !(x.Name != null && x.Name.Contains(...)) matches null model strings`).
    - Direct invocation (bypassing `NullableFilterHandler`): `IsNull = true` and `IsNotNull = true` (including with `IsInverted = true`).
- `RangeFilterHandlerTests`:
  - `CanHandle`: `true` for `RangeFilter<int>`, `false` for `int` / `StringFilter`.
  - `Handle`:
    - `!HasValue()` adds no predicate; `IsNull = true` with `Start = null, End = null` (bypassing `NullableFilterHandler`) returns `null` (no predicate).
    - Inclusive (`IsExclusive = false`) and exclusive (`IsExclusive = true`) for: `Start` only, `End` only, both `Start` and `End` — test boundary values (`Start - 1`, `Start`, mid, `End`, `End + 1`).
    - `UseStartAsEquals = true`: matches only `== Start` (ignores `End`); also test `Start = null, End = 5, UseStartAsEquals = true` on nullable `int?` (`== null`).
    - Works on both non-nullable (`int`, `DateTime`) and nullable (`int?`, `DateTime?`) model properties.

- [ ] **Step 5: Run tests**

Run: `dotnet test XSpecification.Linq.Tests/XSpecification.Linq.Tests.csproj`
Expected: PASS on both `net8.0` and `net10.0`.

- [ ] **Step 6: Commit**

```bash
git add XSpecification.Linq.Tests
git commit -m "test(linq): characterize all LINQ filter handlers and expression helpers"
```

---

### Task 5: `XSpecification.Linq` End-to-End Behavioral, EF Core SQLite & DI Tests

**Files:**
- Create: `XSpecification.Linq.Tests/LinqSpecificationBehaviorTests.cs`
- Create: `XSpecification.Linq.Tests/ServiceRegistrationTests.cs`

**Interfaces:**
- Consumes: `XSpecification.Linq.SpecificationBase<TModel, TFilter>`, `XSpecification.Linq.ISpecification`, `XSpecification.Linq.ServiceRegistrationExtensions`, `XSpecification.Linq.Tests.TestContext`.

- [ ] **Step 1: Write `LinqSpecificationBehaviorTests.cs`**

Use a deterministic dataset of 5–6 records covering nulls, boundary values, substrings, dates, and ints, and assert **identical exact matched IDs** for both `items.AsQueryable().Where(expr)` and `dbContext.TestModels.Where(expr)` (using a fresh per-fixture/per-test in-memory SQLite connection so tests never leak state):
- Empty filter returns all records.
- Single-field filtering: `Id` (constant), `Name` (string constant, empty `""` ignored), `Date`, `NullableDate`, `ListId` (positive, inverted, empty non-null, `IsNull`, `IsNotNull`), `RangeId` (inclusive/exclusive, start-only/end-only/both, `UseStartAsEquals`), `RangeDate`, `ComplexName` (exact, `Contains`, `StartsWith`, `EndsWith`, inverted, `IsNull`, `IsNotNull`).
- Multi-field combined AND filtering.
- `DisablePropertyAutoHandling = true` via `AddLinqSpecification(...).Configure(o => o.DisablePropertyAutoHandling = true)`: auto-matched properties are ignored while explicit `HandleField` still filters.
- `HandleField(filterProp, entityProp)` and `HandleField(filterProp, delegate)` and `IgnoreField`.
- `CreateExpressionFromFilterProperty` protected wrapper: `modelProp == null` returns `null`, `sourceValue == null` returns `null`, `sourceValue == ""` returns `null`, inner handler exception wrapped in `AggregateException` and logged via `ILogger`.
- Explicit `((ISpecification)spec).CreateFilterExpression((object)filter)` returns matching expression.
- `// Characterization:` raw `int[]` property in default pipeline fails because `ConstantFilterHandler` runs before `EnumerableFilterHandler` and wraps the error in `AggregateException`.

- [ ] **Step 2: Write `ServiceRegistrationTests.cs`**

Cover:
- `AddLinqSpecification` registers the 6 default handlers in exact order: `ConstantFilterHandler`, `EnumerableFilterHandler`, `NullableFilterHandler`, `ListFilterHandler`, `StringFilterHandler`, `RangeFilterHandler`.
- `OptionsBuilder<Options>` returned by `AddLinqSpecification` configures `IOptions<Options>`.
- `ValidateSpecifications()`:
  - Succeeds (does not throw) when all registered specs map all filter properties.
  - Skips custom `ISpecification` implementations that do not inherit `SpecificationBase<,>`.
  - Aggregates failures from multiple invalid specifications into a single `AggregateException` containing all inner exceptions.

- [ ] **Step 3: Run tests**

Run: `dotnet test XSpecification.Linq.Tests/XSpecification.Linq.Tests.csproj`
Expected: PASS on both `net8.0` and `net10.0`.

- [ ] **Step 4: Commit**

```bash
git add XSpecification.Linq.Tests
git commit -m "test(linq): add behavioral SQLite/in-memory and DI validation tests"
```

---

### Task 6: `XSpecification.Elasticsearch` Query Helpers & Handler Characterization

**Files:**
- Create: `XSpecification.Elastic.Tests/QueryHelpersTests.cs`
- Create: `XSpecification.Elastic.Tests/Handlers/ConstantFilterHandlerTests.cs`
- Create: `XSpecification.Elastic.Tests/Handlers/EnumerableFilterHandlerTests.cs`
- Create: `XSpecification.Elastic.Tests/Handlers/NullableFilterHandlerTests.cs`
- Create: `XSpecification.Elastic.Tests/Handlers/ListFilterHandlerTests.cs`
- Create: `XSpecification.Elastic.Tests/Handlers/StringFilterHandlerTests.cs`
- Create: `XSpecification.Elastic.Tests/Handlers/RangeFilterHandlerTests.cs`

**Interfaces:**
- Consumes: `XSpecification.Elasticsearch.QueryHelpers`, `ExpressionMemberVisitor`, `Handlers.*`, `Pipeline.QueryContext`.

- [ ] **Step 1: Write `QueryHelpersTests.cs`**

Cover:
- `GetPropertyExpressionPath`: `null` returns `null`, simple `x => x.Name` returns `[Name]`, nested `x => x.Child.Title` returns `[Child, Title]` in root-to-leaf order.
- `GetPropertyPathParts`: `null` returns `null`, simple and nested return expected `string[]`.
- `GetPropertyPath`: `CamelCaseNamingStrategy` converts `NestedModel.LongPropertyName` -> `"nestedModel.longPropertyName"`; `DefaultNamingStrategy` preserves PascalCase; `null` expression throws `InvalidOperationException` with `"Unable get index property name"`.
- `ToPrettyString`: serializes a `TermQuery` to valid JSON matching `{"term":{"id":{"value":42}}}` (compare via `JToken.DeepEquals`).

- [ ] **Step 2: Write `ConstantFilterHandlerTests.cs` and `EnumerableFilterHandlerTests.cs`**

For every query assertion, verify BOTH NEST `IQueryContainer` properties AND normalized `ToPrettyString()` JSON via `JToken.Parse`:
- `ConstantFilterHandlerTests`: `CanHandle` (`true` for scalar & raw `int[]` `// Characterization:`, `false` for `IFilter`); `Handle` emits `TermQuery` (`DisableScoring = false`) and `bool.filter[term]` (`DisableScoring = true`), calls `next`.
- `EnumerableFilterHandlerTests`: `CanHandle` (`true` for `int[]`/`List<string>`, `false` for `string`/`ListFilter<int>`/`int`); `Handle` emits:
  - 0 elements: `TermsQuery` with `IsVerbatim = true` (`{"terms":{"field":[]}}`),
  - 1 element: `TermQuery` optimization (`{"term":{"field":{"value":1}}}`),
  - 2+ elements: `TermsQuery` (`{"terms":{"field":[1,2]}}`),
  - `DisableScoring = true` wraps in `bool.filter`, calls `next`.

- [ ] **Step 3: Write `NullableFilterHandlerTests.cs` and `ListFilterHandlerTests.cs`**

- `NullableFilterHandlerTests`: `CanHandle` (`INullableFilter` vs others); `Handle`:
  - `IsNull = true` -> `!ExistsQuery` (`bool.must_not.exists`), does NOT call `next`.
  - `IsNotNull = true` -> `ExistsQuery` (`exists`), does NOT call `next`.
  - `DisableScoring = true` wraps in `bool.filter`.
  - Neither flag set -> leaves `QueryContainer` empty and DOES call `next`.
- `ListFilterHandlerTests`: `CanHandle` (`IListFilter` vs others); `Handle`:
  - `!HasValue()` -> empty `QueryContainer`, calls `next`.
  - 0 / 1 / N elements -> delegates to `EnumerableFilterHandler.GetQuery` (`TermsQuery` verbatim / `TermQuery` / `TermsQuery`).
  - `IsInverted = true` -> wraps in `bool.must_not`.
  - `DisableScoring = true` -> wraps inner query in `bool.filter`.

- [ ] **Step 4: Write `StringFilterHandlerTests.cs` and `RangeFilterHandlerTests.cs`**

- `StringFilterHandlerTests`: `CanHandle` (`StringFilter` vs others); `Handle`:
  - `!HasValue()` -> empty `QueryContainer`, calls `next`.
  - Non-`[Text]` property: exact -> `TermQuery`, `Contains` -> `WildcardQuery *val*`, `StartsWith` -> `WildcardQuery val*`, `EndsWith` -> `WildcardQuery *val`, `DisableScoring = true` -> wrapped in `bool.filter`.
  - `[Text]` property: exact -> `MatchPhraseQuery`, `Contains` -> `MatchQuery`, `StartsWith` -> `WildcardQuery val*`, `EndsWith` -> `WildcardQuery *val`, `// Characterization: DisableScoring = true is NOT applied when [Text] attribute is present`.
  - Flag precedence: `Contains` > `StartsWith` > `EndsWith`.
  - `IsInverted = true` wraps in `bool.must_not` (for both `[Text]` and non-`[Text]`).
- `RangeFilterHandlerTests`: `CanHandle` (`IRangeFilter` vs others); `Handle`:
  - `!HasValue()` -> empty `QueryContainer`, calls `next`.
  - `DateTime`: `Start` only (`gte`), `End` only (`lte`), both (`gte` + `lte`), `UseStartAsEquals = true` with `Start != null` -> `TermQuery`, `UseStartAsEquals = true` with `Start == null, End != null` -> falls back to `DateRangeQuery` with `lte`.
  - Numeric (`int`, `double`, `decimal`): `Start` only, `End` only, both -> `NumericRangeQuery` (`Convert.ToDouble`), `UseStartAsEquals = true` with `Start != null` -> `TermQuery` with `double` value.
  - `// Characterization: IsExclusive = true is currently ignored and still emits gte/lte`.
  - `[Number(Boost = 2.5)]` and `[Date(Boost = 1.5)]` propagate `Boost` onto the query.
  - `DisableScoring = true` wraps in `bool.filter`.

- [ ] **Step 5: Run tests**

Run: `dotnet test XSpecification.Elastic.Tests/XSpecification.Elastic.Tests.csproj`
Expected: PASS on both `net8.0` and `net10.0`.

- [ ] **Step 6: Commit**

```bash
git add XSpecification.Elastic.Tests
git commit -m "test(elastic): characterize query helpers and all Elasticsearch handlers"
```

---

### Task 7: `XSpecification.Elasticsearch` Specification Behavior & DI Tests

**Files:**
- Create: `XSpecification.Elastic.Tests/ElasticSpecificationBehaviorTests.cs`
- Create: `XSpecification.Elastic.Tests/ServiceRegistrationTests.cs`

**Interfaces:**
- Consumes: `XSpecification.Elasticsearch.SpecificationBase<TModel, TFilter>`, `XSpecification.Elasticsearch.ISpecification`, `XSpecification.Elasticsearch.ServiceRegistrationExtensions`.

- [ ] **Step 1: Write `ElasticSpecificationBehaviorTests.cs`**

Cover:
- Empty filter produces empty `QueryContainer`.
- Single and multi-field filter produces combined `bool.must` JSON with camelCase field names.
- `CombineResults` orders queries without `Bool.Filter` before queries with `Bool.Filter` (verify via custom `HandleField` returning `+new TermQuery(...)` and `new TermQuery(...)`).
- `DisablePropertyAutoHandling = true` skips auto-matched properties while running explicit `HandleField`.
- `HandleField` (delegate & nested property expression `x => x.Nested.Title` -> `"nested.title"`) and `IgnoreField`.
- `GetIndexFieldName` (both 1-type-arg and 2-type-arg overloads).
- `CreateQueryFromFilterProperty` protected wrapper: `modelProp == null`, `sourceValue == null`, `sourceValue == ""` return `null`; inner exception wrapped in `AggregateException` and logged via `ILogger`.
- Explicit `((ISpecification)spec).CreateFilterQuery((object)filter)` produces expected query.

- [ ] **Step 2: Write `ServiceRegistrationTests.cs`**

Cover:
- `AddElasticSpecification` registers the 6 default handlers in exact order: `ConstantFilterHandler`, `EnumerableFilterHandler`, `NullableFilterHandler`, `ListFilterHandler`, `StringFilterHandler`, `RangeFilterHandler`.
- `OptionsBuilder<Options>` configures `IOptions<Options>`.
- `ValidateSpecifications()`: valid specs pass, non-`SpecificationBase<,>` `ISpecification` skipped, multiple invalid specs aggregated in `AggregateException`.

- [ ] **Step 3: Run tests**

Run: `dotnet test XSpecification.Elastic.Tests/XSpecification.Elastic.Tests.csproj`
Expected: PASS on both `net8.0` and `net10.0`.

- [ ] **Step 4: Commit**

```bash
git add XSpecification.Elastic.Tests
git commit -m "test(elastic): add specification behavior and DI validation tests"
```

---

### Task 8: Coverage Audit, Gap Closure & Anomaly Catalog

**Files:**
- Modify: any test files needed to close remaining reachable coverage gaps
- Create: `docs/superpowers/specs/2026-12-14-discovered-anomalies.md`

- [ ] **Step 1: Run full solution test suite with Cobertura coverage collection**

Run: `dotnet test XSpecification.slnx --collect:"XPlat Code Coverage"`
Expected: All tests PASS across `net8.0` and `net10.0`, Cobertura XML files generated under `**/TestResults/**/coverage.cobertura.xml`.

- [ ] **Step 2: Inspect uncovered lines and branches across all 3 libraries**

Parse the Cobertura XML files for `XSpecification.Core`, `XSpecification.Linq`, and `XSpecification.Elasticsearch`. List every file with `< 100%` line or branch coverage and inspect each missed line/branch in source.

- [ ] **Step 3: Close every reachable coverage gap**

Add targeted characterization tests for any reachable uncovered line or branch. Re-run `dotnet test XSpecification.slnx --collect:"XPlat Code Coverage"` and confirm only genuinely unreachable defensive branches (or compiler-generated code such as LoggerMessage helpers) remain uncovered.

- [ ] **Step 4: Write `docs/superpowers/specs/2026-12-14-discovered-anomalies.md`**

Catalog every behavioral quirk/bug discovered during characterization (file + line reference, current behavior, why it is surprising, and which test pins it) plus any genuinely unreachable lines found in coverage audit.

- [ ] **Step 5: Final verification on clean build & both TFMs**

Run: `dotnet build XSpecification.slnx -c Release && dotnet test XSpecification.slnx`
Expected: 0 warnings, 0 errors, all tests passing on `net8.0` and `net10.0`, `git diff -- XSpecification.Core XSpecification.Linq XSpecification.Elasticsearch` is completely empty.

- [ ] **Step 6: Commit**

```bash
git add .
git commit -m "test: close remaining coverage gaps and document discovered anomalies"
```

# Discovered Anomaly Fixes Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Fix the 11 confirmed bugs/anomalies (#1, #2, #3, #5, #6, #7, #8, #9A, #10, #12, #13) across `XSpecification.Core`, `XSpecification.Linq`, and `XSpecification.Elasticsearch` using TDD and verify full green tests + coverage on `net8.0` and `net10.0`.

**Architecture:** Group fixes cleanly by library (`Core`, `Linq`, `Elasticsearch`) so each task has a tight RED -> GREEN TDD cycle and independent commit, finishing with full coverage verification and updating `2026-12-14-discovered-anomalies.md`.

**Tech Stack:** .NET 8 / .NET 10, NUnit 4, FluentAssertions 8, EF Core SQLite 9, NEST 7.17.5, coverlet.collector.

**Spec:** `docs/superpowers/specs/2026-12-14-anomaly-fixes-design.md`

## Global Constraints

- Strict TDD: update/write failing test first, watch it fail, then apply minimal production fix and watch it pass.
- Zero compiler warnings under `<TreatWarningsAsErrors>true</TreatWarningsAsErrors>` on both `net8.0` and `net10.0`.
- Do NOT alter #4 (`ListFilter<T>.IsEmpty()`) or #11 (`NullableFilterHandler` `IsNotNull` fallthrough).

## Review Focus

1. **`CheckTypeCompatibility` with raw `IEnumerable` after fixing `GetGenericElementType` (#1 + #2):** `int[]` against `int` and `int?` must pass, while `string` against `int` and `string[]` against `int` must throw `InvalidOperationException` (pinned in Task 1).
2. **`ListFilter<T>.Clone()` deep copy mutation safety (#5):** mutating the cloned `Values` list must NOT mutate the original `Values` list (pinned in Task 1).
3. **Overriding auto-matched property via `HandleField` / `IgnoreField` (#9A):** must succeed on first registration and throw `InvalidOperationException` on second registration (pinned in Task 1).
4. **Raw `int[]` filter property in default LINQ & Elasticsearch pipelines (#3):** must work end-to-end in memory, EF Core SQLite, and Elasticsearch JSON without hitting `ConstantFilterHandler` (pinned in Tasks 2 & 3).
5. **Inverted `StringFilter` (`Contains`/`StartsWith`/`EndsWith`) in both in-memory LINQ and EF Core SQLite (#10):** must exclude `null` rows AND never throw `NullReferenceException` (pinned in Task 2).

---

### Task 1: Fix `XSpecification.Core` Anomalies (#1, #2, #5, #6, #7, #9A)

**Files:**
- Modify: `XSpecification.Core/ReflectionHelper.cs`
- Modify: `XSpecification.Core/SpecificationBase.cs`
- Modify: `XSpecification.Core/ListFilter.cs`
- Modify: `XSpecification.Core/RangeFilter.cs`
- Test: `XSpecification.Core.Tests/ReflectionHelperTests.cs`, `SpecificationBaseTests.cs`, `ListFilterTests.cs`, `RangeFilterTests.cs`

- [ ] **Step 1: Update `XSpecification.Core.Tests` to assert the fixed behaviors (RED)**
  - `ReflectionHelperTests.cs`: `typeof(int).GetGenericElementType()` returns `typeof(int)`.
  - `SpecificationBaseTests.cs`:
    - `CheckTypeCompatibility("not-an-int", typeof(int))` and `CheckTypeCompatibility(new[] { "a" }, typeof(int))` throw `InvalidOperationException`; `CheckTypeCompatibility(new[] { 1, 2 }, typeof(int))` and `CheckTypeCompatibility(new[] { 1, 2 }, typeof(int?))` succeed.
    - Both `HandleField(delegate)` and `HandleField(entityProp)` allow overriding auto-matched `Id` once and throw `InvalidOperationException` on duplicate explicit registration.
  - `ListFilterTests.cs`:
    - `Remove()` on null `Values` leaves `Values == null` (`IsEmpty() == true`).
    - `Reset()` resets `IsInverted = false`.
    - `Clone()` copies `IsInverted` and creates an independent `List<T>` copy (mutating clone does not mutate original).
  - `RangeFilterTests.cs`:
    - `Clone()` copies `IsExclusive = true`.
    - `Reset()` resets `IsExclusive = false`.

- [ ] **Step 2: Run `dotnet test XSpecification.Core.Tests` and verify tests fail (RED)**
- [ ] **Step 3: Implement fixes #1, #2, #5, #6, #7, #9A in `XSpecification.Core`**
- [ ] **Step 4: Run `dotnet test XSpecification.Core.Tests` and verify all pass (GREEN)**
- [ ] **Step 5: Commit**

```bash
git add XSpecification.Core XSpecification.Core.Tests
git commit -m "fix(core): resolve ReflectionHelper, SpecificationBase, ListFilter, and RangeFilter anomalies"
```

---

### Task 2: Fix `XSpecification.Linq` Anomalies (#3, #10, #13)

**Files:**
- Modify: `XSpecification.Linq/Handlers/ConstantFilterHandler.cs`
- Modify: `XSpecification.Linq/Handlers/StringFilterHandler.cs`
- Modify: `XSpecification.Linq/Handlers/ExpressionExtensions.cs`
- Modify: `XSpecification.Linq/Handlers/EnumerableFilterHandler.cs`
- Modify: `XSpecification.Linq/Handlers/RangeFilterHandler.cs`
- Test: `XSpecification.Linq.Tests/Handlers/ConstantFilterHandlerTests.cs`, `StringFilterHandlerTests.cs`, `ExpressionExtensionsTests.cs`, `LinqSpecificationBehaviorTests.cs`

- [ ] **Step 1: Update `XSpecification.Linq.Tests` to assert the fixed behaviors (RED)**
  - `ConstantFilterHandlerTests.cs`: `CanHandle` returns `false` for `new[] { 1, 2 }`.
  - `StringFilterHandlerTests.cs`: inverted `Contains`/`StartsWith`/`EndsWith` exclude `null` rows (match only non-null non-matching rows, e.g., `[4]`, `[3, 4]`, `[2, 4]`).
  - `LinqSpecificationBehaviorTests.cs`:
    - Inverted `Contains` matches `[4]` (excludes `null` row 3) in both in-memory and EF Core SQLite.
    - Raw `int[]` property in default pipeline filters matching rows `[1, 2]` in both in-memory and EF Core SQLite.
  - `ExpressionExtensionsTests.cs`: call `ExpressionExtensions.CreateClosure(...)`.

- [ ] **Step 2: Run `dotnet test XSpecification.Linq.Tests` and verify failure (RED)**
- [ ] **Step 3: Implement fixes #3, #10, #13 in `XSpecification.Linq`**
- [ ] **Step 4: Run `dotnet test XSpecification.Linq.Tests` and verify all pass (GREEN)**
- [ ] **Step 5: Commit**

```bash
git add XSpecification.Linq XSpecification.Linq.Tests
git commit -m "fix(linq): resolve ConstantFilterHandler, inverted StringFilter, and CreateClosure typo"
```

---

### Task 3: Fix `XSpecification.Elasticsearch` Anomalies (#3, #8, #12)

**Files:**
- Modify: `XSpecification.Elasticsearch/Handlers/ConstantFilterHandler.cs`
- Modify: `XSpecification.Elasticsearch/Handlers/RangeFilterHandler.cs`
- Modify: `XSpecification.Elasticsearch/Handlers/StringFilterHandler.cs`
- Test: `XSpecification.Elastic.Tests/Handlers/ConstantFilterHandlerTests.cs`, `RangeFilterHandlerTests.cs`, `StringFilterHandlerTests.cs`, `ElasticSpecificationBehaviorTests.cs`

- [ ] **Step 1: Update `XSpecification.Elastic.Tests` to assert the fixed behaviors (RED)**
  - `ConstantFilterHandlerTests.cs`: `CanHandle` returns `false` for `new[] { 1, 2 }`.
  - `RangeFilterHandlerTests.cs`: `IsExclusive = true` emits `gt`/`lt` for both numeric (`{"range":{"score":{"gt":10.0,"lt":20.0}}}`) and `DateTime` (`{"range":{"createdAt":{"gt":"...","lt":"..."}}}`).
  - `StringFilterHandlerTests.cs`: `[Text]` property with `DisableScoring = true` wraps in `{"bool":{"filter":[{"match":...}]}}`.
  - `ElasticSpecificationBehaviorTests.cs`: raw `int[]` property in default pipeline emits `{"terms":{"id":[1,2]}}` (single item emits `{"term":{"id":{"value":1}}}`).

- [ ] **Step 2: Run `dotnet test XSpecification.Elastic.Tests` and verify failure (RED)**
- [ ] **Step 3: Implement fixes #3, #8, #12 in `XSpecification.Elasticsearch`**
- [ ] **Step 4: Run `dotnet test XSpecification.Elastic.Tests` and verify all pass (GREEN)**
- [ ] **Step 5: Commit**

```bash
git add XSpecification.Elasticsearch XSpecification.Elastic.Tests
git commit -m "fix(elastic): resolve ConstantFilterHandler, exclusive RangeFilter, and StringFilter DisableScoring"
```

---

### Task 4: Final Verification, Coverage Re-Check & Anomaly Catalog Update

**Files:**
- Modify: `docs/superpowers/specs/2026-12-14-discovered-anomalies.md`

- [ ] **Step 1: Update `2026-12-14-discovered-anomalies.md` with status of all 13 items (Fixed / Intended)**
- [ ] **Step 2: Run full Release build + full test suite with Cobertura coverage across `net8.0` and `net10.0`**

Run: `dotnet build XSpecification.slnx -c Release && dotnet test XSpecification.slnx --collect:"XPlat Code Coverage"`
Expected: 0 warnings, 0 errors, all tests PASS on both TFMs, 100.00% line coverage across `XSpecification.Core`, `XSpecification.Linq`, and `XSpecification.Elasticsearch`.

- [ ] **Step 3: Commit documentation update**

```bash
git add docs/superpowers/specs/2026-12-14-discovered-anomalies.md
git commit -m "docs: update anomaly catalog with resolution statuses"
```

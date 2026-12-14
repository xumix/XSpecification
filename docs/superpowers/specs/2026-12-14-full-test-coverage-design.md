# Full Characterization Test Coverage Design

## Intent & Why

Lock down the complete current runtime behavior of all three libraries in the `XSpecification` solution (`XSpecification.Core`, `XSpecification.Linq`, `XSpecification.Elasticsearch`) with an exhaustive characterization test suite before upcoming refactoring and modernization (Phase 2/3 analyzer cleanup, AOT/source-generator work, and potential new Elasticsearch 8.x backend).

Today's test suite consists mainly of smoke tests ("does not throw" / `.Should().NotBeNull()`) across `XSpecification.Linq.Tests` and `XSpecification.Elastic.Tests`, with no dedicated test project for `XSpecification.Core`. Refactoring on top of smoke tests risks silently changing filtering semantics, generated expressions, or serialized Elasticsearch queries.

## Goals

1. **Dedicated test project per library**: Add `XSpecification.Core.Tests` (registered in `XSpecification.slnx`) and expand `XSpecification.Linq.Tests` and `XSpecification.Elastic.Tests`.
2. **True behavioral assertions (not smoke tests)**:
   - `XSpecification.Core`: assert exact state transitions, return values, exceptions, reflection behavior, expression merging, pipeline execution order, and DI registration.
   - `XSpecification.Linq`: assert exact matching/non-matching records on controlled datasets for both in-memory `IQueryable` (`AsQueryable()`) and EF Core SQLite, plus expression-tree/handler behavior for every branch.
   - `XSpecification.Elasticsearch`: assert both `Nest.QueryContainer` structure and serialized JSON via `QueryHelpers.ToPrettyString()` for every handler, attribute, scoring mode, and combination.
3. **Full line and branch coverage**: Target near-100% line and branch coverage across all three libraries (excluding genuinely unreachable defensive branches, which must be documented if any exist), verified via `coverlet.collector` on both `net8.0` and `net10.0`.
4. **Catalog of discovered anomalies**: Document every bug, quirk, or surprising edge case observed in current production code with inline comments in the corresponding characterization test and a summary list in the final report (or a dedicated markdown note).

## Non-Goals

- **No production code changes**: Zero edits to `XSpecification.Core`, `XSpecification.Linq`, or `XSpecification.Elasticsearch` (Option A — strict characterization).
- **No bug fixes**: Any bugs discovered are locked down as current behavior and reported for separate follow-up tasks.
- **No live Elasticsearch / Docker integration tests**: Query verification is performed deterministically against NEST `QueryContainer` and serialized JSON.
- **No new NuGet dependencies**: Reuse existing centrally managed packages (`NUnit` 4, `FluentAssertions` 8, `NSubstitute` 6, `AutoFixture.NUnit4`, `Microsoft.EntityFrameworkCore.Sqlite`, `coverlet.collector`).

## Anti-Goals

- Tests that only check `NotBeNull()` or "does not throw" without asserting filtering outcomes or generated query content.
- Tests that depend on random `AutoFixture` values for behavioral assertions (keep existing smoke tests if helpful, but all characterization tests must use deterministic data).
- Suppressing compiler/analyzer warnings globally beyond the existing test `Directory.Build.props` (`CA1707` for underscore test names).

## Constraints

- Solution file: `XSpecification.slnx` (XML `.slnx` format).
- Multi-targeting: every test project targets `net8.0;net10.0` with `<Nullable>enable</Nullable>`, `<IsPackable>false</IsPackable>`, `<RollForward>LatestMajor</RollForward>`.
- Central package management (`Directory.Packages.props`) and solution-level `Directory.Build.props` with `<TreatWarningsAsErrors>true</TreatWarningsAsErrors>`.
- New `XSpecification.Core.Tests` must include a local `Directory.Build.props` matching `XSpecification.Linq.Tests/Directory.Build.props` (`<NoWarn>$(NoWarn);CA1707</NoWarn>`).
- Existing tests in `XSpecification.Linq.Tests` and `XSpecification.Elastic.Tests` must continue to pass (moving `ParameterVisitorTests` to `XSpecification.Core.Tests` is allowed as long as all existing test cases remain covered).

## Approaches Considered

### Approach 1 (Selected): Three-Project Modular Structure + Behavioral Characterization (Unit + In-Memory/SQLite LINQ + NEST JSON)
- Add `XSpecification.Core.Tests` to `XSpecification.slnx` and expand `XSpecification.Linq.Tests` and `XSpecification.Elastic.Tests`.
- Organize tests per component/handler with deterministic datasets, EF Core SQLite queries for LINQ, and `QueryContainer` + `QueryHelpers.ToPrettyString()` JSON assertions for Elasticsearch.
- **Trade-offs**: Fast (seconds), zero external dependencies (no Docker), 1:1 symmetry between libraries and test projects, high line/branch coverage. Does not execute queries against a live Elasticsearch 7.x server.

### Approach 2: Approach 1 + Testcontainers Live Elasticsearch Integration Tests
- Adds Docker-based Elasticsearch 7.x container tests executing real `Search` queries.
- **Trade-offs**: Verifies live ES 7.x engine compatibility, but requires Docker locally and in CI, adds new NuGet dependencies, slows feedback loops, and does not increase C# code coverage over Approach 1.

### Approach 3: Keep Only Two Test Projects (No `XSpecification.Core.Tests`)
- Place all Core tests inside `XSpecification.Linq.Tests`.
- **Trade-offs**: Avoids modifying `XSpecification.slnx`, but breaks 1:1 library/test symmetry and couples Core tests to LINQ/EF Core dependencies.

**Why Approach 1**: Matches the user's goal of strict, fast, reproducible behavioral characterization with clean project isolation for future refactoring.

## Coverage Scope & Behavioral Matrix

### 1. `XSpecification.Core` (`XSpecification.Core.Tests`)
- **`ListFilter<T>`**: all 3 constructors (default, `params T[]?`, `IEnumerable<T>?`), `ElementType`, `Count`, `IsInverted`, `IsNull`/`IsNotNull` mutual exclusion, `Values` & explicit `IListFilter.Values`, implicit conversions (`T`, `T[]?`, `List<T>?`), `Add` (null guard, lazy init, multiple items), `Remove` (null guard, lazy init, missing/existing items), `ClearValues` (null vs non-null), `Reset` (documenting that `IsInverted` is not reset), `Clone` & `ICloneable.Clone` (documenting shallow `Values` reference and uncopied `IsInverted`), `GetEnumerator` & `IEnumerable.GetEnumerator` (null vs populated), `HasValue`, `IsEmpty` (documenting `Values == null` semantics even for empty list), `ToString` (empty vs populated).
- **`RangeFilter<T>`**: `ElementType`, `Start`/`End`, `IsExclusive`, `UseStartAsEquals`, `IsNull`/`IsNotNull` mutual exclusion, explicit `IRangeFilter.Start`/`End`, `Clone` (documenting uncopied `IsExclusive`), `HasValue` (all combinations), `Reset` (documenting `IsExclusive` not reset), `ToString` (empty vs populated).
- **`StringFilter`**: both constructors, implicit conversion from `string`, `IsInverted`, `Contains`, `StartsWith`, `EndsWith`, `IsNull`/`IsNotNull` mutual exclusion, `Value`, `Clone` & `ICloneable.Clone`, `HasValue`, `IsEmpty` (null/empty/non-empty), `Reset`, `ToString` (empty vs populated).
- **`Options`**: default and mutated `DisablePropertyAutoHandling`.
- **`ParameterVisitor`**: constructor null guards and mismatched lengths (`InvalidOperationException`), `Merge` (generic & non-generic), `AndAlso` (generic & non-generic), `OrElse` (generic & non-generic), multi-parameter expressions, unbound/foreign parameters preserved untouched.
- **`ReflectionHelper`**:
  - `GetClosedOfOpenGeneric`: direct match, multi-level inheritance, non-matching, `null`, `typeof(object)`.
  - `GetPropertyInfo`: valid property, boxed value-type (`UnaryExpression` `Convert`), null expression (`ArgumentNullException`), field/method expression (`InvalidCastException` / `ArgumentException`).
  - `GetMemberInfo`: property, field, method call, unary convert, invalid expression (`ArgumentException`).
  - `IsNullable`: reference types, `Nullable<T>`, non-nullable value types.
  - `ToArray`: `null` returns `null`, typed casting of `IEnumerable` to target element type array.
  - `CallGenericMethod`: null instance (`ArgumentNullException`), instance & static generic methods, missing method (`MissingMethodException`), ambiguous method (`AmbiguousMatchException`).
  - `GetGenericElementType`: arrays, `IEnumerable<T>`, `List<T>` / derived interfaces, inherited generic collections, non-enumerable types (returns self).
- **`FilterHandlerCollection` & `FilterHandlerCollectionEnumerator`**: `AddBefore<T>` / `AddAfter<T>` (valid & missing anchor throwing `ArgumentException`), `GetEnumerator` (generic & non-generic), `MoveNext` (empty, single, multiple, past-end), `Current` before `MoveNext` and after end (`InvalidOperationException`), `Reset`, `Dispose`.
- **`FilterHandlerPipelineBase<TContext>`**: empty pipeline, multi-handler execution order, `CanHandle == false` skips handler and calls `next`, handler short-circuiting by omitting `next`, lazy pipeline caching across multiple `Execute` calls, missing DI registration throws.
- **`RegistrationConfigurator<TSpec, TFilterCollection>`**: `AddSpecification<T>`, `AddSpecifications(params Type[])`, `Specifications` snapshot, `Services`, `FilterHandlers`, `Configure()` registers handlers as singleton and specs as transient `TSpec` + singleton concrete type.
- **`SpecificationBase<TModel, TFilter, TResult>`**:
  - Auto-handling matching properties (skipping null and empty string `""`).
  - `DisablePropertyAutoHandling = true` skips auto-handling while still invoking explicit handlers.
  - `HandleField(filterProp, delegate)` removes from `UnmatchedProps` and throws `InvalidOperationException` on duplicate or already-matched property.
  - `HandleField(filterProp, entityProp)` maps mismatched property names; documents current behavior when called on already-handled/matched property (does not throw because `List.Remove` returns `false` instead of throwing).
  - `IgnoreField(filterProp)` suppresses unmatched property error.
  - `CheckUnhandledProperties()` throws `InvalidOperationException` listing all unmatched properties.
  - `GetPropertyFilterType` (plain value, `string`, `IFilter`, non-string/non-IFilter `IEnumerable`).
  - `CheckTypeCompatibility` (matching type, enumerable edge branch, mismatch throwing `InvalidOperationException`).

### 2. `XSpecification.Linq` (`XSpecification.Linq.Tests`)
- **`ConstantFilterHandler`**: `CanHandle` (`IFilter` vs non-`IFilter`, documenting raw `IEnumerable` match), equality filtering for value types, nullable value types, strings, enums, dates (in-memory & EF Core SQLite).
- **`EnumerableFilterHandler`**: `CanHandle` (`IEnumerable` non-string non-`IListFilter`, vs `string`, `IListFilter`, scalar), direct handler execution and custom pipeline ordering (documenting interaction with `ConstantFilterHandler` in default pipeline), empty/single/multiple items, nullable model properties, in-memory & EF Core SQLite.
- **`NullableFilterHandler`**: `CanHandle` (`INullableFilter` vs others), `IsNull = true` and `IsNotNull = true` on nullable reference type (`string`) and nullable value type (`int?`, `DateTime?`), `IsNull = true` on non-nullable value type (`int` -> `AlwaysFalseExpression`), `IsNotNull = true` on non-nullable value type (returns `null` and calls `next`), short-circuiting (does NOT call `next` when expression produced; calls `next` when neither flag set).
- **`ListFilterHandler`**: `CanHandle` (`IListFilter` vs others), `!HasValue()` returns `null`, `Values` with 0/1/N items, `IsInverted = true` (`!Contains`), nullable model properties, in-memory & EF Core SQLite.
- **`StringFilterHandler`**: `CanHandle` (`StringFilter` vs others), `!HasValue()` returns `null`, exact match, `Contains`, `StartsWith`, `EndsWith`, flag precedence (`Contains` > `StartsWith` > `EndsWith`), null-safety check on `Contains`/`StartsWith`/`EndsWith` when model string is `null`, `IsInverted = true` with each mode (including `!(x.Name != null && x.Name.Contains(...))` matching `null` rows — characterize explicitly!), direct `IsNull`/`IsNotNull` branches when `NullableFilterHandler` is bypassed, in-memory & EF Core SQLite.
- **`RangeFilterHandler`**: `CanHandle` (`IRangeFilter` vs others), `!HasValue()` returns `null`, inclusive & exclusive (`IsExclusive`) bounds for: `Start` only, `End` only, both `Start` & `End`, neither (`IsNull`/`IsNotNull` bypassed -> `null`), `UseStartAsEquals = true` (with `Start` set and with `Start == null` & `End` set), non-nullable vs nullable model properties (`int`, `int?`, `DateTime`, `DateTime?`, `decimal`), in-memory & EF Core SQLite.
- **`ExpressionExtensions.CreateClousre`**: same target type (`object`) vs converted target type (value type, nullable, string, `IEnumerable<T>`).
- **`KnownExpressions<TModel>`**: `AlwaysFalseExpression` returns `false`, `DoNothing` returns `true`.
- **`SpecificationBase<TModel, TFilter>`**:
  - `CreateFilterExpression` combining 0, 1, and multiple active filters with AND semantics and `ExpressionOptimizer`.
  - Empty filter returns predicate matching all items.
  - `DisablePropertyAutoHandling = true` via `Options`.
  - `HandleField` (custom delegate & property-to-property mapping, including nested property access if supported) and `IgnoreField`.
  - `CreateExpressionFromFilterProperty` protected wrapper (null `modelProp`, null `sourceValue`, empty string `""`, exception wrapping in `AggregateException` + logging).
  - Explicit `ISpecification.CreateFilterExpression(object)`.
- **`ServiceRegistrationExtensions`**:
  - `AddLinqSpecification`: default handler registration order (all 6 handlers), custom handler insertion (`AddFirst`/`AddLast`/`AddBefore`/`AddAfter`), options configuration via returned `OptionsBuilder<Options>`.
  - `ValidateSpecifications`: succeeds when all registered specs are valid, skips custom `ISpecification` not inheriting `SpecificationBase<,>`, aggregates failures across multiple invalid specs into `AggregateException`.

### 3. `XSpecification.Elasticsearch` (`XSpecification.Elastic.Tests`)
- **`ExpressionMemberVisitor` & `QueryHelpers`**:
  - `GetPropertyExpressionPath`: `null`, single property, nested properties (`x => x.Child.Name`), ordering from root to leaf.
  - `GetPropertyPathParts`: `null`, single, nested.
  - `GetPropertyPath`: camelCase naming strategy, custom naming strategy, invalid expression wrapping in `InvalidOperationException`.
  - `ToPrettyString`: produces valid non-empty JSON for `QueryContainer`.
- **`ConstantFilterHandler`**: `CanHandle`, `TermQuery` generation, `DisableScoring = false` vs `true` (`+query` wrapped in `bool.filter`), serialized JSON verification.
- **`EnumerableFilterHandler`**: `CanHandle`, 0 elements (`TermsQuery` with `IsVerbatim = true`), 1 element (`TermQuery`), 2+ elements (`TermsQuery`), `DisableScoring = false` vs `true`, type casting via `ToArray`, serialized JSON verification.
- **`NullableFilterHandler`**: `CanHandle`, `IsNull = true` (`!ExistsQuery` -> `bool.must_not.exists`), `IsNotNull = true` (`ExistsQuery`), neither (returns `null` and calls `next`), short-circuiting when query produced, `DisableScoring = false` vs `true`, serialized JSON verification.
- **`ListFilterHandler`**: `CanHandle`, `!HasValue()` returns `null`, 0/1/N elements, `IsInverted = true` (`!query`), `DisableScoring = false` vs `true`, serialized JSON verification.
- **`StringFilterHandler`**: `CanHandle`, `!HasValue()` returns `null`, non-`[Text]` property vs `[Text]` property across:
  - exact (`TermQuery` vs `MatchPhraseQuery`),
  - `Contains` (`WildcardQuery *val*` vs `MatchQuery`),
  - `StartsWith` (`WildcardQuery val*` for both),
  - `EndsWith` (`WildcardQuery *val` for both),
  - flag precedence (`Contains` > `StartsWith` > `EndsWith`),
  - `IsInverted = true` across modes,
  - `DisableScoring = true` applies ONLY when `!isFullText` (characterize explicitly!),
  - serialized JSON verification.
- **`RangeFilterHandler`**: `CanHandle`, `!HasValue()` returns `null`, `DateTime` (`DateRangeQuery` for Start/End/Both, `TermQuery` for `UseStartAsEquals && Start != null`) vs numeric (`int`/`double`/`decimal` -> `NumericRangeQuery` / `TermQuery` via `Convert.ToDouble`), documenting that `IsExclusive` is currently ignored, `[Number(Boost = ...)]` and `[Date(Boost = ...)]` attribute propagation, `DisableScoring = false` vs `true`, serialized JSON verification.
- **`SpecificationBase<TModel, TFilter>`**:
  - `CreateFilterQuery` combining 0, 1, and multiple filters.
  - `CombineResults` ordering of `Bool.Filter` queries vs non-filter queries.
  - `DisablePropertyAutoHandling = true`.
  - `HandleField` (custom delegate & property mapping including nested property path `child.name`) and `IgnoreField`.
  - `GetIndexFieldName` (both overloads) and `CreateQueryFromFilterProperty` (null/empty guards, `AggregateException` wrapping + logging).
  - Explicit `ISpecification.CreateFilterQuery(object)`.
- **`ServiceRegistrationExtensions`**:
  - `AddElasticSpecification`: default handler registration order (all 6 handlers), custom handlers, `OptionsBuilder<Options>`.
  - `ValidateSpecifications`: valid specs pass, non-`SpecificationBase<,>` `ISpecification` skipped, multiple invalid specs aggregated in `AggregateException`.

## Verification & Coverage Strategy

1. Run `dotnet test --collect:"XPlat Code Coverage"` across the entire solution (`net8.0` and `net10.0`).
2. Parse the Cobertura XML coverage reports for `XSpecification.Core`, `XSpecification.Linq`, and `XSpecification.Elasticsearch` to inspect every uncovered line and branch.
3. Add targeted characterization tests until all reachable lines and branches are covered (and document any genuinely unreachable lines, e.g., the `catch` in `SpecificationBase.HandleField<TFilterProp, TModelProp>` where `List<string>.Remove` cannot throw).
4. Ensure `dotnet build` and `dotnet test` pass with zero warnings on both `net8.0` and `net10.0`.
5. Produce a concise summary of all discovered behavioral anomalies/bugs in the final handoff.

## Left to the Builder

- Exact test class/file decomposition within each test project (e.g., grouping small related types or splitting one file per handler).
- Specific test fixture model/filter definitions and deterministic sample dataset values.
- Whether to keep existing smoke tests intact alongside the new characterization tests or clean up duplicate helper types (as long as no existing test behavior is lost).
- Helper methods for JSON comparison in `XSpecification.Elastic.Tests` (e.g., `JToken.Parse` normalization via `Newtonsoft.Json` already referenced by `XSpecification.Elasticsearch`).

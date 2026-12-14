---
last_mapped_commit: 79e6de614388894212d61ab03e156abaf737a436
last_mapped_at: 2026-12-14
---
# Codebase Concerns

**Analysis Date:** 2026-12-14

## Tech Debt

**Reflection & Dynamic Code Generation Blocking NativeAOT / Trimming:**
- Issue: `SpecificationBase<TModel, TFilter, TResult>` relies on `Type.GetProperties`, `MakeGenericMethod`, `Expression.Compile()`, and `PropertyInfo.GetValue()`. `IsTrimmable` and `IsAotCompatible` are intentionally disabled in `XSpecification.Core/XSpecification.Core.csproj`, and `[RequiresUnreferencedCode]` / `[RequiresDynamicCode]` attributes are applied to `XSpecification.Core/SpecificationBase.cs`. `XSpecification.Core/ReflectionHelper.cs` (`ToArray`) also calls `MakeGenericMethod(...).Invoke(...)` without caching.
- Files: `XSpecification.Core/XSpecification.Core.csproj`, `XSpecification.Core/SpecificationBase.cs`, `XSpecification.Core/ReflectionHelper.cs`, `XSpecification.Linq/Handlers/EnumerableFilterHandler.cs`
- Impact: Consumers targeting NativeAOT or trimmed self-contained deployments receive trim/AOT warnings and risk runtime `MissingMethodException` / `PlatformNotSupportedException` failures.
- Fix approach: Replace runtime reflection discovery and `BuildDispatcher` thunks with a Roslyn incremental source generator that emits strongly typed property dispatchers at compile time.

**Legacy 1.x Compatibility Surface Scheduled for 3.0 Removal:**
- Issue: Obsolete types, constructors, members, and typos remain in the public API alongside `#pragma warning disable CS0618` suppressions in DI registration:
  - `XSpecification.Core/Options.cs` (`Options` class, `[Obsolete]`)
  - `XSpecification.Core/SpecificationBase.cs` (`protected internal IList<string> UnmatchedProps`, `[Obsolete]`)
  - `XSpecification.Linq/SpecificationBase.cs` and `XSpecification.Elasticsearch/SpecificationBase.cs` (`IOptions<Options>` constructor overloads, `[Obsolete]`)
  - `XSpecification.Linq/Handlers/ExpressionExtensions.cs` (`CreateClousre` typo alias, `[Obsolete]`)
  - `XSpecification.Linq/ServiceRegistrationExtensions.cs` and `XSpecification.Elasticsearch/ServiceRegistrationExtensions.cs` (`TryAddSingleton` for legacy `IOptions<Options>`)
- Files: `XSpecification.Core/Options.cs`, `XSpecification.Core/SpecificationBase.cs`, `XSpecification.Linq/SpecificationBase.cs`, `XSpecification.Elasticsearch/SpecificationBase.cs`, `XSpecification.Linq/Handlers/ExpressionExtensions.cs`, `XSpecification.Linq/ServiceRegistrationExtensions.cs`, `XSpecification.Elasticsearch/ServiceRegistrationExtensions.cs`
- Impact: Increases DI registration complexity; if both LINQ and Elasticsearch backends are registered with different `DisablePropertyAutoHandling` values, `TryAddSingleton` causes the first backend to silently win for legacy `IOptions<Options>` consumers.
- Fix approach: Remove all `[Obsolete]` 1.x shims and `#pragma warning disable CS0618` blocks in the 3.0 major release.

**Broad Analyzer Suppressions & Broken XML Doc References:**
- Issue: `Directory.Build.props` globally suppresses 33 compiler/analyzer warnings (`CS1591`, `CS1574`, `CA1031`, `CA1848`, `CA2254`, etc.). Suppressing `CS1574` hides broken XML doc `<see cref>` references such as `<see cref="FilterHandlerPipeline{TModel}"/>` on the non-generic `FilterHandlerPipeline` in `XSpecification.Elasticsearch/Pipeline/FilterHandlerPipeline.cs:13`. `XSpecification.Linq/SpecificationBase.cs:106-109` uses positional log templates (`{0}`, `{1}`, `{2}`) instead of named structured log properties (unlike `XSpecification.Elasticsearch/SpecificationBase.cs:146-151`).
- Files: `Directory.Build.props`, `XSpecification.Elasticsearch/Pipeline/FilterHandlerPipeline.cs`, `XSpecification.Linq/SpecificationBase.cs`
- Impact: Broken API docs slip past `TreatWarningsAsErrors`, and LINQ error logs lose structured property names in observability sinks.
- Fix approach: Fix broken crefs and re-enable `CS1574`; convert `XSpecification.Linq/SpecificationBase.cs:107` to a `[LoggerMessage]` or named structured template; audit and trim `NoWarn` entries incrementally.

**Dead Method Parameter & Unnecessary `AggregateException` Wrapping:**
- Issue: `XSpecification.Linq/Handlers/ConstantFilterHandler.cs:49-67` accepts `Type filterPropertyType`, validates it for null, and never uses it. Both `XSpecification.Linq/SpecificationBase.cs:108` and `XSpecification.Elasticsearch/SpecificationBase.cs:152` catch any single handler exception and wrap it in `new AggregateException(..., e)`.
- Files: `XSpecification.Linq/Handlers/ConstantFilterHandler.cs`, `XSpecification.Linq/SpecificationBase.cs`, `XSpecification.Elasticsearch/SpecificationBase.cs`
- Impact: Callers handling specification build errors must unwrap `AggregateException` for single failures, and `ConstantFilterHandler.GetExpression` carries an unused parameter in its protected-internal signature.
- Fix approach: Introduce a dedicated `SpecificationException` (or preserve the exception with context in `InvalidOperationException`) in 3.0, and remove the unused `filterPropertyType` parameter.

**Duplicated Handler Boilerplate & Redundant Compatibility Checks:**
- Issue: Every built-in handler across `XSpecification.Linq/Handlers/` and `XSpecification.Elasticsearch/Handlers/` repeats the same `ReflectionHelper.CheckModelCompatibility(...)` guard. Because `NullableFilterHandler` runs before `BoolFilterHandler`, `ListFilterHandler`, `StringFilterHandler`, and `RangeFilterHandler` in the pipeline, every `INullableFilter` property triggers `CheckModelCompatibility` twice per evaluation.
- Files: `XSpecification.Linq/Handlers/NullableFilterHandler.cs`, `XSpecification.Linq/Handlers/BoolFilterHandler.cs`, `XSpecification.Linq/Handlers/ListFilterHandler.cs`, `XSpecification.Linq/Handlers/StringFilterHandler.cs`, `XSpecification.Linq/Handlers/RangeFilterHandler.cs`, `XSpecification.Elasticsearch/Handlers/NullableFilterHandler.cs`, `XSpecification.Elasticsearch/Handlers/BoolFilterHandler.cs`, `XSpecification.Elasticsearch/Handlers/ListFilterHandler.cs`, `XSpecification.Elasticsearch/Handlers/StringFilterHandler.cs`, `XSpecification.Elasticsearch/Handlers/RangeFilterHandler.cs`
- Impact: Redundant reflection work on every filter evaluation and duplicated maintenance surface across 14 handler files.
- Fix approach: Run `CheckModelCompatibility` once in `SpecificationBase.CreateResultFromFilterProperty` (or via a single pipeline pre-validation step) rather than inside each handler.

## Known Bugs

**`RangeFilterHandler` Divergence When `UseStartAsEquals = true` and `Start == null` (with `End != null`):**
- Symptoms: In LINQ, a `RangeFilter<T>` with `UseStartAsEquals = true`, `Start = null`, and `End = <value>` generates `x => false` (for non-nullable model properties) or `x => x.Prop == null` (for nullable model properties). In Elasticsearch, the same filter returns `null` (no clause / match-all).
- Files: `XSpecification.Linq/Handlers/RangeFilterHandler.cs:52-63`, `XSpecification.Elasticsearch/Handlers/RangeFilterHandler.cs:62-81`
- Trigger: Instantiate `new RangeFilter<int> { End = 10, UseStartAsEquals = true }` and evaluate against both backends.
- Workaround: Always check `Start.HasValue` before setting `UseStartAsEquals = true`, or guard `if (rangeFilter.Start is null) return null;` in `XSpecification.Linq/Handlers/RangeFilterHandler.cs:57` to match Elasticsearch.

**`CombineOr` Promotes Non-Scoring Filter Branch to Scoring When Mixed with a Scoring Branch:**
- Symptoms: When `OrGroup` or `SpecificationCompositionExtensions.Or` combines one scoring query (e.g., `MatchQuery` from a full-text field) with one non-scoring query (`BoolQuery { Filter = [termQuery] }`), `UnwrapNonScoringBranch` unwraps the single `Filter` clause into a raw `TermQuery` inside `BoolQuery.Should`, turning a non-scoring filter into a scoring `should` clause.
- Files: `XSpecification.Elasticsearch/SpecificationCompositionExtensions.cs:113-128`, `XSpecification.Elasticsearch/SpecificationCompositionExtensions.cs:192-203`
- Trigger: Call `OrGroup(f => f.Query, m => m.FullTextTitle, m => m.KeywordCode)` with `DisableScoring = true` globally and `ConfigureField(m => m.FullTextTitle, isFullText: true)`.
- Workaround: Only call `UnwrapNonScoringBranch` when `allNonScoring` is `true`; keep non-scoring branches wrapped in `BoolQuery { Filter = [...] }` when mixed with scoring branches.

**`ReflectionHelper.GetGenericElementType` Returns `null` for `typeof(Array)`:**
- Symptoms: Passing `typeof(Array)` (the abstract base class) hits `if (typeof(Array).IsAssignableFrom(type)) return type.GetElementType()!;`, which returns `null` despite the non-nullable `Type` return annotation.
- Files: `XSpecification.Core/ReflectionHelper.cs:119-122`
- Trigger: Call `typeof(Array).GetGenericElementType()`.
- Workaround: Guard with `if (type.IsArray)` instead of `typeof(Array).IsAssignableFrom(type)` (matching `TryGetEnumerableElementType` at line 164).

**Single-Pass Non-Generic `IEnumerable` Consumed During Validation:**
- Symptoms: `ReflectionHelper.CheckModelCompatibility` iterates non-generic `IEnumerable` instances (`foreach (var item in enumerable)`) to validate element types before the handler iterates the same enumerable to build the query/expression.
- Files: `XSpecification.Core/ReflectionHelper.cs:260-276`, `XSpecification.Linq/Handlers/EnumerableFilterHandler.cs:89`, `XSpecification.Elasticsearch/Handlers/EnumerableFilterHandler.cs:118`
- Trigger: Pass a custom single-pass non-generic `IEnumerable` (iterator that cannot be reset) as a filter property value.
- Workaround: Materialize filter collections (e.g., `List<T>` or `T[]`) before passing to specifications.

## Security Considerations

**Elasticsearch Wildcard Injection & Regex/Wildcard DoS:**
- Risk: `XSpecification.Elasticsearch/Handlers/StringFilterHandler.cs:82-92` interpolates raw `stringFilter.Value` directly into `WildcardQuery` (`$"*{value}*"`, `$"{value}*"`, `$"*{value}"`) without escaping Elasticsearch wildcard metacharacters (`*`, `?`, `\`). Untrusted user input can inject arbitrary wildcards to bypass intended substring/prefix/suffix matching or send pathological patterns (e.g., `a*b*c*d*e*f*`) that cause severe CPU spikes / DoS on Elasticsearch data nodes.
- Files: `XSpecification.Elasticsearch/Handlers/StringFilterHandler.cs:78-96`
- Current mitigation: None. `Value` is passed verbatim to `WildcardQuery`.
- Recommendations: Escape `\`, `*`, and `?` in `value` before constructing `WildcardQuery` (or provide an opt-in raw wildcard flag with default escaping), and document/enforce maximum input length guidelines for `StringFilter.Value` in user-facing APIs.

**Leading-Wildcard Queries Enabled by Default on Non-FullText Fields:**
- Risk: `StringFilter { Contains = true }` and `StringFilter { EndsWith = true }` generate leading-wildcard `WildcardQuery` (`*value*` / `*value`) whenever `IsFullText` is `false` (the default). On large `keyword` indices without `wildcard` field mapping, an attacker can degrade cluster responsiveness via normal search endpoints.
- Files: `XSpecification.Elasticsearch/Handlers/StringFilterHandler.cs:80-92`
- Current mitigation: Callers can opt into `ConfigureField(m => m.Field, isFullText: true)` to switch `Contains` to `MatchQuery`, but `EndsWith` always emits a leading `WildcardQuery`.
- Recommendations: Document the cluster impact prominently and consider a configuration option to reject leading wildcards or require `wildcard`-mapped / full-text fields.

## Performance Bottlenecks

**Uncached `PropertyInfo.GetValue()` Reflection on Every Auto-Handled Filter Property:**
- Problem: `XSpecification.Core/SpecificationBase.cs:196` calls `filterProperty.GetValue(filter)` on every `CreateFilterResult` invocation for every convention-mapped property, incurring boxing and reflection overhead on the hot path.
- Files: `XSpecification.Core/SpecificationBase.cs:14-19`, `XSpecification.Core/SpecificationBase.cs:196`
- Cause: While `CreateResultDispatcherCache` compiles generic method dispatchers and `HandleField` compiles `filterProp.Compile()`, auto-handled filter property getters were never compiled/cached.
- Improvement path: Pre-compile `Func<TFilter, object?>` property getters into a static array parallel to `FilterProperties` in `SpecificationBase<TModel, TFilter, TResult>`.

**Repeated Expression Tree Walking & Attribute Reflection in Elasticsearch Backend:**
- Problem: Every call to `XSpecification.Elasticsearch/SpecificationBase.cs:119-122` walks the same `modelProp` expression tree **three** times (`ReflectionHelper.GetPropertyInfo(modelProp)`, `GetIndexFieldName(modelProp)` -> `ExpressionMemberVisitor` + `GetCustomAttribute<JsonPropertyNameAttribute>()`, and `GetClrPropertyPath(modelProp)` -> second `ExpressionMemberVisitor`), allocating arrays and strings on every property of every query.
- Files: `XSpecification.Elasticsearch/SpecificationBase.cs:119-122`, `XSpecification.Elasticsearch/SpecificationBase.cs:180-189`, `XSpecification.Elasticsearch/QueryHelpers.cs:23-67`
- Cause: Field metadata (`PropertyInfo`, resolved Elasticsearch field path, CLR path key for `_fieldOptions`) is recomputed per call instead of cached per `modelProp` / `PropertyInfo`.
- Improvement path: Cache `(PropertyInfo, string IndexFieldName, string ClrPath)` per convention-mapped model property and per `HandleField` registration.

**Heavyweight `ElasticsearchClient` Singleton Created Solely for `ToPrettyString()`:**
- Problem: `XSpecification.Elasticsearch/QueryHelpers.cs:14-16` lazily instantiates a full `ElasticsearchClient` configured with `http://localhost:9200` just to access `RequestResponseSerializer.SerializeToString(self)` when debug logging is enabled or `ToPrettyString()` is called.
- Files: `XSpecification.Elasticsearch/QueryHelpers.cs:14-16`, `XSpecification.Elasticsearch/QueryHelpers.cs:72-76`
- Cause: `Elastic.Clients.Elasticsearch` 9.x ties query serialization to `RequestResponseSerializer` on client settings.
- Improvement path: Construct a lightweight `DefaultSourceSerializer` / `ElasticsearchClientSettings` serializer directly without allocating an `ElasticsearchClient` transport pool, or document the singleton footprint.

**`ReflectionHelper.ToArray` Uncached `MakeGenericMethod` + `Invoke`:**
- Problem: `XSpecification.Core/ReflectionHelper.cs:99-112` invokes `MakeGenericMethod(type).Invoke(...)` twice per call (for `Enumerable.Cast` and `Enumerable.ToArray`).
- Files: `XSpecification.Core/ReflectionHelper.cs:99-112`
- Cause: No delegate caching or direct `Array.CreateInstance` loop (unlike `EnumerableFilterHandler.ConvertToTypedArray`).
- Improvement path: Replace reflection-based `Cast`/`ToArray` with an `Array.CreateInstance` loop or cached compiled delegate.

## Fragile Areas

**Cross-Backend Behavioral Divergences (LINQ vs. Elasticsearch):**
- Files: `XSpecification.Linq/Handlers/StringFilterHandler.cs`, `XSpecification.Elasticsearch/Handlers/StringFilterHandler.cs`, `XSpecification.Linq/Handlers/NullableFilterHandler.cs`, `XSpecification.Elasticsearch/Handlers/NullableFilterHandler.cs`, `XSpecification.Linq/Handlers/RangeFilterHandler.cs`, `XSpecification.Elasticsearch/Handlers/RangeFilterHandler.cs`, `XSpecification.Linq/Handlers/ConstantFilterHandler.cs`, `XSpecification.Elasticsearch/Handlers/ConstantFilterHandler.cs`
- Why fragile: Both backends share `XSpecification.Core` filter DTOs (`StringFilter`, `RangeFilter<T>`, `ListFilter<T>`, `BoolFilter`), so users expect uniform semantics, yet several subtle differences exist:
  1. Inverted `StringFilter` (`Contains`/`StartsWith`/`EndsWith` with `IsInverted = true`): LINQ excludes `null` values (`x.Name != null && !x.Name.Contains(v)`), while Elasticsearch emits `must_not` which **includes** documents with `null`/missing fields.
  2. `RangeFilter<T>` with `UseStartAsEquals = true` and `Start = null` (with `End != null`): Elasticsearch returns `null` (no-op); LINQ evaluates `x.Prop == null` or `false`.
  3. Collection model properties (e.g., `string[] Tags`): Elasticsearch passes `unwrapModelCollection: true` and matches elements natively; LINQ passes `unwrapModelCollection: false` and throws incompatibility errors.
  4. `Enum` serialization in Elasticsearch: `FieldValueConverter.ConvertEnum` always serializes enums as numeric `long` (`XSpecification.Elasticsearch/FieldValueConverter.cs:41-50`), which silently fails to match indices that store enums as strings.
- Safe modification: Whenever modifying any handler in either backend, review and update the counterpart handler and document intentional platform differences in `docs/backends/`.
- Test coverage: Each backend has isolated unit/behavior tests, but there is no shared cross-backend parity test matrix asserting identical semantics on the same dataset.

**Non-Mutually-Exclusive Flags on `StringFilter`:**
- Files: `XSpecification.Core/StringFilter.cs:19-23`, `XSpecification.Linq/Handlers/StringFilterHandler.cs:72-78`, `XSpecification.Elasticsearch/Handlers/StringFilterHandler.cs:78-96`
- Why fragile: Unlike `NullableFilterBase` (which enforces mutual exclusivity between `IsNull` and `IsNotNull`), `StringFilter` exposes independent `Contains`, `StartsWith`, and `EndsWith` booleans. Setting multiple flags silently applies precedence (`Contains` > `StartsWith` > `EndsWith`) with no exception or validation.
- Safe modification: Keep switch ordering identical across both backends, or enforce mutual exclusivity in `StringFilter` property setters (breaking change for callers setting multiple flags).
- Test coverage: Precedence order is implicit; conflicting-flag combinations are not guarded by validation.

**`SpecificationValidator.Validate` Only Catches Unmapped Properties, Not Type Incompatibilities:**
- Files: `XSpecification.Core/SpecificationValidator.cs:20-65`, `XSpecification.Core/SpecificationBase.cs:196-200`
- Why fragile: `ValidateSpecifications()` instantiates `Activator.CreateInstance(filterType)` (all nullable/reference properties default to `null`) and invokes `CreateFilterExpression`/`CreateFilterQuery`. This triggers `CheckUnhandledProperties()`, catching unmapped property names, **but** skips `CreateResultFromFilterProperty` for every null property — meaning type mismatches (e.g., `StringFilter` mapped to an `int` model property) are NOT caught at startup unless the filter has non-null default values.
- Safe modification: Do not rely solely on `ValidateSpecifications()` to guarantee type compatibility; add static property-type validation in `SpecificationBase` or `SpecificationValidator` over `FilterProperties` and `ModelProperties`.
- Test coverage: `ServiceRegistrationAndValidationTests.cs` tests unmapped properties; startup validation of type mismatches is not supported.

**Non-Deterministic Interface Resolution for Multi-Enumerable Types:**
- Files: `XSpecification.Core/ReflectionHelper.cs:135-138`, `XSpecification.Core/ReflectionHelper.cs:176-183`
- Why fragile: Both `GetGenericElementType` and `TryGetEnumerableElementType` iterate `Type.GetInterfaces()` and return the first `IEnumerable<T>` found. For types implementing multiple `IEnumerable<T>` interfaces, the returned element type depends on CLR interface enumeration order.
- Safe modification: Prefer explicit element type checks or throw on ambiguous `IEnumerable<T>` implementations if encountered.
- Test coverage: Only single-`IEnumerable<T>` collections are tested in `XSpecification.Core.Tests/ReflectionHelperTests.cs`.

## Scaling Limits

**Decimal & `ulong` Precision Loss in Elasticsearch Numeric Queries:**
- Current capacity: `FieldValueConverter.Convert` (`XSpecification.Elasticsearch/FieldValueConverter.cs:29,32`) and `RangeFilterHandler.ToNumber` (`XSpecification.Elasticsearch/Handlers/RangeFilterHandler.cs:183-184`) downcast `decimal` and `ulong > long.MaxValue` to IEEE-754 `double` (~15-17 significant digits).
- Limit: High-precision financial amounts (`decimal` with > 15 significant digits) or 64-bit unsigned IDs > `2^53` lose precision in `TermQuery`, `TermsQuery`, and `NumberRangeQuery`, causing inaccurate matches or boundary off-by-one errors.
- Scaling path: Use Elasticsearch `scaled_float` / string-encoded representations or custom `IFilterHandler` implementations for high-precision monetary or 64-bit unsigned fields.

**Large `ListFilter<T>` / `Enumerable` Clause Sizes:**
- Current capacity: `XSpecification.Elasticsearch/Handlers/EnumerableFilterHandler.cs:100` emits a single `TermsQuery` with all values; `XSpecification.Linq/Handlers/EnumerableFilterHandler.cs:78` emits a single `Enumerable.Contains(array, prop)` translated to SQL `IN (...)` or `OPENJSON`/`json_each`.
- Limit: Elasticsearch enforces `index.max_terms_count` (default 65,536 terms) and SQL Server / SQLite enforce parameter limits (2,100 in SQL Server, 999–32,766 in SQLite) on `IN (...)` clauses. No chunking or guard exists in either backend.
- Scaling path: Document collection size limits and advise callers to cap or batch large filter lists before invoking specifications.

**Unsupported `RangeFilter<T>` Struct Types in Elasticsearch:**
- Current capacity: `RangeFilter<T>` allows any `struct`, but `XSpecification.Elasticsearch/Handlers/RangeFilterHandler.cs:83-89,173-185` only supports `DateTime`, `DateTimeOffset`, `DateOnly`, and `IConvertible` numeric types.
- Limit: `RangeFilter<TimeOnly>`, `RangeFilter<TimeSpan>`, `RangeFilter<Guid>`, or custom `IComparable` structs throw `InvalidCastException` inside `Convert.ToDouble`.
- Scaling path: Add explicit handling or a clear `NotSupportedException` with guidance for non-numeric/non-date structs.

## Dependencies at Risk

**`FluentAssertions` 8.x Commercial License Change (Test Projects Only):**
- Risk: `Directory.Packages.props:29` pins `FluentAssertions` `8.11.0`. Starting with v8, FluentAssertions moved from Apache-2.0 to the Xceed Software License (free for non-commercial / OSS use, paid commercial license required for commercial use).
- Impact: Does not affect NuGet package consumers (test-only dependency), but commercial forks or corporate contributors running the test suite internally may face licensing compliance issues.
- Migration plan: Monitor licensing requirements; if needed, migrate test assertions to `Shouldly`, `AwesomeAssertions`, or NUnit 4's built-in `Assert.That` constraints.

**`Elastic.Clients.Elasticsearch` 9.6.1 Tight Coupling:**
- Risk: `XSpecification.Elasticsearch` directly exposes `Elastic.Clients.Elasticsearch.QueryDsl.Query` in its public API (`SpecificationBase<TModel, TFilter>`, `QueryContext`, `ISpecification`, `SpecificationCompositionExtensions`). Major upgrades to the Elastic .NET client (e.g., 7.x NEST -> 8.x -> 9.x) historically introduce breaking API changes.
- Impact: Any future Elastic 10.x client release will require a breaking major version of `XSpecification.Elasticsearch`.
- Migration plan: Accept as intentional design (already reflected in the 2.0 ES 9.x rewrite) and keep `XSpecification.Elasticsearch` versioned independently or aligned with Elastic major releases.

**`Microsoft.EntityFrameworkCore.Sqlite` 9.0.23 vs. `net10.0` Target Framework:**
- Risk: `Directory.Packages.props:25` pins EF Core SQLite to `9.0.23` while the test projects multi-target `net8.0;net10.0` and `Microsoft.Extensions.*` packages are on `10.0.16`.
- Impact: EF Core 10 query translation changes (such as `Contains` / parameterized collection translation changes in EF Core 10) are not exercised against `net10.0` in tests.
- Migration plan: Conditionally reference EF Core 10 on `net10.0` (or upgrade when dropping `net8.0`) to validate EF Core 10 query translation behavior.

## Missing Critical Features

**No Case-Insensitivity Control on `StringFilter`:**
- Problem: `StringFilter` (`XSpecification.Core/StringFilter.cs`) has no `IgnoreCase` / `StringComparison` property. `XSpecification.Linq/Handlers/StringFilterHandler.cs:18-24` binds to the 1-argument `string.Contains(string)` / `StartsWith(string)` / `EndsWith(string)` overloads, and `XSpecification.Elasticsearch/Handlers/StringFilterHandler.cs:82-92` does not set `CaseInsensitive` on `WildcardQuery` or `TermQuery`.
- Blocks: Predictable case-insensitive search across in-memory LINQ-to-Objects, PostgreSQL (case-sensitive `LIKE`), and Elasticsearch `keyword` fields without writing custom handlers.

**No Nested Object / `nested` Query Support in Elasticsearch:**
- Problem: `XSpecification.Elasticsearch/QueryHelpers.cs:23-55` resolves dotted paths like `nested.child`, which works for Elasticsearch `object` mappings, but there is no `NestedQuery` wrapper support for fields mapped as Elasticsearch `nested` type.
- Blocks: Filtering arrays of nested objects with correlated field predicates in Elasticsearch without custom handlers.

**No LINQ Support for Collection-Valued Model Properties:**
- Problem: While Elasticsearch handlers unwrap collection model properties (`unwrapModelCollection: true`), LINQ handlers cannot filter against `ICollection<T>` / `T[]` properties on `TModel` (e.g., `m.Tags.Contains(filterTag)` or `m.Tags.Any(t => filterTags.Contains(t))`).
- Blocks: Using identical `TModel` / `TFilter` pairs across LINQ and Elasticsearch when models contain tag arrays or primitive collections.

**No Async/Cancellation or Dynamic Composition Beyond Same-Filter `And`/`Or`:**
- Problem: `SpecificationCompositionExtensions` in both `XSpecification.Linq/SpecificationCompositionExtensions.cs` and `XSpecification.Elasticsearch/SpecificationCompositionExtensions.cs` only compose two specs sharing the exact same `TModel` and `TFilter` types, and there is no `Not()` composition helper.
- Blocks: Composing heterogeneous specifications (different filter types over the same model) or negating a composite specification.

## Test Coverage Gaps

**Zero Live Elasticsearch Integration Tests:**
- What's not tested: Actual execution of generated `Query` DSL against a running Elasticsearch 9.x node (index mappings, `keyword` vs `text` analyzers, `date` format parsing, `exists` / `must_not` behavior, `wildcard` escaping, scoring/boosting).
- Files: `XSpecification.Elastic.Tests/` (all tests assert on `ToPrettyString()` JSON serialization only)
- Risk: Generated JSON may be syntactically valid in the client SDK yet rejected by Elasticsearch 9.x or produce unexpected search results against real mappings.
- Priority: High

**EF Core Testing Limited to SQLite In-Memory:**
- What's not tested: SQL translation on SQL Server (`Microsoft.EntityFrameworkCore.SqlServer`) and PostgreSQL (`Npgsql.EntityFrameworkCore.PostgreSQL`), where closure parameterization (`ExpressionExtensions.CreateClosure`), `Contains`, `DateOnly`, and `StringFilter` null-guard expressions can translate differently.
- Files: `XSpecification.Linq.Tests/LinqBehaviorTests.cs`, `XSpecification.Linq.Tests/LinqFilterConverterTests.cs`, `XSpecification.Linq/Handlers/ExpressionExtensions.cs`
- Risk: Provider-specific EF Core translation failures (note `ExpressionExtensions.cs:15` explicitly warns of past EF Core `.Contains()` closure issues) can go undetected until production.
- Priority: Medium

**Missing Cross-Backend Semantic Parity Suite:**
- What's not tested: Running an identical filter test matrix against both LINQ and Elasticsearch and asserting matching document sets (or explicitly documenting divergences).
- Files: `XSpecification.Linq.Tests/LinqBehaviorTests.cs`, `XSpecification.Elastic.Tests/ElasticBehaviorTests.cs`
- Risk: Subtle behavioral drift (like `RangeFilter.UseStartAsEquals` with `Start == null` and inverted `StringFilter` null handling) accumulates unnoticed.
- Priority: Medium

**Missing Edge-Case Tests for Wildcard Metacharacters, High-Precision Decimals, and `typeof(Array)`:**
- What's not tested: `StringFilter` values containing `*`, `?`, `\`; `RangeFilter<TimeOnly>` / `RangeFilter<TimeSpan>` in Elasticsearch; `decimal` precision boundaries in `FieldValueConverter`; `typeof(Array).GetGenericElementType()`; single-pass non-generic `IEnumerable` in `CheckModelCompatibility`.
- Files: `XSpecification.Elastic.Tests/HandlerEdgeCasesTests.cs`, `XSpecification.Core.Tests/ReflectionHelperTests.cs`
- Risk: Runtime exceptions (`InvalidCastException`, `NullReferenceException`) or silent data mismatches in production edge cases.
- Priority: Medium

---

*Concerns audit: 2026-12-14*

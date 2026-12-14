# Discovered Behavioral Anomalies & Resolution Status

This catalog tracks the 13 behavioral anomalies originally discovered during characterization testing and their resolution status.

## Resolution Summary

| # | Summary | Status |
|---|---|---|
| 1 | `ReflectionHelper.GetGenericElementType` walked non-enumerable types to `typeof(object)` | **Fixed** — now returns the original `type` when `BaseType == null`. |
| 2 | `SpecificationBase.CheckTypeCompatibility` accepted `IEnumerable` (`string`, `string[]`) for non-enumerable types | **Fixed** — rejects `string` against non-string types and checks `(Nullable.GetUnderlyingType(propType) ?? propType).IsAssignableFrom(sourceValue.GetType().GetGenericElementType())`. |
| 3 | `ConstantFilterHandler` intercepted raw `IEnumerable` before `EnumerableFilterHandler` | **Fixed** — both LINQ and Elasticsearch `ConstantFilterHandler.CanHandle` now exclude non-string `IEnumerable`. |
| 4 | `ListFilter<T>.IsEmpty()` returns `false` for an empty non-null list | **Intended (by design)** — empty non-null list actively filters to zero matches (`Contains` / verbatim `terms: []`). |
| 5 | `ListFilter<T>.Clone()` and `Reset()` omitted `IsInverted`; `Clone()` shallow-copied `Values` | **Fixed** — `Reset()` clears `IsInverted`; `Clone()` copies `IsInverted` and deep-copies `Values`. |
| 6 | `ListFilter<T>.Remove()` allocated an empty `Values` list when `Values == null` | **Fixed** — returns early when `Values == null`. |
| 7 | `RangeFilter<T>.Clone()` and `Reset()` omitted `IsExclusive` | **Fixed** — `Clone()` copies `IsExclusive`; `Reset()` clears `IsExclusive`. |
| 8 | `RangeFilter<T>.IsExclusive` ignored in `XSpecification.Elasticsearch` | **Fixed** — `RangeFilterHandler` emits `gt`/`lt` when `IsExclusive == true` for both `DateRangeQuery` and `NumericRangeQuery`. |
| 9 | `SpecificationBase.HandleField(filterProp, entityProp)` silently overwrote duplicates; dead `try/catch` | **Fixed (Option 9A)** — both `HandleField` overloads check `ExplicitHandlers.ContainsKey(member.Name)` -> throw `InvalidOperationException`, remove dead `try/catch`, and allow overriding auto-matched properties. |
| 10 | `Linq.StringFilterHandler` inverted `Contains`/`StartsWith`/`EndsWith` matched `null` rows | **Fixed** — generates `x.Name != null && !x.Name.Op(value)` (excludes `null` rows and stays null-safe in-memory and SQLite). |
| 11 | `Linq.NullableFilterHandler` with `IsNotNull = true` on non-nullable value types falls through to `next` | **Intended (by design)**. |
| 12 | `Elasticsearch.StringFilterHandler` skipped `DisableScoring` when `[Text]` attribute was present | **Fixed** — applies `DisableScoring` (`+query`) regardless of `[Text]`. |
| 13 | `ExpressionExtensions.CreateClousre` typo | **Fixed** — renamed to `ExpressionExtensions.CreateClosure`. |

## Unreachable Defensive Code (Coverage Audit Notes)

- **`XSpecification.Core`**: 0 unreachable lines remaining after removing the dead `try/catch` in `SpecificationBase.HandleField` (#9A).
- **`XSpecification.Linq/Handlers/EnumerableFilterHandler.cs:37` & `XSpecification.Elasticsearch/Handlers/EnumerableFilterHandler.cs:30`**: `if (ret != default)` false branch is unreachable because `GetExpression` / `GetQuery` always returns a non-null instance.
- **`XSpecification.Elasticsearch/QueryHelpers.cs:29`**: second `?.` null branch in `selector?.GetPropertyExpressionPath()?.Select(...)` is unreachable because `GetPropertyExpressionPath` only returns `null` when `selector == null`.
- **`XSpecification.Elasticsearch`**: compiler-generated `op_False` short-circuit branches on NEST `QueryContainer && ...` and `x as IQueryContainer` null branch at `SpecificationBase.cs:57` (after `.Where(x => x != null)`).

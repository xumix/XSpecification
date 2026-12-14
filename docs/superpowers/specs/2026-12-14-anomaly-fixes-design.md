# Discovered Anomaly Fixes Design

## Intent

Fix the 11 confirmed bugs and behavioral anomalies cataloged in `docs/superpowers/specs/2026-12-14-discovered-anomalies.md` (#1, #2, #3, #5, #6, #7, #8, #9A, #10, #12, #13) while keeping #4 and #11 as intentional behavior, using TDD (update tests to assert corrected behavior -> verify RED -> implement fix -> verify GREEN across `net8.0` and `net10.0`).

## Scope & Decisions

| # | Target | Decision |
|---|---|---|
| 1 | `XSpecification.Core/ReflectionHelper.cs` | Save original `type` in `GetGenericElementType` and return it when `BaseType == null` instead of `typeof(object)`. |
| 2 | `XSpecification.Core/SpecificationBase.cs` | In `CheckTypeCompatibility`, reject `string` against non-string types and check `propType.IsAssignableFrom(elementType) \|\| underlyingPropType.IsAssignableFrom(elementType)` for non-string `IEnumerable`. **Breaking change:** passing a transformed `sourceValue` whose type does not match `filterProp` (e.g. `string` for a `bool` `filterProp` as in the old `README.md` example) now throws `InvalidOperationException` as intended. |
| 3 | `XSpecification.Linq` & `XSpecification.Elasticsearch` `ConstantFilterHandler.cs` | Return `false` from `CanHandle` for non-string `IEnumerable` so `EnumerableFilterHandler` handles raw collections cleanly. |
| 4 | `ListFilter<T>.IsEmpty()` | **Intended** — no code change; update test comments & anomaly doc. |
| 5 | `XSpecification.Core/ListFilter.cs` | `Reset()` clears `IsInverted`; `Clone()` copies `IsInverted` and creates a new `List<T>(Values)` copy when non-null. |
| 6 | `XSpecification.Core/ListFilter.cs` | `Remove()` returns early when `Values == null` without allocating an empty list. |
| 7 | `XSpecification.Core/RangeFilter.cs` | `Clone()` copies `IsExclusive`; `Reset()` resets `IsExclusive = false`. |
| 8 | `XSpecification.Elasticsearch/Handlers/RangeFilterHandler.cs` | Honor `IsExclusive` using `GreaterThan`/`LessThan` (`gt`/`lt`) vs `GreaterThanOrEqualTo`/`LessThanOrEqualTo` (`gte`/`lte`) for both `DateRangeQuery` and `NumericRangeQuery`. |
| 9A | `XSpecification.Core/SpecificationBase.cs` | Both `HandleField` overloads check `ExplicitHandlers.ContainsKey(member.Name)` -> throw `InvalidOperationException`, remove dead `try/catch`, and call `UnmatchedProps.Remove(member.Name)` unconditionally (allowing override/ignore of auto-matched properties). |
| 10 | `XSpecification.Linq/Handlers/StringFilterHandler.cs` | For `Contains`/`StartsWith`/`EndsWith` with `IsInverted = true`, generate `x.Name != null && !x.Name.Op(value)` so `null` rows are excluded and in-memory LINQ remains null-safe. |
| 11 | `Linq/Handlers/NullableFilterHandler.cs` | **Intended** — no code change; update anomaly doc. |
| 12 | `XSpecification.Elasticsearch/Handlers/StringFilterHandler.cs` | Apply `DisableScoring` (`+query`) regardless of `[Text]` attribute (`if (context.DisableScoring)`). |
| 13 | `XSpecification.Linq/Handlers/ExpressionExtensions.cs` | Rename `CreateClousre` -> `CreateClosure` and update all internal callers & tests. |

## Verification

- Every fix follows strict TDD (update/add test -> RED -> implement -> GREEN).
- Full `dotnet build XSpecification.slnx -c Release` and `dotnet test XSpecification.slnx --collect:"XPlat Code Coverage"` pass with 0 warnings on `net8.0` and `net10.0`.
- Update `docs/superpowers/specs/2026-12-14-discovered-anomalies.md` to mark each item's resolution status.

# Discovered Behavioral Anomalies & Unreachable Code Catalog

This document records behavioral quirks, likely bugs, and unreachable defensive branches observed in `XSpecification.Core`, `XSpecification.Linq`, and `XSpecification.Elasticsearch` during full characterization testing. Per the design spec (Option A), **zero production code was modified**; every item below is pinned by a characterization test so future fixes are intentional and visible.

## Behavioral Anomalies & Potential Bugs

1. **`ReflectionHelper.GetGenericElementType` walks non-enumerable types up to `typeof(object)`**
   - **Location:** `XSpecification.Core/ReflectionHelper.cs:128-162`
   - **Current behavior:** For non-enumerable types (e.g., `typeof(int)`), the `while (true)` loop overwrites `type = type.BaseType` until `type.BaseType == null`, returning `typeof(object)` instead of the original `type`.
   - **Pinned by:** `XSpecification.Core.Tests/ReflectionHelperTests.cs` (`GetGenericElementType_ResolvesArraysEnumerablesDerivedListsAndNonCollections`).

2. **`SpecificationBase.CheckTypeCompatibility` never rejects `IEnumerable` (including `string`) against non-enumerable property types**
   - **Location:** `XSpecification.Core/SpecificationBase.cs:171-181`
   - **Current behavior:** Because `string` implements `IEnumerable` and `typeof(int).GetGenericElementType()` returns `typeof(object)` (see #1), `CheckTypeCompatibility("not-an-int", typeof(int))` evaluates `typeof(object).IsInstanceOfType("not-an-int") == true` and does **not** throw.
   - **Pinned by:** `XSpecification.Core.Tests/SpecificationBaseTests.cs` (`CheckTypeCompatibility_ValidatesMatchingAndMismatchingTypes`).

3. **`ConstantFilterHandler` intercepts raw `IEnumerable` filter properties before `EnumerableFilterHandler`**
   - **Location:** `XSpecification.Linq/Handlers/ConstantFilterHandler.cs:32-35`, `XSpecification.Linq/ServiceRegistrationExtensions.cs:25-26`, `XSpecification.Elasticsearch/Handlers/ConstantFilterHandler.cs:34-37`, `XSpecification.Elasticsearch/ServiceRegistrationExtensions.cs:25-26`
   - **Current behavior:** `ConstantFilterHandler` is registered first in both pipelines and `CanHandle` returns `context.FilterPropertyValue is not IFilter`, which is `true` for raw arrays/lists (e.g. `int[]`). In LINQ, `ConstantFilterHandler` builds `m.Id == (int)(object)intArray` and calls `next`, so `EnumerableFilterHandler` also runs; evaluating the combined expression throws `InvalidCastException`.
   - **Pinned by:** `XSpecification.Linq.Tests/Handlers/ConstantFilterHandlerTests.cs`, `XSpecification.Linq.Tests/LinqSpecificationBehaviorTests.cs` (`RawArrayPropertyInDefaultPipeline_RunsConstantAndEnumerableHandlers_AndThrowsInvalidCastOnEvaluation`), `XSpecification.Elastic.Tests/Handlers/ConstantFilterHandlerTests.cs`.

4. **`ListFilter<T>.IsEmpty()` returns `false` for an empty non-null list**
   - **Location:** `XSpecification.Core/ListFilter.cs:167-178`
   - **Current behavior:** `IsEmpty()` checks `Values == null` (ignoring `Values.Count == 0`). Thus `new ListFilter<int>(Array.Empty<int>())` has `IsEmpty() == false` and `HasValue() == true`, generating a zero-match `Contains` in LINQ and a `TermsQuery` with `IsVerbatim = true` (`{"terms":{"field":[]}}`) in Elasticsearch.
   - **Pinned by:** `XSpecification.Core.Tests/ListFilterTests.cs`, `XSpecification.Linq.Tests/Handlers/ListFilterHandlerTests.cs`, `XSpecification.Elastic.Tests/Handlers/ListFilterHandlerTests.cs`.

5. **`ListFilter<T>.Clone()` and `Reset()` omit `IsInverted`, and `Clone()` shallow-copies `Values`**
   - **Location:** `XSpecification.Core/ListFilter.cs:134-149`
   - **Current behavior:** `Reset()` does not clear `IsInverted`; `Clone()` does not copy `IsInverted` and copies the `Values` reference directly instead of cloning the list.
   - **Pinned by:** `XSpecification.Core.Tests/ListFilterTests.cs`.

6. **`ListFilter<T>.Remove()` allocates an empty `Values` list when `Values` was `null`**
   - **Location:** `XSpecification.Core/ListFilter.cs:115-127`
   - **Current behavior:** Calling `Remove(...)` on a default `ListFilter<T>` initializes `Values = new List<T>()`, which flips `IsEmpty()` to `false` and `HasValue()` to `true`.
   - **Pinned by:** `XSpecification.Core.Tests/ListFilterTests.cs`.

7. **`RangeFilter<T>.Clone()` and `Reset()` omit `IsExclusive`**
   - **Location:** `XSpecification.Core/RangeFilter.cs:80-110`
   - **Current behavior:** Neither `Clone()` nor `Reset()` handles `IsExclusive`.
   - **Pinned by:** `XSpecification.Core.Tests/RangeFilterTests.cs`.

8. **`RangeFilter<T>.IsExclusive` is completely ignored in `XSpecification.Elasticsearch`**
   - **Location:** `XSpecification.Elasticsearch/Handlers/RangeFilterHandler.cs:69-105`
   - **Current behavior:** Always populates `GreaterThanOrEqualTo` / `LessThanOrEqualTo` (`gte`/`lte`), never `GreaterThan` / `LessThan` (`gt`/`lt`), regardless of `IsExclusive`.
   - **Pinned by:** `XSpecification.Elastic.Tests/Handlers/RangeFilterHandlerTests.cs`.

9. **`SpecificationBase.HandleField(filterProp, entityProp)` silently overwrites duplicate registrations**
   - **Location:** `XSpecification.Core/SpecificationBase.cs:92-114`
   - **Current behavior:** Wraps `UnmatchedProps.Remove(member.Name)` in `try/catch` instead of checking the `bool` return value (unlike `HandleField(filterProp, handler)` at line 83). Calling it twice or on an auto-matched property silently replaces the explicit handler without throwing.
   - **Pinned by:** `XSpecification.Core.Tests/SpecificationBaseTests.cs` (`HandleField_EntityPropOverload_SilentlyOverwritesWhenCalledTwice`).

10. **`Linq.StringFilterHandler` inverted `Contains`/`StartsWith`/`EndsWith` matches `null` rows**
    - **Location:** `XSpecification.Linq/Handlers/StringFilterHandler.cs:88-97`
    - **Current behavior:** Generates `!(x.Name != null && x.Name.Contains(value))`, which evaluates to `true` when `x.Name == null` in both in-memory LINQ and EF Core SQLite.
    - **Pinned by:** `XSpecification.Linq.Tests/Handlers/StringFilterHandlerTests.cs`, `XSpecification.Linq.Tests/LinqSpecificationBehaviorTests.cs`.

11. **`Linq.NullableFilterHandler` with `IsNotNull = true` on non-nullable value types falls through to `next`**
    - **Location:** `XSpecification.Linq/Handlers/NullableFilterHandler.cs:51-54`
    - **Current behavior:** For non-nullable value types (`int`), `IsNull = true` short-circuits with `AlwaysFalseExpression`, whereas `IsNotNull = true` returns `null` and invokes `next(context)` (meaning downstream handlers like `ListFilterHandler` or `RangeFilterHandler` still execute).
    - **Pinned by:** `XSpecification.Linq.Tests/Handlers/NullableFilterHandlerTests.cs`.

12. **`Elasticsearch.StringFilterHandler` skips `DisableScoring` when `[Text]` attribute is present**
    - **Location:** `XSpecification.Elasticsearch/Handlers/StringFilterHandler.cs:81-84`
    - **Current behavior:** `if (!isFullText && context.DisableScoring)` prevents wrapping `[Text]`-annotated fields in `bool.filter` even when `DisableScoring = true`.
    - **Pinned by:** `XSpecification.Elastic.Tests/Handlers/StringFilterHandlerTests.cs`.

13. **`ExpressionExtensions.CreateClousre` method name typo**
    - **Location:** `XSpecification.Linq/Handlers/ExpressionExtensions.cs:11`
    - **Current behavior:** Public static method is spelled `CreateClousre` instead of `CreateClosure`.
    - **Pinned by:** `XSpecification.Linq.Tests/Handlers/ExpressionExtensionsTests.cs`.

## Unreachable Defensive Code (Coverage Audit Notes)

- **`XSpecification.Core/SpecificationBase.cs:101-105`**: `catch (Exception e)` around `UnmatchedProps.Remove(member.Name)` — `UnmatchedProps` is always `new List<string>(...)`, whose `Remove` method never throws. These 5 lines are the only uncovered non-generated lines across all 3 libraries.
- **`XSpecification.Linq/Handlers/EnumerableFilterHandler.cs:37` & `XSpecification.Elasticsearch/Handlers/EnumerableFilterHandler.cs:30`**: `if (ret != default)` false branch is unreachable because `GetExpression` / `GetQuery` always returns a non-null instance.
- **`XSpecification.Elasticsearch/QueryHelpers.cs:29`**: second `?.` null branch in `selector?.GetPropertyExpressionPath()?.Select(...)` is unreachable because `GetPropertyExpressionPath` only returns `null` when `selector == null`.

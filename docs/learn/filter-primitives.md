# Filter primitives

## Filter primitives { #filter-primitives }

Plain nullable scalars cannot distinguish between "do not filter", "match null", "negate", or "substring match".

A **filter primitive** is a built-in type in `XSpecification.Core` that implements [`IFilter`](../reference/core.md#IFilter) and [`INullableFilter`](../reference/core.md#INullableFilter) (via [`NullableFilterBase`](../reference/core.md#NullableFilterBase)). All four primitives behave consistently across both backends.

## StringFilter { #stringfilter }

A plain `string?` property cannot express prefix, suffix, substring, or negated matching.

[`StringFilter`](../reference/core.md#StringFilter) represents exact, substring (`Contains`), prefix (`StartsWith`), suffix (`EndsWith`), and negated (`IsInverted`) string matching.

```csharp
--8<-- "LearnExamples.cs:string_filter"
```

When `Value` is `null` or `""` (`IsEmpty()`), no string predicate is emitted unless a [null check](#null-checks) is set.

??? note "Multiple mode flags priority"
    When more than one mode flag is `true` on [`StringFilter`](../reference/core.md#StringFilter), handlers evaluate them in priority order: `Contains`, then `StartsWith`, then `EndsWith`, then exact equality.

## RangeFilter { #rangefilter }

Modeling lower and upper bounds with pairs of nullable properties (`CreatedFrom`, `CreatedTo`) duplicates wiring and drops inclusivity flags.

[`RangeFilter`](../reference/core.md#RangeFilter) (implementing [`IRangeFilter`](../reference/core.md#IRangeFilter)) pairs `Start` and `End` bounds for any `struct` type with `IsExclusive` and `UseStartAsEquals`.

```csharp
--8<-- "LearnExamples.cs:range_filter"
```

??? note "`UseStartAsEquals` when `Start` is `null`"
    When `UseStartAsEquals` is `true` and `Start` is `null`, `UseStartAsEquals` is ignored and no equality clause is emitted.

## ListFilter { #listfilter }

A plain collection cannot represent negated membership (`NOT IN`) or distinguish an omitted filter from an intentionally empty set.

[`ListFilter`](../reference/core.md#ListFilter) (implementing [`IListFilter`](../reference/core.md#IListFilter)) wraps `Values` (`List<T>?`) with `IsInverted`.

```csharp
--8<-- "LearnExamples.cs:list_filter"
```

??? note "Unset (`null`) vs explicitly empty (`[]`)"
    | `Values` | `IsInverted` | LINQ result | Elasticsearch result |
    | --- | --- | --- | --- |
    | `null` (`IsEmpty() == true`) | `false` or `true` | No clause emitted | No clause emitted |
    | `[]` (empty non-null list) | `false` | `false` (0 rows) | `match_none` |
    | `[]` (empty non-null list) | `true` | `true` (all rows) | No exclusion clause |

## BoolFilter { #boolfilter }

A non-nullable `bool` property is always active, and a `bool?` cannot express explicit null checks alongside a tri-state value.

[`BoolFilter`](../reference/core.md#BoolFilter) provides a tri-state `Value` (`null`, `true`, `false`) plus [`INullableFilter`](../reference/core.md#INullableFilter) null checks.

```csharp
--8<-- "LearnExamples.cs:bool_filter"
```

## Null checks { #null-checks }

Callers frequently need to query for missing (`IS NULL`) or present (`IS NOT NULL`) values, sometimes combined with a value constraint.

[`NullableFilterBase`](../reference/core.md#NullableFilterBase) exposes mutually exclusive `IsNull` and `IsNotNull` flags on all four filter primitives:

- `IsNull = true`: checks that the model property is null and **short-circuits** any value rule on that filter.
- `IsNotNull = true`: emits a non-null check and continues, combining with any active value rule using logical AND.
- Both `false`: emits no null check.

## Plain scalars and collections { #plain-scalars-and-collections }

Simple filter properties do not require a wrapper class when exact equality or membership is enough.

Filter properties can be plain scalars (`int?`, `string?`, enums, `bool?`, `DateTime?`) or collections (`T[]`, `List<T>`, `IEnumerable<T>`). A `null` value or empty `string` emits no clause; a non-null scalar produces equality, and a collection produces `Contains` / `terms` (or `false` / `match_none` when empty).

## What it unlocks

Next, learn how to combine specifications and catch mapping errors at startup in [Composing and validating](composing-and-validating.md).

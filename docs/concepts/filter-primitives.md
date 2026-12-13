# Filter primitives

All primitives live in `XSpecification.Core` and behave consistently across both the LINQ and
Elasticsearch backends.

## `StringFilter`

`StringFilter` supports exact matching, substring (`Contains`), prefix (`StartsWith`), suffix
(`EndsWith`), inversion (`IsInverted`), and null checks (`IsNull` / `IsNotNull`).

```csharp
public sealed class CustomerFilter
{
    public StringFilter Name { get; set; } = new();
}

// Exact match (implicit conversion from string sets Value)
filter.Name = "Acme";

// Substring match (LIKE '%cme%' / Wildcard or Match when isFullText: true)
filter.Name = new StringFilter("cme") { Contains = true };

// Prefix match (LIKE 'Acm%' / Wildcard 'Acm*')
filter.Name = new StringFilter("Acm") { StartsWith = true };

// Suffix match (LIKE '%me' / Wildcard '*me')
filter.Name = new StringFilter("me") { EndsWith = true };

// Inverted match (!= / NOT LIKE / must_not)
filter.Name = new StringFilter("Acme") { IsInverted = true };
```

When multiple mode flags are set, handlers evaluate them in priority order: `Contains`, then
`StartsWith`, then `EndsWith`, then exact equality. When `Value` is `null` or `""` (`IsEmpty()`),
no string predicate is added (unless `IsNull` or `IsNotNull` is set).

## `RangeFilter<T>` (struct types)

```csharp
public RangeFilter<DateTime> CreatedAt { get; set; } = new();

filter.CreatedAt.Start = DateTime.UtcNow.AddDays(-7);
filter.CreatedAt.End = DateTime.UtcNow;
filter.CreatedAt.IsExclusive = false;      // >= / <= (when true: > / <)
filter.CreatedAt.UseStartAsEquals = false; // when true and Start != null: == Start, ignores End
filter.CreatedAt.IsNotNull = true;         // also assert non-null (AND)
```

If `UseStartAsEquals = true` while `Start` is `null`, `UseStartAsEquals` is ignored (no `== null`
clause is emitted).

## `ListFilter<T>`

```csharp
public ListFilter<int> StatusIn { get; set; } = new();
filter.StatusIn.Values = [1, 2, 3];

// Or via implicit conversion
filter.StatusIn = new[] { 1, 2, 3 };

// Inverted (NOT IN / must_not)
filter.StatusIn = new ListFilter<int>(1, 2, 3) { IsInverted = true };
```

`ListFilter<T>` distinguishes an **unset** filter from an **explicitly empty** set:

| `Values` | `IsInverted` | LINQ result | Elasticsearch result |
| --- | --- | --- | --- |
| `null` (`IsEmpty() == true`) | `false` / `true` | No clause emitted | No clause emitted |
| `[]` (empty non-null list) | `false` | `false` (matches 0 rows) | `match_none` |
| `[]` (empty non-null list) | `true` | `true` (matches all rows) | No exclusion clause |

## `BoolFilter`

`BoolFilter` is a tri-state filter — *unset* (`Value == null`), `true`, or `false` — plus null
checks (`IsNull` / `IsNotNull`). Use it when a filter DTO needs an optional boolean filter even
against non-nullable model properties.

```csharp
public BoolFilter IsVip { get; set; } = new();

filter.IsVip = true;             // implicit conversion: Value = true
filter.IsVip.HasValue();         // true
filter.IsVip = new BoolFilter(); // unset — no filtering
```

## `NullableFilterBase` / `INullableFilter`

`StringFilter`, `RangeFilter<T>`, `ListFilter<T>`, and `BoolFilter` all inherit from
`NullableFilterBase` and expose mutually exclusive `IsNull` and `IsNotNull` properties (setting
either one to `true` automatically resets the other to `false`):

- **`IsNull = true`** — checks that the model property is null (`m.Prop == null` in LINQ or `false`
  when the CLR property is non-nullable; `must_not exists` in Elasticsearch) and **short-circuits**
  any value rule (`Value`, `Start`/`End`, `Values`) on that filter.
- **`IsNotNull = true`** — emits a non-null check (for nullable CLR properties in LINQ; `exists` in
  Elasticsearch `bool.filter`) and **continues** through the pipeline, so combining `IsNotNull = true`
  with `RangeFilter` (`Start`/`End`), `StringFilter` (`Value`), `ListFilter` (`Values`), or
  `BoolFilter` (`Value`) applies **both** conditions with `AND`.
- When both are `false`, no null/not-null clause is emitted.

## Plain primitives & `IEnumerable<T>`

Filter properties can also be plain primitives (`int?`, `string?`, enums, `bool?`, `DateTime?`, etc.)
or collections (`T[]`, `List<T>`, `IEnumerable<T>`). A `null` scalar/collection or empty `string`
emits no filter clause; a non-null scalar produces equality, and a collection produces `Contains` /
`terms` (or `false` / `match_none` when empty).

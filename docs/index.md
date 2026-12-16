# Why XSpecification

## The problem

Query endpoints start simple and quickly turn into repetitive conditional branching. Each new filter parameter adds another `if` check, null guard, and backend-specific query translation.

```csharp
--8<-- "LearnExamples.cs:problem_if_soup"
```

When an application queries both a relational database (LINQ / EF Core) and a search index (Elasticsearch), those filtering rules are written twice and drift apart.

## The solution

XSpecification implements the Specification pattern for .NET 8 and .NET 10. You model query criteria once as a strongly typed **filter** class, bind its properties to a **model** in a **specification**, and execute the same contract on two **backends**:

- **LINQ** (`XSpecification.Linq`): produces native `Expression<Func<TModel, bool>>` trees without `LinqKit` or `Expression.Invoke`.
- **Elasticsearch** (`XSpecification.Elasticsearch`): produces flat `Elastic.Clients.Elasticsearch` 9.x `Query` DSL without `NEST` or `Newtonsoft.Json`.

Properties with the same name on the filter and model (such as `CreatedAt` and `IsPaid` below) are wired automatically via [auto-handling](learn/filters-and-specifications.md#auto-handling-and-strict-mode), so you only write mappings when names or shapes differ.

```csharp
--8<-- "LearnExamples.cs:why_solution"
```

## What it unlocks

- Need working code right away? Jump to the [LINQ quick start](quick-start/linq.md) or [Elasticsearch quick start](quick-start/elasticsearch.md).
- Ready to learn the model from first principles? Continue to [Filters and specifications](learn/filters-and-specifications.md).

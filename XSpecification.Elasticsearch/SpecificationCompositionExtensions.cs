using Elastic.Clients.Elasticsearch.QueryDsl;

namespace XSpecification.Elasticsearch;

/// <summary>
/// Composition helpers for Elasticsearch specifications. They combine two specs sharing the
/// same model and filter types into a single flat <see cref="Query"/>.
/// </summary>
public static class SpecificationCompositionExtensions
{
    /// <summary>Combine two specifications with logical AND for a given filter instance.</summary>
    public static Query And<TModel, TFilter>(
        this SpecificationBase<TModel, TFilter> left,
        SpecificationBase<TModel, TFilter> right,
        TFilter filter)
        where TFilter : class, new()
        where TModel : class, new()
    {
        ArgumentNullException.ThrowIfNull(left);
        ArgumentNullException.ThrowIfNull(right);
        ArgumentNullException.ThrowIfNull(filter);

        return CombineAnd([left.CreateFilterQuery(filter), right.CreateFilterQuery(filter)]);
    }

    /// <summary>Combine two specifications with logical OR for a given filter instance.</summary>
    public static Query Or<TModel, TFilter>(
        this SpecificationBase<TModel, TFilter> left,
        SpecificationBase<TModel, TFilter> right,
        TFilter filter)
        where TFilter : class, new()
        where TModel : class, new()
    {
        ArgumentNullException.ThrowIfNull(left);
        ArgumentNullException.ThrowIfNull(right);
        ArgumentNullException.ThrowIfNull(filter);

        return CombineOr([left.CreateFilterQuery(filter), right.CreateFilterQuery(filter)]);
    }

    internal static Query CombineAnd(IReadOnlyCollection<Query> results)
    {
        ArgumentNullException.ThrowIfNull(results);

        var must = new List<Query>();
        var filter = new List<Query>();
        var mustNot = new List<Query>();

        foreach (var query in results)
        {
            FlattenAndClause(query, must, filter, mustNot);
        }

        if (must.Count == 0 && filter.Count == 0 && mustNot.Count == 0)
        {
            return new MatchAllQuery();
        }

        if (must.Count == 1 && filter.Count == 0 && mustNot.Count == 0)
        {
            return must[0];
        }

        var combined = new BoolQuery();
        if (must.Count > 0)
        {
            combined.Must = must.ToArray();
        }

        if (filter.Count > 0)
        {
            combined.Filter = filter.ToArray();
        }

        if (mustNot.Count > 0)
        {
            combined.MustNot = mustNot.ToArray();
        }

        return combined;
    }

    internal static Query CombineOr(IReadOnlyCollection<Query> results)
    {
        ArgumentNullException.ThrowIfNull(results);

        var items = new List<Query>(results.Count);
        foreach (var query in results)
        {
            if (query is null || query.VariantName is null)
            {
                continue;
            }

            if (query.MatchAll is not null)
            {
                return new MatchAllQuery();
            }

            items.Add(query);
        }

        if (items.Count == 0)
        {
            return new MatchAllQuery();
        }

        if (items.Count == 1)
        {
            return items[0];
        }

        var allNonScoring = items.All(IsNonScoringBoolQuery);
        var branches = new List<Query>(items.Count);
        foreach (var item in items)
        {
            branches.Add(UnwrapNonScoringBranch(item));
        }

        Query orQuery = new BoolQuery
        {
            Should = branches.ToArray(),
            MinimumShouldMatch = 1,
        };

        return allNonScoring
            ? new BoolQuery { Filter = new[] { orQuery } }
            : orQuery;
    }

    private static void FlattenAndClause(Query? query, List<Query> must, List<Query> filter, List<Query> mustNot)
    {
        if (query is null || query.VariantName is null)
        {
            return;
        }

        if (query.MatchAll is { Boost: null, QueryName: null })
        {
            return;
        }

        if (query.Bool is { } boolQuery && CanFlattenBool(boolQuery))
        {
            if (boolQuery.Must is not null)
            {
                foreach (var clause in boolQuery.Must)
                {
                    FlattenAndClause(clause, must, filter, mustNot);
                }
            }

            AddValidClauses(filter, boolQuery.Filter);
            AddValidClauses(mustNot, boolQuery.MustNot);
            return;
        }

        must.Add(query);
    }

    private static void AddValidClauses(List<Query> target, ICollection<Query>? source)
    {
        if (source is null)
        {
            return;
        }

        foreach (var clause in source)
        {
            if (clause is not null && clause.VariantName is not null)
            {
                target.Add(clause);
            }
        }
    }

    private static bool IsNullOrEmpty(ICollection<Query>? clauses) =>
        clauses is null || clauses.Count == 0;

    private static bool CanFlattenBool(BoolQuery bq) =>
        IsNullOrEmpty(bq.Should)
        && bq.MinimumShouldMatch is null
        && bq.Boost is null
        && bq.QueryName is null;

    private static bool IsNonScoringBoolQuery(Query query) =>
        query.Bool is { } bq
        && IsNullOrEmpty(bq.Must)
        && CanFlattenBool(bq)
        && (!IsNullOrEmpty(bq.Filter) || !IsNullOrEmpty(bq.MustNot));

    private static Query UnwrapNonScoringBranch(Query query)
    {
        if (IsNonScoringBoolQuery(query)
            && query.Bool is { } bq
            && IsNullOrEmpty(bq.MustNot)
            && bq.Filter is { Count: 1 })
        {
            return bq.Filter.First();
        }

        return query;
    }
}

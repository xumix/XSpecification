using Elastic.Clients.Elasticsearch.QueryDsl;

using Context = XSpecification.Core.Pipeline.Context;

namespace XSpecification.Elasticsearch.Pipeline;

public class QueryContext : Context
{
    private readonly List<Query> _mustQueries = new();
    private readonly List<Query> _filterQueries = new();
    private readonly List<Query> _mustNotQueries = new();

    public required string IndexFieldName { get; init; }

    public bool DisableScoring { get; init; }

    public bool IsFullText { get; init; }

    public float? Boost { get; init; }

    /// <summary>
    /// Adds a query clause to either the non-scoring <c>filter</c> list or scoring <c>must</c> list
    /// based on <paramref name="disableScoring"/> (or <see cref="DisableScoring"/> when omitted).
    /// Pure <c>must_not</c>-only <see cref="BoolQuery"/> wrappers are flattened directly into
    /// <c>must_not</c>.
    /// </summary>
    public void AddQuery(Query query, bool? disableScoring = null)
    {
        ArgumentNullException.ThrowIfNull(query);

        if (query.Bool is { } boolQuery && CanFlattenMustNotOnlyBool(boolQuery))
        {
            foreach (var mustNot in boolQuery.MustNot!)
            {
                if (mustNot is not null)
                {
                    _mustNotQueries.Add(mustNot);
                }
            }

            return;
        }

        if (disableScoring ?? DisableScoring)
        {
            _filterQueries.Add(query);
        }
        else
        {
            _mustQueries.Add(query);
        }
    }

    /// <summary>Adds a negated query clause to the <c>must_not</c> list.</summary>
    public void AddMustNot(Query query)
    {
        ArgumentNullException.ThrowIfNull(query);
        _mustNotQueries.Add(query);
    }

    /// <summary>
    /// Builds the combined query for this property context, or <see langword="null"/> when no
    /// clauses were added.
    /// </summary>
    public Query? BuildQuery()
    {
        if (_mustQueries.Count == 0 && _filterQueries.Count == 0 && _mustNotQueries.Count == 0)
        {
            return null;
        }

        if (_mustQueries.Count == 1 && _filterQueries.Count == 0 && _mustNotQueries.Count == 0)
        {
            return _mustQueries[0];
        }

        var boolQuery = new BoolQuery();
        if (_mustQueries.Count > 0)
        {
            boolQuery.Must = _mustQueries.ToArray();
        }

        if (_filterQueries.Count > 0)
        {
            boolQuery.Filter = _filterQueries.ToArray();
        }

        if (_mustNotQueries.Count > 0)
        {
            boolQuery.MustNot = _mustNotQueries.ToArray();
        }

        return boolQuery;
    }

    private static bool CanFlattenMustNotOnlyBool(BoolQuery bq) =>
        (bq.Must is null || bq.Must.Count == 0)
        && (bq.Filter is null || bq.Filter.Count == 0)
        && (bq.Should is null || bq.Should.Count == 0)
        && bq.MinimumShouldMatch is null
        && bq.Boost is null
        && bq.QueryName is null
        && bq.MustNot is { Count: > 0 };
}

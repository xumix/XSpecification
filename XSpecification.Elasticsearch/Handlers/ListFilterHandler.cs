using Elastic.Clients.Elasticsearch.QueryDsl;

using Microsoft.Extensions.Logging;

using XSpecification.Core;
using XSpecification.Elasticsearch.Pipeline;

namespace XSpecification.Elasticsearch.Handlers;

public partial class ListFilterHandler : IFilterHandler
{
    private readonly ILogger<ListFilterHandler> _logger;

    public ListFilterHandler(ILogger<ListFilterHandler> logger)
    {
        _logger = logger;
    }

    /// <inheritdoc />
    public virtual void Handle(QueryContext context, Action<QueryContext> next)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(next);

        var listFilter = (IListFilter)context.FilterPropertyValue!;
        var query = BuildQuery(context);

        if (query is not null)
        {
            if (_logger.IsEnabled(LogLevel.Debug))
            {
                LogCreatedListQuery(query.ToPrettyString());
            }

            if (listFilter.IsInverted)
            {
                context.AddMustNot(query);
            }
            else
            {
                context.AddQuery(query);
            }
        }

        next(context);
    }

    /// <inheritdoc />
    public virtual bool CanHandle(QueryContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        return context.FilterPropertyValue is IListFilter;
    }

    protected internal static Query? BuildQuery(QueryContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        var listFilter = (IListFilter)context.FilterPropertyValue!;
        if (listFilter.IsEmpty())
        {
            return null;
        }

        var queryContext = listFilter.IsInverted && context.Boost.HasValue && !context.DisableScoring
            ? new QueryContext
            {
                IndexFieldName = context.IndexFieldName,
                FilterProperty = context.FilterProperty,
                FilterPropertyValue = context.FilterPropertyValue,
                ModelProperty = context.ModelProperty,
                ModelPropertyExpression = context.ModelPropertyExpression,
                DisableScoring = true,
                IsFullText = context.IsFullText,
                Boost = null,
            }
            : context;

        var query = EnumerableFilterHandler.BuildQuery(queryContext);
        if (listFilter.IsInverted && query.MatchNone is not null)
        {
            // Negating an empty set matches everything, so emit no clause.
            return null;
        }

        return query;
    }

    [LoggerMessage(LogLevel.Debug, "Created List query: {Query}")]
    partial void LogCreatedListQuery(string query);
}

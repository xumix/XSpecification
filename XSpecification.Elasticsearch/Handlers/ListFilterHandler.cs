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

        if (context.ModelProperty is not null && context.FilterPropertyValue is not null)
        {
            ReflectionHelper.CheckModelCompatibility(
                context.FilterPropertyValue,
                context.ModelProperty.PropertyType,
                unwrapModelCollection: true);
        }

        var listFilter = (IListFilter)context.FilterPropertyValue!;
        if (!listFilter.IsEmpty())
        {
            if (listFilter.IsInverted)
            {
                HandleInverted(context, listFilter);
            }
            else
            {
                var query = EnumerableFilterHandler.BuildQuery(context);
                if (_logger.IsEnabled(LogLevel.Debug))
                {
                    LogCreatedListQuery(query.ToPrettyString());
                }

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

    private void HandleInverted(QueryContext context, IListFilter listFilter)
    {
        var (values, hasNull) = EnumerableFilterHandler.ExtractFieldValues(
            listFilter,
            context.ModelProperty?.PropertyType);

        if (values.Length == 0 && !hasNull)
        {
            // Negating an empty set matches everything, so emit no clause.
            return;
        }

        if (values.Length > 0)
        {
            var nonNullQuery = EnumerableFilterHandler.BuildNonNullQuery(context.IndexFieldName, values, boost: null);
            if (_logger.IsEnabled(LogLevel.Debug))
            {
                LogCreatedListQuery(nonNullQuery.ToPrettyString());
            }

            context.AddMustNot(nonNullQuery);
        }

        if (hasNull)
        {
            // De Morgan: !(x IN values || x IS NULL) == (x NOT IN values) && (x IS NOT NULL).
            Query existsQuery = new ExistsQuery(context.IndexFieldName);
            if (_logger.IsEnabled(LogLevel.Debug))
            {
                LogCreatedListQuery(existsQuery.ToPrettyString());
            }

            context.AddQuery(existsQuery, disableScoring: true);
        }
    }

    [LoggerMessage(LogLevel.Debug, "Created List query: {Query}")]
    partial void LogCreatedListQuery(string query);
}

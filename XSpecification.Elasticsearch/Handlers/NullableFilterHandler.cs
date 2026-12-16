using Elastic.Clients.Elasticsearch.QueryDsl;

using Microsoft.Extensions.Logging;

using XSpecification.Core;
using XSpecification.Elasticsearch.Pipeline;

namespace XSpecification.Elasticsearch.Handlers;

public partial class NullableFilterHandler : IFilterHandler
{
    private readonly ILogger<NullableFilterHandler> _logger;

    public NullableFilterHandler(ILogger<NullableFilterHandler> logger)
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

        var nullableFilter = (INullableFilter)context.FilterPropertyValue!;

        if (nullableFilter.IsNull)
        {
            Query query = new ExistsQuery(context.IndexFieldName);
            if (_logger.IsEnabled(LogLevel.Debug))
            {
                LogCreatedNullableQuery(query.ToPrettyString());
            }

            context.AddMustNot(query);
            return;
        }

        if (nullableFilter.IsNotNull)
        {
            Query query = new ExistsQuery(context.IndexFieldName);
            if (_logger.IsEnabled(LogLevel.Debug))
            {
                LogCreatedNullableQuery(query.ToPrettyString());
            }

            context.AddQuery(query, disableScoring: true);
        }

        next(context);
    }

    /// <inheritdoc />
    public virtual bool CanHandle(QueryContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        return context.FilterPropertyValue is INullableFilter;
    }

    [LoggerMessage(LogLevel.Debug, "Created Nullable query: {Query}")]
    partial void LogCreatedNullableQuery(string query);
}

using Elastic.Clients.Elasticsearch;
using Elastic.Clients.Elasticsearch.QueryDsl;

using Microsoft.Extensions.Logging;

using XSpecification.Core;
using XSpecification.Elasticsearch.Pipeline;

namespace XSpecification.Elasticsearch.Handlers;

public partial class BoolFilterHandler : IFilterHandler
{
    private readonly ILogger<BoolFilterHandler> _logger;

    public BoolFilterHandler(ILogger<BoolFilterHandler> logger)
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

        var query = BuildQuery(context);
        if (query is not null)
        {
            if (_logger.IsEnabled(LogLevel.Debug))
            {
                LogCreatedBoolQuery(query.ToPrettyString());
            }

            context.AddQuery(query);
        }

        next(context);
    }

    /// <inheritdoc />
    public virtual bool CanHandle(QueryContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        return context.FilterPropertyValue is BoolFilter;
    }

    protected internal static Query? BuildQuery(QueryContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        var boolFilter = (BoolFilter)context.FilterPropertyValue!;
        if (boolFilter.Value is not bool boolValue)
        {
            return null;
        }

        var boost = context.DisableScoring ? null : context.Boost;
        return new TermQuery(context.IndexFieldName, FieldValue.Boolean(boolValue))
        {
            Boost = boost,
        };
    }

    [LoggerMessage(LogLevel.Debug, "Created Bool query: {Query}")]
    partial void LogCreatedBoolQuery(string query);
}

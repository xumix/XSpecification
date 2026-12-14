using System.Collections;

using Elastic.Clients.Elasticsearch.QueryDsl;

using Microsoft.Extensions.Logging;

using XSpecification.Core;
using XSpecification.Elasticsearch.Pipeline;

namespace XSpecification.Elasticsearch.Handlers;

public partial class ConstantFilterHandler : IFilterHandler
{
    private readonly ILogger<ConstantFilterHandler> _logger;

    public ConstantFilterHandler(ILogger<ConstantFilterHandler> logger)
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
        if (_logger.IsEnabled(LogLevel.Debug))
        {
            LogCreatedConstantQuery(query.ToPrettyString());
        }

        context.AddQuery(query);
        next(context);
    }

    /// <inheritdoc />
    public virtual bool CanHandle(QueryContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        return context.FilterPropertyValue is not null and not IFilter
            && (context.FilterPropertyValue is string || context.FilterPropertyValue is not IEnumerable);
    }

    protected internal static Query BuildQuery(QueryContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        var boost = context.DisableScoring ? null : context.Boost;
        return new TermQuery(context.IndexFieldName, FieldValueConverter.Convert(context.FilterPropertyValue))
        {
            Boost = boost,
        };
    }

    [LoggerMessage(LogLevel.Debug, "Created Constant query: {Query}")]
    partial void LogCreatedConstantQuery(string query);
}

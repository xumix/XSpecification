using Elastic.Clients.Elasticsearch;
using Elastic.Clients.Elasticsearch.QueryDsl;

using Microsoft.Extensions.Logging;

using XSpecification.Core;
using XSpecification.Elasticsearch.Pipeline;

namespace XSpecification.Elasticsearch.Handlers;

public partial class StringFilterHandler : IFilterHandler
{
    private readonly ILogger<StringFilterHandler> _logger;

    public StringFilterHandler(ILogger<StringFilterHandler> logger)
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

        var stringFilter = (StringFilter)context.FilterPropertyValue!;
        var query = BuildQuery(context);

        if (query is not null)
        {
            if (_logger.IsEnabled(LogLevel.Debug))
            {
                LogCreatedStringQuery(query.ToPrettyString());
            }

            if (stringFilter.IsInverted)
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
        return context.FilterPropertyValue is StringFilter;
    }

    internal static string EscapeWildcard(string value)
    {
        if (value.AsSpan().IndexOfAny('\\', '*', '?') < 0)
        {
            return value;
        }

        return value
            .Replace("\\", "\\\\", StringComparison.Ordinal)
            .Replace("*", "\\*", StringComparison.Ordinal)
            .Replace("?", "\\?", StringComparison.Ordinal);
    }

    protected internal static Query? BuildQuery(QueryContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        var stringFilter = (StringFilter)context.FilterPropertyValue!;
        if (stringFilter.IsEmpty())
        {
            return null;
        }

        var value = stringFilter.Value!;
        var field = context.IndexFieldName;
        var boost = !context.DisableScoring && !stringFilter.IsInverted ? context.Boost : null;

        return stringFilter switch
        {
            { Contains: true } => context.IsFullText
                ? new MatchQuery(field, value) { Boost = boost }
                : new WildcardQuery(field) { Value = $"*{EscapeWildcard(value)}*", Boost = boost },
            { StartsWith: true } => new WildcardQuery(field)
            {
                Value = $"{EscapeWildcard(value)}*",
                Boost = boost,
            },
            { EndsWith: true } => new WildcardQuery(field)
            {
                Value = $"*{EscapeWildcard(value)}",
                Boost = boost,
            },
            _ => context.IsFullText
                ? new MatchPhraseQuery(field, value) { Boost = boost }
                : new TermQuery(field, FieldValue.String(value)) { Boost = boost },
        };
    }

    [LoggerMessage(LogLevel.Debug, "Created String query: {Query}")]
    partial void LogCreatedStringQuery(string query);
}

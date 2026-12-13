using System.Collections;
using System.Globalization;

using Elastic.Clients.Elasticsearch;
using Elastic.Clients.Elasticsearch.QueryDsl;

using Microsoft.Extensions.Logging;

using XSpecification.Core;
using XSpecification.Elasticsearch.Pipeline;

namespace XSpecification.Elasticsearch.Handlers;

public partial class EnumerableFilterHandler : IFilterHandler
{
    private readonly ILogger<EnumerableFilterHandler> _logger;

    public EnumerableFilterHandler(ILogger<EnumerableFilterHandler> logger)
    {
        _logger = logger;
    }

    /// <inheritdoc />
    public virtual void Handle(QueryContext context, Action<QueryContext> next)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(next);

        var query = BuildQuery(context);
        if (_logger.IsEnabled(LogLevel.Debug))
        {
            LogCreatedEnumerableQuery(query.ToPrettyString());
        }

        context.AddQuery(query);
        next(context);
    }

    /// <inheritdoc />
    public virtual bool CanHandle(QueryContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        return context.FilterPropertyValue is IEnumerable
            && context.FilterPropertyValue is not string
            && context.FilterPropertyValue is not IFilter;
    }

    protected internal static Query BuildQuery(QueryContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        var enumerable = (IEnumerable)context.FilterPropertyValue!;
        var values = ConvertToFieldValues(enumerable, context.ModelProperty?.PropertyType);

        if (values.Length == 0)
        {
            return new MatchNoneQuery();
        }

        var boost = context.DisableScoring ? null : context.Boost;
        if (values.Length == 1)
        {
            return new TermQuery(context.IndexFieldName, values[0])
            {
                Boost = boost,
            };
        }

        return new TermsQuery(context.IndexFieldName, new TermsQueryField(values))
        {
            Boost = boost,
        };
    }

    private static FieldValue[] ConvertToFieldValues(IEnumerable enumerable, Type? targetType)
    {
        var values = new List<FieldValue>();
        var underlyingType = targetType is null ? null : Nullable.GetUnderlyingType(targetType) ?? targetType;
        var allowNull = targetType is null || targetType.IsNullable();

        foreach (var item in enumerable)
        {
            if (item is null)
            {
                if (!allowNull)
                {
                    throw new InvalidOperationException(
                        $"Cannot convert null element to non-nullable type '{targetType!.Name}'.");
                }

                values.Add(FieldValue.Null);
                continue;
            }

            object? converted;
            if (underlyingType is null || underlyingType.IsInstanceOfType(item))
            {
                converted = item;
            }
            else if (underlyingType.IsEnum)
            {
                converted = item is string enumName
                    ? Enum.Parse(underlyingType, enumName)
                    : Enum.ToObject(underlyingType, item);
            }
            else
            {
                converted = Convert.ChangeType(item, underlyingType, CultureInfo.InvariantCulture);
            }

            values.Add(FieldValueConverter.Convert(converted));
        }

        return values.ToArray();
    }

    [LoggerMessage(LogLevel.Debug, "Created Enumerable query: {Query}")]
    partial void LogCreatedEnumerableQuery(string query);
}

using System.Globalization;

using Elastic.Clients.Elasticsearch;
using Elastic.Clients.Elasticsearch.QueryDsl;

using Microsoft.Extensions.Logging;

using XSpecification.Core;
using XSpecification.Elasticsearch.Pipeline;

namespace XSpecification.Elasticsearch.Handlers;

public partial class RangeFilterHandler : IFilterHandler
{
    private readonly ILogger<RangeFilterHandler> _logger;

    public RangeFilterHandler(ILogger<RangeFilterHandler> logger)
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
                LogCreatedRangeQuery(query.ToPrettyString());
            }

            context.AddQuery(query);
        }

        next(context);
    }

    /// <inheritdoc />
    public virtual bool CanHandle(QueryContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        return context.FilterPropertyValue is IRangeFilter;
    }

    protected internal static Query? BuildQuery(QueryContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        var rangeFilter = (IRangeFilter)context.FilterPropertyValue!;
        if (rangeFilter.Start is null && rangeFilter.End is null)
        {
            return null;
        }

        var boost = context.DisableScoring ? null : context.Boost;
        var field = context.IndexFieldName;

        if (rangeFilter.UseStartAsEquals)
        {
            if (rangeFilter.Start is null)
            {
                return null;
            }

            return new TermQuery(field, FieldValueConverter.Convert(rangeFilter.Start))
            {
                Boost = boost,
            };
        }

        var elementType = Nullable.GetUnderlyingType(rangeFilter.ElementType) ?? rangeFilter.ElementType;
        if (elementType == typeof(DateTime) || elementType == typeof(DateTimeOffset) || elementType == typeof(DateOnly))
        {
            return BuildDateRangeQuery(field, rangeFilter, boost);
        }

        return BuildNumberRangeQuery(field, rangeFilter, boost);
    }

    private static DateRangeQuery BuildDateRangeQuery(string field, IRangeFilter rangeFilter, float? boost)
    {
        var query = new DateRangeQuery(field)
        {
            Boost = boost,
        };

        if (rangeFilter.Start is not null)
        {
            var start = ToDateMath(rangeFilter.Start);
            if (rangeFilter.IsExclusive)
            {
                query.Gt = start;
            }
            else
            {
                query.Gte = start;
            }
        }

        if (rangeFilter.End is not null)
        {
            var end = ToDateMath(rangeFilter.End);
            if (rangeFilter.IsExclusive)
            {
                query.Lt = end;
            }
            else
            {
                query.Lte = end;
            }
        }

        return query;
    }

    private static NumberRangeQuery BuildNumberRangeQuery(string field, IRangeFilter rangeFilter, float? boost)
    {
        var query = new NumberRangeQuery(field)
        {
            Boost = boost,
        };

        if (rangeFilter.Start is not null)
        {
            var start = ToNumber(rangeFilter.Start);
            if (rangeFilter.IsExclusive)
            {
                query.Gt = start;
            }
            else
            {
                query.Gte = start;
            }
        }

        if (rangeFilter.End is not null)
        {
            var end = ToNumber(rangeFilter.End);
            if (rangeFilter.IsExclusive)
            {
                query.Lt = end;
            }
            else
            {
                query.Lte = end;
            }
        }

        return query;
    }

    private static DateMathExpression ToDateMath(object value) =>
        value switch
        {
            DateTime dt => DateMath.Anchored(dt),
            DateTimeOffset dto => DateMath.Anchored(dto.ToString("O", CultureInfo.InvariantCulture)),
            DateOnly dateOnly => DateMath.Anchored(dateOnly.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)),
            _ => throw new InvalidOperationException($"Unsupported date range value type '{value.GetType().Name}'."),
        };

    private static Number ToNumber(object value) =>
        value switch
        {
            sbyte sb => new Number(sb),
            byte b => new Number(b),
            short s => new Number(s),
            ushort us => new Number(us),
            int i => new Number(i),
            uint ui => new Number(ui),
            long l => new Number(l),
            ulong ul => ul <= long.MaxValue ? new Number((long)ul) : new Number(Convert.ToDouble(ul, CultureInfo.InvariantCulture)),
            _ => new Number(Convert.ToDouble(value, CultureInfo.InvariantCulture)),
        };

    [LoggerMessage(LogLevel.Debug, "Created Range query: {Query}")]
    partial void LogCreatedRangeQuery(string query);
}

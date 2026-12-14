using System.Linq.Expressions;

using Microsoft.Extensions.Logging;

using XSpecification.Core;
using XSpecification.Linq.Pipeline;

namespace XSpecification.Linq.Handlers;

public partial class RangeFilterHandler : IFilterHandler
{
    private readonly ILogger<RangeFilterHandler> _logger;

    public RangeFilterHandler(ILogger<RangeFilterHandler> logger)
    {
        _logger = logger;
    }

    /// <inheritdoc />
    public virtual void Handle<TModel>(LinqFilterContext<TModel> context, Action<LinqFilterContext<TModel>> next)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(next);

        if (context.ModelProperty is not null && context.FilterPropertyValue is not null)
        {
            ReflectionHelper.CheckModelCompatibility(context.FilterPropertyValue, context.ModelProperty.PropertyType);
        }

        var ret = GetExpression(context);
        if (ret != null)
        {
            LogCreatedRangeExpressionExpression(ret.Body);
            context.And(ret);
        }

        next(context);
    }

    public virtual bool CanHandle<TModel>(LinqFilterContext<TModel> context)
    {
        ArgumentNullException.ThrowIfNull(context);
        return context.FilterPropertyValue is IRangeFilter;
    }

    protected internal Expression<Func<TModel, bool>>? GetExpression<TModel>(LinqFilterContext<TModel> context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var propAccessor = context.ModelPropertyExpression!;
        var rangeFilter = (IRangeFilter)context.FilterPropertyValue!;

        if (rangeFilter.Start == null && rangeFilter.End == null)
        {
            return null;
        }

        if (rangeFilter.UseStartAsEquals && rangeFilter.Start != null)
        {
            return ConstantFilterHandler.GetExpression<TModel>(
                context.FilterProperty?.PropertyType ?? rangeFilter.GetType(),
                propAccessor,
                rangeFilter.Start);
        }

        var memberBody = propAccessor.Body;
        var targetType = memberBody.Type;

        var start = () => ExpressionExtensions.CreateClosure(rangeFilter.Start, targetType);
        var end = () => ExpressionExtensions.CreateClosure(rangeFilter.End, targetType);

        var more = () => rangeFilter.IsExclusive
            ? Expression.GreaterThan(memberBody, start())
            : Expression.GreaterThanOrEqual(memberBody, start());

        var less = () => rangeFilter.IsExclusive
            ? Expression.LessThan(memberBody, end())
            : Expression.LessThanOrEqual(memberBody, end());

        Expression? body = (rangeFilter.Start != null, rangeFilter.End != null) switch
        {
            (true, true) => Expression.AndAlso(more(), less()),
            (true, _) => more(),
            (_, true) => less(),
            _ => null,
        };

        if (body == null)
        {
            return null;
        }

        var lam = (Expression<Func<TModel, bool>>)Expression.Lambda(body, propAccessor.Parameters);
        return lam;
    }

    [LoggerMessage(LogLevel.Debug, "Created Range expression: {Expression}")]
    partial void LogCreatedRangeExpressionExpression(Expression expression);
}

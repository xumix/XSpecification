using System.Linq.Expressions;

using Microsoft.Extensions.Logging;

using XSpecification.Core;
using XSpecification.Linq.Pipeline;

namespace XSpecification.Linq.Handlers;

public partial class ListFilterHandler : IFilterHandler
{
    private readonly ILogger<ListFilterHandler> _logger;

    public ListFilterHandler(ILogger<ListFilterHandler> logger)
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
            LogCreatedListExpressionExpression(ret.Body);
            context.And(ret);
        }

        next(context);
    }

    public virtual bool CanHandle<TModel>(LinqFilterContext<TModel> context)
    {
        ArgumentNullException.ThrowIfNull(context);
        return context.FilterPropertyValue is IListFilter;
    }

    protected static Expression<Func<TModel, bool>>? GetExpression<TModel>(LinqFilterContext<TModel> context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var propAccessor = context.ModelPropertyExpression!;
        var value = (IListFilter)context.FilterPropertyValue!;

        if (value.IsEmpty())
        {
            return null;
        }

        var targetType = propAccessor.Body.Type;
        var typedArray = EnumerableFilterHandler.ConvertToTypedArray(value, targetType);
        if (typedArray.Length == 0)
        {
            return value.IsInverted
                ? null
                : static _ => false;
        }

        var body = EnumerableFilterHandler.BuildContainsExpression<TModel>(propAccessor, typedArray, targetType).Body;

        if (value.IsInverted)
        {
            body = Expression.Not(body);
        }

        var lam = (Expression<Func<TModel, bool>>)Expression.Lambda(body, propAccessor.Parameters);
        return lam;
    }

    [LoggerMessage(LogLevel.Debug, "Created List expression: {Expression}")]
    partial void LogCreatedListExpressionExpression(Expression expression);
}

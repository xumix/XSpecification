using System.Linq.Expressions;

using Microsoft.Extensions.Logging;

using XSpecification.Core;
using XSpecification.Linq.Pipeline;

namespace XSpecification.Linq.Handlers;

public partial class BoolFilterHandler : IFilterHandler
{
    private readonly ILogger<BoolFilterHandler> _logger;

    public BoolFilterHandler(ILogger<BoolFilterHandler> logger)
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
            LogCreatedBoolExpressionExpression(ret.Body);
            context.And(ret);
        }

        next(context);
    }

    public virtual bool CanHandle<TModel>(LinqFilterContext<TModel> context)
    {
        ArgumentNullException.ThrowIfNull(context);
        return context.FilterPropertyValue is BoolFilter;
    }

    protected static Expression<Func<TModel, bool>>? GetExpression<TModel>(LinqFilterContext<TModel> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        var boolFilter = (BoolFilter)context.FilterPropertyValue!;
        if (boolFilter.Value is not bool boolValue)
        {
            return null;
        }

        var propAccessor = context.ModelPropertyExpression!;
        return ConstantFilterHandler.GetExpression<TModel>(
            context.FilterProperty?.PropertyType ?? typeof(BoolFilter),
            propAccessor,
            boolValue);
    }

    [LoggerMessage(LogLevel.Debug, "Created Bool expression: {Expression}")]
    partial void LogCreatedBoolExpressionExpression(Expression expression);
}

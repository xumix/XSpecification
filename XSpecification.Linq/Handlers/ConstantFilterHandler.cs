using System.Collections;
using System.Linq.Expressions;

using Microsoft.Extensions.Logging;

using XSpecification.Core;
using XSpecification.Linq.Pipeline;

namespace XSpecification.Linq.Handlers;

public partial class ConstantFilterHandler : IFilterHandler
{
    private readonly ILogger<ConstantFilterHandler> _logger;

    public ConstantFilterHandler(ILogger<ConstantFilterHandler> logger)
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

        var ret = GetExpression<TModel>(
            context.FilterProperty?.PropertyType ?? context.FilterPropertyValue!.GetType(),
            context.ModelPropertyExpression!,
            context.FilterPropertyValue);
        context.And(ret);

        LogCreatedConstantExpressionExpression(ret.Body);

        next(context);
    }

    public virtual bool CanHandle<TModel>(LinqFilterContext<TModel> context)
    {
        ArgumentNullException.ThrowIfNull(context);
        return context.FilterPropertyValue is not null and not IFilter
            && (context.FilterPropertyValue is string || context.FilterPropertyValue is not IEnumerable);
    }

    protected internal static Expression<Func<TModel, bool>> GetExpression<TModel>(
        Type filterPropertyType,
        LambdaExpression propAccessor,
        object? value)
    {
        ArgumentNullException.ThrowIfNull(filterPropertyType);
        ArgumentNullException.ThrowIfNull(propAccessor);

        if (value is null && !propAccessor.Body.Type.IsNullable())
        {
            return static _ => false;
        }

        var valueExpr = ExpressionExtensions.CreateClosure(value, propAccessor.Body.Type);

        var body = Expression.Equal(propAccessor.Body, valueExpr);
        var lam = (Expression<Func<TModel, bool>>)Expression.Lambda(body, propAccessor.Parameters);
        return lam;
    }

    [LoggerMessage(LogLevel.Debug, "Created Constant expression: {Expression}")]
    partial void LogCreatedConstantExpressionExpression(Expression expression);
}

using System.Linq.Expressions;

using Microsoft.Extensions.Logging;

using XSpecification.Core;
using XSpecification.Linq.Pipeline;

namespace XSpecification.Linq.Handlers;

public partial class NullableFilterHandler : IFilterHandler
{
    private readonly ILogger<NullableFilterHandler> _logger;

    public NullableFilterHandler(ILogger<NullableFilterHandler> logger)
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
            LogCreatedNullableExpressionExpression(ret.Body);
            context.And(ret);
        }

        if (context.FilterPropertyValue is not INullableFilter { IsNull: true })
        {
            next(context);
        }
    }

    public virtual bool CanHandle<TModel>(LinqFilterContext<TModel> context)
    {
        ArgumentNullException.ThrowIfNull(context);
        return context.FilterPropertyValue is INullableFilter;
    }

    protected static Expression<Func<TModel, bool>>? GetExpression<TModel>(LinqFilterContext<TModel> context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var propAccessor = context.ModelPropertyExpression!;
        var memberBody = propAccessor.Body;
        var propertyType = memberBody.Type;
        var value = (INullableFilter)context.FilterPropertyValue!;

        if (!propertyType.IsNullable())
        {
            return value.IsNull ? (static _ => false) : null;
        }

        var body = value switch
        {
            { IsNull: true } => Expression.Equal(memberBody, Expression.Constant(null, propertyType)),
            { IsNotNull: true } => Expression.NotEqual(memberBody, Expression.Constant(null, propertyType)),
            _ => null,
        };

        if (body == null)
        {
            return null;
        }

        var lam = (Expression<Func<TModel, bool>>)Expression.Lambda(body, propAccessor.Parameters);
        return lam;
    }

    [LoggerMessage(LogLevel.Debug, "Created Nullable expression: {Expression}")]
    partial void LogCreatedNullableExpressionExpression(Expression expression);
}

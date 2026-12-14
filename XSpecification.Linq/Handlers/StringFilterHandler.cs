using System.Linq.Expressions;
using System.Reflection;

using Microsoft.Extensions.Logging;

using XSpecification.Core;
using XSpecification.Linq.Pipeline;

namespace XSpecification.Linq.Handlers;

public partial class StringFilterHandler : IFilterHandler
{
    private readonly ILogger<StringFilterHandler> _logger;

    private static readonly IDictionary<string, MethodInfo> TypeMethods =
        new Dictionary<string, MethodInfo>
        {
            {
                nameof(string.Contains), typeof(string).GetMethod(nameof(string.Contains), new[] { typeof(string) })!
            },
            {
                nameof(string.StartsWith),
                typeof(string).GetMethod(nameof(string.StartsWith), new[] { typeof(string) })!
            },
            { nameof(string.EndsWith), typeof(string).GetMethod(nameof(string.EndsWith), new[] { typeof(string) })! },
        };

    public StringFilterHandler(ILogger<StringFilterHandler> logger)
    {
        _logger = logger;
    }

    /// <inheritdoc />
    public virtual void Handle<TModel>(LinqFilterContext<TModel> context, Action<LinqFilterContext<TModel>> next)
    {
        var ret = GetExpression(context);
        if (ret != default)
        {
            LogCreatedStringExpressionExpression(ret.Body);

            context.Expression.And(ret);
        }

        next(context);
    }

    public virtual bool CanHandle<TModel>(LinqFilterContext<TModel> context)
    {
        if (!typeof(StringFilter).IsAssignableFrom(context.FilterProperty!.PropertyType))
        {
            return false;
        }

        return true;
    }

    protected static Expression<Func<TModel, bool>>? GetExpression<TModel>(LinqFilterContext<TModel> context)
    {
        var propAccessor = context.ModelPropertyExpression!;
        var filter = (StringFilter)context.FilterPropertyValue!;

        if (!filter.HasValue())
        {
            return null;
        }

        var method = filter switch
        {
            { Contains: true } => TypeMethods[nameof(string.Contains)],
            { StartsWith: true } => TypeMethods[nameof(string.StartsWith)],
            { EndsWith: true } => TypeMethods[nameof(string.EndsWith)],
            _ => null
        };

        var value = ExpressionExtensions.CreateClosure(filter.Value, typeof(string));
        var memberBody = propAccessor.Body;

        Expression body;
        if (method == null)
        {
            body = filter switch
            {
                { IsNull: true } => Expression.Equal(memberBody, Expression.Constant(null)),
                { IsNotNull: true } => Expression.NotEqual(memberBody, Expression.Constant(null)),
                _ => Expression.Equal(memberBody, value)
            };

            if (filter.IsInverted)
            {
                body = Expression.Not(body);
            }
        }
        else
        {
            Expression call = Expression.Call(memberBody, method, value);
            if (filter.IsInverted)
            {
                call = Expression.Not(call);
            }

            body = Expression.AndAlso(Expression.NotEqual(memberBody, Expression.Constant(null)), call);
        }

        return (Expression<Func<TModel, bool>>)Expression.Lambda(body, propAccessor.Parameters);
    }

    [LoggerMessage(LogLevel.Debug, "Created String expression: {Expression}")]
    partial void LogCreatedStringExpressionExpression(Expression expression);
}

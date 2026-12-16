using System.Collections;
using System.Globalization;
using System.Linq.Expressions;
using System.Reflection;

using Microsoft.Extensions.Logging;

using XSpecification.Core;
using XSpecification.Core.Pipeline;
using XSpecification.Linq.Pipeline;

namespace XSpecification.Linq.Handlers;

public partial class EnumerableFilterHandler : IFilterHandler
{
    private static readonly MethodInfo ContainsMethod = typeof(Enumerable)
        .GetMethods()
        .First(m => m.Name == nameof(Enumerable.Contains) && m.GetParameters().Length == 2);

    private readonly ILogger<EnumerableFilterHandler> _logger;

    public EnumerableFilterHandler(ILogger<EnumerableFilterHandler> logger)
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

        var ret = GetExpression<TModel>(context);
        LogCreatedEnumerableExpressionExpression(ret.Body);
        context.And(ret);

        next(context);
    }

    public virtual bool CanHandle<TModel>(LinqFilterContext<TModel> context)
    {
        ArgumentNullException.ThrowIfNull(context);
        return context.FilterPropertyValue is IEnumerable
            && context.FilterPropertyValue is not string
            && context.FilterPropertyValue is not IFilter;
    }

    protected internal static Expression<Func<TModel, bool>> GetExpression<TModel>(Context context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var propAccessor = context.ModelPropertyExpression!;
        var targetType = propAccessor.Body.Type;
        var enumerable = (IEnumerable)context.FilterPropertyValue!;

        var typedArray = ConvertToTypedArray(enumerable, targetType);
        if (typedArray.Length == 0)
        {
            return static _ => false;
        }

        return BuildContainsExpression<TModel>(propAccessor, typedArray, targetType);
    }

    internal static Expression<Func<TModel, bool>> BuildContainsExpression<TModel>(
        LambdaExpression propAccessor,
        Array typedArray,
        Type targetType)
    {
        var constant =
            ExpressionExtensions.CreateClosure(typedArray, typeof(IEnumerable<>).MakeGenericType(targetType));

        Expression body =
            Expression.Call(ContainsMethod.MakeGenericMethod(targetType), constant, propAccessor.Body);

        return (Expression<Func<TModel, bool>>)Expression.Lambda(body, propAccessor.Parameters);
    }

    internal static Array ConvertToTypedArray(IEnumerable enumerable, Type targetType)
    {
        var items = new List<object?>();
        var underlyingType = Nullable.GetUnderlyingType(targetType) ?? targetType;
        var allowNull = targetType.IsNullable();

        foreach (var item in enumerable)
        {
            if (item is null)
            {
                if (!allowNull)
                {
                    throw new InvalidOperationException(
                        $"Cannot convert null element to non-nullable type '{targetType.Name}'.");
                }

                items.Add(null);
                continue;
            }

            object? converted;
            if (underlyingType.IsInstanceOfType(item))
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

            items.Add(converted);
        }

        var result = Array.CreateInstance(targetType, items.Count);
        for (var i = 0; i < items.Count; i++)
        {
            result.SetValue(items[i], i);
        }

        return result;
    }

    [LoggerMessage(LogLevel.Debug, "Created Enumerable expression: {Expression}")]
    partial void LogCreatedEnumerableExpressionExpression(Expression expression);
}

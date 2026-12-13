using System.Collections;
using System.Collections.Concurrent;
using System.Diagnostics.CodeAnalysis;
using System.Linq.Expressions;
using System.Reflection;

namespace XSpecification.Core;

[RequiresUnreferencedCode("Specifications use reflection over TFilter/TModel properties; AOT trimming may remove members.")]
[RequiresDynamicCode("Specifications use MakeGenericMethod and Expression.Compile() which are not AOT-friendly.")]
public abstract class SpecificationBase<TModel, TFilter, TResult>
    where TFilter : class, new()
    where TModel : class, new()
{
    private static readonly PropertyInfo[] FilterProperties = typeof(TFilter)
        .GetProperties(BindingFlags.Public | BindingFlags.Instance)
        .Where(static p => p.GetIndexParameters().Length == 0 && p.CanRead)
        .GroupBy(static p => p.Name, StringComparer.Ordinal)
        .Select(static g => g.OrderByDescending(static p => GetTypeDepth(p.DeclaringType)).First())
        .ToArray();

    private static readonly Dictionary<string, PropertyInfo> ModelProperties = typeof(TModel)
        .GetProperties(BindingFlags.Public | BindingFlags.Instance)
        .Where(static p => p.GetIndexParameters().Length == 0 && p.CanRead)
        .GroupBy(static p => p.Name, StringComparer.Ordinal)
        .ToDictionary(
            static g => g.Key,
            static g => g.OrderByDescending(static p => GetTypeDepth(p.DeclaringType)).First(),
            StringComparer.Ordinal);

    private static readonly Dictionary<string, LambdaExpression> ModelPropertyExpressions =
        ModelProperties.ToDictionary(k => k.Key, v =>
        {
            var param = Expression.Parameter(typeof(TModel));
            var body = Expression.MakeMemberAccess(param, v.Value);
            var lam = Expression.Lambda(body, param);

            return lam;
        });

    // Cache of compiled per-(model-property-type) thunks that dispatch into the
    // generic abstract CreateResultFromFilterProperty<TProperty> (virtual call).
    // This replaces dynamic MakeGenericMethod + Invoke on the hot path.
    private static readonly ConcurrentDictionary<Type, GenericDispatcher> CreateResultDispatcherCache = new();

    private static readonly MethodInfo OpenGenericCreateResultMethod = typeof(SpecificationBase<TModel, TFilter, TResult>)
        .GetMethods(BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)
        .Single(m => m.Name == nameof(CreateResultFromFilterProperty)
                     && m.IsGenericMethodDefinition);

    private readonly bool _disablePropertyAutoHandling;
    private readonly List<string> _unmatchedProps;
    private readonly Dictionary<string, FilterPropertyHandler> _explicitHandlers;

    // Toggled on the first CreateFilterResult call to short-circuit subsequent
    // CheckUnhandledProperties() invocations on the hot path.
    private volatile bool _unhandledPropertiesChecked;

    protected SpecificationBase(bool disablePropertyAutoHandling)
    {
        _disablePropertyAutoHandling = disablePropertyAutoHandling;

        var unmatched = disablePropertyAutoHandling
            ? FilterProperties.Select(static s => s.Name)
            : FilterProperties.Select(static s => s.Name).Where(static f => !ModelProperties.ContainsKey(f));

        _unmatchedProps = new List<string>(unmatched);
        _explicitHandlers = new Dictionary<string, FilterPropertyHandler>();
    }

    /// <summary>
    /// Filter property names that are not yet mapped to a model property — either by convention
    /// (same name on <typeparamref name="TModel"/>) or via an explicit <c>HandleField</c> /
    /// <c>IgnoreField</c> registration. The collection becomes empty once all filter properties
    /// are covered.
    /// </summary>
    protected IReadOnlyCollection<string> UnhandledFilterProperties => _unmatchedProps;

    /// <summary>Read-only view of explicit handlers registered via <c>HandleField</c>.</summary>
    protected IReadOnlyDictionary<string, FilterPropertyHandler> ExplicitHandlers => _explicitHandlers;

    /// <summary>
    /// Legacy mutable accessor preserved for 1.x source compatibility — internal to allow
    /// existing test fixtures to assert on it without exposing mutability publicly.
    /// </summary>
    [Obsolete("Use UnhandledFilterProperties (IReadOnlyCollection<string>). This member will become private in 3.0.")]
    protected internal IList<string> UnmatchedProps => _unmatchedProps;

    protected virtual TResult CreateFilterResult(TFilter filter)
    {
        ArgumentNullException.ThrowIfNull(filter);

        if (!_unhandledPropertiesChecked)
        {
            // Validate spec configuration once on first use; not on every call.
            CheckUnhandledProperties();
            _unhandledPropertiesChecked = true;
        }

        var results = new List<TResult>();

        foreach (var filterProperty in FilterProperties)
        {
            if (_explicitHandlers.TryGetValue(filterProperty.Name, out var handler))
            {
                var result = handler(filterProperty, filter);
                if (result is not null)
                {
                    results.Add(result);
                }

                continue;
            }

            if (_disablePropertyAutoHandling)
            {
                continue;
            }

            var defHandler = CreateResultFromFilterProperty(filterProperty, filter);
            if (defHandler is not null)
            {
                results.Add(defHandler);
            }
        }

        return CombineResults(results);
    }

    protected virtual void HandleField<TProp>(
        Expression<Func<TFilter, TProp>> filterProp,
        FilterPropertyHandler handler)
    {
        ArgumentNullException.ThrowIfNull(filterProp);
        ArgumentNullException.ThrowIfNull(handler);

        var member = ReflectionHelper.GetPropertyInfo(filterProp);
        RegisterExplicitHandler(member, filterProp, handler);
    }

    protected virtual void HandleField<TFilterProp, TModelProp>(
        Expression<Func<TFilter, TFilterProp>> filterProp,
        Expression<Func<TModel, TModelProp>> entityProp)
    {
        ArgumentNullException.ThrowIfNull(filterProp);
        ArgumentNullException.ThrowIfNull(entityProp);

        var member = ReflectionHelper.GetPropertyInfo(filterProp);
        var valueGetter = filterProp.Compile();
        RegisterExplicitHandler(
            member,
            filterProp,
            (prop, filter) =>
            {
                var value = valueGetter(filter);
                return CreateResultFromFilterProperty(prop, entityProp, value);
            });
    }

    /// <summary>
    /// Register a filter property whose value is matched against any of the supplied model
    /// properties (logical OR).
    /// </summary>
    protected void OrGroup<TFilterProp, TModelProp>(
        Expression<Func<TFilter, TFilterProp>> filterProp,
        params Expression<Func<TModel, TModelProp>>[] modelProps)
    {
        RegisterGroup(filterProp, modelProps, CombineOr);
    }

    /// <summary>
    /// Register a filter property whose value must match all of the supplied model properties
    /// (logical AND).
    /// </summary>
    protected void AndGroup<TFilterProp, TModelProp>(
        Expression<Func<TFilter, TFilterProp>> filterProp,
        params Expression<Func<TModel, TModelProp>>[] modelProps)
    {
        RegisterGroup(filterProp, modelProps, CombineAnd);
    }

    protected virtual void IgnoreField<TProp>(Expression<Func<TFilter, TProp>> filterProp)
    {
        ArgumentNullException.ThrowIfNull(filterProp);
        HandleField(filterProp, (_, _) => default);
    }

    protected virtual TResult? CreateResultFromFilterProperty(PropertyInfo filterProperty, object? filter)
    {
        ArgumentNullException.ThrowIfNull(filterProperty);

        if (filter is null || !ModelProperties.TryGetValue(filterProperty.Name, out var modelProperty))
        {
            return default;
        }

        var sourceValue = filterProperty.GetValue(filter);
        if (sourceValue is null || (sourceValue is string sourceText && string.IsNullOrEmpty(sourceText)))
        {
            return default;
        }

        var modelPropertyExpression = ModelPropertyExpressions[modelProperty.Name];
        var dispatcher = CreateResultDispatcherCache.GetOrAdd(modelProperty.PropertyType, BuildDispatcher);
        return dispatcher(this, filterProperty, modelPropertyExpression, sourceValue);
    }

    protected abstract TResult CombineResults(IReadOnlyCollection<TResult> results);

    protected virtual TResult CombineAnd(IReadOnlyCollection<TResult> results) => CombineResults(results);

    protected abstract TResult CombineOr(IReadOnlyCollection<TResult> results);

    protected abstract TResult? CreateResultFromFilterProperty<TProperty>(
        PropertyInfo filterProp,
        Expression<Func<TModel, TProperty>>? modelProp,
        object? sourceValue);

    protected delegate TResult? FilterPropertyHandler(PropertyInfo prop, TFilter filter);

    protected static void CheckModelCompatibility(object sourceValue, Type modelPropertyType)
    {
        ArgumentNullException.ThrowIfNull(sourceValue);
        ArgumentNullException.ThrowIfNull(modelPropertyType);

        var targetType = Nullable.GetUnderlyingType(modelPropertyType) ?? modelPropertyType;

        switch (sourceValue)
        {
            case StringFilter:
                if (targetType != typeof(string))
                {
                    throw CreateIncompatibleException(sourceValue, modelPropertyType);
                }

                return;

            case BoolFilter:
                if (targetType != typeof(bool))
                {
                    throw CreateIncompatibleException(sourceValue, modelPropertyType);
                }

                return;

            case IRangeFilter rangeFilter:
            {
                var elementType = Nullable.GetUnderlyingType(rangeFilter.ElementType) ?? rangeFilter.ElementType;
                if (!targetType.IsAssignableFrom(elementType))
                {
                    throw CreateIncompatibleException(sourceValue, modelPropertyType);
                }

                return;
            }

            case IListFilter listFilter:
            {
                var elementType = Nullable.GetUnderlyingType(listFilter.ElementType) ?? listFilter.ElementType;
                if (!targetType.IsAssignableFrom(elementType))
                {
                    throw CreateIncompatibleException(sourceValue, modelPropertyType);
                }

                return;
            }

            case IFilter:
                // Custom user filters skip strict structural checks so custom handlers work freely.
                return;

            case IEnumerable enumerable when sourceValue is not string:
            {
                if (TryGetEnumerableElementType(sourceValue.GetType(), out var elementType))
                {
                    var unwrappedElementType = Nullable.GetUnderlyingType(elementType) ?? elementType;
                    if (!targetType.IsAssignableFrom(unwrappedElementType))
                    {
                        throw CreateIncompatibleException(sourceValue, modelPropertyType);
                    }

                    return;
                }

                var allowsNullElement = modelPropertyType.IsNullable();
                foreach (var item in enumerable)
                {
                    if (item is null)
                    {
                        if (!allowsNullElement)
                        {
                            throw CreateIncompatibleException(sourceValue, modelPropertyType);
                        }

                        continue;
                    }

                    if (!targetType.IsAssignableFrom(item.GetType()))
                    {
                        throw CreateIncompatibleException(sourceValue, modelPropertyType);
                    }
                }

                return;
            }

            default:
            {
                if (!targetType.IsAssignableFrom(sourceValue.GetType()))
                {
                    throw CreateIncompatibleException(sourceValue, modelPropertyType);
                }

                return;
            }
        }
    }

    private static int GetTypeDepth(Type? type)
    {
        var depth = 0;
        while (type != null)
        {
            depth++;
            type = type.BaseType;
        }

        return depth;
    }

    private static InvalidOperationException CreateIncompatibleException(object sourceValue, Type modelPropertyType) =>
        new(
            $"Filter value type '{sourceValue.GetType().Name}' is incompatible with model property type '{modelPropertyType.Name}'.");

    private static bool TryGetEnumerableElementType(Type enumerableType, [NotNullWhen(true)] out Type? elementType)
    {
        if (enumerableType.IsArray)
        {
            elementType = enumerableType.GetElementType()!;
            return true;
        }

        if (enumerableType.IsGenericType && enumerableType.GetGenericTypeDefinition() == typeof(IEnumerable<>))
        {
            elementType = enumerableType.GetGenericArguments()[0];
            return true;
        }

        foreach (var iface in enumerableType.GetInterfaces())
        {
            if (iface.IsGenericType && iface.GetGenericTypeDefinition() == typeof(IEnumerable<>))
            {
                elementType = iface.GetGenericArguments()[0];
                return true;
            }
        }

        elementType = null;
        return false;
    }

    private void RegisterExplicitHandler(PropertyInfo member, LambdaExpression filterProp, FilterPropertyHandler handler)
    {
        if (!_unmatchedProps.Remove(member.Name) && _explicitHandlers.ContainsKey(member.Name))
        {
            throw new InvalidOperationException(
                $"Unable add filter field handler: {filterProp}, property already handled");
        }

        _explicitHandlers[member.Name] = handler;

        // Re-validate on next CreateFilterResult call.
        _unhandledPropertiesChecked = false;
    }

    private void RegisterGroup<TFilterProp, TModelProp>(
        Expression<Func<TFilter, TFilterProp>> filterProp,
        Expression<Func<TModel, TModelProp>>[] modelProps,
        Func<IReadOnlyCollection<TResult>, TResult> combine)
    {
        ArgumentNullException.ThrowIfNull(filterProp);
        ArgumentNullException.ThrowIfNull(modelProps);

        if (modelProps.Length == 0)
        {
            throw new ArgumentException("At least one model property must be specified.", nameof(modelProps));
        }

        foreach (var modelProp in modelProps)
        {
            ArgumentNullException.ThrowIfNull(modelProp, nameof(modelProps));
        }

        var valueGetter = filterProp.Compile();
        HandleField(filterProp, (prop, filter) =>
        {
            var value = valueGetter(filter);
            if (value is null)
            {
                return default;
            }

            var branchResults = new List<TResult>(modelProps.Length);
            foreach (var modelProp in modelProps)
            {
                var result = CreateResultFromFilterProperty(prop, modelProp, value);
                if (result is not null)
                {
                    branchResults.Add(result);
                }
            }

            return branchResults.Count switch
            {
                0 => default,
                1 => branchResults[0],
                _ => combine(branchResults),
            };
        });
    }

    private static GenericDispatcher BuildDispatcher(Type modelPropertyType)
    {
        var closedMethod = OpenGenericCreateResultMethod.MakeGenericMethod(modelPropertyType);

        var instanceParam = Expression.Parameter(typeof(SpecificationBase<TModel, TFilter, TResult>), "instance");
        var filterPropParam = Expression.Parameter(typeof(PropertyInfo), "filterProp");
        var modelPropExprParam = Expression.Parameter(typeof(LambdaExpression), "modelPropExpr");
        var sourceValueParam = Expression.Parameter(typeof(object), "sourceValue");

        // Cast LambdaExpression -> Expression<Func<TModel, TProperty>> (typed)
        var typedExpression = typeof(Expression<>)
            .MakeGenericType(typeof(Func<,>).MakeGenericType(typeof(TModel), modelPropertyType));

        var castedExpr = Expression.TypeAs(modelPropExprParam, typedExpression);

        var call = Expression.Call(instanceParam, closedMethod, filterPropParam, castedExpr, sourceValueParam);

        var lambda = Expression.Lambda<GenericDispatcher>(
            call,
            instanceParam,
            filterPropParam,
            modelPropExprParam,
            sourceValueParam);

        return lambda.Compile();
    }

    private void CheckUnhandledProperties()
    {
        if (_unmatchedProps.Count == 0)
        {
            return;
        }

        throw new InvalidOperationException(
            $"Filter '{typeof(TFilter)}' properties " +
            $"'{string.Join(",", _unmatchedProps)}'" +
            $" are not mapped to entity '{typeof(TModel)}' fields");
    }

    private delegate TResult? GenericDispatcher(
        SpecificationBase<TModel, TFilter, TResult> instance,
        PropertyInfo filterProperty,
        LambdaExpression? modelPropertyExpression,
        object? sourceValue);
}

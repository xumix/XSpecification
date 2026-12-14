using System.Collections;
using System.Collections.Frozen;
using System.Diagnostics.CodeAnalysis;
using System.Linq.Expressions;
using System.Reflection;

namespace XSpecification.Core
{
    public static class ReflectionHelper
    {
        public const BindingFlags CommonFlags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;

        private static readonly FrozenDictionary<string, MethodInfo> TypeMethods =
            new Dictionary<string, MethodInfo>
            {
                {
                    nameof(Enumerable.Cast), typeof(Enumerable)
                                             .GetMethods()
                                             .First(m => m.Name == nameof(Enumerable.Cast) &&
                                                         m.GetParameters().Length == 1)
                },
                {
                    nameof(Enumerable.ToArray), typeof(Enumerable)
                                                .GetMethods()
                                                .First(m => m.Name == nameof(Enumerable.ToArray) &&
                                                            m.GetParameters().Length == 1)
                },
            }.ToFrozenDictionary(StringComparer.Ordinal);

        public static Type? GetClosedOfOpenGeneric(this Type? toCheck, Type generic)
        {
            while (toCheck != null && toCheck != typeof(object))
            {
                var cur = toCheck.IsGenericType ? toCheck.GetGenericTypeDefinition() : toCheck;
                if (generic == cur)
                {
                    return toCheck;
                }

                toCheck = toCheck.BaseType;
            }

            return null;
        }

        public static PropertyInfo GetPropertyInfo<TObject, TProperty>(Expression<Func<TObject, TProperty>> func)
        {
            var obj = default(TObject);
            if (func == null)
            {
                throw new ArgumentNullException(nameof(func));
            }

            var prop = GetMemberInfo(obj, func!) as PropertyInfo;
            if (prop == null)
            {
                throw new InvalidCastException($"Expression '{func}' is not a property.");
            }

            return prop;
        }

        public static MemberInfo GetMemberInfo<TObject, TMember>(
            this TObject target,
            Expression<Func<TObject, TMember>> func)
        {
            ArgumentNullException.ThrowIfNull(func);

            var res = func.Body;
            while (res is UnaryExpression
                   {
                       NodeType: ExpressionType.Convert or ExpressionType.ConvertChecked or ExpressionType.TypeAs
                   } unary)
            {
                res = unary.Operand;
            }

            if (res is MemberExpression me)
            {
                return me.Member;
            }

            if (res is MethodCallExpression mc)
            {
                return mc.Method;
            }

            throw new ArgumentException(
                "Invalid expression. Only property access and method calls are supported.",
                nameof(func));
        }

        public static bool IsNullable(this Type type)
        {
            ArgumentNullException.ThrowIfNull(type);
            return !type.IsValueType || Nullable.GetUnderlyingType(type) != null;
        }

        public static IList? ToArray(this IEnumerable? enumerable, Type type)
        {
            if (enumerable == null)
            {
                return null;
            }

            var castMethod = TypeMethods[nameof(Enumerable.Cast)];
            var arrayMethod = TypeMethods[nameof(Enumerable.ToArray)];
            var castedValue = castMethod.MakeGenericMethod(type)
                                        .Invoke(null, new object?[] { enumerable });

            return (IList)arrayMethod.MakeGenericMethod(type).Invoke(null, new object?[] { castedValue })!;
        }

        public static Type GetGenericElementType(this Type type)
        {
            ArgumentNullException.ThrowIfNull(type);

            // Short-circuit for Array types
            if (typeof(Array).IsAssignableFrom(type))
            {
                return type.GetElementType()!;
            }

            var originalType = type;

            while (true)
            {
                // Type is IEnumerable<T>
                if (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(IEnumerable<>))
                {
                    return type.GetGenericArguments().First();
                }

                // Type implements/extends IEnumerable<T>
                var elementType = (from subType in type.GetInterfaces()
                                   let retType = subType.GetGenericElementType()
                                   where retType != subType
                                   select retType).FirstOrDefault();

                if (elementType != null)
                {
                    return elementType;
                }

                if (type.BaseType == null)
                {
                    return originalType;
                }

                type = type.BaseType;
            }
        }

        public static bool TryGetEnumerableElementType(Type enumerableType, [NotNullWhen(true)] out Type? elementType)
        {
            ArgumentNullException.ThrowIfNull(enumerableType);

            if (enumerableType == typeof(string))
            {
                elementType = null;
                return false;
            }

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

        public static void CheckModelCompatibility(
            object sourceValue,
            Type modelPropertyType,
            bool unwrapModelCollection = false)
        {
            ArgumentNullException.ThrowIfNull(sourceValue);
            ArgumentNullException.ThrowIfNull(modelPropertyType);

            if (unwrapModelCollection && TryGetEnumerableElementType(modelPropertyType, out var modelElementType))
            {
                modelPropertyType = modelElementType!;
            }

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
                    if (!IsCompatibleCollectionElement(targetType, listFilter.ElementType, modelPropertyType.IsNullable()))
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
                    var allowsNullElement = modelPropertyType.IsNullable();
                    if (TryGetEnumerableElementType(sourceValue.GetType(), out var elementType))
                    {
                        if (!IsCompatibleCollectionElement(targetType, elementType!, allowsNullElement))
                        {
                            throw CreateIncompatibleException(sourceValue, modelPropertyType);
                        }

                        return;
                    }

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

                        if (!IsCompatibleCollectionElement(targetType, item.GetType(), allowsNullElement))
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

        private static bool IsCompatibleCollectionElement(Type targetType, Type elementType, bool allowsNullElement)
        {
            var underlying = Nullable.GetUnderlyingType(elementType);
            if (underlying is not null && !allowsNullElement)
            {
                return false;
            }

            var unwrapped = underlying ?? elementType;
            if (targetType.IsAssignableFrom(unwrapped))
            {
                return true;
            }

            if (targetType.IsEnum)
            {
                return unwrapped == Enum.GetUnderlyingType(targetType) || unwrapped == typeof(string);
            }

            return false;
        }

        private static InvalidOperationException CreateIncompatibleException(object sourceValue, Type modelPropertyType) =>
            new(
                $"Filter value type '{sourceValue.GetType().Name}' is incompatible with model property type '{modelPropertyType.Name}'.");
    }
}

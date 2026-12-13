using System.Collections;
using System.Collections.Frozen;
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
                    return type;
                }

                type = type.BaseType;
            }
        }
    }
}

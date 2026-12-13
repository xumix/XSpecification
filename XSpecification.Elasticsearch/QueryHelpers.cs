using System.Linq.Expressions;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;

using Elastic.Clients.Elasticsearch;
using Elastic.Clients.Elasticsearch.QueryDsl;
using Elastic.Transport.Extensions;

namespace XSpecification.Elasticsearch;

public static class QueryHelpers
{
    private static readonly Lazy<ElasticsearchClient> SerializerClient = new(
        static () => new ElasticsearchClient(new ElasticsearchClientSettings(new Uri("http://localhost:9200"))),
        LazyThreadSafetyMode.ExecutionAndPublication);

    /// <summary>
    /// Resolves a dotted Elasticsearch field path from a property expression, honoring
    /// <see cref="JsonPropertyNameAttribute"/> on each member and falling back to
    /// <paramref name="namingPolicy"/> (or the raw CLR member name when <see langword="null"/>).
    /// </summary>
    public static string GetPropertyPath<T, TProp>(
        Expression<Func<T, TProp>> indexPath,
        JsonNamingPolicy? namingPolicy = null)
    {
        ArgumentNullException.ThrowIfNull(indexPath);

        try
        {
            var members = indexPath.GetPropertyExpressionPath();
            if (members is null || members.Length == 0)
            {
                throw new InvalidOperationException($"No member path found in expression '{indexPath}'.");
            }

            var segments = members.Select(memberExpression =>
            {
                var jsonPropertyName = memberExpression.Member.GetCustomAttribute<JsonPropertyNameAttribute>();
                if (jsonPropertyName is not null)
                {
                    return jsonPropertyName.Name;
                }

                var rawName = memberExpression.Member.Name;
                return namingPolicy?.ConvertName(rawName) ?? rawName;
            });

            return string.Join(".", segments);
        }
        catch (Exception e)
        {
            throw new InvalidOperationException($"Unable to get index property name from indexPath: {indexPath}", e);
        }
    }

    public static string[]? GetPropertyPathParts<T, TResult>(this Expression<Func<T, TResult>>? selector)
    {
        return selector?.GetPropertyExpressionPath()?.Select(static s => s.Member.Name).ToArray();
    }

    public static MemberExpression[]? GetPropertyExpressionPath(this Expression? selector)
    {
        return selector is null
            ? null
            : new ExpressionMemberVisitor(selector).Expressions.ToArray();
    }

    /// <summary>
    /// Serializes an Elasticsearch <see cref="Query"/> into its JSON DSL string representation.
    /// </summary>
    public static string ToPrettyString(this Query self)
    {
        ArgumentNullException.ThrowIfNull(self);
        return SerializerClient.Value.RequestResponseSerializer.SerializeToString(self);
    }
}

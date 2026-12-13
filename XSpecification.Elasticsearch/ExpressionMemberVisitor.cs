using System.Linq.Expressions;

namespace XSpecification.Elasticsearch;

/// <summary>
/// Collects the chain of <see cref="MemberExpression"/> nodes from a property path expression
/// in outer-to-inner order (for example, <c>m =&gt; m.Nested.Child</c>).
/// </summary>
public sealed class ExpressionMemberVisitor : ExpressionVisitor
{
    /// <summary>
    /// Initializes a new instance of the <see cref="ExpressionMemberVisitor"/> class and walks
    /// <paramref name="expression"/>.
    /// </summary>
    /// <param name="expression">The expression tree to walk when populating <see cref="Expressions"/>.</param>
    public ExpressionMemberVisitor(Expression expression)
    {
        ArgumentNullException.ThrowIfNull(expression);
        Visit(expression);
    }

    /// <summary>Gets the ordered member expressions discovered along the path.</summary>
    public ICollection<MemberExpression> Expressions { get; } = new List<MemberExpression>();

    /// <inheritdoc />
    protected override Expression VisitMember(MemberExpression node)
    {
        ArgumentNullException.ThrowIfNull(node);

        if (node.Expression is MemberExpression expression)
        {
            VisitMember(expression);
            Expressions.Add(node);
            return node;
        }

        Expressions.Add(node);
        return base.VisitMember(node);
    }
}

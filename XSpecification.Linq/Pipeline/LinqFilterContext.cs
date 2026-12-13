using System.Linq.Expressions;

using XSpecification.Core;
using XSpecification.Core.Pipeline;

namespace XSpecification.Linq.Pipeline;

public class LinqFilterContext<TModel> : Context
{
    public Expression<Func<TModel, bool>>? Expression { get; set; }

    public void And(Expression<Func<TModel, bool>> predicate)
    {
        ArgumentNullException.ThrowIfNull(predicate);
        Expression = Expression == null
            ? predicate
            : ParameterVisitor.AndAlso(Expression, predicate);
    }

    public void Or(Expression<Func<TModel, bool>> predicate)
    {
        ArgumentNullException.ThrowIfNull(predicate);
        Expression = Expression == null
            ? predicate
            : ParameterVisitor.OrElse(Expression, predicate);
    }
}

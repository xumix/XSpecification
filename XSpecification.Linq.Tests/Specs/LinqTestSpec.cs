using System;
using System.Linq.Expressions;

using Microsoft.Extensions.Logging;

using XSpecification.Core;
using XSpecification.Linq.Pipeline;

namespace XSpecification.Linq.Tests.Specs;

public class LinqTestSpec : SpecificationBase<LinqTestModel, LinqTestFilter>
{
    /// <inheritdoc />
    public LinqTestSpec(ILogger<LinqTestSpec> logger, LinqSpecificationConfiguration configuration, IFilterHandlerPipeline<LinqTestModel> handlerPipeline)
        : base(logger, configuration, handlerPipeline)
    {
        IgnoreField(f => f.Ignored);
        HandleField(f => f.Explicit, m => m.UnmatchingProperty);
        HandleField(f => f.Conditional, (prop, filter) =>
        {
            if (filter.Conditional)
            {
                return CreateExpressionFromFilterProperty(prop, f => f.Name, filter.Conditional.ToString());
            }

            if (!filter.Conditional && filter.Id == 312)
            {
                return ParameterVisitor.AndAlso<Func<LinqTestModel, bool>>(
                    f => f.Date.Hour == 1,
                    f => f.UnmatchingProperty == 123);
            }

            return null;
        });
        HandleField(f => f.NameOrListName, (prop, filter) =>
        {
            var ne = CreateExpressionFromFilterProperty(prop, f => f.Name, filter.NameOrListName);
            var le = CreateExpressionFromFilterProperty(prop, f => f.ListName, filter.NameOrListName);

            if (ne != null && le != null)
            {
                return ParameterVisitor.OrElse(ne, le);
            }

            return ne ?? le;
        });
    }
}

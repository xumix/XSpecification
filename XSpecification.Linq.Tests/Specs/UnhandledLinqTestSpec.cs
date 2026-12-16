using Microsoft.Extensions.Logging;

using XSpecification.Linq.Pipeline;

namespace XSpecification.Linq.Tests.Specs;

public class UnhandledLinqTestSpec : SpecificationBase<LinqTestModel, LinqTestFilter>
{
    /// <inheritdoc />
    public UnhandledLinqTestSpec(ILogger<UnhandledLinqTestSpec> logger, LinqSpecificationConfiguration configuration, IFilterHandlerPipeline<LinqTestModel> handlerPipeline)
        : base(logger, configuration, handlerPipeline)
    {
    }
}

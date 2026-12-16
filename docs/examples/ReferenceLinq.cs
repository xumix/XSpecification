using System.Linq.Expressions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using XSpecification.Core;
using XSpecification.Linq;
using XSpecification.Linq.Handlers;
using XSpecification.Linq.Pipeline;

namespace DocsExamples.Reference.Linq;

public sealed class SampleModel
{
    public string Name { get; set; } = string.Empty;
}

public sealed class SampleFilter
{
    public StringFilter Name { get; set; } = new();
}

// --8<-- [start:SpecificationBase]
public sealed class SampleLinqSpec : SpecificationBase<SampleModel, SampleFilter>
{
    public SampleLinqSpec(
        ILogger<SampleLinqSpec> logger,
        LinqSpecificationConfiguration configuration,
        IFilterHandlerPipeline<SampleModel> pipeline)
        : base(logger, configuration, pipeline)
    {
        HandleField(f => f.Name, m => m.Name);
    }
}
// --8<-- [end:SpecificationBase]

public static class LinqReferenceChecks
{
    public static void ISpecification_Check(ISpecification spec)
    {
        // --8<-- [start:ISpecification]
        ISpecification marker = spec;
        // --8<-- [end:ISpecification]
    }

    public static void LinqFilterHandlerCollection_Check()
    {
        // --8<-- [start:LinqFilterHandlerCollection]
        var handlers = new LinqFilterHandlerCollection();
        int defaultCount = handlers.Count;
        // --8<-- [end:LinqFilterHandlerCollection]
    }

    public static void LinqSpecificationConfiguration_Check()
    {
        // --8<-- [start:LinqSpecificationConfiguration]
        var config = new LinqSpecificationConfiguration
        {
            DisablePropertyAutoHandling = true,
        };
        // --8<-- [end:LinqSpecificationConfiguration]
    }

    public static void IFilterHandlerPipeline_Check(
        IFilterHandlerPipeline<SampleModel> pipeline,
        LinqFilterContext<SampleModel> context)
    {
        // --8<-- [start:IFilterHandlerPipeline]
        pipeline.Execute(context);
        // --8<-- [end:IFilterHandlerPipeline]
    }

    public static void LinqFilterContext_Check(
        LinqFilterContext<SampleModel> context,
        Expression<Func<SampleModel, bool>> predicate)
    {
        // --8<-- [start:LinqFilterContext]
        context.And(predicate);
        context.Or(predicate);
        Expression<Func<SampleModel, bool>>? result = context.Expression;
        // --8<-- [end:LinqFilterContext]
    }

    public static void ServiceRegistrationExtensions_Check(IServiceCollection services)
    {
        // --8<-- [start:ServiceRegistrationExtensions]
        services.AddLinqSpecification(
            configureAction: cfg => cfg.AddSpecification<SampleLinqSpec>(),
            configure: c => c.DisablePropertyAutoHandling = true);

        using var provider = services.BuildServiceProvider();
        provider.ValidateSpecifications();
        // --8<-- [end:ServiceRegistrationExtensions]
    }

    public static void SpecificationCompositionExtensions_Check(
        SampleLinqSpec first,
        SampleLinqSpec second,
        SampleFilter filter)
    {
        // --8<-- [start:SpecificationCompositionExtensions]
        Expression<Func<SampleModel, bool>> andExpr = first.And(second, filter);
        Expression<Func<SampleModel, bool>> orExpr = first.Or(second, filter);
        // --8<-- [end:SpecificationCompositionExtensions]
    }

    public static void ExpressionExtensions_Check()
    {
        // --8<-- [start:ExpressionExtensions]
        Expression closure = ExpressionExtensions.CreateClosure("Acme", typeof(string));
        // --8<-- [end:ExpressionExtensions]
    }

    public static void IFilterHandler_Check(
        IFilterHandler handler,
        LinqFilterContext<SampleModel> context)
    {
        // --8<-- [start:IFilterHandler]
        if (handler.CanHandle(context))
        {
            handler.Handle(context, _ => { });
        }
        // --8<-- [end:IFilterHandler]
    }

    public static void BuiltInHandlers_Check(
        ILogger<BoolFilterHandler> boolLog,
        ILogger<ConstantFilterHandler> constLog,
        ILogger<EnumerableFilterHandler> enumLog,
        ILogger<ListFilterHandler> listLog,
        ILogger<NullableFilterHandler> nullLog,
        ILogger<RangeFilterHandler> rangeLog,
        ILogger<StringFilterHandler> strLog)
    {
        // --8<-- [start:BoolFilterHandler]
        IFilterHandler boolHandler = new BoolFilterHandler(boolLog);
        // --8<-- [end:BoolFilterHandler]

        // --8<-- [start:ConstantFilterHandler]
        IFilterHandler constantHandler = new ConstantFilterHandler(constLog);
        // --8<-- [end:ConstantFilterHandler]

        // --8<-- [start:EnumerableFilterHandler]
        IFilterHandler enumerableHandler = new EnumerableFilterHandler(enumLog);
        // --8<-- [end:EnumerableFilterHandler]

        // --8<-- [start:ListFilterHandler]
        IFilterHandler listHandler = new ListFilterHandler(listLog);
        // --8<-- [end:ListFilterHandler]

        // --8<-- [start:NullableFilterHandler]
        IFilterHandler nullableHandler = new NullableFilterHandler(nullLog);
        // --8<-- [end:NullableFilterHandler]

        // --8<-- [start:RangeFilterHandler]
        IFilterHandler rangeHandler = new RangeFilterHandler(rangeLog);
        // --8<-- [end:RangeFilterHandler]

        // --8<-- [start:StringFilterHandler]
        IFilterHandler stringHandler = new StringFilterHandler(strLog);
        // --8<-- [end:StringFilterHandler]
    }
}

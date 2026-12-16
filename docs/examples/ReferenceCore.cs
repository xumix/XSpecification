using System.Collections;
using System.Linq.Expressions;
using System.Reflection;
using Microsoft.Extensions.DependencyInjection;
using XSpecification.Core;
using XSpecification.Core.Pipeline;

namespace DocsExamples.Reference.Core;

public static class CoreReferenceChecks
{
    public static void BoolFilter_Check()
    {
        // --8<-- [start:BoolFilter]
        BoolFilter filter = true;
        bool? value = filter.Value;
        bool active = filter.HasValue();
        filter.Reset();
        object clone = filter.Clone();
        // --8<-- [end:BoolFilter]
    }

    public static void IFilter_Check(IFilter filter)
    {
        // --8<-- [start:IFilter]
        IFilter marker = filter;
        // --8<-- [end:IFilter]
    }

    public static void IListFilter_Check(IListFilter listFilter)
    {
        // --8<-- [start:IListFilter]
        Type elementType = listFilter.ElementType;
        IEnumerable? values = listFilter.Values;
        bool inverted = listFilter.IsInverted;
        bool hasValue = listFilter.HasValue();
        bool isEmpty = listFilter.IsEmpty();
        // --8<-- [end:IListFilter]
    }

    public static void INullableFilter_Check(INullableFilter nullable)
    {
        // --8<-- [start:INullableFilter]
        nullable.IsNull = true;
        nullable.IsNotNull = false;
        // --8<-- [end:INullableFilter]
    }

    public static void IRangeFilter_Check(IRangeFilter range)
    {
        // --8<-- [start:IRangeFilter]
        Type elementType = range.ElementType;
        object? start = range.Start;
        object? end = range.End;
        bool exclusive = range.IsExclusive;
        bool useStartAsEquals = range.UseStartAsEquals;
        bool hasValue = range.HasValue();
        // --8<-- [end:IRangeFilter]
    }

    public static void ListFilter_Check()
    {
        // --8<-- [start:ListFilter]
        ListFilter<int> filter = new(1, 2, 3);
        filter.Add(4);
        filter.Remove(1);
        filter.IsInverted = true;
        bool active = filter.HasValue();
        bool empty = filter.IsEmpty();
        ListFilter<int> copy = filter.Clone();
        filter.ClearValues();
        filter.Reset();
        // --8<-- [end:ListFilter]
    }

    public static void NullableFilterBase_Check(NullableFilterBase filter)
    {
        // --8<-- [start:NullableFilterBase]
        filter.IsNull = true;     // resets IsNotNull to false
        filter.IsNotNull = true;  // resets IsNull to false
        // --8<-- [end:NullableFilterBase]
    }

    public static void Options_Check()
    {
        // --8<-- [start:Options]
        var legacy = new Options { DisablePropertyAutoHandling = true };
        SpecificationConfiguration config = legacy.ToConfiguration();
        // --8<-- [end:Options]
    }

    public static void ParameterVisitor_Check(
        Expression<Func<SampleModel, bool>> left,
        Expression<Func<SampleModel, bool>> right)
    {
        // --8<-- [start:ParameterVisitor]
        var visitor = new ParameterVisitor(left.Parameters, right.Parameters);
        Expression<Func<SampleModel, bool>> andExpr = ParameterVisitor.AndAlso(left, right);
        Expression<Func<SampleModel, bool>> orExpr = ParameterVisitor.OrElse(left, right);
        Expression<Func<SampleModel, bool>> merged = ParameterVisitor.Merge(left, right, Expression.AndAlso);
        // --8<-- [end:ParameterVisitor]
    }

    public static void RangeFilter_Check()
    {
        // --8<-- [start:RangeFilter]
        var filter = new RangeFilter<DateTime>
        {
            Start = DateTime.UtcNow.AddDays(-7),
            End = DateTime.UtcNow,
            IsExclusive = false,
            UseStartAsEquals = false,
        };
        bool active = filter.HasValue();
        object copy = filter.Clone();
        filter.Reset();
        // --8<-- [end:RangeFilter]
    }

    public static void ReflectionHelper_Check()
    {
        // --8<-- [start:ReflectionHelper]
        PropertyInfo prop = ReflectionHelper.GetPropertyInfo<SampleModel, string>(m => m.Name);
        MemberInfo member = ReflectionHelper.GetMemberInfo(new SampleModel(), m => m.Name);
        bool nullable = typeof(int?).IsNullable();
        bool isEnum = ReflectionHelper.TryGetEnumerableElementType(typeof(List<int>), out Type? elem);
        Type? closed = typeof(List<int>).GetClosedOfOpenGeneric(typeof(IEnumerable<>));
        Type elemType = typeof(List<int>).GetGenericElementType();
        IList? array = new[] { 1, 2 }.ToArray(typeof(int));
        ReflectionHelper.CheckModelCompatibility("abc", typeof(string));
        // --8<-- [end:ReflectionHelper]
    }

    public static void SpecificationConfiguration_Check()
    {
        // --8<-- [start:SpecificationConfiguration]
        SpecificationConfiguration defaults = SpecificationConfiguration.Default;
        var config = new SpecificationConfiguration { DisablePropertyAutoHandling = true };
        // --8<-- [end:SpecificationConfiguration]
    }

    public static void SpecificationValidator_Check(IServiceProvider provider)
    {
        // --8<-- [start:SpecificationValidator]
        SpecificationValidator.Validate<XSpecification.Linq.ISpecification>(
            provider,
            (spec, defaultFilter) => { });
        // --8<-- [end:SpecificationValidator]
    }

    public static void StringFilter_Check()
    {
        // --8<-- [start:StringFilter]
        StringFilter filter = new("Acme") { Contains = true, IsInverted = false };
        bool active = filter.HasValue();
        bool empty = filter.IsEmpty();
        StringFilter copy = filter.Clone();
        filter.Reset();
        // --8<-- [end:StringFilter]
    }

    public static void Context_Check(Context context)
    {
        // --8<-- [start:Context]
        PropertyInfo? filterProp = context.FilterProperty;
        object? filterValue = context.FilterPropertyValue;
        PropertyInfo? modelProp = context.ModelProperty;
        LambdaExpression? modelExpr = context.ModelPropertyExpression;
        // --8<-- [end:Context]
    }

    public static void IFilterHandlerCollection_Check(IFilterHandlerCollection handlers, Type handlerType)
    {
        // --8<-- [start:IFilterHandlerCollection]
        int count = handlers.Count;
        handlers.AddFirst(handlerType);
        handlers.AddLast(handlerType);
        handlers.AddBefore<XSpecification.Linq.Handlers.StringFilterHandler>(handlerType);
        handlers.AddAfter<XSpecification.Linq.Handlers.StringFilterHandler>(handlerType);
        bool exists = handlers.Contains(handlerType);
        IEnumerable<Type> reversed = handlers.EnumerateReversed();
        handlers.Clear();
        // --8<-- [end:IFilterHandlerCollection]
    }

    public static void IRegistrationConfigurator_Check(
        IRegistrationConfigurator<XSpecification.Linq.LinqFilterHandlerCollection> cfg)
    {
        // --8<-- [start:IRegistrationConfigurator]
        cfg.AddSpecification<DocsExamples.QuickStartLinq.CustomerSpec>();
        cfg.AddSpecifications(typeof(DocsExamples.QuickStartLinq.CustomerSpec));
        XSpecification.Linq.LinqFilterHandlerCollection handlers = cfg.FilterHandlers;
        IEnumerable<Type> specs = cfg.Specifications;
        IServiceCollection services = cfg.Services;
        cfg.Configure();
        // --8<-- [end:IRegistrationConfigurator]
    }

    public static void RegistrationConfigurator_Check(IServiceCollection services)
    {
        // --8<-- [start:RegistrationConfigurator]
        var configurator = new RegistrationConfigurator<
            XSpecification.Linq.ISpecification,
            XSpecification.Linq.LinqFilterHandlerCollection>(services);
        configurator.AddSpecification<DocsExamples.QuickStartLinq.CustomerSpec>();
        configurator.Configure();
        // --8<-- [end:RegistrationConfigurator]
    }
}

public sealed class SampleModel
{
    public string Name { get; set; } = string.Empty;
}

public sealed class SampleFilter
{
    public StringFilter Name { get; set; } = new();
}

// --8<-- [start:FilterHandlerCollection]
public sealed class CustomFilterHandlerCollection : FilterHandlerCollection
{
    public CustomFilterHandlerCollection()
    {
        AddLast(typeof(XSpecification.Linq.Handlers.StringFilterHandler));
    }
}
// --8<-- [end:FilterHandlerCollection]

// --8<-- [start:FilterHandlerPipelineBase]
public sealed class CustomPipeline : FilterHandlerPipelineBase<SampleContext>
{
    public CustomPipeline(IServiceProvider provider, IFilterHandlerCollection handlers)
        : base(provider, handlers)
    {
    }

    protected override bool CanHandle(object handler, SampleContext context) => true;

    protected override void Handle(object handler, SampleContext context, Action<SampleContext> next) =>
        next(context);
}
// --8<-- [end:FilterHandlerPipelineBase]

public sealed class SampleContext : Context { }

// --8<-- [start:SpecificationBase_Core]
public sealed class CustomCoreSpec : SpecificationBase<SampleModel, SampleFilter, string>
{
    public CustomCoreSpec() : base(disablePropertyAutoHandling: false)
    {
        HandleField(f => f.Name, m => m.Name);
    }

    public string Build(SampleFilter filter) => CreateFilterResult(filter);

    protected override string CombineResults(IReadOnlyCollection<string> results) =>
        string.Join(" AND ", results);

    protected override string CombineOr(IReadOnlyCollection<string> results) =>
        string.Join(" OR ", results);

    protected override string? CreateResultFromFilterProperty<TProperty>(
        PropertyInfo filterProp,
        Expression<Func<SampleModel, TProperty>>? modelProp,
        object? filterValue) =>
        $"{filterProp.Name}={filterValue}";
}
// --8<-- [end:SpecificationBase_Core]

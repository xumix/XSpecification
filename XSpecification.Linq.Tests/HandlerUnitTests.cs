using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Reflection;

using FluentAssertions;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

using NUnit.Framework;

using XSpecification.Core;
using XSpecification.Linq.Handlers;
using XSpecification.Linq.Pipeline;
using XSpecification.Linq.Tests.Specs;

namespace XSpecification.Linq.Tests;

[TestFixture]
public class HandlerUnitTests
{
    private static readonly int[] SampleIds = [1, 2];

    private sealed class HandlerModel
    {
        public int Id { get; set; }

        public int? NullableId { get; set; }

        public string? Name { get; set; }

        public int? NullableScore { get; set; }

        public DateTime? NullableDate { get; set; }
    }

    private sealed class HandlerFilter
    {
        public int?[]? Ids { get; set; }

        public StringFilter? Name { get; set; }

        public RangeFilter<int>? Score { get; set; }

        public RangeFilter<DateTime>? Date { get; set; }
    }

    [Test]
    public void ExpressionExtensions_CreateClosure_HandlesObjectTypedValuesAndNullTargetType()
    {
        var objExpr = ExpressionExtensions.CreateClosure("hello", typeof(object));
        objExpr.NodeType.Should().NotBe(ExpressionType.Convert);
        Expression.Lambda<Func<object?>>(objExpr).Compile()().Should().Be("hello");

        var intExpr = ExpressionExtensions.CreateClosure(42, typeof(int));
        intExpr.NodeType.Should().Be(ExpressionType.Convert);
        Expression.Lambda<Func<int>>(intExpr).Compile()().Should().Be(42);

        var nullableExpr = ExpressionExtensions.CreateClosure(null, typeof(int?));
        nullableExpr.NodeType.Should().Be(ExpressionType.Convert);
        Expression.Lambda<Func<int?>>(nullableExpr).Compile()().Should().BeNull();

        var strExpr = ExpressionExtensions.CreateClosure("abc", typeof(string));
        strExpr.NodeType.Should().Be(ExpressionType.Convert);
        Expression.Lambda<Func<string?>>(strExpr).Compile()().Should().Be("abc");

        var enumExpr = ExpressionExtensions.CreateClosure(SampleIds, typeof(IEnumerable<int>));
        enumExpr.NodeType.Should().Be(ExpressionType.Convert);
        Expression.Lambda<Func<IEnumerable<int>>>(enumExpr).Compile()().Should().Equal(1, 2);

        var nullTypeAct = () => ExpressionExtensions.CreateClosure("hello", null!);
        nullTypeAct.Should().Throw<ArgumentNullException>();
    }

    [Test]
    public void ExpressionExtensions_CreateClousre_DelegatesToCreateClosure()
    {
#pragma warning disable CS0618
        var objExpr = ExpressionExtensions.CreateClousre("hello", typeof(object));
        objExpr.NodeType.Should().NotBe(ExpressionType.Convert);
        Expression.Lambda<Func<object?>>(objExpr).Compile()().Should().Be("hello");

        var intExpr = ExpressionExtensions.CreateClousre(7, typeof(int));
        intExpr.NodeType.Should().Be(ExpressionType.Convert);
        Expression.Lambda<Func<int>>(intExpr).Compile()().Should().Be(7);

        var nullTypeAct = () => ExpressionExtensions.CreateClousre("hello", null!);
        nullTypeAct.Should().Throw<ArgumentNullException>();
#pragma warning restore CS0618
    }

    [Test]
    public void StringFilterHandler_FlagPrecedence_ContainsBeatsStartsWithBeatsEndsWith()
    {
        var handler = new StringFilterHandler(NullLogger<StringFilterHandler>.Instance);
        var items = new[]
        {
            new HandlerModel { Id = 1, Name = "alpha" },
            new HandlerModel { Id = 2, Name = "alphabet" },
            new HandlerModel { Id = 3, Name = "pre-alpha" },
            new HandlerModel { Id = 4, Name = "beta" },
            new HandlerModel { Id = 5, Name = null },
        };

        RunStringHandler(
            handler,
            items,
            new StringFilter("alpha") { Contains = true, StartsWith = true, EndsWith = true },
            [1, 2, 3]);

        RunStringHandler(
            handler,
            items,
            new StringFilter("alpha") { StartsWith = true, EndsWith = true },
            [1, 2]);
    }

    [Test]
    public void StringFilterHandler_InvertedSubstringOperations_ExcludeNullRows_DirectAndInMemory()
    {
        var handler = new StringFilterHandler(NullLogger<StringFilterHandler>.Instance);
        var directItems = new[]
        {
            new HandlerModel { Id = 1, Name = "alpha" },
            new HandlerModel { Id = 2, Name = "alphabet" },
            new HandlerModel { Id = 3, Name = "pre-alpha" },
            new HandlerModel { Id = 4, Name = "beta" },
            new HandlerModel { Id = 5, Name = null },
        };

        RunStringHandler(handler, directItems, new StringFilter("alpha") { Contains = true, IsInverted = true }, [4]);
        RunStringHandler(handler, directItems, new StringFilter("alpha") { StartsWith = true, IsInverted = true }, [3, 4]);
        RunStringHandler(handler, directItems, new StringFilter("alpha") { EndsWith = true, IsInverted = true }, [2, 4]);

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddLinqSpecification(cfg => cfg.AddSpecification<LinqTestSpec>());

        using var provider = services.BuildServiceProvider();
        var spec = provider.GetRequiredService<LinqTestSpec>();

        var modelItems = new[]
        {
            new LinqTestModel { Id = 1, ComplexName = "alpha" },
            new LinqTestModel { Id = 2, ComplexName = "alphabet" },
            new LinqTestModel { Id = 3, ComplexName = "pre-alpha" },
            new LinqTestModel { Id = 4, ComplexName = "beta" },
            new LinqTestModel { Id = 5, ComplexName = null },
        };

        var containsPred = spec.CreateFilterExpression(new LinqTestFilter
        {
            ComplexName = new StringFilter("alpha") { Contains = true, IsInverted = true },
        });
        modelItems.AsQueryable().Where(containsPred).Select(m => m.Id).Should().Equal(4);

        var startsWithPred = spec.CreateFilterExpression(new LinqTestFilter
        {
            ComplexName = new StringFilter("alpha") { StartsWith = true, IsInverted = true },
        });
        modelItems.AsQueryable().Where(startsWithPred).Select(m => m.Id).Should().Equal(3, 4);

        var endsWithPred = spec.CreateFilterExpression(new LinqTestFilter
        {
            ComplexName = new StringFilter("alpha") { EndsWith = true, IsInverted = true },
        });
        modelItems.AsQueryable().Where(endsWithPred).Select(m => m.Id).Should().Equal(2, 4);
    }

    [Test]
    public void EnumerableFilterHandler_NullElement_MatchesNullRowsOnNullableProperty_AndThrowsOnNonNullableProperty()
    {
        var handler = new EnumerableFilterHandler(NullLogger<EnumerableFilterHandler>.Instance);
        var items = new[]
        {
            new HandlerModel { Id = 1, NullableId = 10 },
            new HandlerModel { Id = 2, NullableId = null },
            new HandlerModel { Id = 3, NullableId = 30 },
        };

        Expression<Func<HandlerModel, int?>> nullableExpr = m => m.NullableId;
        var nullableNextCalled = false;
        var nullableContext = new LinqFilterContext<HandlerModel>
        {
            FilterProperty = typeof(HandlerFilter).GetProperty(nameof(HandlerFilter.Ids)),
            FilterPropertyValue = new int?[] { null },
            ModelProperty = ((MemberExpression)nullableExpr.Body).Member as PropertyInfo,
            ModelPropertyExpression = nullableExpr,
        };

        handler.Handle(nullableContext, _ => nullableNextCalled = true);

        nullableNextCalled.Should().BeTrue();
        nullableContext.Expression.Should().NotBeNull();
        items.AsQueryable().Where(nullableContext.Expression!).Select(m => m.Id).Should().Equal(2);

        Expression<Func<HandlerModel, int>> nonNullableExpr = m => m.Id;
        var nonNullableContext = new LinqFilterContext<HandlerModel>
        {
            FilterProperty = typeof(HandlerFilter).GetProperty(nameof(HandlerFilter.Ids)),
            FilterPropertyValue = new int?[] { 1, null },
            ModelProperty = ((MemberExpression)nonNullableExpr.Body).Member as PropertyInfo,
            ModelPropertyExpression = nonNullableExpr,
        };

        var act = () => handler.Handle(nonNullableContext, static _ => { });
        act.Should().Throw<InvalidOperationException>();
    }

    [Test]
    public void RangeFilterHandler_UseStartAsEqualsWithNullStart_DelegatesToConstantFilterHandler()
    {
        var handler = new RangeFilterHandler(NullLogger<RangeFilterHandler>.Instance);
        var items = new[]
        {
            new HandlerModel { Id = 1, NullableScore = 10 },
            new HandlerModel { Id = 2, NullableScore = null },
        };

        // Nullable property -> compares equal to null
        Expression<Func<HandlerModel, int?>> nullableScoreExpr = m => m.NullableScore;
        var nullableNextCalled = false;
        var nullableContext = new LinqFilterContext<HandlerModel>
        {
            FilterProperty = typeof(HandlerFilter).GetProperty(nameof(HandlerFilter.Score)),
            FilterPropertyValue = new RangeFilter<int> { UseStartAsEquals = true, Start = null, End = 5 },
            ModelProperty = ((MemberExpression)nullableScoreExpr.Body).Member as PropertyInfo,
            ModelPropertyExpression = nullableScoreExpr,
        };

        handler.Handle(nullableContext, _ => nullableNextCalled = true);

        nullableNextCalled.Should().BeTrue();
        nullableContext.Expression.Should().NotBeNull();
        items.AsQueryable().Where(nullableContext.Expression!).Select(m => m.Id).Should().Equal(2);

        // Non-nullable property -> ConstantFilterHandler returns x => false
        Expression<Func<HandlerModel, int>> idExpr = m => m.Id;
        var nonNullableNextCalled = false;
        var nonNullableContext = new LinqFilterContext<HandlerModel>
        {
            FilterProperty = typeof(HandlerFilter).GetProperty(nameof(HandlerFilter.Score)),
            FilterPropertyValue = new RangeFilter<int> { UseStartAsEquals = true, Start = null, End = 5 },
            ModelProperty = ((MemberExpression)idExpr.Body).Member as PropertyInfo,
            ModelPropertyExpression = idExpr,
        };

        handler.Handle(nonNullableContext, _ => nonNullableNextCalled = true);

        nonNullableNextCalled.Should().BeTrue();
        nonNullableContext.Expression.Should().NotBeNull();
        items.AsQueryable().Where(nonNullableContext.Expression!).Should().BeEmpty();
    }

    [Test]
    public void RangeFilter_DateTime_IsNull_MatchesNullRowsOnNullableDateTime()
    {
        var rangeHandler = new RangeFilterHandler(NullLogger<RangeFilterHandler>.Instance);
        Expression<Func<HandlerModel, DateTime?>> dateExpr = m => m.NullableDate;
        var directNextCalled = false;
        var directContext = new LinqFilterContext<HandlerModel>
        {
            FilterProperty = typeof(HandlerFilter).GetProperty(nameof(HandlerFilter.Date)),
            FilterPropertyValue = new RangeFilter<DateTime> { IsNull = true },
            ModelProperty = ((MemberExpression)dateExpr.Body).Member as PropertyInfo,
            ModelPropertyExpression = dateExpr,
        };

        rangeHandler.Handle(directContext, _ => directNextCalled = true);
        directNextCalled.Should().BeTrue();
        directContext.Expression.Should().BeNull();

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddLinqSpecification(cfg => cfg.AddSpecification<LinqTestSpec>());

        using var provider = services.BuildServiceProvider();
        var spec = provider.GetRequiredService<LinqTestSpec>();

        var baseDate = new DateTime(2026, 1, 10, 0, 0, 0, DateTimeKind.Utc);
        var items = new[]
        {
            new LinqTestModel { Id = 1, RangeDate = baseDate },
            new LinqTestModel { Id = 2, RangeDate = null },
            new LinqTestModel { Id = 3, RangeDate = baseDate.AddDays(1) },
        };

        var predicate = spec.CreateFilterExpression(new LinqTestFilter
        {
            RangeDate = new RangeFilter<DateTime> { IsNull = true },
        });

        items.AsQueryable().Where(predicate).Select(m => m.Id).Should().Equal(2);
    }

    [Test]
    public void CanHandle_AllSevenBuiltInHandlers_MatchExpectedInputs()
    {
        var constant = new ConstantFilterHandler(NullLogger<ConstantFilterHandler>.Instance);
        var enumerable = new EnumerableFilterHandler(NullLogger<EnumerableFilterHandler>.Instance);
        var nullable = new NullableFilterHandler(NullLogger<NullableFilterHandler>.Instance);
        var boolHandler = new BoolFilterHandler(NullLogger<BoolFilterHandler>.Instance);
        var list = new ListFilterHandler(NullLogger<ListFilterHandler>.Instance);
        var str = new StringFilterHandler(NullLogger<StringFilterHandler>.Instance);
        var range = new RangeFilterHandler(NullLogger<RangeFilterHandler>.Instance);

        var nullCtx = new LinqFilterContext<HandlerModel> { FilterPropertyValue = null };
        var scalarCtx = new LinqFilterContext<HandlerModel> { FilterPropertyValue = 42 };
        var stringCtx = new LinqFilterContext<HandlerModel> { FilterPropertyValue = "abc" };
        var arrayCtx = new LinqFilterContext<HandlerModel> { FilterPropertyValue = SampleIds };
        var boolFilterCtx = new LinqFilterContext<HandlerModel> { FilterPropertyValue = new BoolFilter { Value = true } };
        var listFilterCtx = new LinqFilterContext<HandlerModel> { FilterPropertyValue = new ListFilter<int>(1) };
        var stringFilterCtx = new LinqFilterContext<HandlerModel> { FilterPropertyValue = new StringFilter("a") };
        var rangeFilterCtx = new LinqFilterContext<HandlerModel> { FilterPropertyValue = new RangeFilter<int> { Start = 1 } };

        constant.CanHandle(nullCtx).Should().BeFalse();
        constant.CanHandle(scalarCtx).Should().BeTrue();
        constant.CanHandle(stringCtx).Should().BeTrue();
        constant.CanHandle(arrayCtx).Should().BeFalse();
        constant.CanHandle(boolFilterCtx).Should().BeFalse();
        constant.CanHandle(listFilterCtx).Should().BeFalse();
        constant.CanHandle(stringFilterCtx).Should().BeFalse();
        constant.CanHandle(rangeFilterCtx).Should().BeFalse();

        enumerable.CanHandle(nullCtx).Should().BeFalse();
        enumerable.CanHandle(scalarCtx).Should().BeFalse();
        enumerable.CanHandle(stringCtx).Should().BeFalse();
        enumerable.CanHandle(arrayCtx).Should().BeTrue();
        enumerable.CanHandle(boolFilterCtx).Should().BeFalse();
        enumerable.CanHandle(listFilterCtx).Should().BeFalse();
        enumerable.CanHandle(stringFilterCtx).Should().BeFalse();
        enumerable.CanHandle(rangeFilterCtx).Should().BeFalse();

        nullable.CanHandle(nullCtx).Should().BeFalse();
        nullable.CanHandle(scalarCtx).Should().BeFalse();
        nullable.CanHandle(stringCtx).Should().BeFalse();
        nullable.CanHandle(arrayCtx).Should().BeFalse();
        nullable.CanHandle(boolFilterCtx).Should().BeTrue();
        nullable.CanHandle(listFilterCtx).Should().BeTrue();
        nullable.CanHandle(stringFilterCtx).Should().BeTrue();
        nullable.CanHandle(rangeFilterCtx).Should().BeTrue();

        boolHandler.CanHandle(nullCtx).Should().BeFalse();
        boolHandler.CanHandle(scalarCtx).Should().BeFalse();
        boolHandler.CanHandle(stringCtx).Should().BeFalse();
        boolHandler.CanHandle(arrayCtx).Should().BeFalse();
        boolHandler.CanHandle(boolFilterCtx).Should().BeTrue();
        boolHandler.CanHandle(listFilterCtx).Should().BeFalse();
        boolHandler.CanHandle(stringFilterCtx).Should().BeFalse();
        boolHandler.CanHandle(rangeFilterCtx).Should().BeFalse();

        list.CanHandle(nullCtx).Should().BeFalse();
        list.CanHandle(scalarCtx).Should().BeFalse();
        list.CanHandle(stringCtx).Should().BeFalse();
        list.CanHandle(arrayCtx).Should().BeFalse();
        list.CanHandle(boolFilterCtx).Should().BeFalse();
        list.CanHandle(listFilterCtx).Should().BeTrue();
        list.CanHandle(stringFilterCtx).Should().BeFalse();
        list.CanHandle(rangeFilterCtx).Should().BeFalse();

        str.CanHandle(nullCtx).Should().BeFalse();
        str.CanHandle(scalarCtx).Should().BeFalse();
        str.CanHandle(stringCtx).Should().BeFalse();
        str.CanHandle(arrayCtx).Should().BeFalse();
        str.CanHandle(boolFilterCtx).Should().BeFalse();
        str.CanHandle(listFilterCtx).Should().BeFalse();
        str.CanHandle(stringFilterCtx).Should().BeTrue();
        str.CanHandle(rangeFilterCtx).Should().BeFalse();

        range.CanHandle(nullCtx).Should().BeFalse();
        range.CanHandle(scalarCtx).Should().BeFalse();
        range.CanHandle(stringCtx).Should().BeFalse();
        range.CanHandle(arrayCtx).Should().BeFalse();
        range.CanHandle(boolFilterCtx).Should().BeFalse();
        range.CanHandle(listFilterCtx).Should().BeFalse();
        range.CanHandle(stringFilterCtx).Should().BeFalse();
        range.CanHandle(rangeFilterCtx).Should().BeTrue();
    }

    [Test]
    public void NullableFilterHandler_Handle_ShortCircuitsOnlyOnIsNull()
    {
        var handler = new NullableFilterHandler(NullLogger<NullableFilterHandler>.Instance);
        var items = new[]
        {
            new HandlerModel { Id = 1, Name = "alpha" },
            new HandlerModel { Id = 2, Name = null },
        };

        Expression<Func<HandlerModel, string?>> nameExpr = m => m.Name;

        // IsNull = true -> short-circuits (does NOT invoke next)
        var isNullNextCalled = false;
        var isNullContext = new LinqFilterContext<HandlerModel>
        {
            FilterProperty = typeof(HandlerFilter).GetProperty(nameof(HandlerFilter.Name)),
            FilterPropertyValue = new StringFilter { IsNull = true },
            ModelProperty = ((MemberExpression)nameExpr.Body).Member as PropertyInfo,
            ModelPropertyExpression = nameExpr,
        };
        handler.Handle(isNullContext, _ => isNullNextCalled = true);
        isNullNextCalled.Should().BeFalse();
        isNullContext.Expression.Should().NotBeNull();
        items.AsQueryable().Where(isNullContext.Expression!).Select(m => m.Id).Should().Equal(2);

        // IsNotNull = true -> DOES invoke next
        var isNotNullNextCalled = false;
        var isNotNullContext = new LinqFilterContext<HandlerModel>
        {
            FilterProperty = typeof(HandlerFilter).GetProperty(nameof(HandlerFilter.Name)),
            FilterPropertyValue = new StringFilter { IsNotNull = true },
            ModelProperty = ((MemberExpression)nameExpr.Body).Member as PropertyInfo,
            ModelPropertyExpression = nameExpr,
        };
        handler.Handle(isNotNullContext, _ => isNotNullNextCalled = true);
        isNotNullNextCalled.Should().BeTrue();
        isNotNullContext.Expression.Should().NotBeNull();
        items.AsQueryable().Where(isNotNullContext.Expression!).Select(m => m.Id).Should().Equal(1);

        // Neither IsNull nor IsNotNull -> DOES invoke next, no expression added
        var neitherNextCalled = false;
        var neitherContext = new LinqFilterContext<HandlerModel>
        {
            FilterProperty = typeof(HandlerFilter).GetProperty(nameof(HandlerFilter.Name)),
            FilterPropertyValue = new StringFilter("alpha"),
            ModelProperty = ((MemberExpression)nameExpr.Body).Member as PropertyInfo,
            ModelPropertyExpression = nameExpr,
        };
        handler.Handle(neitherContext, _ => neitherNextCalled = true);
        neitherNextCalled.Should().BeTrue();
        neitherContext.Expression.Should().BeNull();

        // Non-nullable value type: IsNull -> x => false (short-circuits), IsNotNull -> x => true (invokes next)
        Expression<Func<HandlerModel, int>> idExpr = m => m.Id;

        var nonNullIsNullNextCalled = false;
        var nonNullIsNullContext = new LinqFilterContext<HandlerModel>
        {
            FilterProperty = typeof(HandlerFilter).GetProperty(nameof(HandlerFilter.Score)),
            FilterPropertyValue = new RangeFilter<int> { IsNull = true },
            ModelProperty = ((MemberExpression)idExpr.Body).Member as PropertyInfo,
            ModelPropertyExpression = idExpr,
        };
        handler.Handle(nonNullIsNullContext, _ => nonNullIsNullNextCalled = true);
        nonNullIsNullNextCalled.Should().BeFalse();
        nonNullIsNullContext.Expression.Should().NotBeNull();
        items.AsQueryable().Where(nonNullIsNullContext.Expression!).Should().BeEmpty();

        var nonNullIsNotNullNextCalled = false;
        var nonNullIsNotNullContext = new LinqFilterContext<HandlerModel>
        {
            FilterProperty = typeof(HandlerFilter).GetProperty(nameof(HandlerFilter.Score)),
            FilterPropertyValue = new RangeFilter<int> { IsNotNull = true },
            ModelProperty = ((MemberExpression)idExpr.Body).Member as PropertyInfo,
            ModelPropertyExpression = idExpr,
        };
        handler.Handle(nonNullIsNotNullContext, _ => nonNullIsNotNullNextCalled = true);
        nonNullIsNotNullNextCalled.Should().BeTrue();
        nonNullIsNotNullContext.Expression.Should().NotBeNull();
        items.AsQueryable().Where(nonNullIsNotNullContext.Expression!).Select(m => m.Id).Should().Equal(1, 2);
    }

    private static void RunStringHandler(
        StringFilterHandler handler,
        HandlerModel[] items,
        StringFilter filterValue,
        int[] expectedIds)
    {
        var nextCalled = false;
        Expression<Func<HandlerModel, string?>> modelExpr = m => m.Name;
        var context = new LinqFilterContext<HandlerModel>
        {
            FilterProperty = typeof(HandlerFilter).GetProperty(nameof(HandlerFilter.Name)),
            FilterPropertyValue = filterValue,
            ModelProperty = ((MemberExpression)modelExpr.Body).Member as PropertyInfo,
            ModelPropertyExpression = modelExpr,
        };

        handler.Handle(context, _ => nextCalled = true);

        nextCalled.Should().BeTrue();
        context.Expression.Should().NotBeNull();
        items.AsQueryable().Where(context.Expression!).Select(m => m.Id).Should().Equal(expectedIds);
    }
}

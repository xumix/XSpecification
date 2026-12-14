using System;
using System.Linq;
using System.Linq.Expressions;
using System.Reflection;

using FluentAssertions;

using Microsoft.Extensions.Logging.Abstractions;

using NUnit.Framework;

using XSpecification.Core;
using XSpecification.Linq.Handlers;
using XSpecification.Linq.Pipeline;

namespace XSpecification.Linq.Tests.Handlers;

[TestFixture]
public class NullableFilterHandlerTests
{
    private sealed class Model
    {
        public int Id { get; set; }

        public int? NullableId { get; set; }

        public string? Name { get; set; }
    }

    private sealed class PlainFilter : IFilter
    {
    }

    private sealed class Filter
    {
        public StringFilter? Name { get; set; }

        public ListFilter<int>? ListProp { get; set; }

        public RangeFilter<int>? RangeProp { get; set; }

        public int? ScalarProp { get; set; }

        public PlainFilter? PlainProp { get; set; }
    }

    private static NullableFilterHandler CreateHandler() => new(NullLogger<NullableFilterHandler>.Instance);

    [Test]
    public void CanHandle_MatchesOnlyINullableFilterProperties()
    {
        var handler = CreateHandler();

        handler.CanHandle(new LinqFilterContext<Model> { FilterProperty = typeof(Filter).GetProperty(nameof(Filter.Name)) }).Should().BeTrue();
        handler.CanHandle(new LinqFilterContext<Model> { FilterProperty = typeof(Filter).GetProperty(nameof(Filter.ListProp)) }).Should().BeTrue();
        handler.CanHandle(new LinqFilterContext<Model> { FilterProperty = typeof(Filter).GetProperty(nameof(Filter.RangeProp)) }).Should().BeTrue();

        handler.CanHandle(new LinqFilterContext<Model> { FilterProperty = typeof(Filter).GetProperty(nameof(Filter.ScalarProp)) }).Should().BeFalse();
        handler.CanHandle(new LinqFilterContext<Model> { FilterProperty = typeof(Filter).GetProperty(nameof(Filter.PlainProp)) }).Should().BeFalse();
    }

    [Test]
    public void Handle_NullableReferenceAndValueProperties_ShortCircuitsWhenFlagSet_AndCallsNextOtherwise()
    {
        var handler = CreateHandler();
        var items = new[]
        {
            new Model { Id = 1, NullableId = 10, Name = "alpha" },
            new Model { Id = 2, NullableId = null, Name = null },
            new Model { Id = 3, NullableId = 30, Name = "gamma" },
        };

        // String IsNull
        Run(handler, items, nameof(Filter.Name), new StringFilter { IsNull = true }, m => m.Name, expectedNext: false, new[] { 2 });

        // String IsNotNull
        Run(handler, items, nameof(Filter.Name), new StringFilter { IsNotNull = true }, m => m.Name, expectedNext: false, new[] { 1, 3 });

        // Nullable<int> IsNull
        Run(handler, items, nameof(Filter.RangeProp), new RangeFilter<int> { IsNull = true }, m => m.NullableId, expectedNext: false, new[] { 2 });

        // Nullable<int> IsNotNull
        Run(handler, items, nameof(Filter.RangeProp), new RangeFilter<int> { IsNotNull = true }, m => m.NullableId, expectedNext: false, new[] { 1, 3 });

        // Neither flag set -> calls next, leaves predicate true
        Run(handler, items, nameof(Filter.Name), new StringFilter("alpha"), m => m.Name, expectedNext: true, new[] { 1, 2, 3 });
    }

    [Test]
    public void Handle_NonNullableValueProperty_IsNullReturnsAlwaysFalse_AndIsNotNullFallsThroughToNext()
    {
        var handler = CreateHandler();
        var items = new[]
        {
            new Model { Id = 1 },
            new Model { Id = 2 },
        };

        Run(handler, items, nameof(Filter.ListProp), new ListFilter<int> { IsNull = true }, m => m.Id, expectedNext: false, Array.Empty<int>());

        // Characterization: IsNotNull on a non-nullable value type returns null and falls through to next(context).
        Run(handler, items, nameof(Filter.ListProp), new ListFilter<int> { IsNotNull = true }, m => m.Id, expectedNext: true, new[] { 1, 2 });
    }

    private static void Run<TProp>(
        NullableFilterHandler handler,
        Model[] items,
        string filterPropName,
        INullableFilter filterValue,
        Expression<Func<Model, TProp>> modelExpr,
        bool expectedNext,
        int[] expectedIds)
    {
        var nextCalled = false;
        var context = new LinqFilterContext<Model>
        {
            FilterProperty = typeof(Filter).GetProperty(filterPropName),
            FilterPropertyValue = filterValue,
            ModelProperty = ((MemberExpression)modelExpr.Body).Member as PropertyInfo,
            ModelPropertyExpression = modelExpr,
        };

        handler.Handle(context, _ => nextCalled = true);

        nextCalled.Should().Be(expectedNext);
        items.AsQueryable().Where(context.Expression).Select(m => m.Id).Should().Equal(expectedIds);
    }
}

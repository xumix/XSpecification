using System;
using System.Linq;
using System.Linq.Expressions;

using FluentAssertions;

using Microsoft.Extensions.Logging.Abstractions;

using NUnit.Framework;

using XSpecification.Core;
using XSpecification.Linq.Handlers;
using XSpecification.Linq.Pipeline;

namespace XSpecification.Linq.Tests.Handlers;

[TestFixture]
public class ConstantFilterHandlerTests
{
    private sealed class Model
    {
        public int Id { get; set; }

        public int? NullableId { get; set; }

        public string? Name { get; set; }

        public DateTime Date { get; set; }
    }

    private sealed class Filter
    {
        public int? Id { get; set; }

        public int? NullableId { get; set; }

        public string? Name { get; set; }

        public DateTime? Date { get; set; }

        public int[]? RawArray { get; set; }

        public ListFilter<int>? ListFilterProp { get; set; }

        public StringFilter? StringFilterProp { get; set; }

        public RangeFilter<int>? RangeFilterProp { get; set; }
    }

    private static ConstantFilterHandler CreateHandler() => new(NullLogger<ConstantFilterHandler>.Instance);

    [Test]
    public void CanHandle_ReturnsTrueForNonIFilterValues_AndFalseForIFilter()
    {
        var handler = CreateHandler();

        handler.CanHandle(new LinqFilterContext<Model> { FilterPropertyValue = 1 }).Should().BeTrue();
        handler.CanHandle(new LinqFilterContext<Model> { FilterPropertyValue = "abc" }).Should().BeTrue();
        handler.CanHandle(new LinqFilterContext<Model> { FilterPropertyValue = DateTime.Today }).Should().BeTrue();

        // Characterization: raw IEnumerable (e.g. int[]) is not IFilter, so ConstantFilterHandler.CanHandle returns true.
        handler.CanHandle(new LinqFilterContext<Model> { FilterPropertyValue = new[] { 1, 2 } }).Should().BeTrue();

        handler.CanHandle(new LinqFilterContext<Model> { FilterPropertyValue = new ListFilter<int>(1) }).Should().BeFalse();
        handler.CanHandle(new LinqFilterContext<Model> { FilterPropertyValue = new StringFilter("a") }).Should().BeFalse();
        handler.CanHandle(new LinqFilterContext<Model> { FilterPropertyValue = new RangeFilter<int> { Start = 1 } }).Should().BeFalse();
    }

    [Test]
    public void Handle_FiltersExactMatchesForValueNullableStringAndDate_AndCallsNext()
    {
        var handler = CreateHandler();
        var today = new DateTime(2026, 6, 15, 0, 0, 0, DateTimeKind.Utc);
        var items = new[]
        {
            new Model { Id = 1, NullableId = 10, Name = "alpha", Date = today },
            new Model { Id = 2, NullableId = null, Name = "beta", Date = today.AddDays(1) },
            new Model { Id = 3, NullableId = 20, Name = null, Date = today },
        };

        AssertMatches(handler, items, nameof(Filter.Id), m => m.Id, 2, new[] { 2 });
        AssertMatches(handler, items, nameof(Filter.NullableId), m => m.NullableId, 10, new[] { 1 });
        AssertMatches(handler, items, nameof(Filter.Name), m => m.Name, "alpha", new[] { 1 });
        AssertMatches(handler, items, nameof(Filter.Date), m => m.Date, today, new[] { 1, 3 });
    }

    private static void AssertMatches<TProp>(
        ConstantFilterHandler handler,
        Model[] items,
        string filterPropName,
        Expression<Func<Model, TProp>> modelExpr,
        object value,
        int[] expectedIds)
    {
        var nextCalled = false;
        var context = new LinqFilterContext<Model>
        {
            FilterProperty = typeof(Filter).GetProperty(filterPropName),
            FilterPropertyValue = value,
            ModelProperty = ((MemberExpression)modelExpr.Body).Member as System.Reflection.PropertyInfo,
            ModelPropertyExpression = modelExpr,
        };

        handler.Handle(context, _ => nextCalled = true);

        nextCalled.Should().BeTrue();
        items.AsQueryable().Where(context.Expression).Select(m => m.Id).Should().Equal(expectedIds);
    }
}

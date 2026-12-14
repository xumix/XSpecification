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
public class ListFilterHandlerTests
{
    private sealed class Model
    {
        public int Id { get; set; }

        public int? NullableId { get; set; }
    }

    private sealed class Filter
    {
        public ListFilter<int>? ListProp { get; set; }

        public int[]? RawArray { get; set; }

        public StringFilter? StringProp { get; set; }
    }

    private static ListFilterHandler CreateHandler() => new(NullLogger<ListFilterHandler>.Instance);

    [Test]
    public void CanHandle_MatchesOnlyIListFilterProperties()
    {
        var handler = CreateHandler();

        handler.CanHandle(new LinqFilterContext<Model> { FilterProperty = typeof(Filter).GetProperty(nameof(Filter.ListProp)) }).Should().BeTrue();
        handler.CanHandle(new LinqFilterContext<Model> { FilterProperty = typeof(Filter).GetProperty(nameof(Filter.RawArray)) }).Should().BeFalse();
        handler.CanHandle(new LinqFilterContext<Model> { FilterProperty = typeof(Filter).GetProperty(nameof(Filter.StringProp)) }).Should().BeFalse();
    }

    [Test]
    public void Handle_CoversNoValueEmptySingleMultipleInvertedAndNullable()
    {
        var handler = CreateHandler();
        var items = new[]
        {
            new Model { Id = 1, NullableId = 10 },
            new Model { Id = 2, NullableId = null },
            new Model { Id = 3, NullableId = 30 },
        };

        // !HasValue() -> no predicate added
        Run(handler, items, new ListFilter<int>(), m => m.Id, new[] { 1, 2, 3 });

        // Characterization: empty non-null list has HasValue() == true and matches zero rows.
        Run(handler, items, new ListFilter<int>(Array.Empty<int>()), m => m.Id, Array.Empty<int>());

        Run(handler, items, new ListFilter<int>(2), m => m.Id, new[] { 2 });
        Run(handler, items, new ListFilter<int>(1, 3), m => m.Id, new[] { 1, 3 });
        Run(handler, items, new ListFilter<int>(1, 3) { IsInverted = true }, m => m.Id, new[] { 2 });

        Run(handler, items, new ListFilter<int>(10), m => m.NullableId, new[] { 1 });
        Run(handler, items, new ListFilter<int>(10) { IsInverted = true }, m => m.NullableId, new[] { 2, 3 });
    }

    private static void Run<TProp>(
        ListFilterHandler handler,
        Model[] items,
        IListFilter filterValue,
        Expression<Func<Model, TProp>> modelExpr,
        int[] expectedIds)
    {
        var nextCalled = false;
        var context = new LinqFilterContext<Model>
        {
            FilterProperty = typeof(Filter).GetProperty(nameof(Filter.ListProp)),
            FilterPropertyValue = filterValue,
            ModelProperty = ((MemberExpression)modelExpr.Body).Member as PropertyInfo,
            ModelPropertyExpression = modelExpr,
        };

        handler.Handle(context, _ => nextCalled = true);

        nextCalled.Should().BeTrue();
        items.AsQueryable().Where(context.Expression).Select(m => m.Id).Should().Equal(expectedIds);
    }
}

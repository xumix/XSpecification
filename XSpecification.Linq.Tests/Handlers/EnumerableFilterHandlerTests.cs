using System;
using System.Collections.Generic;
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
public class EnumerableFilterHandlerTests
{
    private sealed class Model
    {
        public int Id { get; set; }

        public int? NullableId { get; set; }
    }

    private sealed class Filter
    {
        public int[]? Ids { get; set; }
    }

    private static EnumerableFilterHandler CreateHandler() => new(NullLogger<EnumerableFilterHandler>.Instance);

    [Test]
    public void CanHandle_MatchesRawEnumerables_AndRejectsStringsListFiltersAndScalars()
    {
        var handler = CreateHandler();

        handler.CanHandle(new LinqFilterContext<Model> { FilterPropertyValue = new[] { 1, 2 } }).Should().BeTrue();
        handler.CanHandle(new LinqFilterContext<Model> { FilterPropertyValue = new List<string> { "a" } }).Should().BeTrue();

        handler.CanHandle(new LinqFilterContext<Model> { FilterPropertyValue = "not-an-array" }).Should().BeFalse();
        handler.CanHandle(new LinqFilterContext<Model> { FilterPropertyValue = new ListFilter<int>(1) }).Should().BeFalse();
        handler.CanHandle(new LinqFilterContext<Model> { FilterPropertyValue = 42 }).Should().BeFalse();
    }

    [Test]
    public void Handle_FiltersEmptySingleMultipleAndNullableProperties_AndCallsNext()
    {
        var handler = CreateHandler();
        var items = new[]
        {
            new Model { Id = 1, NullableId = 10 },
            new Model { Id = 2, NullableId = null },
            new Model { Id = 3, NullableId = 30 },
        };

        AssertMatches(handler, items, m => m.Id, Array.Empty<int>(), Array.Empty<int>());
        AssertMatches(handler, items, m => m.Id, new[] { 2 }, new[] { 2 });
        AssertMatches(handler, items, m => m.Id, new[] { 1, 3 }, new[] { 1, 3 });
        AssertMatches(handler, items, m => m.NullableId, new int?[] { 10, 30 }, new[] { 1, 3 });
        AssertMatches(handler, items, m => m.NullableId, new int?[] { null }, new[] { 2 });
    }

    private static void AssertMatches<TProp>(
        EnumerableFilterHandler handler,
        Model[] items,
        Expression<Func<Model, TProp>> modelExpr,
        object enumerableValue,
        int[] expectedIds)
    {
        var nextCalled = false;
        var context = new LinqFilterContext<Model>
        {
            FilterProperty = typeof(Filter).GetProperty(nameof(Filter.Ids)),
            FilterPropertyValue = enumerableValue,
            ModelProperty = ((MemberExpression)modelExpr.Body).Member as PropertyInfo,
            ModelPropertyExpression = modelExpr,
        };

        handler.Handle(context, _ => nextCalled = true);

        nextCalled.Should().BeTrue();
        items.AsQueryable().Where(context.Expression).Select(m => m.Id).Should().Equal(expectedIds);
    }
}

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
public class RangeFilterHandlerTests
{
    private sealed class Model
    {
        public int Id { get; set; }

        public int Score { get; set; }

        public int? NullableScore { get; set; }

        public DateTime CreatedAt { get; set; }
    }

    private sealed class Filter
    {
        public RangeFilter<int>? Score { get; set; }

        public RangeFilter<DateTime>? CreatedAt { get; set; }

        public int? PlainInt { get; set; }

        public StringFilter? StringProp { get; set; }
    }

    private static RangeFilterHandler CreateHandler() => new(NullLogger<RangeFilterHandler>.Instance);

    [Test]
    public void CanHandle_MatchesOnlyIRangeFilterProperties()
    {
        var handler = CreateHandler();

        handler.CanHandle(new LinqFilterContext<Model> { FilterProperty = typeof(Filter).GetProperty(nameof(Filter.Score)) }).Should().BeTrue();
        handler.CanHandle(new LinqFilterContext<Model> { FilterProperty = typeof(Filter).GetProperty(nameof(Filter.CreatedAt)) }).Should().BeTrue();
        handler.CanHandle(new LinqFilterContext<Model> { FilterProperty = typeof(Filter).GetProperty(nameof(Filter.PlainInt)) }).Should().BeFalse();
        handler.CanHandle(new LinqFilterContext<Model> { FilterProperty = typeof(Filter).GetProperty(nameof(Filter.StringProp)) }).Should().BeFalse();
    }

    [Test]
    public void Handle_CoversInclusiveExclusiveBoundsUseStartAsEqualsNullFlagsAndNullableProperties()
    {
        var handler = CreateHandler();
        var baseDate = new DateTime(2026, 1, 10, 0, 0, 0, DateTimeKind.Utc);
        var items = new[]
        {
            new Model { Id = 1, Score = 10, NullableScore = 10, CreatedAt = baseDate },
            new Model { Id = 2, Score = 20, NullableScore = 20, CreatedAt = baseDate.AddDays(1) },
            new Model { Id = 3, Score = 30, NullableScore = 30, CreatedAt = baseDate.AddDays(2) },
            new Model { Id = 4, Score = 40, NullableScore = null, CreatedAt = baseDate.AddDays(3) },
        };

        // !HasValue() -> no predicate
        Run(handler, items, nameof(Filter.Score), new RangeFilter<int>(), m => m.Score, new[] { 1, 2, 3, 4 });

        // IsNull without Start/End (bypassing NullableFilterHandler) -> body is null -> no predicate
        Run(handler, items, nameof(Filter.Score), new RangeFilter<int> { IsNull = true }, m => m.Score, new[] { 1, 2, 3, 4 });

        // Inclusive bounds
        Run(handler, items, nameof(Filter.Score), new RangeFilter<int> { Start = 20 }, m => m.Score, new[] { 2, 3, 4 });
        Run(handler, items, nameof(Filter.Score), new RangeFilter<int> { End = 20 }, m => m.Score, new[] { 1, 2 });
        Run(handler, items, nameof(Filter.Score), new RangeFilter<int> { Start = 20, End = 30 }, m => m.Score, new[] { 2, 3 });

        // Exclusive bounds
        Run(handler, items, nameof(Filter.Score), new RangeFilter<int> { Start = 20, IsExclusive = true }, m => m.Score, new[] { 3, 4 });
        Run(handler, items, nameof(Filter.Score), new RangeFilter<int> { End = 30, IsExclusive = true }, m => m.Score, new[] { 1, 2 });
        Run(handler, items, nameof(Filter.Score), new RangeFilter<int> { Start = 10, End = 40, IsExclusive = true }, m => m.Score, new[] { 2, 3 });

        // UseStartAsEquals
        Run(handler, items, nameof(Filter.Score), new RangeFilter<int> { Start = 20, End = 40, UseStartAsEquals = true }, m => m.Score, new[] { 2 });

        // Characterization: UseStartAsEquals with Start == null and End != null compares against null on nullable property.
        Run(handler, items, nameof(Filter.Score), new RangeFilter<int> { Start = null, End = 40, UseStartAsEquals = true }, m => m.NullableScore, new[] { 4 });

        // Nullable model property range
        Run(handler, items, nameof(Filter.Score), new RangeFilter<int> { Start = 15, End = 30 }, m => m.NullableScore, new[] { 2, 3 });

        // DateTime range
        Run(handler, items, nameof(Filter.CreatedAt), new RangeFilter<DateTime> { Start = baseDate.AddDays(1), End = baseDate.AddDays(2) }, m => m.CreatedAt, new[] { 2, 3 });
    }

    private static void Run<TProp>(
        RangeFilterHandler handler,
        Model[] items,
        string filterPropName,
        IRangeFilter filterValue,
        Expression<Func<Model, TProp>> modelExpr,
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

        nextCalled.Should().BeTrue();
        items.AsQueryable().Where(context.Expression).Select(m => m.Id).Should().Equal(expectedIds);
    }
}

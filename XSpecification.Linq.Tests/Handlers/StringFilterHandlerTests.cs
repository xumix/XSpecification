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
public class StringFilterHandlerTests
{
    private sealed class Model
    {
        public int Id { get; set; }

        public string? Name { get; set; }
    }

    private sealed class Filter
    {
        public StringFilter? Name { get; set; }

        public string? PlainString { get; set; }

        public ListFilter<string>? ListProp { get; set; }
    }

    private static StringFilterHandler CreateHandler() => new(NullLogger<StringFilterHandler>.Instance);

    [Test]
    public void CanHandle_MatchesOnlyStringFilterProperties()
    {
        var handler = CreateHandler();

        handler.CanHandle(new LinqFilterContext<Model> { FilterProperty = typeof(Filter).GetProperty(nameof(Filter.Name)) }).Should().BeTrue();
        handler.CanHandle(new LinqFilterContext<Model> { FilterProperty = typeof(Filter).GetProperty(nameof(Filter.PlainString)) }).Should().BeFalse();
        handler.CanHandle(new LinqFilterContext<Model> { FilterProperty = typeof(Filter).GetProperty(nameof(Filter.ListProp)) }).Should().BeFalse();
    }

    [Test]
    public void Handle_CoversExactContainsStartsWithEndsWithPrecedenceNullSafetyAndInversion()
    {
        var handler = CreateHandler();
        var items = new[]
        {
            new Model { Id = 1, Name = "alpha" },
            new Model { Id = 2, Name = "alphabet" },
            new Model { Id = 3, Name = "pre-alpha" },
            new Model { Id = 4, Name = "beta" },
            new Model { Id = 5, Name = null },
        };

        // !HasValue() -> no predicate
        Run(handler, items, new StringFilter(), new[] { 1, 2, 3, 4, 5 });

        // Exact
        Run(handler, items, new StringFilter("alpha"), new[] { 1 });
        Run(handler, items, new StringFilter("alpha") { IsInverted = true }, new[] { 2, 3, 4, 5 });

        // Contains / StartsWith / EndsWith (null-safe)
        Run(handler, items, new StringFilter("alpha") { Contains = true }, new[] { 1, 2, 3 });
        Run(handler, items, new StringFilter("alpha") { StartsWith = true }, new[] { 1, 2 });
        Run(handler, items, new StringFilter("alpha") { EndsWith = true }, new[] { 1, 3 });

        // Flag precedence: Contains > StartsWith > EndsWith
        Run(handler, items, new StringFilter("alpha") { Contains = true, StartsWith = true, EndsWith = true }, new[] { 1, 2, 3 });
        Run(handler, items, new StringFilter("alpha") { StartsWith = true, EndsWith = true }, new[] { 1, 2 });

        // Characterization: Inverted Contains/StartsWith/EndsWith negates (x.Name != null && x.Name.Op(...)), so null rows match.
        Run(handler, items, new StringFilter("alpha") { Contains = true, IsInverted = true }, new[] { 4, 5 });
        Run(handler, items, new StringFilter("alpha") { StartsWith = true, IsInverted = true }, new[] { 3, 4, 5 });
        Run(handler, items, new StringFilter("alpha") { EndsWith = true, IsInverted = true }, new[] { 2, 4, 5 });

        // Direct invocation (bypassing NullableFilterHandler): IsNull / IsNotNull
        Run(handler, items, new StringFilter { IsNull = true }, new[] { 5 });
        Run(handler, items, new StringFilter { IsNotNull = true }, new[] { 1, 2, 3, 4 });
        Run(handler, items, new StringFilter { IsNull = true, IsInverted = true }, new[] { 1, 2, 3, 4 });
    }

    private static void Run(
        StringFilterHandler handler,
        Model[] items,
        StringFilter filterValue,
        int[] expectedIds)
    {
        var nextCalled = false;
        Expression<Func<Model, string?>> modelExpr = m => m.Name;
        var context = new LinqFilterContext<Model>
        {
            FilterProperty = typeof(Filter).GetProperty(nameof(Filter.Name)),
            FilterPropertyValue = filterValue,
            ModelProperty = ((MemberExpression)modelExpr.Body).Member as PropertyInfo,
            ModelPropertyExpression = modelExpr,
        };

        handler.Handle(context, _ => nextCalled = true);

        nextCalled.Should().BeTrue();
        items.AsQueryable().Where(context.Expression).Select(m => m.Id).Should().Equal(expectedIds);
    }
}

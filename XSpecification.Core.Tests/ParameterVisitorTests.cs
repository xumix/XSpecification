using System.Linq.Expressions;

using FluentAssertions;

using NUnit.Framework;

using XSpecification.Core;

namespace XSpecification.Core.Tests;

[TestFixture]
public class ParameterVisitorTests
{
    private sealed class SampleModel
    {
        public int Id { get; set; }
    }

    [Test]
    public void Constructor_ThrowsOnNullOrMismatchedParameterCounts()
    {
        var p1 = Expression.Parameter(typeof(int), "p1");
        var p2 = Expression.Parameter(typeof(int), "p2");

        var nullFrom = () => new ParameterVisitor(null!, new[] { p1 });
        var nullTo = () => new ParameterVisitor(new[] { p1 }, null!);
        var mismatch = () => new ParameterVisitor(new[] { p1 }, new[] { p1, p2 });

        nullFrom.Should().Throw<ArgumentNullException>();
        nullTo.Should().Throw<ArgumentNullException>();
        mismatch.Should().Throw<InvalidOperationException>()
            .WithMessage("Parameter lengths must match");
    }

    [Test]
    public void Constructor_AcceptsNonArrayEnumerables()
    {
        var from = Expression.Parameter(typeof(int), "a");
        var to = Expression.Parameter(typeof(int), "b");

        var visitor = new ParameterVisitor(new List<ParameterExpression> { from }, new List<ParameterExpression> { to });
        var visited = visitor.Visit(from);

        visited.Should().BeSameAs(to);
    }

    [Test]
    public void VisitParameter_LeavesUnmatchedParameterUntouched()
    {
        var from = Expression.Parameter(typeof(int), "a");
        var to = Expression.Parameter(typeof(int), "b");
        var other = Expression.Parameter(typeof(int), "c");

        var visitor = new ParameterVisitor(new[] { from }, new[] { to });

        visitor.Visit(other).Should().BeSameAs(other);
    }

    [Test]
    public void AndAlso_GenericAndNonGeneric_CombinePredicates()
    {
        Expression<Func<SampleModel, bool>> left = x => x.Id > 1;
        Expression<Func<SampleModel, bool>> right = y => y.Id < 10;

        var combinedGeneric = ParameterVisitor.AndAlso(left, right).Compile();
        var combinedLambda = ((Expression<Func<SampleModel, bool>>)ParameterVisitor.AndAlso((LambdaExpression)left, right)).Compile();

        foreach (var predicate in new[] { combinedGeneric, combinedLambda })
        {
            predicate(new SampleModel { Id = 5 }).Should().BeTrue();
            predicate(new SampleModel { Id = 1 }).Should().BeFalse();
            predicate(new SampleModel { Id = 10 }).Should().BeFalse();
        }
    }

    [Test]
    public void OrElse_GenericAndNonGeneric_CombinePredicates()
    {
        Expression<Func<SampleModel, bool>> left = x => x.Id < 2;
        Expression<Func<SampleModel, bool>> right = y => y.Id > 8;

        var combinedGeneric = ParameterVisitor.OrElse(left, right).Compile();
        var combinedLambda = ((Expression<Func<SampleModel, bool>>)ParameterVisitor.OrElse((LambdaExpression)left, right)).Compile();

        foreach (var predicate in new[] { combinedGeneric, combinedLambda })
        {
            predicate(new SampleModel { Id = 1 }).Should().BeTrue();
            predicate(new SampleModel { Id = 9 }).Should().BeTrue();
            predicate(new SampleModel { Id = 5 }).Should().BeFalse();
        }
    }

    [Test]
    public void Merge_GenericAndNonGeneric_SupportsMultiParameterExpressions()
    {
        Expression<Func<SampleModel, int, bool>> left = (x, threshold) => x.Id > threshold;
        Expression<Func<SampleModel, int, bool>> right = (y, limit) => y.Id == limit;

        var mergedGeneric = ParameterVisitor.Merge(left, right, Expression.ExclusiveOr).Compile();
        var mergedLambda = ((Expression<Func<SampleModel, int, bool>>)ParameterVisitor.Merge(
            (LambdaExpression)left,
            right,
            Expression.ExclusiveOr)).Compile();

        foreach (var predicate in new[] { mergedGeneric, mergedLambda })
        {
            predicate(new SampleModel { Id = 5 }, 5).Should().BeTrue();
            predicate(new SampleModel { Id = 6 }, 5).Should().BeTrue();
            predicate(new SampleModel { Id = 4 }, 5).Should().BeFalse();
        }
    }
}

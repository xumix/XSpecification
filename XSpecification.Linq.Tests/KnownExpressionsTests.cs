using FluentAssertions;

using NUnit.Framework;

namespace XSpecification.Linq.Tests;

[TestFixture]
public class KnownExpressionsTests
{
    [Test]
    public void AlwaysFalseExpression_ReturnsFalse_AndDoNothing_ReturnsTrue()
    {
        var alwaysFalse = KnownExpressions<LinqTestModel>.AlwaysFalseExpression.Compile();
        var doNothing = KnownExpressions<LinqTestModel>.DoNothing.Compile();

        alwaysFalse(new LinqTestModel()).Should().BeFalse();
        doNothing(new LinqTestModel()).Should().BeTrue();
    }
}

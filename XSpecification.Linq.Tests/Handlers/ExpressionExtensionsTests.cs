using System;
using System.Collections.Generic;
using System.Linq.Expressions;

using FluentAssertions;

using NUnit.Framework;

using XSpecification.Linq.Handlers;

namespace XSpecification.Linq.Tests.Handlers;

[TestFixture]
public class ExpressionExtensionsTests
{
    [Test]
    public void CreateClosure_ReturnsClosureWithoutConvertForObject_AndWithConvertForOtherTypes()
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

        var enumExpr = ExpressionExtensions.CreateClosure(new[] { 1, 2 }, typeof(IEnumerable<int>));
        enumExpr.NodeType.Should().Be(ExpressionType.Convert);
        Expression.Lambda<Func<IEnumerable<int>>>(enumExpr).Compile()().Should().Equal(1, 2);
    }
}

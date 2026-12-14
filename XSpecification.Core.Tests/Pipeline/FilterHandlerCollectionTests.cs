using System.Collections;

using FluentAssertions;

using NUnit.Framework;

using XSpecification.Core.Pipeline;

namespace XSpecification.Core.Tests.Pipeline;

[TestFixture]
public class FilterHandlerCollectionTests
{
    private sealed class TestHandlerCollection : FilterHandlerCollection
    {
    }

    private sealed class HandlerA
    {
    }

    private sealed class HandlerB
    {
    }

    private sealed class HandlerC
    {
    }

    private sealed class MissingHandler
    {
    }

    [Test]
    public void AddBefore_InsertsBeforeAnchor_AndThrowsWhenAnchorMissing()
    {
        var collection = new TestHandlerCollection();
        collection.AddLast(typeof(HandlerB));

        collection.AddBefore<HandlerB>(typeof(HandlerA));
        collection.Should().Equal(typeof(HandlerA), typeof(HandlerB));

        var act = () => collection.AddBefore<MissingHandler>(typeof(HandlerC));
        act.Should().Throw<ArgumentException>().WithMessage("*MissingHandler*");
    }

    [Test]
    public void AddAfter_InsertsAfterAnchor_AndThrowsWhenAnchorMissing()
    {
        var collection = new TestHandlerCollection();
        collection.AddLast(typeof(HandlerA));

        collection.AddAfter<HandlerA>(typeof(HandlerB));
        collection.Should().Equal(typeof(HandlerA), typeof(HandlerB));

        var act = () => collection.AddAfter<MissingHandler>(typeof(HandlerC));
        act.Should().Throw<ArgumentException>().WithMessage("*MissingHandler*");
    }

    [Test]
    public void Enumerator_EmptyCollection_HandlesMoveNextAndCurrentThrows()
    {
        var collection = new TestHandlerCollection();
        using var enumerator = collection.GetEnumerator();

        var beforeStart = () => enumerator.Current;
        var beforeStartNonGeneric = () => ((IEnumerator)enumerator).Current;

        beforeStart.Should().Throw<InvalidOperationException>();
        beforeStartNonGeneric.Should().Throw<InvalidOperationException>();

        enumerator.MoveNext().Should().BeFalse();
        enumerator.MoveNext().Should().BeFalse();

        var afterEnd = () => enumerator.Current;
        afterEnd.Should().Throw<InvalidOperationException>();
    }

    [Test]
    public void Enumerator_PopulatedCollection_IteratesResetsAndThrowsOutOfBounds()
    {
        var collection = new TestHandlerCollection();
        collection.AddLast(typeof(HandlerA));
        collection.AddLast(typeof(HandlerB));

        using var enumerator = collection.GetEnumerator();
        var nonGeneric = (IEnumerator)enumerator;

        enumerator.MoveNext().Should().BeTrue();
        enumerator.Current.Should().Be(typeof(HandlerA));
        nonGeneric.Current.Should().Be(typeof(HandlerA));

        enumerator.MoveNext().Should().BeTrue();
        enumerator.Current.Should().Be(typeof(HandlerB));

        enumerator.MoveNext().Should().BeFalse();
        enumerator.MoveNext().Should().BeFalse();

        var afterEnd = () => enumerator.Current;
        afterEnd.Should().Throw<InvalidOperationException>();

        enumerator.Reset();
        enumerator.MoveNext().Should().BeTrue();
        enumerator.Current.Should().Be(typeof(HandlerA));

        var viaNonGeneric = new List<object?>();
        var nonGenericFromCollection = ((IEnumerable)collection).GetEnumerator();
        while (nonGenericFromCollection.MoveNext())
        {
            viaNonGeneric.Add(nonGenericFromCollection.Current);
        }

        viaNonGeneric.Should().Equal(typeof(HandlerA), typeof(HandlerB));
    }
}

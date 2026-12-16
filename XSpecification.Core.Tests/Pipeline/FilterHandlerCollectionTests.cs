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
    public void AddFirstAndAddLast_MaintainInsertionOrderAndCount()
    {
        var collection = new TestHandlerCollection();

        collection.Count.Should().Be(0);

        collection.AddLast(typeof(HandlerB));
        collection.AddFirst(typeof(HandlerA));
        collection.AddLast(typeof(HandlerC));

        collection.Count.Should().Be(3);
        collection.Should().Equal(typeof(HandlerA), typeof(HandlerB), typeof(HandlerC));
    }

    [Test]
    public void AddBefore_InsertsBeforeAnchor_AndThrowsWhenAnchorMissingOrNull()
    {
        var collection = new TestHandlerCollection();
        collection.AddLast(typeof(HandlerB));

        collection.AddBefore<HandlerB>(typeof(HandlerA));
        collection.Should().Equal(typeof(HandlerA), typeof(HandlerB));

        var missingAct = () => collection.AddBefore<MissingHandler>(typeof(HandlerC));
        missingAct.Should().Throw<ArgumentException>().WithMessage("*MissingHandler*");

        var nullAct = () => collection.AddBefore<HandlerB>(null!);
        nullAct.Should().Throw<ArgumentNullException>();
    }

    [Test]
    public void AddAfter_InsertsAfterAnchor_AndThrowsWhenAnchorMissingOrNull()
    {
        var collection = new TestHandlerCollection();
        collection.AddLast(typeof(HandlerA));

        collection.AddAfter<HandlerA>(typeof(HandlerB));
        collection.Should().Equal(typeof(HandlerA), typeof(HandlerB));

        var missingAct = () => collection.AddAfter<MissingHandler>(typeof(HandlerC));
        missingAct.Should().Throw<ArgumentException>().WithMessage("*MissingHandler*");

        var nullAct = () => collection.AddAfter<HandlerA>(null!);
        nullAct.Should().Throw<ArgumentNullException>();
    }

    [Test]
    public void AddFirst_AddLast_AndContains_ThrowOnNull()
    {
        var collection = new TestHandlerCollection();

        var nullFirst = () => collection.AddFirst(null!);
        var nullLast = () => collection.AddLast(null!);
        var nullContains = () => collection.Contains(null!);

        nullFirst.Should().Throw<ArgumentNullException>();
        nullLast.Should().Throw<ArgumentNullException>();
        nullContains.Should().Throw<ArgumentNullException>();
    }

    [Test]
    public void Contains_AndClear_WorkAsExpected()
    {
        var collection = new TestHandlerCollection();
        collection.AddLast(typeof(HandlerA));
        collection.AddLast(typeof(HandlerB));

        collection.Contains(typeof(HandlerA)).Should().BeTrue();
        collection.Contains(typeof(HandlerC)).Should().BeFalse();

        collection.Clear();

        collection.Count.Should().Be(0);
        collection.Contains(typeof(HandlerA)).Should().BeFalse();
        collection.Should().BeEmpty();
    }

    [Test]
    public void EnumerateReversed_YieldsHandlersFromLastToFirst()
    {
        var collection = new TestHandlerCollection();
        collection.EnumerateReversed().Should().BeEmpty();

        collection.AddLast(typeof(HandlerA));
        collection.AddLast(typeof(HandlerB));
        collection.AddLast(typeof(HandlerC));

        collection.EnumerateReversed().Should().Equal(typeof(HandlerC), typeof(HandlerB), typeof(HandlerA));
    }

    [Test]
    public void Enumerators_IterateEmptyAndPopulatedCollections()
    {
        var empty = new TestHandlerCollection();
        using (var emptyEnumerator = empty.GetEnumerator())
        {
            emptyEnumerator.MoveNext().Should().BeFalse();
        }

        var collection = new TestHandlerCollection();
        collection.AddLast(typeof(HandlerA));
        collection.AddLast(typeof(HandlerB));

        var viaGeneric = new List<Type>();
        using (var enumerator = collection.GetEnumerator())
        {
            while (enumerator.MoveNext())
            {
                viaGeneric.Add(enumerator.Current);
            }

            ((IEnumerator)enumerator).Reset();
            enumerator.MoveNext().Should().BeTrue();
            enumerator.Current.Should().Be(typeof(HandlerA));
        }

        viaGeneric.Should().Equal(typeof(HandlerA), typeof(HandlerB));

        var viaNonGeneric = new List<object?>();
        var nonGenericEnumerator = ((IEnumerable)collection).GetEnumerator();
        while (nonGenericEnumerator.MoveNext())
        {
            viaNonGeneric.Add(nonGenericEnumerator.Current);
        }

        viaNonGeneric.Should().Equal(typeof(HandlerA), typeof(HandlerB));
    }
}

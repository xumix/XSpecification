using System.Linq.Expressions;

using FluentAssertions;

using Microsoft.Extensions.DependencyInjection;

using NUnit.Framework;

using XSpecification.Core.Pipeline;

namespace XSpecification.Core.Tests.Pipeline;

[TestFixture]
public class FilterHandlerPipelineBaseTests
{
    private sealed class TestContext : Context
    {
        public List<string> Trace { get; } = new List<string>();
    }

    private interface ITestHandler
    {
        bool CanHandle(TestContext context);

        void Handle(TestContext context, Action<TestContext> next);
    }

    private sealed class TestHandlerCollection : FilterHandlerCollection
    {
    }

    private sealed class TestPipeline : FilterHandlerPipelineBase<TestContext>
    {
        public TestPipeline(IServiceProvider serviceProvider, IFilterHandlerCollection handlers)
            : base(serviceProvider, handlers)
        {
        }

        protected override bool CanHandle(object handler, TestContext context)
        {
            return ((ITestHandler)handler).CanHandle(context);
        }

        protected override void Handle(object handler, TestContext context, Action<TestContext> next)
        {
            ((ITestHandler)handler).Handle(context, next);
        }
    }

    private sealed class HandlerA : ITestHandler
    {
        public bool CanHandle(TestContext context) => true;

        public void Handle(TestContext context, Action<TestContext> next)
        {
            context.Trace.Add("A");
            next(context);
        }
    }

    private sealed class SkippedHandler : ITestHandler
    {
        public bool CanHandle(TestContext context) => false;

        public void Handle(TestContext context, Action<TestContext> next)
        {
            context.Trace.Add("Skipped");
            next(context);
        }
    }

    private sealed class ShortCircuitHandler : ITestHandler
    {
        public bool CanHandle(TestContext context) => true;

        public void Handle(TestContext context, Action<TestContext> next)
        {
            context.Trace.Add("Short");
        }
    }

    private sealed class HandlerB : ITestHandler
    {
        public bool CanHandle(TestContext context) => true;

        public void Handle(TestContext context, Action<TestContext> next)
        {
            context.Trace.Add("B");
            next(context);
        }
    }

    [Test]
    public void Constructor_ThrowsOnNullArguments()
    {
        using var provider = new ServiceCollection().BuildServiceProvider();
        var handlers = new TestHandlerCollection();

        var nullProvider = () => new TestPipeline(null!, handlers);
        var nullHandlers = () => new TestPipeline(provider, null!);

        nullProvider.Should().Throw<ArgumentNullException>();
        nullHandlers.Should().Throw<ArgumentNullException>();
    }

    [Test]
    public void Execute_EmptyPipeline_DoesNothing()
    {
        using var provider = new ServiceCollection().BuildServiceProvider();
        var pipeline = new TestPipeline(provider, new TestHandlerCollection());
        var context = new TestContext();

        pipeline.Execute(context);

        context.Trace.Should().BeEmpty();
    }

    [Test]
    public void Execute_BuildsPipelineLazilyOnce_RunsHandlersInOrder_AndSkipsNonMatching()
    {
        var resolveCount = 0;
        var services = new ServiceCollection();
        services.AddTransient(_ =>
        {
            resolveCount++;
            return new HandlerA();
        });
        services.AddSingleton<SkippedHandler>();
        services.AddSingleton<HandlerB>();
        using var provider = services.BuildServiceProvider();

        var handlers = new TestHandlerCollection();
        handlers.AddLast(typeof(HandlerA));
        handlers.AddLast(typeof(SkippedHandler));
        handlers.AddLast(typeof(HandlerB));

        var pipeline = new TestPipeline(provider, handlers);
        resolveCount.Should().Be(0);

        var first = new TestContext();
        var second = new TestContext();

        pipeline.Execute(first);
        pipeline.Execute(second);

        resolveCount.Should().Be(1);
        first.Trace.Should().Equal("A", "B");
        second.Trace.Should().Equal("A", "B");
    }

    [Test]
    public void Execute_ShortCircuits_WhenHandlerOmitsNext()
    {
        var services = new ServiceCollection();
        services.AddSingleton<HandlerA>();
        services.AddSingleton<ShortCircuitHandler>();
        services.AddSingleton<HandlerB>();
        using var provider = services.BuildServiceProvider();

        var handlers = new TestHandlerCollection();
        handlers.AddLast(typeof(HandlerA));
        handlers.AddLast(typeof(ShortCircuitHandler));
        handlers.AddLast(typeof(HandlerB));

        var pipeline = new TestPipeline(provider, handlers);
        var context = new TestContext();

        pipeline.Execute(context);

        context.Trace.Should().Equal("A", "Short");
    }

    [Test]
    public void Execute_ThrowsWhenHandlerNotRegisteredInServiceProvider()
    {
        using var provider = new ServiceCollection().BuildServiceProvider();
        var handlers = new TestHandlerCollection();
        handlers.AddLast(typeof(HandlerA));

        var pipeline = new TestPipeline(provider, handlers);
        var act = () => pipeline.Execute(new TestContext());

        act.Should().Throw<InvalidOperationException>();
    }

    [Test]
    public void Context_BaseProperties_GetAndSetValues()
    {
        var prop = typeof(TestContext).GetProperty(nameof(TestContext.Trace))!;
        Expression<Func<TestContext, List<string>>> expr = c => c.Trace;

        var context = new TestContext
        {
            FilterProperty = prop,
            FilterPropertyValue = "value",
            ModelProperty = prop,
            ModelPropertyExpression = expr,
        };

        context.FilterProperty.Should().BeSameAs(prop);
        context.FilterPropertyValue.Should().Be("value");
        context.ModelProperty.Should().BeSameAs(prop);
        context.ModelPropertyExpression.Should().BeSameAs(expr);
    }
}

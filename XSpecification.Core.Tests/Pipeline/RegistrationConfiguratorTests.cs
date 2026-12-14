using FluentAssertions;

using Microsoft.Extensions.DependencyInjection;

using NUnit.Framework;

using XSpecification.Core.Pipeline;

namespace XSpecification.Core.Tests.Pipeline;

[TestFixture]
public class RegistrationConfiguratorTests
{
    private interface ITestSpec
    {
    }

    private sealed class SpecA : ITestSpec
    {
    }

    private sealed class SpecB : ITestSpec
    {
    }

    private sealed class HandlerA
    {
    }

    private sealed class TestHandlerCollection : FilterHandlerCollection
    {
    }

    [Test]
    public void AddSpecificationAndConfigure_RegisterHandlersAndSpecsWithExpectedLifetimes()
    {
        var services = new ServiceCollection();
        var configurator = new RegistrationConfigurator<ITestSpec, TestHandlerCollection>(services);

        configurator.Services.Should().BeSameAs(services);
        configurator.FilterHandlers.AddLast(typeof(HandlerA));
        configurator.AddSpecification<SpecA>();
        configurator.AddSpecifications(typeof(SpecB));

        configurator.Specifications.Should().Equal(typeof(SpecA), typeof(SpecB));

        configurator.Configure();

        services.Should().ContainSingle(d => d.ServiceType == typeof(HandlerA) && d.Lifetime == ServiceLifetime.Singleton);
        services.Should().ContainSingle(d => d.ServiceType == typeof(SpecA) && d.Lifetime == ServiceLifetime.Singleton);
        services.Should().ContainSingle(d => d.ServiceType == typeof(SpecB) && d.Lifetime == ServiceLifetime.Singleton);
        services.Where(d => d.ServiceType == typeof(ITestSpec))
            .Should().HaveCount(2)
            .And.OnlyContain(d => d.Lifetime == ServiceLifetime.Transient);

        using var provider = services.BuildServiceProvider();
        provider.GetRequiredService<HandlerA>().Should().BeSameAs(provider.GetRequiredService<HandlerA>());
        provider.GetRequiredService<SpecA>().Should().BeSameAs(provider.GetRequiredService<SpecA>());
        provider.GetServices<ITestSpec>().Select(s => s.GetType()).Should().Equal(typeof(SpecA), typeof(SpecB));
    }
}

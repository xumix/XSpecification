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

    private abstract class AbstractSpec : ITestSpec
    {
    }

    private sealed class OpenGenericSpec<T> : ITestSpec
    {
    }

    private sealed class SpecA : ITestSpec
    {
    }

    private sealed class SpecB : ITestSpec
    {
    }

    private sealed class UnrelatedClass
    {
    }

    private readonly struct ValueTypeSpec : ITestSpec
    {
    }

    private sealed class HandlerA
    {
    }

    private sealed class TestHandlerCollection : FilterHandlerCollection
    {
    }

    [Test]
    public void Constructor_ThrowsOnNullServices()
    {
        var act = () => new RegistrationConfigurator<ITestSpec, TestHandlerCollection>(null!);

        act.Should().Throw<ArgumentNullException>();
    }

    [Test]
    public void AddSpecificationAndConfigure_RegisterHandlersAndSpecsAsSingletons()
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
            .And.OnlyContain(d => d.Lifetime == ServiceLifetime.Singleton);

        using var provider = services.BuildServiceProvider();
        provider.GetRequiredService<HandlerA>().Should().BeSameAs(provider.GetRequiredService<HandlerA>());

        var specA = provider.GetRequiredService<SpecA>();
        specA.Should().BeSameAs(provider.GetRequiredService<SpecA>());

        var resolvedSpecs = provider.GetServices<ITestSpec>().ToArray();
        resolvedSpecs.Select(s => s.GetType()).Should().Equal(typeof(SpecA), typeof(SpecB));
        resolvedSpecs[0].Should().BeSameAs(specA);
        resolvedSpecs[1].Should().BeSameAs(provider.GetRequiredService<SpecB>());
    }

    [Test]
    public void AddSpecifications_EagerlyValidatesSpecificationTypes()
    {
        var configurator = new RegistrationConfigurator<ITestSpec, TestHandlerCollection>(new ServiceCollection());

        var nullArray = () => configurator.AddSpecifications(null!);
        nullArray.Should().Throw<ArgumentNullException>();

        var nullElement = () => configurator.AddSpecifications(typeof(SpecA), null!);
        nullElement.Should().Throw<ArgumentException>().WithMessage("*cannot be null*");

        var abstractType = () => configurator.AddSpecification<AbstractSpec>();
        abstractType.Should().Throw<ArgumentException>();

        var interfaceType = () => configurator.AddSpecification<ITestSpec>();
        interfaceType.Should().Throw<ArgumentException>();

        var openGenericType = () => configurator.AddSpecifications(typeof(OpenGenericSpec<>));
        openGenericType.Should().Throw<ArgumentException>();

        var unrelatedType = () => configurator.AddSpecification<UnrelatedClass>();
        unrelatedType.Should().Throw<ArgumentException>();

        var structType = () => configurator.AddSpecification<ValueTypeSpec>();
        structType.Should().Throw<ArgumentException>();

        configurator.Specifications.Should().BeEmpty();
    }
}

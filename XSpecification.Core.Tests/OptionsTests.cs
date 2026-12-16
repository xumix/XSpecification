using FluentAssertions;

using NUnit.Framework;

namespace XSpecification.Core.Tests;

[TestFixture]
public class OptionsTests
{
    [Test]
    public void SpecificationConfiguration_DefaultsToFalse_AndCanBeSet()
    {
        SpecificationConfiguration.Default.DisablePropertyAutoHandling.Should().BeFalse();

        var config = new SpecificationConfiguration();
        config.DisablePropertyAutoHandling.Should().BeFalse();

        config.DisablePropertyAutoHandling = true;
        config.DisablePropertyAutoHandling.Should().BeTrue();
    }

#pragma warning disable CS0618
    [Test]
    public void LegacyOptions_DisablePropertyAutoHandling_DefaultsToFalse_CanBeSet_AndConvertsToConfiguration()
    {
        var options = new Options();
        options.DisablePropertyAutoHandling.Should().BeFalse();
        options.ToConfiguration().DisablePropertyAutoHandling.Should().BeFalse();

        options.DisablePropertyAutoHandling = true;
        options.DisablePropertyAutoHandling.Should().BeTrue();

        var configuration = options.ToConfiguration();
        configuration.Should().NotBeNull();
        configuration.DisablePropertyAutoHandling.Should().BeTrue();
    }
#pragma warning restore CS0618
}

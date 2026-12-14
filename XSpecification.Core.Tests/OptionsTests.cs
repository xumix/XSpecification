using FluentAssertions;

using NUnit.Framework;

using XSpecification.Core;

namespace XSpecification.Core.Tests;

[TestFixture]
public class OptionsTests
{
    [Test]
    public void DisablePropertyAutoHandling_DefaultsToFalse_AndCanBeSet()
    {
        var options = new Options();
        options.DisablePropertyAutoHandling.Should().BeFalse();

        options.DisablePropertyAutoHandling = true;
        options.DisablePropertyAutoHandling.Should().BeTrue();
    }
}

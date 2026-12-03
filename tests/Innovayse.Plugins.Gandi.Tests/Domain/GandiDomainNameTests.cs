using Innovayse.Plugins.Gandi.Domain;

namespace Innovayse.Plugins.Gandi.Tests.Domain;

/// <summary>The checks a name passes before it reaches a path or a body.</summary>
public sealed class GandiDomainNameTests
{
    /// <summary>Valid names are lower cased, lose a trailing dot, and unicode becomes punycode.</summary>
    /// <param name="input">The name.</param>
    /// <param name="expected">The normalized name.</param>
    [Theory]
    [InlineData("Example.COM.", "example.com")]
    [InlineData(" sub.example.co.uk ", "sub.example.co.uk")]
    [InlineData("bücher.example", "xn--bcher-kva.example")]
    public void TryNormalizeDomain_Valid_Normalizes(string input, string expected)
    {
        GandiDomainName.TryNormalizeDomain(input, out var normalized).Should().BeTrue();
        normalized.Should().Be(expected);
    }

    /// <summary>Names that could change a path, or are not names, are refused.</summary>
    /// <param name="input">The name.</param>
    [Theory]
    [InlineData("")]
    [InlineData("com")]
    [InlineData("example.com/../v5")]
    [InlineData("example.com?sharing_id=x")]
    [InlineData("-bad.com")]
    [InlineData("exa mple.com")]
    [InlineData("example..com")]
    public void TryNormalizeDomain_Invalid_IsRefused(string input)
    {
        GandiDomainName.TryNormalizeDomain(input, out var normalized).Should().BeFalse();
        normalized.Should().BeNull();
    }

    /// <summary>The pricing setting is parsed into distinct top level domains.</summary>
    [Fact]
    public void PricingTlds_ParsesDistinctList()
    {
        GandiPricingTlds.TryParse(" .com, net ,COM,co.uk", out var tlds).Should().BeTrue();
        tlds.Should().Equal("com", "net", "co.uk");
    }

    /// <summary>A malformed pricing setting is refused.</summary>
    [Fact]
    public void PricingTlds_Malformed_IsRefused()
    {
        GandiPricingTlds.TryParse("com,ne/t", out _).Should().BeFalse();
    }
}

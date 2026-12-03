using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Registrar;
using Innovayse.Plugins.Gandi.Api.Wire;
using Innovayse.Plugins.Gandi.Domain;

namespace Innovayse.Plugins.Gandi.Tests.Domain;

/// <summary>The conversion between a host DNS record and a LiveDNS value.</summary>
public sealed class GandiDnsValueTests
{
    /// <summary>An MX priority moves into the value.</summary>
    [Fact]
    public void TryToGandi_Mx_PutsPriorityFirst()
    {
        var record = new RegistrarDnsRecord(null, RegistrarDnsRecordType.Mx, "@", "mx.example.net.", 300, 10);

        GandiDnsValue.TryToGandi(record, out var key, out var value).Should().BeTrue();

        key.Should().Be(new GandiRrsetKey("@", "MX"));
        value.Should().Be("10 mx.example.net.");
    }

    /// <summary>A TXT value is quoted and its quotes escaped, and reads back unchanged.</summary>
    [Fact]
    public void Txt_RoundTrips()
    {
        var record = new RegistrarDnsRecord(null, RegistrarDnsRecordType.Txt, "_dmarc", "v=DMARC1; p=\"none\"", 0, null);

        GandiDnsValue.TryToGandi(record, out var key, out var value).Should().BeTrue();
        value.Should().Be("\"v=DMARC1; p=\\\"none\\\"\"");

        var back = GandiDnsValue.FromGandi(new GandiRrset(key!.Name, key.Type, null, [value!])).Single();
        back.Value.Should().Be(record.Value);
        back.Ttl.Should().Be(0);
    }

    /// <summary>Records that LiveDNS would refuse, or that could change a path, are refused.</summary>
    /// <param name="host">The record name.</param>
    /// <param name="value">The value.</param>
    /// <param name="ttl">The time to live.</param>
    [Theory]
    [InlineData("www/../x", "192.0.2.1", 300)]
    [InlineData("www", "192.0.2.1\r\nX: y", 300)]
    [InlineData("www", "192.0.2.1", 299)]
    [InlineData("www", "", 300)]
    public void TryToGandi_Invalid_IsRefused(string host, string value, int ttl)
    {
        var record = new RegistrarDnsRecord(null, RegistrarDnsRecordType.A, host, value, ttl, null);

        GandiDnsValue.TryToGandi(record, out _, out _).Should().BeFalse();
    }

    /// <summary>An MX record without a priority is refused.</summary>
    [Fact]
    public void TryToGandi_MxWithoutPriority_IsRefused()
    {
        var record = new RegistrarDnsRecord(null, RegistrarDnsRecordType.Mx, "@", "mx.example.net.", 300, null);

        GandiDnsValue.TryToGandi(record, out _, out _).Should().BeFalse();
    }
}

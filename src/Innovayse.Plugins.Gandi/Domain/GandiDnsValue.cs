using System.Globalization;
using System.Text;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Registrar;
using Innovayse.Plugins.Gandi.Api.Wire;

namespace Innovayse.Plugins.Gandi.Domain;

/// <summary>
/// Converts between one host DNS record and one value of a LiveDNS record set. LiveDNS keeps the priority of an MX or
/// SRV record at the start of the value and a TXT value in double quotes, as in a zone file.
/// </summary>
internal static class GandiDnsValue
{
    /// <summary>The shortest time to live LiveDNS accepts.</summary>
    public const int MinTtl = 300;

    /// <summary>The longest time to live LiveDNS accepts.</summary>
    public const int MaxTtl = 2592000;

    /// <summary>The longest value accepted.</summary>
    private const int MaxValueLength = 4096;

    /// <summary>The longest record name accepted.</summary>
    private const int MaxNameLength = 253;

    /// <summary>The name of the zone itself.</summary>
    private const string Apex = "@";

    /// <summary>Gives the LiveDNS type name of a host record type.</summary>
    /// <param name="type">The host type.</param>
    /// <returns>The LiveDNS type, or <see langword="null"/> for a type the plugin does not know.</returns>
    public static string? TypeName(RegistrarDnsRecordType type)
    {
        return type switch
        {
            RegistrarDnsRecordType.A => "A",
            RegistrarDnsRecordType.Aaaa => "AAAA",
            RegistrarDnsRecordType.Cname => "CNAME",
            RegistrarDnsRecordType.Mx => "MX",
            RegistrarDnsRecordType.Txt => "TXT",
            RegistrarDnsRecordType.Ns => "NS",
            RegistrarDnsRecordType.Srv => "SRV",
            RegistrarDnsRecordType.Caa => "CAA",
            _ => null,
        };
    }

    /// <summary>Checks a host record and gives the record set it belongs to and the value it adds there.</summary>
    /// <param name="record">The host record.</param>
    /// <param name="key">The record set the record belongs to, or <see langword="null"/> when the record is invalid.</param>
    /// <param name="value">The LiveDNS value, or <see langword="null"/> when the record is invalid.</param>
    /// <returns><see langword="true"/> when the record is valid.</returns>
    public static bool TryToGandi(RegistrarDnsRecord record, out GandiRrsetKey? key, out string? value)
    {
        ArgumentNullException.ThrowIfNull(record);
        key = null;
        value = null;

        var type = TypeName(record.Type);
        var name = NormalizeName(record.Host);
        var raw = record.Value?.Trim();
        if (type is null || name is null || string.IsNullOrEmpty(raw) || raw.Length > MaxValueLength || raw.Any(char.IsControl))
        {
            return false;
        }

        if (record.Ttl != 0 && record.Ttl is < MinTtl or > MaxTtl)
        {
            return false;
        }

        var needsPriority = record.Type is RegistrarDnsRecordType.Mx or RegistrarDnsRecordType.Srv;
        if (needsPriority != record.Priority.HasValue || record.Priority is < 0 or > ushort.MaxValue)
        {
            return false;
        }

        value = record.Type switch
        {
            RegistrarDnsRecordType.Mx or RegistrarDnsRecordType.Srv => $"{record.Priority?.ToString(CultureInfo.InvariantCulture)} {raw}",
            RegistrarDnsRecordType.Txt => Quote(raw),
            _ => raw,
        };
        key = new GandiRrsetKey(name, type);
        return true;
    }

    /// <summary>Gives the time to live to send for a host record: <see langword="null"/> for zero, which keeps Gandi's default.</summary>
    /// <param name="record">The host record.</param>
    /// <returns>The time to live, or <see langword="null"/>.</returns>
    public static int? TtlOf(RegistrarDnsRecord record)
    {
        ArgumentNullException.ThrowIfNull(record);

        return record.Ttl == 0 ? null : record.Ttl;
    }

    /// <summary>Converts a LiveDNS record set into one host record per value.</summary>
    /// <param name="rrset">The record set.</param>
    /// <returns>The host records; empty for a type the host does not model or a value that cannot be read.</returns>
    public static IEnumerable<RegistrarDnsRecord> FromGandi(GandiRrset rrset)
    {
        ArgumentNullException.ThrowIfNull(rrset);

        var type = ParseType(rrset.Type);
        if (type is null || string.IsNullOrEmpty(rrset.Name))
        {
            yield break;
        }

        foreach (var value in rrset.Values ?? [])
        {
            if (TryRead(type.Value, value, out var priority, out var text))
            {
                yield return new RegistrarDnsRecord(null, type.Value, rrset.Name, text, rrset.Ttl ?? 0, priority);
            }
        }
    }

    /// <summary>Normalizes a record name: <c>@</c> or empty is the zone itself, otherwise letters, digits, hyphens, underscores, dots and a leading wildcard.</summary>
    /// <param name="host">The host name relative to the zone.</param>
    /// <returns>The LiveDNS name, or <see langword="null"/> when it is not valid.</returns>
    public static string? NormalizeName(string? host)
    {
        var name = string.IsNullOrWhiteSpace(host) ? Apex : host.Trim().TrimEnd('.').ToLowerInvariant();
        if (name == Apex)
        {
            return Apex;
        }

        if (name.Length > MaxNameLength || name.Split('.').Any(label => label.Length is 0 or > 63))
        {
            return null;
        }

        var body = name.StartsWith("*.", StringComparison.Ordinal) ? name[2..] : name == "*" ? string.Empty : name;
        return body.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_' or '.') ? name : null;
    }

    /// <summary>Reads one LiveDNS value into the host's value and priority.</summary>
    /// <param name="type">The record type.</param>
    /// <param name="value">The LiveDNS value.</param>
    /// <param name="priority">The priority of an MX or SRV value, otherwise <see langword="null"/>.</param>
    /// <param name="text">The value without the priority and quotes.</param>
    /// <returns><see langword="true"/> when the value could be read.</returns>
    private static bool TryRead(RegistrarDnsRecordType type, string? value, out int? priority, out string text)
    {
        priority = null;
        text = value?.Trim() ?? string.Empty;
        if (text.Length == 0)
        {
            return false;
        }

        if (type is RegistrarDnsRecordType.Mx or RegistrarDnsRecordType.Srv)
        {
            var space = text.IndexOf(' ', StringComparison.Ordinal);
            if (space <= 0 || !int.TryParse(text.AsSpan(0, space), NumberStyles.None, CultureInfo.InvariantCulture, out var parsed))
            {
                return false;
            }

            priority = parsed;
            text = text[(space + 1)..].Trim();
            return text.Length > 0;
        }

        if (type == RegistrarDnsRecordType.Txt)
        {
            text = Unquote(text);
        }

        return true;
    }

    /// <summary>Reads a LiveDNS type name.</summary>
    /// <param name="type">The type name.</param>
    /// <returns>The host type, or <see langword="null"/> for one the host does not model.</returns>
    private static RegistrarDnsRecordType? ParseType(string? type)
    {
        return type?.ToUpperInvariant() switch
        {
            "A" => RegistrarDnsRecordType.A,
            "AAAA" => RegistrarDnsRecordType.Aaaa,
            "CNAME" => RegistrarDnsRecordType.Cname,
            "MX" => RegistrarDnsRecordType.Mx,
            "TXT" => RegistrarDnsRecordType.Txt,
            "NS" => RegistrarDnsRecordType.Ns,
            "SRV" => RegistrarDnsRecordType.Srv,
            "CAA" => RegistrarDnsRecordType.Caa,
            _ => null,
        };
    }

    /// <summary>Writes a TXT value as one quoted string, escaping quotes and backslashes; a value already quoted is kept.</summary>
    /// <param name="text">The text.</param>
    /// <returns>The quoted value.</returns>
    private static string Quote(string text)
    {
        if (text.Length >= 2 && text[0] == '"' && text[^1] == '"')
        {
            return text;
        }

        var builder = new StringBuilder(text.Length + 2).Append('"');
        foreach (var c in text)
        {
            if (c is '"' or '\\')
            {
                builder.Append('\\');
            }

            builder.Append(c);
        }

        return builder.Append('"').ToString();
    }

    /// <summary>Reads a TXT value written as one quoted string back to its text; anything else is returned as it is.</summary>
    /// <param name="value">The LiveDNS value.</param>
    /// <returns>The text.</returns>
    private static string Unquote(string value)
    {
        if (value.Length < 2 || value[0] != '"' || value[^1] != '"')
        {
            return value;
        }

        var builder = new StringBuilder(value.Length);
        for (var i = 1; i < value.Length - 1; i++)
        {
            var c = value[i];
            if (c == '"')
            {
                // Several quoted strings in one value: keep the value as Gandi wrote it rather than guess.
                return value;
            }

            if (c == '\\' && i + 1 < value.Length - 1)
            {
                i++;
                c = value[i];
            }

            builder.Append(c);
        }

        return builder.ToString();
    }
}

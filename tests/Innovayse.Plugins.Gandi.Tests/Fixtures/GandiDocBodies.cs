namespace Innovayse.Plugins.Gandi.Tests.Fixtures;

/// <summary>
/// Answer bodies shaped after the Gandi v5 reference documentation (api.gandi.net/docs: Domain, LiveDNS and Email),
/// with example values. Each member names the route it answers.
/// </summary>
public static class GandiDocBodies
{
    /// <summary>GET /v5/domain/check for an available name, priced in euros for one to ten years.</summary>
    public const string CheckAvailable = """
        {"currency":"EUR","grid":"A","products":[{"status":"available","name":"example.com","process":"create","taxes":[{"type":"service","rate":20,"name":"vat"}],"prices":[{"max_duration":10,"duration_unit":"y","min_duration":1,"discount":false,"price_after_taxes":14.4,"price_before_taxes":12.0}]}]}
        """;

    /// <summary>GET /v5/domain/check for a registered name.</summary>
    public const string CheckUnavailable = """
        {"currency":"EUR","grid":"A","products":[{"status":"unavailable","name":"example.com","process":"create","taxes":[],"prices":[]}]}
        """;

    /// <summary>GET /v5/domain/check with the create, renew and transfer processes.</summary>
    public const string CheckPrices = """
        {"currency":"EUR","grid":"A","products":[
          {"status":"available","name":"hostpanel-price-probe-7f3c9a.com","process":"create","taxes":[],"prices":[{"max_duration":10,"duration_unit":"y","min_duration":1,"price_after_taxes":14.4,"price_before_taxes":12.0}]},
          {"status":"available","name":"hostpanel-price-probe-7f3c9a.com","process":"renew","taxes":[],"prices":[{"max_duration":9,"duration_unit":"y","min_duration":1,"price_after_taxes":18.0,"price_before_taxes":15.0}]},
          {"status":"available","name":"hostpanel-price-probe-7f3c9a.com","process":"transfer","taxes":[],"prices":[{"max_duration":1,"duration_unit":"y","min_duration":1,"price_after_taxes":12.0,"price_before_taxes":10.0}]}]}
        """;

    /// <summary>GET /v5/domain/domains/{domain} for a locked domain that renews automatically.</summary>
    public const string DomainInfo = """
        {"fqdn":"example.com","fqdn_unicode":"example.com","tld":"com","authinfo":"Abc-123-secret","status":["clientTransferProhibited"],
         "dates":{"created_at":"2020-01-15T10:00:00Z","registry_created_at":"2020-01-15T10:00:00Z","registry_ends_at":"2027-01-15T10:00:00Z","updated_at":"2026-01-15T10:00:00Z"},
         "autorenew":{"enabled":true,"duration":1},"nameservers":["ns1.gandi.net","ns2.gandi.net"],"services":["gandilivedns"],"sharing_space":{"id":"3fa85f64-5717-4562-b3fc-2c963f66afa6","name":"Example"}}
        """;

    /// <summary>GET /v5/domain/domains/{domain}/nameservers.</summary>
    public const string Nameservers = """["ns1.gandi.net","ns2.gandi.net"]""";

    /// <summary>GET /v5/domain/domains/{domain}/contacts.</summary>
    public const string Contacts = """
        {"owner":{"type":"individual","given":"Ada","family":"Lovelace","email":"ada@example.test","phone":"+33.123456789","streetaddr":"1 Example Street","city":"Paris","zip":"75001","state":"FR-IDF","country":"FR","data_obfuscated":true},
         "admin":{"type":"individual","given":"Ada","family":"Lovelace","email":"ada@example.test","phone":"+33.123456789","streetaddr":"1 Example Street","city":"Paris","zip":"75001","state":"FR-IDF","country":"FR","same_as_owner":true},
         "tech":{"type":"individual","given":"Ada","family":"Lovelace","email":"ada@example.test","phone":"+33.123456789","streetaddr":"1 Example Street","city":"Paris","zip":"75001","state":"FR-IDF","country":"FR","same_as_owner":true},
         "bill":{"type":"individual","given":"Ada","family":"Lovelace","email":"ada@example.test","phone":"+33.123456789","streetaddr":"1 Example Street","city":"Paris","zip":"75001","state":"FR-IDF","country":"FR","same_as_owner":true}}
        """;

    /// <summary>GET /v5/domain/domains/{domain}/createstatus while the registration runs.</summary>
    public const string CreateStatusRunning = """{"step":"RUN","step_nb":3}""";

    /// <summary>GET /v5/domain/domains/{domain}/livedns for a domain on LiveDNS.</summary>
    public const string LiveDnsOn = """{"current":"livedns","nameservers":["ns-1.gandi.net","ns-2.gandi.net"],"dnssec_available":true,"livednssec_available":true}""";

    /// <summary>GET /v5/domain/domains/{domain}/livedns for a domain on other nameservers.</summary>
    public const string LiveDnsOff = """{"current":"other","nameservers":["ns1.example.net","ns2.example.net"]}""";

    /// <summary>GET /v5/livedns/domains/{fqdn}/records.</summary>
    public const string Records = """
        [{"rrset_name":"@","rrset_type":"A","rrset_ttl":10800,"rrset_values":["192.0.2.1"],"rrset_href":"https://api.gandi.net/v5/livedns/domains/example.com/records/%40/A"},
         {"rrset_name":"@","rrset_type":"MX","rrset_ttl":10800,"rrset_values":["10 mx1.example.net.","50 mx2.example.net."],"rrset_href":"https://api.gandi.net/v5/livedns/domains/example.com/records/%40/MX"},
         {"rrset_name":"@","rrset_type":"TXT","rrset_ttl":10800,"rrset_values":["\"v=spf1 include:_mailcust.gandi.net ?all\""],"rrset_href":"https://api.gandi.net/v5/livedns/domains/example.com/records/%40/TXT"},
         {"rrset_name":"@","rrset_type":"SOA","rrset_ttl":10800,"rrset_values":["ns1.gandi.net. hostmaster.gandi.net. 1 10800 3600 604800 10800"],"rrset_href":"https://api.gandi.net/v5/livedns/domains/example.com/records/%40/SOA"}]
        """;

    /// <summary>GET /v5/livedns/domains/{fqdn}/records/www/A.</summary>
    public const string RrsetWww = """{"rrset_name":"www","rrset_type":"A","rrset_ttl":10800,"rrset_values":["192.0.2.1"],"rrset_href":"https://api.gandi.net/v5/livedns/domains/example.com/records/www/A"}""";

    /// <summary>GET /v5/email/forwards/{domain}.</summary>
    public const string Forwards = """[{"source":"info","destinations":["owner@example.net"],"href":"https://api.gandi.net/v5/email/forwards/example.com/info"}]""";

    /// <summary>The confirmation body of an accepted change (202 or 201).</summary>
    public const string Confirmation = """{"message":"Confirmation message."}""";

    /// <summary>The error body of a 403.</summary>
    public const string Forbidden = """{"cause":"Forbidden","code":403,"message":"Access was denied to this resource.","object":"HTTPForbidden"}""";

    /// <summary>The error body of a 400 with a vendor message that must never reach a result.</summary>
    public const string BadRequest = """{"cause":"Bad Request","code":400,"message":"Contact ada@example.test is invalid","object":"HTTPBadRequest","status":"error","errors":[{"location":"body","name":"owner","description":"invalid"}]}""";

    /// <summary>The error body of a 404.</summary>
    public const string NotFound = """{"cause":"Not Found","code":404,"message":"The resource could not be found.","object":"HTTPNotFound"}""";
}

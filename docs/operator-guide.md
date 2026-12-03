# Gandi registrar plugin: operator guide

The Gandi plugin lets the panel register, transfer and renew domains at [Gandi](https://www.gandi.net), and manage
their nameservers, registrar lock, authorization (EPP) code, contacts, LiveDNS records and e-mail forwards through the
Gandi v5 REST API.

> **Test status:** this version has **not** been tested against the Gandi sandbox (`api.sandbox.gandi.net`) or the
> live API. It was written from the Gandi v5 reference documentation and covered by unit tests that replay answers
> shaped after that documentation. Run the checklist at the end of this page in the sandbox before you enable it for
> real orders.

## Before you start

1. Create a **personal access token** (PAT) in the Gandi admin (Organization > Sharing > Personal Access Tokens).
   Give it the *Domains* permissions (see and renew, manage technical configuration, register), *LiveDNS* and,
   for e-mail forwarding, *Email*. Limit it to the organization that owns your domains and set an expiry you track.
2. Make sure that organization has prepaid funds or a payment method: Gandi charges registrations, transfers and
   renewals to it.
3. For testing, create a separate token in the sandbox admin (`admin.sandbox.gandi.net`). A live token does not work
   in the sandbox and the other way round.

## Settings

| Setting | Required | What it does |
|---|---|---|
| Personal access token | Yes | Sent as `Authorization: Bearer <token>`. Stored as a secret (encrypted by the host), never shown again, never logged. |
| Organization (sharing id) | No | The UUID of the Gandi organization. Sent as `sharing_id` on the domain list, availability checks and purchases, so the right organization is filtered and charged. A value that is not a UUID makes every call refuse. |
| Use the Gandi sandbox | No | Calls `https://api.sandbox.gandi.net/` instead of `https://api.gandi.net/`. |
| Top level domains to price | No | Comma separated, at most 50 (default `com,net,org`). Each costs one request when prices are read. Empty means prices are not read. |

The plugin never sends the token anywhere but the two Gandi hosts above; it ignores any API address setting.

## What the plugin does

| Operation | Gandi route | Notes |
|---|---|---|
| Availability | `GET /v5/domain/check` | `error_timeout`/`error_unknown` from the registry are retried, never reported as available. |
| TLD prices | `GET /v5/domain/check` with `processes=create,renew,transfer` | Gandi prices a name, so a fixed probe name is priced per TLD. Prices are before taxes, per year, multiplied by the years. Launch-period prices are skipped. |
| Register | `POST /v5/domain/domains` | Looked up first (domain, then `createstatus`); a retry never buys twice. Pending until the domain is in the account. |
| Transfer in | `POST /v5/domain/transferin` | Looked up first (domain, `createstatus`, `transferin/{domain}`). Pending until done. |
| Renew | `POST /v5/domain/domains/{domain}/renew` | Skipped when the registry expiry already covers the requested years. |
| Poll an order | `GET` domain, `createstatus`, `transferin` | A registration whose step is `ERROR` is refused. |
| Nameservers | `GET`/`PUT .../nameservers` | The same list (any order or case) is not rewritten. |
| Registrar lock | `PATCH .../status` (`clientTransferProhibited`) | Read from the domain's status list first. |
| Auto renew | `PATCH .../autorenew` | Read first. |
| EPP code | `authinfo` of `GET /v5/domain/domains/{domain}` | Not supported when Gandi does not return one. |
| Contacts | `GET .../contacts`, `PUT .../contacts/owner`, `PATCH .../contacts` | The owner's name or organization cannot change here (that is a Gandi change of owner) and is refused. |
| WHOIS | domain and contacts of a domain **in the account** | Gandi has no public WHOIS lookup; other domains answer not found. |
| DNS records | LiveDNS `/v5/livedns/domains/{fqdn}/records/{name}/{type}` | Only for domains on LiveDNS; others answer not supported. TTL 300 to 2592000, or 0 for Gandi's default. The TTL is per record set (name and type), so a new TTL applies to every value of the set. |
| DNS management | `GET`/`POST .../livedns` | Switches a domain to LiveDNS. Switching off is done by setting other nameservers. |
| E-mail forwarding | `/v5/email/forwards/{domain}` | Per mailbox. A source is a mailbox name or an address on the same domain. |
| Test connection | `GET /v5/domain/domains?per_page=1` | Reports the number of domains when Gandi sends `Total-Count`. |

Not supported (answered as *not supported*, never an error): cancelling a transfer in, the WHOIS privacy switch after
registration (privacy is sent per contact at registration as `data_obfuscated`), and a domain wide forwarding switch.

## Failing safely

- Gandi documents no idempotency key, and the host does not pass an order reference, so every purchase checks first
  whether the domain is already in the account or already being registered or transferred.
- When Gandi cannot be reached, times out (30 s), answers 429 or 5xx, or redirects, the plugin throws. The host keeps
  the order pending and retries; nothing is reported as registered.
- Results never contain Gandi's own error text, the token or contact details; contacts, codes and the token print as `***`.

## Sandbox checklist

Run each against the sandbox with a sandbox token, and note the result before enabling live mode:

1. Test connection: connected; a wrong token gives *authentication failed*.
2. Availability of a free and a taken `.com`.
3. Register a `.com` for one year; poll until active; repeat the order and confirm no second charge.
4. Read and set nameservers, lock, auto renew, EPP code, contacts.
5. Switch to LiveDNS; add, update and delete an A, MX and TXT record.
6. Add, update and delete an e-mail forward.
7. Renew for one year; repeat with the old expiry and confirm no second charge.
8. Transfer in a domain from another sandbox account.

# Gandi registrar plugin for Hostpanel

A `Registrar` plugin built on the public [`Hostpanel.Sdk`](https://www.nuget.org/packages/Hostpanel.Sdk) 3.19.0. It
implements `IRegistrarOperationsPlugin` plus the optional `IRegistrarWhoisPlugin`, `IRegistrarDnsManagementPlugin`
and `IRegistrarEmailForwardingPlugin`, against the Gandi v5 REST API (Domain, LiveDNS and Email).

Operators: see [docs/operator-guide.md](docs/operator-guide.md).

## Layout

| Path | What it holds |
|---|---|
| `src/Innovayse.Plugins.Gandi/GandiRegistrarPlugin.cs` | Entry point: checks credentials and names, hands each call to an operation. |
| `src/.../Api` | HTTP client on the host's `IPanelTransport` (Bearer token, deadlines, bounded reads, final-host check), requests and wire types. |
| `src/.../Domain` | Pure rules: name normalization, contact, DNS value, availability and price mapping. |
| `src/.../Operations` | One class per area: orders, pricing, domain settings, LiveDNS, e-mail forwarding, connection test. |
| `src/.../plugin.json` | Manifest v2: settings with `connectionRole`, capabilities, English texts. |
| `tests/Innovayse.Plugins.Gandi.Tests` | xUnit tests against `StubHttpServer` (real Kestrel on loopback) with bodies shaped after the Gandi docs. |

## API facts and what is not verified

Verified in the Gandi v5 reference (api.gandi.net/docs): the base URL `https://api.gandi.net/v5/`; `Authorization:
Bearer <PAT>`; `sharing_id` query for lists and payments; `GET /domain/check` (statuses and price fields);
`POST /domain/domains`, `GET /domain/domains/{domain}` (dates, `authinfo`, `status`, `autorenew`),
`PATCH .../autorenew`, `GET .../createstatus` (steps, 303 when finished), contacts `GET`/`PATCH` and
`PUT .../contacts/owner`, `GET`/`POST .../livedns`; LiveDNS record routes (POST 201/200/409, PUT 201, DELETE 204,
TTL 300 to 2592000); Email forwards `GET`/`POST`/`PUT`/`DELETE`; error body `{cause, code, message, object}`;
1000 requests per minute.

Taken from the `gandi_v5` client library because the docs page could not be read in full, so **unverified**:
`PUT .../nameservers` with `{nameservers}`, `PATCH .../status` with `{clientTransferProhibited}`,
`POST .../renew` with `{duration}`, `POST /domain/transferin` and `GET /domain/transferin/{domain}`.

Assumptions to confirm in the sandbox:

- The sandbox API host is `api.sandbox.gandi.net` (the docs name it for the sandbox docs; the host was unreachable when checked).
- A 404 means "not in the account" for `GET /domain/domains/{domain}`, `createstatus`, `transferin/{domain}`,
  a LiveDNS record set and the forwards of an unknown domain (the docs list 404 only for a record set).
- 402 means the organization cannot pay (mapped to `InsufficientFunds`); 400/422 are refusals without a usable reason.
- `processes` repeated in the query (`processes=create&processes=renew&processes=transfer`) and a check price being
  per year over `min_duration`..`max_duration`.
- `data_obfuscated` is accepted on contacts of a registration and a transfer.
- An e-mail forward `source` is the mailbox name (`info`), not the full address.
- LiveDNS wants TXT values quoted and MX/SRV values as `priority target`.
- No idempotency key exists, so the look-up-first rule protects retries; a crash between Gandi accepting a
  registration and `createstatus` showing it is the remaining window.

## Host requirement

The plugin needs Hostpanel **0.12.0** or later (`minHostVersion`), the first host release that ships
`Hostpanel.Sdk` 3.19.0 according to the SDK's `PluginSdkHostReleases` table. The SDK is pinned to exactly 3.19.0 in
`Directory.Packages.props`; moving the pin means moving `minHostVersion` with it.

## Settings

Configured on the Integrations page after installing the plugin. The full operator guide is
[docs/operator-guide.md](docs/operator-guide.md).

| Key | Type | Required | Meaning |
|---|---|---|---|
| `accessToken` | secret | yes | A Gandi personal access token with the Domains and LiveDNS permissions (and Email for forwarding). |
| `sharingId` | text | no | The id of the Gandi organization that owns the domains and pays for orders. |
| `testMode` | boolean | no | Calls `api.sandbox.gandi.net` instead of the live API; default off. |
| `pricingTlds` | text | no | Comma separated top level domains (at most 50) whose prices are read; default `com,net,org`. |

## Testing status

Tested against vendor test environment: not yet.

The unit tests run the plugin against a local stub of the Gandi API. Before the first live use, run through the
assumptions listed above and in the operator guide on a Gandi test account.

## Brand assets

The Gandi name and logo belong to Gandi SAS and are used here only to identify the service this plugin connects to; they
are not licensed under this repository's license. The logo in the cover and the screenshots is `logo-gandi-black.png`,
unaltered, from the logo package on Gandi's press kit page (`https://news.gandi.net/fr/presskit/`, package
`https://news.gandi.net/wp-content/uploads/2020/02/logo-gandi-png.zip`). The plugin icon,
`src/Innovayse.Plugins.Gandi/assets/icon.png`, is the official 192 pixel Gandi app icon published by Gandi on that same
site (`https://news.gandi.net/wp-content/uploads/2021/06/cropped-gandi-favicon-192.9d8e7b4c4306-192x192.png`), unaltered.
The design sources in `design/` embed the logo file byte for byte, and the cover and the screenshots in `screenshots/` are
rendered from them at 1600 by 1000. `BrandAssetsTests` pins the files by SHA-256.

## Development

Rules for changing this repository are in [rules/](rules/README.md). Build and test in a container with the
repository's `.editorconfig`; warnings are errors:

```bash
dotnet build -p:NuGetAudit=false
dotnet test --no-build
```

CI (`.github/workflows/ci.yml`) builds, tests and stages the unsigned package on every pull request. Releases are made
only by a maintainer by pushing a `vX.Y.Z` tag: `.github/workflows/release.yml` builds, tests, packs, signs the package
with the `PLUGIN_SIGNING_KEY` secret of the protected `release` environment, attaches the zip to the GitHub release
and uploads it to the marketplace, as described in [rules/plugin.md](rules/plugin.md).

License: proprietary, all rights reserved by Innovayse (see `LICENSE`).

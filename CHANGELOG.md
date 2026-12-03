# Changelog

All notable changes to this plugin are documented here. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/) and the plugin follows
[Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [1.0.0]

The first release; the version in `plugin.json` and the project is 1.0.0, and the release tag is `v1.0.0`.

### Added

- Gandi registrar plugin published by Innovayse: register, transfer and renew through the Gandi v5 API, with
  nameservers, lock, contacts, LiveDNS records, e-mail forwarding and WHOIS.
- Built on `Hostpanel.Sdk` 3.19.0, manifest version 2, for host 0.12.0 or later. Not yet tested against the vendor's test environment.
- Phone numbers are sent from the structured `RegistrarContact.PhoneNumber` as `+CC.NNN`; the state is sent as an ISO 3166-2 code.

# Hostpanel CWP plugin

[Hostpanel](https://github.com/innovayse/hostpanel) |
[Documentation](https://hostpanel.innovayse.com/docs/)

Owned and published by Innovayse. Hosting account provisioning on servers that run [Control Web Panel](https://control-webpanel.com) (CWP), for [Hostpanel](https://github.com/innovayse/hostpanel), as an installable provisioning plugin. It is built only against the published [`Hostpanel.Sdk`](https://www.nuget.org/packages/Hostpanel.Sdk) package (pinned to 3.7.0) and does not reference the host.

## What it does

The plugin implements `IProvisioningPanelPlugin` and serves the server module `cwp7`. One plugin serves every server of that type: the host hands each call the server's address and credentials, and every request goes out through the host's `IPanelTransport`, so the host's address guard, timeouts and no retry rule apply.

| Operation | How |
|---|---|
| Create | Adds the account on `/v1/account` with the client's own email address and the server's IP address. A create without either is refused with the reason `Other` before the panel is called. The process and open file limits come from the settings below. The user name is the reference. A panel that refuses a repeat is asked about the account, and an account that is already there is answered as already applied with its domain. |
| Suspend, unsuspend | Act on `/v1/account`. A refusal is settled by reading the account: one already in the wanted state is a success. |
| Terminate | Deletes the account, sending only the user name. An account that is already gone is answered as already applied, never as not found. |
| Change package, change password | Call `/v1/changepack` and `/v1/changepass`. An account the panel does not hold is answered as not found. A refused package change is read against the package the panel reports for the account (the `package` member of `/v1/accountdetail`): an account already on the package is answered as already applied. That member name is the one the create call uses and has not been confirmed against a live server. When the panel sends no package, the refusal stands as a refusal with the reason `Other`. |
| Single sign on | Asks `/v1/user_session` and hands over the address only when the entry is exactly the asked account and the address is `https`, has no user information and is on the server's own host name or address. |
| Test connection | Lists the hosting packages on `/v1/packages`. Connected, authentication failed (the panel refused the call), not configured (no key saved) or unreachable (no answer, or an answer that is not the panel's API). The panel has no version call, so a connected test reports no version; it reports the number of accounts from the account list. The panel refuses a wrong key and an address that is not allowed for the key in the same way, and the plugin does not read the panel's sentence to tell them apart, so both are reported as authentication failed. The server id is logged when the panel refuses. |
| Usage | Reads `account_info` of `/v1/accountdetail`: disk and bandwidth used and the limits, which the panel reports in megabytes. A limit of zero or a word such as unlimited is reported as no limit. An account the panel does not hold is answered as not found. |
| Account listing | Reads the `list` action of `/v1/account`, which answers every account the key can see, and hands the host 50 at a time. The cursor is the position in that list, so an account made between two pages can shift the next one. |

The usage and list shapes follow the panel's published API documentation and have not been run against a live server.

A refusal, a missing account and an unsupported operation are outcomes. The plugin throws only when it does not know what happened: the server could not be reached, the answer was empty or was not the panel's JSON, or a refusal could not be checked against the account. The panel's own sentence, the API key and passwords never appear in a result or a log line.

## Install

1. Download `cwp-<version>.zip` and its `.sha256` file from the plugin page on the plugin marketplace or from the GitHub release. Check the download: `sha256sum -c cwp-<version>.zip.sha256`.
2. Make the server trust the signing key published with the release. Add the public key under `PluginSigning:OperatorKeys`, then restart.
3. In the admin panel open **Plugins**, upload the zip, then restart the server from the banner.
4. Open **Integrations**, find Control Web Panel and enable it. Add servers of the CWP7 module: the server's access hash is the panel's API key (a server moved from the legacy CentOS Web Panel module may hold it as the API token, which is used when no access hash is saved), and its port (default 2304) and SSL switch decide the API address.

### Changes from the built in provider

Operators and the host change in these ways when a server moves from the provider built into the host to this plugin:

* **Contact address.** A new account gets the client's own email address as its contact address. The built in provider sent `{username}@{domain}`. A client without an email address cannot be provisioned.
* **Delete and package change.** Neither call sends an email address. The current CWP API documentation lists only `user` for a delete and `user` and `package` for a package change, and the host's terminate and package change contexts carry no client email, so none is invented. If an older CWP version answers "You must indicate an email" on these calls, the contract needs the client's email in those contexts, which is a change for the SDK. This has not been checked against a live panel.
* **Server address.** The account is bound to the server's IP address. A server saved with only a host name is refused on a create, where the built in provider sent the host name.
* **API port.** The host wide `Cwp7ApiPort` option is gone. The port is on the server card, and a server with none saved uses 2304. Operators who changed the option must put the port on each server.
* **Scheme.** The API address is `https` or `http` according to the server's SSL switch. The built in provider always used `https`.
* **Refusals.** A refusal is no longer an exception. It is a `PanelRefusalReason`, and the plugin settles it by reading the account, so a repeat of a create, suspend, unsuspend, terminate or package change after a lost answer is a success. Only the reason `Other` is reported, because the panel does not say why it refused. A page that is not the panel's JSON, an error status, or a refusal whose account lookup cannot be read throws, and the host retries.
* **Sign-in page port.** The host wide `Cwp7UserPanelPort` option is the plugin setting `user_panel_port` below.
* **Credentials.** The built in provider's `GetCredentials` is gone: the contract has no such operation. The host keeps the user name as the reference and shows the sign-in page address that create returns as `ControlPanelUrl`. The password is never read back, as before.
* **Connection test.** It reports the number of accounts from the account list. The built in test reported the number of packages as the account count, which was not one.

### Settings

| Key | Type | Required | Meaning |
|---|---|---|---|
| `user_panel_port` | number | no | The port of the panel's sign-in page for account owners, shown to clients as the panel address. Defaults to 2083. |
| `process_limit` | number | no | The most processes a new account may run at once. Defaults to 40. |
| `open_file_limit` | number | no | The most files a new account may hold open at once. Defaults to 150. |

## Host version

`minHostVersion` in `plugin.json` is `0.4.0`, the value the other Hostpanel plugins carry. It must be raised to the first host version that loads panel plugins (`IProvisioningPanelPlugin`, `IPanelTransport` and `serverModules`) once there is one. The host does not load them yet, so this plugin does nothing on a host today.

## Develop

Needs the .NET 8 SDK and nothing else: no Hostpanel checkout, no running host and no panel. The panel is replaced by an in-process HTTP handler behind the transport in the tests.

```bash
dotnet build -c Release
dotnet test -c Release --no-build
```

Layout:

```text
src/Innovayse.Hostpanel.Plugins.Cwp/         the plugin project: Domain, Application, Infrastructure
tests/Innovayse.Hostpanel.Plugins.Cwp.Tests/ tests that mirror the layers, plus the SDK contract checks and the architecture test
plugin.json                                  manifest version 2
assets/icon.svg                              the plugin icon named by "icon" in plugin.json (plain SVG, no script or external reference)
screenshots/                                 the cover and the screenshots the marketplace shows (WebP, at most 2 MiB each), shipped in the package
design/                                      the editable SVG sources of the images (not packaged)
scripts/package.sh                           stages the folder that is signed and zipped
rules/                                       the house rules, read them before a change
.github/workflows/                           ci.yml and release.yml
```

Dependencies point inward only: Infrastructure uses Application and Domain, Application uses Domain. See [CONTRIBUTING.md](CONTRIBUTING.md) and [rules/README.md](rules/README.md).

## Signing and release

1. Bump `version` in `plugin.json` and `Version` in `src/Innovayse.Hostpanel.Plugins.Cwp/Innovayse.Hostpanel.Plugins.Cwp.csproj` (a test fails when they differ) and add a `CHANGELOG.md` section headed `## [X.Y.Z]` with at least 10 characters of notes: the file ships inside the package and the release stops without it.
2. Merge, then push a tag `v<version>` that equals the manifest version.
3. `release.yml` builds and tests without any secret, then a second job in the protected `release` environment signs the staged folder (the plugin assembly, `plugin.json`, `CHANGELOG.md`, `assets/icon.svg`, `screenshots/` and `LICENSE` only) and attaches the signed zip and its checksum to a GitHub release. A third job uploads that signed zip to the plugin marketplace.

The signing tool is checked out from the public Hostpanel repository at the commit held in the repository variable `HOSTPANEL_SIGNER_REF`, so the format a package is signed in is the code the host verifies it with.

One-time repository setup, by name only:

* An environment named `release`, restricted to the `v*` tags, with a required reviewer.
* The environment secrets `PLUGIN_SIGNING_KEY` and `PLUGIN_SIGNING_KEY_ID`, and the repository variable `HOSTPANEL_SIGNER_REF`.
* The environment secret `HOSTPANEL_PLUGINS_API_KEY` and the variable `HOSTPANEL_PLUGINS_API_URL`, an `innovayse.com` https origin. The plugin id `cwp` must be reserved under the official publisher first.

## Licence

`AGPL-3.0`, the GNU Affero General Public License version 3, the same identifier as the `license` member of `plugin.json` and as the other Hostpanel plugins; the code continues Hostpanel's. See [LICENSE](LICENSE) and [NOTICE](NOTICE).

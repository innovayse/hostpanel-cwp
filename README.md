# Hostpanel CWP plugin

[Hostpanel](https://github.com/innovayse/hostpanel) |
[Documentation](https://hostpanel.innovayse.com/docs/)

Owned and published by Innovayse. Hosting account provisioning on servers that run [Control Web Panel](https://control-webpanel.com) (CWP), for [Hostpanel](https://github.com/innovayse/hostpanel), as an installable provisioning plugin. It is built only against the published [`Hostpanel.Sdk`](https://www.nuget.org/packages/Hostpanel.Sdk) package (pinned to 3.5.0) and does not reference the host.

## What it does

The plugin implements `IProvisioningPanelPlugin` and serves the server module `cwp7`. One plugin serves every server of that type: the host hands each call the server's address and credentials, and every request goes out through the host's `IPanelTransport`, so the host's address guard, timeouts and no retry rule apply.

| Operation | How |
|---|---|
| Create | Adds the account on `/v1/account`. The user name is the reference. A panel that refuses a repeat is asked about the account, and an account that is already there is answered as already applied with its domain. |
| Suspend, unsuspend | Act on `/v1/account`. A refusal is settled by reading the account: one already in the wanted state is a success. |
| Terminate | Deletes the account. An account that is already gone is answered as already applied, never as not found. |
| Change package, change password | Call `/v1/changepack` and `/v1/changepass`. An account the panel does not hold is answered as not found. |
| Single sign on | Asks `/v1/user_session` and hands over the address only when the entry is exactly the asked account. |
| Test connection | Lists the hosting packages on `/v1/packages`. Connected, authentication failed (the panel refused the key), not configured (no key saved) or unreachable (no answer, or an answer that is not the panel's API). The panel has no version call, so a connected test reports no version and no account count. |
| Usage, account listing | Not supported: the panel's API reports no usage figures and does not enable an account list. |

A refusal, a missing account and an unsupported operation are outcomes. The plugin throws only when it does not know what happened: the server could not be reached, the answer was empty or was not the panel's JSON, or a refusal could not be checked against the account. The panel's own sentence, the API key and passwords never appear in a result or a log line.

## Install

1. Download `cwp-<version>.zip` and its `.sha256` file from the plugin page on the plugin marketplace or from the GitHub release. Check the download: `sha256sum -c cwp-<version>.zip.sha256`.
2. Make the server trust the signing key published with the release. Add the public key under `PluginSigning:OperatorKeys`, then restart.
3. In the admin panel open **Plugins**, upload the zip, then restart the server from the banner.
4. Open **Integrations**, find Control Web Panel and enable it. Add servers of the CWP7 module: the server's access hash is the panel's API key, and its port (default 2304) and SSL switch decide the API address.

### Settings

| Key | Type | Required | Meaning |
|---|---|---|---|
| `user_panel_port` | number | no | The port of the panel's sign-in page for account owners, shown to clients as the panel address. Defaults to 2083. |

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

GNU Affero General Public License v3.0 or later, the same as Hostpanel, whose code this plugin continues. See [LICENSE](LICENSE) and [NOTICE](NOTICE).

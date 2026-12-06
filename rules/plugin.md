# Plugin rules

This repository is one Hostpanel plugin, built as an independent package against the published SDK. It is owned and published by Innovayse and licensed under the AGPL, like the host whose code it continues.

## Contract

- The plugin compiles only against the published `Hostpanel.Sdk` NuGet package, pinned to one exact version in `Directory.Packages.props`. No project reference, no submodule, no private feed. A new SDK version is a deliberate change of that one line.
- `nuget.config` lists nuget.org as the only active source; a commented `local` line is the only other thing it may carry, for trying an unreleased SDK build, and is never committed enabled.
- `plugin.json` is manifest version 2: `id`, `name`, `version`, `author` (Innovayse), `license` (it must agree with the `LICENSE` file), `description`, `type`, `entryPoint`, `sdkVersion`, `capabilities`, `serverModules`, typed `settings` and `locales` for en, ru and hy. The `entryPoint` is the full name of the class in `Application/` that the host builds.
- The plugin implements `IProvisioningPanelPlugin`, lists the capability `provisioningPanel` and the server modules it serves. It reaches its panel only through the `IPanelTransport` the host hands it: it never creates an `HttpClient`, a handler or a socket.
- An operation answers an outcome for a refusal, a missing account and an operation the panel does not have. It throws only when it does not know what happened. A repeat of an operation ends in the same state as the first call and answers a success. `ProvisioningContract` checks these promises in the tests.
- The host builds the plugin from its configuration. Settings arrive as `integration:<id>:<key>`. The plugin never reads files, environment variables or another configuration source.
- The plugin never references a host assembly. A package must not carry an assembly the host already provides (the SDK, `System.*`, `Microsoft.*`, or anything named like a host assembly): the host refuses it, and a second copy of the SDK would give the process two different plugin contracts.

## Layers

```text
src/Innovayse.Hostpanel.Plugins.<Name>/
  Domain/            pure panel rules and values: addresses, accounts, lookups, verdicts
    Enums/
  Application/       the entry point and the operations, and the ports
    Interfaces/      ICwpApi and other ports
  Infrastructure/    the client implementing the port, readers of the panel's replies, wire shapes, configuration keys
    Configuration/
    Enums/
    Json/
    Wire/
```

- Dependencies point inward only: Infrastructure uses Application and Domain, Application uses Domain, Domain uses neither.
- Domain has no HTTP, no JSON and no configuration.
- The entry point is the one Application type that names an Infrastructure type, to compose the client. The architecture test pins this.
- Every call to the panel goes through a port.

## Secrets and errors

- A credential is never logged, never put in an exception message, never returned to the host and never present in a fixture that could work.
- The panel's own sentence is never returned: it can carry a user name, a domain or an address. A refusal is a `PanelRefusalReason`. The one sentence that is logged is the panel's answer to a refused API key (HTTP 401 or 403, or an error reply about the key), shortened to a line of at most 120 characters with the key masked in every form (`CwpSecretMask`, an Infrastructure type), because it is what tells an operator the key was refused. A refused key is answered with `PanelRefusalReason.AccessDenied`. The same shortened and masked sentence is logged when the panel issues no sign-in session for an account, because it is what tells an operator why the Open panel button failed (a missing account, a key without the Autologin permission); that answer is still a `PanelRefusalReason` or not found, never the sentence.
- An exception message is a fixed phrase. It carries no panel text, request body or address.

- `minHostVersion` is the first host release that ships the pinned SDK (SDK 3.19.0 is first shipped by host 0.12.0); it is a host version, never an SDK version. `sdkPackageVersion` names the pinned package (3.19.0) and equals the pin in `Directory.Packages.props`.

## The package

A package is a folder with exactly these entries: the plugin assembly, `plugin.json`, `CHANGELOG.md` (the marketplace reads the release notes of the version from it), `screenshots/` (the images the marketplace shows), `agent/` (the SSH key agent profile and helpers that `sshAgentProfile` names), `assets/icon.png` (the icon `plugin.json` names, the official PNG mark of the vendor, at most 256 KiB) and `LICENSE`. `scripts/package.sh <folder>` stages it from a Release build. Never copy the whole build output.

## The SSH key agent profile

- `plugin.json` names the profile with `sshAgentProfile` (`cwp`). Only a plugin that lists `provisioningPanel` may, and `generic-linux` is the host's own and is never named.
- The package carries the profile at `agent/profile.conf` and one file per helper directly in `agent/helpers`. The profile sets only keys the agent defines, has `provider` equal to the profile id, leaves `binding` empty and keeps `account_check_command` and `helper_dir` in the agent's standard libexec directory. `AgentPackageTests` runs the host's `PluginAgentPackageChecker` over these files.
- Helpers are shell scripts for Linux: LF line endings (`.gitattributes` pins them) and the executable bit, which `scripts/package.sh` keeps with `cp -p`. A helper reads no setting of the plugin, and `HP_ROOT` is a test seam only.
- A change to a helper comes with a test case in `tests/agent/test-helpers.sh` (bash, no other language), which runs the real helper against a stand-in server tree with fake tools.

## Signing

- An uploaded package carries a detached Ed25519 signature, `plugin.sig` at its root. The host checks it before any assembly of the plugin is loaded. An unsigned package, a malformed signature, an unknown key id and a changed file are each refused with their own error.
- The signature is produced by the signing tool of the Hostpanel repository, so the format is the code the host verifies with.
- Operators trust a key by adding its id and public key under `PluginSigning:OperatorKeys`. Release notes carry the key id and the public key.
- The private key lives only in the protected `release` environment of this repository as the secret `PLUGIN_SIGNING_KEY`, with its id in `PLUGIN_SIGNING_KEY_ID`. It is never committed, never written inside a git working tree, and removed from the runner as soon as the signature exists.
- The signing tool comes from the Hostpanel repository at the commit named by the repository variable `HOSTPANEL_SIGNER_REF`. It is a variable with no default, so a release never signs with a tool nobody pinned.

## Release

1. Bump `version` in `plugin.json` and `Version` in the project (a test fails when they differ), and add a `CHANGELOG.md` section headed `## [X.Y.Z]` with at least 10 characters of notes: the file ships inside the package and the release stops without it.
2. Merge, then push the tag `v<version>`.
3. `release.yml` builds, tests, stages the package, signs it in the `release` environment and attaches the signed zip and its checksum to a GitHub release.

## Public repository hygiene

Issues, pull requests, commits and code describe this plugin and its panel only. Do not name servers, deployments or other products.

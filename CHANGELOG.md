# Changelog

All notable changes to this plugin are documented here. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/) and the plugin follows
[Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

## [1.0.0]

First release as a separate plugin, moved out of the Hostpanel host.

### Added

- Control Web Panel provisioning through `IProvisioningPanelPlugin` of `Hostpanel.Sdk` 3.5.0, for the server module `cwp7`: create, suspend, unsuspend, terminate, change package, change password, single sign on and the connection test. Usage and account listing answer not supported.
- Every request goes out through the host's `IPanelTransport`. A refusal is settled by asking the panel about the account, so a repeated create, suspend, unsuspend or terminate after a lost answer is a success.
- The optional setting `user_panel_port` for the port of the sign-in page shown to clients, with English, Russian and Armenian texts.
- Tests against an in-process stand-in panel, including the SDK's `ProvisioningContract` checks, and an architecture test for the layers.
- Marketplace listing: tags in `plugin.json`, a cover and three screenshots in `screenshots/`, shipped in the package. The editable sources are in `design/`. `PluginListingTests` pins the tags and the images.
- A signed release workflow with the key held in a protected environment.

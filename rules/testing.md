# Testing

Tests come with the code, in the same change.

## One test project

`tests/Innovayse.Hostpanel.Plugins.Cwp.Tests` uses xUnit and FluentAssertions. Its folders mirror the source layers:

| Folder | What it covers |
|---|---|
| `Domain/` | addresses, secret printing and the account defaults, as pure functions |
| `Application/` | the account operations, the connection test and the SDK contract checks, against the real Infrastructure code and a stand-in panel |
| `Infrastructure/` | the readers of the panel's replies and the wire spelling of its API |
| `Architecture/` | the layer rule, below |
| `Fixtures/` | the stand-in panel, the transport, the harness and the invented samples, documented like any other code |

`PluginManifestTests`, `PluginListingTests`, `ReleaseMetadataTests`, `OwnershipTests` and `AgentPackageTests` stay at the root of the test project.

The agent helpers in `agent/helpers` are tested outside the .NET project, in `tests/agent` (Python `unittest`): each helper runs as a process against a stand-in server tree in a temporary directory, with fake `apachectl`, `php-fpm`, `mysql` and the like, and the tests read its exit code and its `RESULT` line.

## No network, no host, no mocks of our own code

- The panel is replaced by an in-process HTTP handler behind the SDK's `IPanelTransport`. A test never calls a real panel and never needs real credentials.
- Do not mock our own types. Use the real plugin and the real client with a fake for the outside edge (the HTTP transport).
- Fixtures contain invented servers, users and keys that cannot work anywhere.

## Tests every change keeps green

- The manifest tests: `plugin.json` parses, its version equals the project version, its entry point implements `IProvisioningPanelPlugin` in the plugin assembly, its capability and server modules agree with the code, its setting keys equal the keys in code.
- The behaviour tests: every operation against a panel that accepts, refuses, does not hold the account and cannot be read, and that a secret or the panel's sentence never appears in a result, a log line or an exception message.
- The contract tests: `ProvisioningContract` from the SDK against a stand-in that behaves as a real panel does, accepting the first call and refusing every repeat.
- The architecture test (`Architecture/LayerDependencyTests`): Domain references neither Application nor Infrastructure; Application references no Infrastructure type except in the entry point, which composes the client; every type lives in a layer.

## Running

Needs the .NET 9 SDK (the tests target net9.0 because `Hostpanel.Sdk.Packaging` does; the plugin stays on net8.0) and Python 3 with bash for the helper tests.

```bash
dotnet test
python3 -m unittest discover -s tests/agent
```

CI runs the same command with warnings as errors.

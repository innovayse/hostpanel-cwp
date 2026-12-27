# Changelog

All notable changes to this plugin are documented here. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/) and the plugin follows
[Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

## [1.5.1]

### Fixed

- Creating an account waits up to 110 seconds for the panel instead of 30. On a server that takes longer than 30 seconds the account was made, but the setup answered that it could not be confirmed and had to be repeated. Needs HostPanel 0.16.2 or later to take effect; an older host still ends the call after 30 seconds.

## [1.5.0]

### Added

- `ensure-website` and `remove-website` accept a companion site beside the account's domain under a shared zone listed in `shared_zones` of `agent.conf` (`intera-stage.sites.example.com` for the domain `intera.sites.example.com`, or the reverse), so the stage site HostPanel names under a shared zone can be made on the account. The key is read only from a root-owned file not writable by group or others; without it the helper behaves as before. Set `shared_zones` on the server and rerun the install command to get the helpers.

## [1.4.10]

### Fixed

- `ensure-website` waits an hour (`TLS_RETRY_AFTER`) after a failed certificate issue for a hostname before it asks acme.sh again; the time is kept as `tls_failed_at` in the registry and cleared once a certificate is issued. Before, every call retried at once, so repeated calls while the DNS record was not yet visible could reach Let's Encrypt's limit on failed validations for the hostname. Rerun the install command on the server to get the fix.

## [1.4.9]

### Fixed

- `ensure-website` asks Let's Encrypt for the certificate (`acme.sh --issue --server letsencrypt`), the CA CWP's AutoSSL uses. Without it acme.sh picks its default CA, ZeroSSL, which needs an account email first, so no certificate was issued. Rerun the install command on the server to get the fix.

## [1.4.8]

### Fixed

- `ensure-website` asks acme.sh for an `ec-384` key (`--keylength ec-384`), where 1.4.7 asked for `ec-256`: current acme.sh refuses `ec-256` without `--force`, so no certificate was ever issued and the new hostname stayed on http. The key is still ECC, so renewal by CWP's acme.sh cron and `acme.sh --remove --ecc` are unchanged. Rerun the install command on the server to get the fix.

## [1.4.7]

### Fixed

- A vhost `ensure-website` writes for a new hostname now listens on the address CWP's vhost of the account's main domain uses (the first `<VirtualHost ADDR:80>` of `/usr/local/apache/conf.d/vhosts/<domain>.conf`, for example `5.189.134.7`), where it used `*:80`. Apache 2.4 never offers a `*:80` vhost a connection on an address that has IP-based vhosts, so CWP's default vhost answered the new hostname with the wrong site. Only an IPv4 address, a bracketed IPv6 address or `*` is taken; anything else, or no main domain vhost, falls back to `*`. A vhost written by an earlier version is rendered again on the next `ensure-website` call.

### Added

- `ensure-website` gets a TLS certificate for a new hostname (never for the main domain, which CWP's AutoSSL covers) from CWP's own acme.sh: `/root/.acme.sh/acme.sh --issue -d <host> -w /usr/local/apache/autossl_tmp/ --home /root/.acme.sh/cwp_certs --keylength ec-256`, installed as CWP installs its certificates (`/etc/pki/tls/certs/<host>.cert`, chain `/etc/pki/tls/certs/<host>.bundle`, key `/etc/pki/tls/private/<host>.key`, root:root 0640) with an Apache graceful as the reload command, so root's acme.sh cron renews it. A managed `<host>.ssl.conf` then serves the same document root, suexec user and PHP handler on `<address>:443` (the address of CWP's `<domain>.ssl.conf`, or the :80 one). It is issued only when no valid certificate covering the hostname (not expiring within 14 days) is installed; a certificate file the helper did not install is never replaced, and a CWP-made ssl vhost is left alone. A failed issue (DNS not propagated yet, a rate limit) never fails the call: the website stays on http and the next `ensure-website` call tries again. The registry notes `tls_created=1`; `remove-website` then removes the ssl vhost, runs `acme.sh --remove -d <host> --ecc` and deletes the certificate, key and chain it installed, never CWP's own. Servers without CWP's acme.sh are left alone. Rerun the install command on the server to get the fix.

## [1.4.6]

### Fixed

- `ensure-website` now adds a DNS record for a new hostname under a zone that CWP serves with its own named (`/var/named/<zone>.db`), as CWP does for a subdomain. Without it a preview hostname such as `preview.<domain>` answered NXDOMAIN, the AI Sites deployer's health check failed and the deploy was rolled back. The record (`<name> 14400 IN A <apex address> ; #hostpanel-ssh-key-agent <hostname>`, plus `AAAA` when the apex has one) is added only when the zone has no record of that name; the SOA serial is raised (`YYYYMMDDnn`), the zone passes `named-checkzone` and only it is reloaded with `rndc reload <zone>`, and a failed check restores everything. `remove-website` removes only the record it added. Servers without named or without a matching zone are left alone. Rerun the install command on the server to get the fix.

## [1.4.5]

### Fixed

- The SSH key agent profile now has a `jail-extras` helper, as the agent's generic Linux profile does. Without it the agent copied no PHP CLI into a customer's Jailkit jail on a CWP server, so a deploy over SSH (for example of an AI-built site) failed with "missing on the hosting account: /opt/alt/php-fpm85/usr/bin/php". The helper lists, read only, the installed deploy tools, every PHP CLI that `php-versions` offers (`/opt/alt/php-fpm<NN>/usr/bin/php`, or `/opt/alt/php<NN>/usr/bin/php`) with its ini, additional ini and extension directories, and the CA bundle in the trust directories the agent passes; the agent copies them into each jail. Rerun the install command on the server to get the helper; the next enrolment fills the jails.

## [1.4.4]

### Fixed

- A vhost `ensure-website` writes for a new hostname (for example a preview subdomain) now puts `SuexecUserGroup` inside `<IfModule mod_suexec.c>`, as CWP's own vhosts do. On a server whose Apache does not load mod_suexec the bare directive failed `apachectl -t`, the change was rolled back and the agent answered `website_failed`. Rerun the install command on the server to get the fix.

## [1.4.3]

### Fixed

- `ensure-website` could not create a php-fpm pool for an account that had none at the requested PHP version: the pool it wrote started with a `#` comment, which php-fpm's ini format rejects, so `php-fpm -t` failed, the change was rolled back and the agent answered `website_failed`. A new pool now starts with a `;` marker. `remove-website` recognises both markers, so it still removes only the pools the helper wrote. Rerun the install command on the server to get the fix.

## [1.4.2]

### Fixed

- `ensure-website` can now serve another document root on an account's main domain. CWP made that vhost and serves `/home/<account>/public_html` from it, and the helper keeps it as it is because CWP renders it again, so a plugin that asked for, for example, `sites/live/current/public` on the main domain was always refused with a conflict (exit code 4). The helper now makes `public_html` a symlink to the requested document root, relative and owned by the account (CWP's vhosts follow links only when the owners match). A `public_html` that holds only what CWP puts in a new account (the default page of its new-account template, an empty `cgi-bin`, AutoSSL tokens under `.well-known/acme-challenge`) is moved to `public_html.hostpanel-bak-<UTC time>`, owner and group kept; anything else in it is the account's own and is a conflict, left untouched. A `public_html` that is already a symlink to the document root is accepted as it is, and one that points elsewhere is a conflict. The vhost itself is never changed beyond the PHP handler.
- For the main domain the helper also creates `<first directory of the document root>/.well-known` (for example `sites/.well-known`), owned by the account, for AutoSSL's HTTP-01 tokens, which it writes under `public_html/.well-known`. A deployer that switches releases under the document root links it into every release (see the README).
- `remove-website` for the main domain turns `public_html` back into a directory, only while it is still the symlink `ensure-website` made: the newest `public_html.hostpanel-bak-*` is renamed back, or an empty `public_html` is made when there was none. The shared `.well-known` directory goes when the helper created it and it is empty.
- `ensure-website` with `link_root` now takes the document root's parent directory as the link point, the symlink a deployer switches (`current` of `sites/live/current/public`, `public` being a real directory in each release), where it took the last component (`public`) and so made `sites/live/current` a real directory, which the deployer's first `mv -T` over `current` could not replace. The helper now creates only the directories above the link point (`sites`, `sites/live`) and never the link point or anything below it, and `link_root` needs a document root of at least two components. A directory or a file at the link point is a conflict (exit code 4) and is left untouched; an empty directory that an earlier version made there (the registry holds the same document root with `link_root`) is removed, and a non-empty one never is. An existing symlink is accepted. The `public_html` symlink of the main domain is unchanged and resolves as soon as the deployer makes `current`; its owner must match the target's owner (`SymLinksIfOwnerMatch`). The shared `.well-known` stays beside the releases (`sites/.well-known`); for a document root of two components with `link_root` it is `.well-known` in the home, since the first directory is then the link point. The same contract holds in the generic Linux profile of the agent: with `link_root` the document root's parent directory is the symlink the deployer switches.

## [1.4.1]

### Fixed

- The SSH key agent's `php-versions` helper now finds the PHP CLI that CWP's PHP-FPM selector installs next to php-fpm (`/opt/alt/php-fpm<NN>/usr/bin/php`). It looked only in the separate alt-php tree (`/opt/alt/php<NN>/usr/bin/php`), which a CWP server without it lacks, so the agent reported no PHP version and plugins that create a website (for example a PHP site builder) were refused although PHP 8.3 and newer were installed. The alt-php tree is still read when the php-fpm tree has no CLI.

## [1.4.0]

### Changed

- The plugin is built against `Hostpanel.Sdk` and `Hostpanel.Sdk.Packaging` 3.19.0 from nuget.org, pinned as `[3.19.0]`, and `plugin.json` names it in `sdkPackageVersion`.
- `minHostVersion` is now `0.12.0`, the first host release that ships SDK 3.19.0. An older host refuses the package at install.

## [1.3.8]

### Fixed

- Terminate no longer ends in an error when the panel deleted the account. The panel runs a delete to the end before it answers, and its answer to a delete is not always one the plugin can read as a verdict (an empty body, text that is not JSON, or JSON without a status). The plugin threw for such an answer, so the host reported a gateway error and kept the service as active although the account was gone. An answer without a verdict is now settled like a refusal: the plugin reads the account, an account that is gone counts as deleted, and an account that is still there is refused with the reason `Other`. The same applies to suspend, unsuspend, package change, password change and create.

### Changed

- An answer without a verdict is logged as a warning with the size of the body and the panel's short sentence, when it sent one (at most 120 characters, on one line, with the key masked). The host hides what a plugin throws, so this is what tells an operator why a call failed.

## [1.3.7]

### Fixed

- A server that holds no account no longer writes a warning to the log. The panel answers the account list call of an empty server with the documented sentence `no records exist`, which the plugin already read as an empty list but still logged as an answer that is not a list. The plugin now recognises that sentence as a normal empty list and logs nothing at warning level for it. The account list reader is the one place that decides what is a list, so the connection test and the account lookups agree.

### Changed

- Only an account list answer the panel does not document (any other sentence, an object, a number or a page in place of the list) is logged as a warning, with the panel's short sentence (at most 120 characters, on one line, with the key masked) and the size of the body, as before.

## [1.3.6]

### Fixed

- A panel that holds no account no longer ends the connection test with an unknown account count, and a lookup on it no longer ends in an exception. A server with no accounts answers the account list call with a sentence, or nothing, where the list belongs. The plugin reads an accepted reply like that as an empty list: the connection test reports zero accounts and a lookup answers that the account is not found. An accepted reply that holds an object, a number or a flag in place of the list, and a body that is not the panel's JSON, still make the operation throw, because nothing can be said about the account from them.
- When the panel answers a call that names a user with "user does not exist", the operation answers that the account was not found, without reading the account list and without an exception. This covers the sign-in link, the usage read, suspend, unsuspend, terminate (an account that is already gone counts as terminated), the package change and the password change. The Open panel button for a service whose account is not on the panel now shows a refusal that the account was not found, where the host used to answer a gateway error. A refused key keeps its own answer.

### Changed

- Whenever the account list answer is not a list, the plugin logs the panel's short sentence (at most 120 characters, on one line, with the key masked) and the size of the body. The log line of a sign-in link that was not issued for an account the panel holds is unchanged.

## [1.3.5]

### Added

- Optional plugin settings for new accounts, with English, Russian and Armenian texts: `inode_limit` (default 0, no limit), `autossl_on_create` (ask the panel for a free SSL certificate, off by default) and `backup_on_create` (switch backup on, off by default). A switch is sent to the panel only when it is on, and the inode limit is sent as before, so a server with no saved setting behaves as it did.
- Usage reports the domains in use (the entries of the domain list of the account detail) and the addon domain limit (`addons_domains`). A package listing reports the addon domain limit of each package as its domain limit. The SDK usage figures have no FTP field, so FTP is not reported.
- The README has a section on setting up the API key: the permission each operation needs, the IP origin of the key, port 2304 and how the connection test tells these cases apart. The list of assumptions to verify is brought up to date.

### Changed

- The connection test calls the panel's own test call, `/v1/testconex`, instead of the package list. A key that may not list packages is no longer reported as refused, and the account count is still shown when the key may list accounts.
- A sign-in link is asked for with the documented `timer` of one hour. The panel counts the timer in hours and keeps a session for 15 hours when none is sent.
- The sentences the panel documents for an unknown key (`key does not exist`), an address that is not the key's origin (`unauthorized host`) and a disabled key (`Key off`) are read as a refused key, and the sentence of an error is read from `msj`, `result` or `message`, as the documentation allows.

### Fixed

- A sign-in link for an account the panel issued no session for no longer ends in an exception that the host answers with a gateway error. The lookup below settles it: an account the panel does not hold is not found, an account it holds is a refusal with the reason `Other`. The panel's short sentence for the failure, shortened and with the key masked, is now logged, so an operator can see why the Open panel button failed.
- The lookup that settles a repeated create, suspend, unsuspend, terminate or package change, and that answers the login details and the sign-in link, read the account detail call as if it carried the user name, the domain and the suspension flag under `msj`. The documented reply of that call holds the figures of the account under `result` and carries neither the user name nor a state that tells a missing account from an error. The lookup now uses the documented account list, which names the user, the domain, the package and the state, and the account detail call is used for usage only.

## [1.3.4]

### Changed

- The plugin is built against `Hostpanel.Sdk` and `Hostpanel.Sdk.Packaging` 3.16.0. That SDK adds `PluginWebsite.PhpCliPath` and `PluginSshAccess.HostKey`, both values the host builds for the plugins that call its hosting and SSH access APIs. This plugin is a hosting panel plugin that builds neither type, so no behaviour changes: the helpers of its SSH key agent profile already answer `php_cli` from `ensure-website` and the `N.N`, tab, absolute path lines from `php-versions`, which is what the host stores as the PHP CLI path of a website. The host key is the agent's own and CWP has no means of its own to report it, so the plugin leaves it to the host.
- `minHostVersion` stays `0.10.0`. The host ships SDK 3.16.0 from that release.

## [1.3.3]

### Changed

- The minimum host version is now `0.10.0`, the first host that knows the capability `provisioningPanelAccount` and the plugin SSH key agent profile. A host older than that refuses the package at install instead of loading a plugin it only half supports.
- The SSH key agent helpers follow the same contract as the agent's generic Linux profile. `php-versions` prints one line per version, `N.N`, a tab and the absolute path of that version's CLI binary (`/opt/alt/php<NN>/usr/bin/php`), and a version is offered only when both its php-fpm binary and its CLI binary are installed. The `ensure-website` answer carries `php_cli`, the CLI path of the chosen version, whenever a PHP version was asked for.
- With `link_root`, `ensure-website` creates every directory of the document root except the last one and never creates a directory at the link point or under it, also when the link point is a symlink that points nowhere yet. A directory or a file that already exists at the link point is a conflict (exit code 4) and is left untouched, before anything else is changed.

## [1.3.2]

### Changed

- The helpers of the SSH key agent profile carry no wording about how a site is deployed: a symlink switched behind Apache is described by what the helper does for it, as the agent contract names it. The behaviour is unchanged.

### Removed

- An unused constant from the helper tests.

## [1.3.1]

### Fixed

- A panel that refuses the API key, with HTTP 401 or 403 or with an error reply such as "API key required" or "missing api_key", is now told apart from an account state the plugin cannot establish. Every operation and read, the account listing and the account read included, answers the refusal with the reason `AccessDenied` instead of failing with a generic error. It stops at the first call: the panel is not asked about the account again. The connection test and the package listing report the same cause.
- The log line for a refused key carries the panel's short message, cut to 120 characters, so an operator can see why the key was refused, once per refusal. The key is masked in it as written, trimmed, URL encoded and as any run of 8 or more of its characters. Any other panel sentence is still never logged.

## [1.3.0]

### Added

- SSH key agent profile: the package carries `agent/profile.conf` and the seven helpers in `agent/helpers` (account check, website and database create and remove, PHP versions), and `plugin.json` names the profile with `sshAgentProfile` (`cwp`). A host that reads the field gives the SSH key agent on a CWP server this profile and these helpers, so key management, websites and databases of CWP accounts no longer depend on the host's own copy. A host that does not read the field ignores it.
- Account read (`provisioningPanelAccount`): one account of a server, read from the `list` action of `/v1/account` filtered to its user name. An account the list does not hold is answered as not found, and a list the panel refuses as a refusal with the reason `Other`.
- The server address an account is bound to (`ip_address` of the account list) is now reported for an account, in the account read and in the account listing. A blank value, or text that is not an IP address, is left unknown.

### Changed

- The plugin is built against `Hostpanel.Sdk` 3.15.0.

## [1.2.0]

### Added

- Login details (`provisioningPanelLogin`): the user name, the domain, the server's IP address and the sign-in page address of an account. The panel never returns a password, so the details carry none.
- Package listing (`provisioningPanelPackages`): the packages of a server with their disk quota, traffic quota, mailbox limit and database limit, read from the `list` action of `/v1/packages`. A limit of zero is reported as no limit.
- Usage now also reports the mailboxes and databases used and their limits, read from `account_info`.
- A create or a list for a reseller account is refused with the reason `Other` without calling the panel, so a user account is never made in place of a reseller.
- The plugin icon (`assets/icon.png`) and the marketplace cover use the official Control Web Panel logo from control-webpanel.com, unaltered, replacing the drawn icon. The vendor publishes no SVG of the mark, so the icon is a PNG, which the host accepts.

### Fixed

- A package change now uses the account update route with the package name. The package change route takes a package id and refused a name.

### Changed

- The plugin is built against `Hostpanel.Sdk` 3.11.0, and `minHostVersion` is now `0.8.0`, because an older host refuses the two new capabilities.
- The API address and the sign-in page address are built by the SDK from the saved server. A saved host name that is not a host name, or a saved port outside 1 to 65535, is refused with the reason `Other` before anything is sent, for every operation. The connection test reports such a server as not configured.
- A package listing the panel refuses is reported with the reason `AccessDenied`, the same cause the connection test reports as a failed authentication.
- The connection test and the package listing share one call to `/v1/packages`. A reply to it that is not a list now makes the connection test report unreachable.
- A size or count from the panel that is too large to hold is reported as unknown, where it could wrap to a wrong number before.

## [1.1.0]

### Added

- Account listing through the `list` action of `/v1/account`. The host pages through it, 50 accounts at a time, and each account carries its domain, package, state and the sign-in page address.
- Usage: disk and bandwidth figures, in bytes, read from the `account_info` of `/v1/accountdetail`. A limit of zero or a non numeric limit is reported as no limit.
- The connection test reports the number of accounts on the server.
- The settings `process_limit` and `open_file_limit` with the defaults 40 and 150, in English, Russian and Armenian.

### Changed

- A server saved under the legacy CentOS Web Panel module, which keeps its key as the API token and no access key, is served like a CWP7 server: the API key is the access key, or the API token when no access key is saved. The host maps that module to `cwp7`.
- A new account gets the client's own email address as its contact address, not `user@domain`.
- A create is refused with the reason `Other`, without calling the panel, when the client has no email address or the server has no IP address saved. The host name is no longer sent as the server address.
- A delete and a package change no longer send an email address, because the current API documentation lists only the user (and the package) for them and the host's contexts carry no client email. An older panel version that still demands one is noted in the README.
- A malformed account list no longer fails the connection test after the package call succeeded: the test is connected, without a count.

### Removed

- The placeholder addresses `terminated.local` and `change.local`, and the fixed process and open file limits.

## [1.0.1]

### Changed

- Built on `Hostpanel.Sdk` 3.7.0, pinned to `[3.7.0]`.
- Panel requests and answers go through `PluginHttp`: the request has a 30 second deadline, the body is limited to 8 MiB,
  the final host is checked, and a refused or dropped connection, a timeout, an oversized answer or an answer from
  another host is mapped to `HttpRequestException` or `InvalidOperationException` in one place, with a message that
  holds no address.
- The client is created with `IPanelTransport.CreateClient(server)`, so the operator's "accept a self signed
  certificate" setting works for CWP servers.
- The masked key and password print with `SecretMask.Text` instead of a private copy of the mask.

### Added

- Tests with the SDK contract checks `PluginHttpContract.AssertRedirectIsNotFollowedAsync` and
  `PanelTransportContract.AssertSelfSignedIsRefusedByDefaultAsync` and
  `AssertSelfSignedIsAcceptedForTheServerOnlyAsync`.

## [1.0.0]

First release as a separate plugin, moved out of the Hostpanel host.

### Added

- Control Web Panel provisioning through `IProvisioningPanelPlugin` of `Hostpanel.Sdk` 3.5.0, for the server module `cwp7`: create, suspend, unsuspend, terminate, change package, change password, single sign on and the connection test. Usage and account listing answer not supported.
- Every request goes out through the host's `IPanelTransport`. A refusal is settled by asking the panel about the account, so a repeated create, suspend, unsuspend or terminate after a lost answer is a success.
- The optional setting `user_panel_port` for the port of the sign-in page shown to clients, with English, Russian and Armenian texts.
- Tests against an in-process stand-in panel, including the SDK's `ProvisioningContract` checks, and an architecture test for the layers.
- Changes from the built in provider of the host:
  - The contact address of a new account is `{username}@{domain}`, as before. The client's own email address is not sent to the panel.
  - The host wide `Cwp7ApiPort` option is gone. The API port is on the server card, default 2304, so operators must put a changed port on each server.
  - The API address is `https` or `http` by the server's SSL switch.
  - A refusal is a `PanelRefusalReason` (only `Other`), settled by reading the account. A refused package change for an account already on the package is already applied when the panel reports its package. A reply that is not the panel's JSON, an error status, or an unreadable lookup throws.
  - The host wide `Cwp7UserPanelPort` option is the plugin setting `user_panel_port`.
  - `GetCredentials` is gone. The sign-in page address is returned as `ControlPanelUrl`.
  - The connection test reports no account count, and a refusal is reported as authentication failed.
  - A sign-in address is handed over only when it is `https`, has no user information and is on the server's own host.
- Marketplace listing: tags in `plugin.json`, a cover and three screenshots in `screenshots/`, shipped in the package. The editable sources are in `design/`. `PluginListingTests` pins the tags and the images.
- A signed release workflow with the key held in a protected environment.

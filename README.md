# Hostpanel CWP plugin

[Hostpanel](https://github.com/innovayse/hostpanel) |
[Documentation](https://hostpanel.innovayse.com/docs/)

Owned and published by Innovayse. Hosting account provisioning on servers that run [Control Web Panel](https://control-webpanel.com) (CWP), for [Hostpanel](https://github.com/innovayse/hostpanel), as an installable provisioning plugin. It is built only against the published [`Hostpanel.Sdk`](https://www.nuget.org/packages/Hostpanel.Sdk) package (pinned to 3.19.0) and does not reference the host.

## What it does

The plugin implements `IProvisioningPanelPlugin`, `IProvisioningPanelLoginPlugin`, `IProvisioningPanelPackagesPlugin` and `IProvisioningPanelAccountPlugin`, and serves the server module `cwp7`. One plugin serves every server of that type: the host hands each call the server's address and credentials, and every request goes out through the host's `IPanelTransport`, so the host's address guard, timeouts and no retry rule apply.

| Operation | How |
|---|---|
| Create | Adds the account on `/v1/account` with the client's own email address and the server's IP address. A create without either is refused with the reason `Other` before the panel is called. The process, open file and inode limits come from the settings below, and the free SSL and backup switches are sent only when they are on. The user name is the reference. A panel that refuses a repeat is asked about the account, and an account that is already there is answered as already applied with its domain. |
| Suspend, unsuspend | Act on `/v1/account`. A refusal is settled by reading the account: one already in the wanted state is a success. |
| Terminate | Deletes the account, sending only the user name. An account that is already gone is answered as already applied, never as not found. The panel runs a delete to the end before it answers, and an answer that is empty, is not JSON or holds no status is settled like a refusal: the account is read, and one that is gone counts as deleted. |
| Change package, change password | Change package calls `/v1/account` with `action=udp` and `package=<name>`, and change password calls `/v1/changepass`. An account the panel does not hold is answered as not found. A refused package change is read against the package the panel reports for the account (the `package_name` of its entry in the account list): an account already on the package is answered as already applied. When the panel sends no package, the refusal stands as a refusal with the reason `Other`. |
| Single sign on | Asks `/v1/user_session` (`action=list`, `user`, `timer`) with the documented `timer` of one hour (the panel counts it in hours and keeps a session for 15 hours when none is sent) and hands over the address only when the entry is exactly the asked account and the address is `https`, has no user information and is on the server's own host name or address. An error reply (no such account, a key without the Autologin permission) is answered as not found or as a refusal with the reason `Other`, and the panel's short sentence is logged with the key masked. |
| Test connection | Calls the panel's own test call, `/v1/testconex`, which needs no permission on the key. Connected, authentication failed (the panel refused the key), not configured (no key saved) or unreachable (no answer, or an answer that is not the panel's API). The panel has no version call, so a connected test reports no version; it reports the number of accounts from the account list, and leaves the count out when the key may not read that list. The panel refuses a wrong key, a disabled key and an address that is not the origin of the key in the same way, and the plugin does not read the panel's sentence to tell them apart, so all of them are reported as authentication failed. The log line of the refusal carries the panel's short sentence (`key does not exist`, `unauthorized host`, `Key off`), which tells an operator which of them it was (see the API setup section). The server id is logged when the panel refuses. |
| Usage | Reads `account_info` of `/v1/accountdetail`: disk and bandwidth used and the limits, which the panel reports in megabytes, the mailboxes and databases used and their limits (`email_accounts`, `email_accounts_used`, `db_max` and `db_used`), the addon domain limit (`addons_domains`) and the domains in use, which are the entries of the `domains` list of the reply. A limit of zero or a word such as unlimited is reported as no limit. The panel documents no inode figure for an account, and the SDK usage figures have no FTP field, so those are not reported. An account the panel does not hold is answered as not found. |
| Account listing | Reads the `list` action of `/v1/account`, which answers every account the key can see, with the server address of each (`ip_address`), and hands the host 50 at a time. The cursor is the position in that list, so an account made between two pages can shift the next one. |
| Account read | Reads the `list` action of `/v1/account` filtered to the account's user name and answers that account: the user name as its reference, the domain, the state, the package, the sign-in page address and the server address the account is bound to (`ip_address`). An account the list does not hold is answered as not found, and a list the panel refuses as a refusal with the reason `Other`. A server address that is blank or not an IP address is left unknown. |
| Login details | Reads the account from the account list, filtered to its user name, and answers the user name, the domain, the server's IP address and the sign-in page address. The panel never returns a password, so the details carry none: the client signs in with the password the host set. An account the panel does not hold is answered as not found. |
| Package listing | Reads the `list` action of `/v1/packages` and answers each package with its name, disk quota, traffic quota, mailbox limit, database limit and addon domain limit (`addons_domains`). A limit of zero is reported as no limit. The panel documents no inode limit for a package, so that stays unknown. The connection test and the listing share this one call. |
| SSH key agent profile | The package carries the profile the host's SSH key agent uses on a CWP server (`agent/profile.conf`) and the helpers it runs there (`agent/helpers`: the account check, website and database create and remove, the list of PHP versions, and the list of what each jail needs). `plugin.json` names it with `sshAgentProfile`. The files are checked in the tests with `PluginAgentPackageChecker` of `Hostpanel.Sdk.Packaging`, the same code the host checks an upload with, and the helpers run for real against a stand-in server tree in `tests/agent`. A host that does not read `sshAgentProfile` ignores it. |
| Reseller accounts | Refused with the reason `Other`, for a create and for a list, without calling the panel. The plugin serves ordinary accounts only, and a user account is never made in place of a reseller. |

The usage, list and package shapes follow the panel's published API documentation (https://docs.control-webpanel.com, the Developer Guide API articles) and have not been run against a live server. Every field name the plugin reads or sends is checked against those articles.

## CWP API setup

The plugin talks to the panel's REST API on the server's API port. Create the key in the CWP admin panel under **CWP Settings, API Manager**, and give it what follows.

* **Permissions.** Enable only the functions the plugin uses. The test call needs none.

| Plugin operation | Endpoint | Permission of the key in API Manager |
|---|---|---|
| Create, suspend, unsuspend, terminate, change package, account list and read, lookups | `/v1/account` | Account |
| Change password | `/v1/changepass` | Change of password |
| Usage | `/v1/accountdetail` | Account Details |
| Single sign on | `/v1/user_session` | Autologin |
| Package listing | `/v1/packages` | Packages |
| Connection test | `/v1/testconex` | none, any valid key |

* **Ip Origin.** The key accepts calls only from the address entered as its Ip Origin. It must be the address the Hostpanel host calls from: its outgoing public address, or, when the host reaches the panel over a private route, its address on that private network. `ALL` or `%` allows any address and should not be used in production.
* **Owner.** `root` for every server. A reseller key sees only that reseller's accounts and packages, and this plugin does not create reseller accounts.
* **Format Request.** JSON.
* **Port.** The host must reach port 2304 of the server (or the port saved on the server card). Keep it closed to everybody else.
* **Key in Hostpanel.** The key goes into the server's access hash.

How the connection test reports each case:

| Test result | What it means | What the log line says |
|---|---|---|
| Connected | The panel accepted the key from the host's address. The account count is shown when the key may list accounts. | nothing |
| Authentication failed | The panel refused the key. | `key does not exist` for a wrong or deleted key, `unauthorized host` when the host's address is not the Ip Origin of the key, `Key off` for a disabled key, or the HTTP 401 or 403 the panel answered |
| Unreachable | No answer: the address, the port or a firewall is wrong, or the answer was not the panel's API. | the exception type only |
| Not configured | No key is saved on the server, or its host name or port cannot make an address. | nothing |

A key that lacks the permission of one operation passes the connection test and fails that operation later. The panel words that refusal as `Unauthorized action`, which is not specific to the key, so the plugin answers it as an ordinary refusal with the reason `Other`.

## Assumptions to verify

These vendor field names and meanings come from the panel's documentation and have not been seen on a live server:

* The package fields `disk_quota`, `bandwidth`, `email_accounts`, `databases` and `addons_domains` of the `list` action of `/v1/packages`, and that their values are megabytes and counts.
* The account fields `db_max`, `db_used`, `email_accounts`, `email_accounts_used`, `addons_domains`, `space_disk`, `space_usage`, `bandwidth` and `bandwidth_used` of the `account_info` of `/v1/accountdetail`.
* That the `domains` list of `/v1/accountdetail` holds the addon domains of the account, so its length is comparable with `addons_domains`. The documentation does not say whether the primary domain is one of its entries, so the domains in use may be one higher than the addon domains.
* That a zero in a count (mailboxes, databases or addon domains, in a package or an account) means no limit, as it does for the disk and traffic quotas.
* The account list fields `username`, `domain`, `package_name`, `status` (`active` or `suspended`) and `ip_address` of `/v1/account`, and that the panel applies the `user` field of the `list` action as a filter. The documentation tells the caller to filter in its own code, and the plugin does: it looks for the account in the answer either way.
* That the `timer` of `/v1/user_session` is in hours, as the documentation says, and that a value of 1 is accepted.
* That `autossl=1`, `backup=on` and `inode=<number>` are accepted by the `add` action of `/v1/account` as the documentation describes, and that the panel does not refuse a create because the domain does not yet point to the server when `autossl=1` is sent.
* That the sentence of a refused key is the one the documentation gives (`key does not exist`, `unauthorized host`, `Key off`) and sits in `msj`, `result` or `message`. A wording the plugin does not know is an ordinary refusal, not a refused key.
* That a package list the panel refuses is how it answers a key without the `Packages` permission, so the listing reports the reason `AccessDenied`.
* That a server with no accounts answers the `list` action of `/v1/account` with an accepted reply that holds a sentence, a null or nothing where the list belongs. The documentation shows no empty reply, so the plugin reads exactly those three as an empty list, logs the sentence (short, key masked) and treats any other shape, an object or a number, as unreadable. Check the logged sentence on a server with no accounts.
* That a call naming a user the panel does not hold answers an error reply whose sentence is `user does not exist` (the documentation lists it for the `user` parameter). The plugin reads it, ignoring case, as a missing account for the sign-in link, the usage read, suspend, unsuspend, terminate, the package change and the password change. Every other sentence of an error reply is an ordinary refusal that is settled against the account list.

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
* **Server address.** The account is bound to the server's IP address. A server saved with only a host name is refused on a create, where the built in provider sent the host name. A saved host name that is not a host name, or a port outside 1 to 65535, is refused with the reason `Other` on every operation, and the connection test reports it as not configured.
* **API port.** The host wide `Cwp7ApiPort` option is gone. The port is on the server card, and a server with none saved uses 2304. Operators who changed the option must put the port on each server.
* **Scheme.** The API address is `https` or `http` according to the server's SSL switch. The built in provider always used `https`.
* **Refusals.** A refusal is no longer an exception. It is a `PanelRefusalReason`, and the plugin settles it by reading the account, so a repeat of a create, suspend, unsuspend, terminate or package change after a lost answer is a success. Only the reason `Other` is reported, because the panel does not say why it refused, except for the package listing, which reports `AccessDenied`. A page that is not the panel's JSON, an error status, or a refusal whose account lookup cannot be read throws, and the host retries.
* **Sign-in page port.** The host wide `Cwp7UserPanelPort` option is the plugin setting `user_panel_port` below.
* **Credentials.** The built in provider's `GetCredentials` is replaced by the login details operation: the user name, the domain, the server address and the sign-in page address. The password is never read back, as before.
* **Connection test.** It uses the panel's test call, which needs no permission on the key, and reports the number of accounts from the account list. The built in test reported the number of packages as the account count, which was not one.

### Settings

| Key | Type | Required | Meaning |
|---|---|---|---|
| `user_panel_port` | number | no | The port of the panel's sign-in page for account owners, shown to clients as the panel address. Defaults to 2083. |
| `process_limit` | number | no | The most processes a new account may run at once. Defaults to 40. |
| `open_file_limit` | number | no | The most files a new account may hold open at once. Defaults to 150. |
| `inode_limit` | number | no | The most files and directories a new account may hold. 0 means no limit. Defaults to 0. |
| `autossl_on_create` | boolean | no | Ask the panel for a free SSL certificate for the domain of a new account (`autossl=1`). The domain must already point to the server. Off by default, and then nothing is sent. |
| `backup_on_create` | boolean | no | Switch backup on for a new account (`backup=on`). Off by default, and then nothing is sent, which leaves the panel's own default, off. |

## Websites and PHP through the SSH key agent

The helpers follow the same contract as the agent's own generic Linux profile, through CWP's own means: its alt-php trees under `/opt/alt` and its Apache vhost layout.

* **`php-versions`** prints one line per PHP version, `N.N`, a tab and the absolute path of that version's CLI binary (for example `8.3`, a tab, `/opt/alt/php83/usr/bin/php`), sorted by version. A version is offered when its php-fpm binary (`/opt/alt/php-fpm83/usr/sbin/php-fpm`) and its CLI binary (`/opt/alt/php83/usr/bin/php`) are both installed. The agent reports the paths as the `php_cli` map of its ping.
* **`jail-extras`** prints, one absolute logical path per line, what a jailed account needs to deploy a site and run PHP: the deploy tools that are installed (resolved with `command -v`), every PHP CLI that `php-versions` lists with its ini directory, additional ini directory and extension directory (asked of the CLI itself), and the CA bundle found in the trust directories the agent passes as arguments. It is read only; the agent copies the paths into each Jailkit jail. A trust directory that is not a plain absolute path is refused with exit code 2.
* **`ensure-website`** answers `{"changed": true, "php_cli": "/abs/path/to/php"}` when a PHP version was asked for, with the CLI path of that version, and `{"changed": true}` without one.
* **`link_root`.** When it is set, the document root's parent directory is the link point: the symlink a deployer switches (`current` of `sites/live/current/public`, where `public` is a real directory in every release). The helper creates only the directories above the link point (`sites/live`) and never the link point or anything below it. At least two components are needed. An existing symlink at the link point is accepted, also a dangling one. A directory or a file there is a conflict (exit code 4, `website_conflict`) and is never changed or removed, with one exception: an empty directory that an earlier version of this helper made there (the registry holds the same document root with `link_root`) is removed, so that the deployer can make the symlink.
* **The main domain.** CWP makes the vhost of an account's main domain itself, serves `/home/<account>/public_html` from it and renders it again when it rebuilds vhosts, so the helper never edits it beyond the PHP handler. When another document root is asked for on the main domain, `public_html` becomes a symlink to it, relative (`public_html -> sites/live/current/public`) and owned by the account, because CWP's vhosts follow a link only when its owner matches the target's (`SymLinksIfOwnerMatch`). A `public_html` holding only what CWP puts in a new account (a file equal to the one of the same name in `/usr/local/cwpsrv/htdocs/resources/admin/tpl/new_account_tpl`, an empty `cgi-bin`, AutoSSL tokens under `.well-known/acme-challenge`) is moved to `public_html.hostpanel-bak-<UTC time>`; anything else in it is the customer's and is a conflict (exit code 4), never moved or removed. `remove-website` renames the newest backup back (or makes an empty `public_html`), only while `public_html` is still that symlink. A document root inside `public_html` is a conflict.
* **AutoSSL on the main domain.** AutoSSL writes its HTTP-01 tokens to `public_html/.well-known/acme-challenge`, which now resolves into the live release. The helper creates one directory that outlives releases, `<first directory of the document root>/.well-known` (for `sites/live/current/public`, `/home/<account>/sites/.well-known`, shared by `sites/live` and `sites/preview`; with `link_root` and a document root of two components such as `current/public`, whose first directory is the link point, `/home/<account>/.well-known`), owned by the account, group `nobody`, mode 2750. A deployer that switches releases must, in every release before it goes live, make `<release>/public/.well-known` a symlink owned by the account to that directory (for example `ln -s /home/<account>/sites/.well-known public/.well-known`) and ship no `.well-known` of its own there. Without it the tokens land in whichever release is live, and a release switch during validation, or a release directory the web server user cannot write, breaks the renewal.
* **DNS on CWP's own named.** CWP serves its zones with BIND, one file per domain in `/var/named/<zone>.db`, and adds an A record when it makes a subdomain. A new hostname under a zone of the account (the longest zone, the main domain or a zone below it, whose file exists) gets the same: `ensure-website` appends `<name> 14400 IN A <apex address> ; #hostpanel-ssh-key-agent <hostname>` (and an `AAAA` line when the apex has one) unless the zone already has a record of that name, raises the SOA serial the way CWP writes it (`YYYYMMDDnn`), runs `named-checkzone` and reloads only that zone with `rndc reload <zone>`. A failed check restores the zone with the rest of the change. The registry notes `dns_created=1`, and `remove-website` removes only those tagged lines. Without `rndc` and `named-checkzone` or without a matching zone file, the DNS lives elsewhere and nothing is touched.
* **Address and TLS of a new hostname.** A vhost the helper writes listens on the address of CWP's vhost of the main domain (`<VirtualHost 5.189.134.7:80>`), because Apache 2.4 never matches a `*:80` vhost on an address that has IP-based vhosts; without a readable address it is `*`. With CWP's AutoSSL installed (`/root/.acme.sh/acme.sh`, home `/root/.acme.sh/cwp_certs`), a hostname other than the main domain gets a certificate through the HTTP-01 webroot `/usr/local/apache/autossl_tmp/`, installed at `/etc/pki/tls/certs/<host>.cert`, `.bundle` and `/etc/pki/tls/private/<host>.key`, and a managed `<host>.ssl.conf` on `<address>:443`. A failed issue leaves the site on http and is retried on the next call; `remove-website` removes the certificate the helper issued (registry `tls_created=1`), never CWP's own.

* **Companion sites under a shared zone.** A hostname must be the account's CWP domain or a subdomain of it. On a server where HostPanel gives each service one label under a shared zone (`intera.sites.example.com` under `sites.example.com`), the stage site is the sibling `intera-stage.sites.example.com`, which is not a subdomain of the account's domain. List such zones in `/etc/hostpanel-ssh-key-agent/agent.conf`, `[agent]` section, as `shared_zones = sites.example.com` (comma separated, the same zones as HostPanel's hosting setting "Shared zones"). Then a hostname one label under a listed zone whose label is the domain's label followed by `-` and letters or digits (or the reverse) is accepted and gets its own managed vhost and certificate like a subdomain. The file is read only when it is a regular file owned by root and not writable by group or others; entries that are not hostnames are skipped. Without the key nothing changes.

The CLI path `/opt/alt/php<NN>/usr/bin/php` follows the alt-php layout of the PHP selector. The CWP documentation names the per-version configuration under `/opt/alt/php<NN>/usr/php` but not the binary itself, so check it on a server before relying on it.

## Jailed SSH enrolment

`agent/profile.conf` ships with `jail_enrol = false`. Turn it on per server and a customer gets SSH by adding the first key in Hostpanel, with nothing run by hand on the server. It assumes that the server's customer sshd chroots `jail_group` into `jail_root/%u` (for example `Match Group sftp-ssh` with `ChrootDirectory /home/jail/%u`) and that Jailkit is installed. Set the keys in `/etc/hostpanel-ssh-key-agent/agent.conf` on the server, not in the package.

| Key | Default | Meaning |
|---|---|---|
| `jail_enrol` | `false` | Enrol the account on its first key and withdraw it on the last. |
| `jail_root` | `/home/jail` | Parent of every jail, owned by root. |
| `jail_group` | `sftp-ssh` | The group the customer sshd chroots. Leave `ssh_group` empty while this is on. |
| `jail_sections` | `basicshell,editors,extendedshell,netutils,terminfo` | The `jk_init` sections copied into a new jail. |
| `jail_shell` | `/bin/bash` | The login shell set on enrolment. |
| `jail_extras` | `uname`, `id`, `hostname`, `dircolors`, `rsync`, `tar`, `gzip`, `unzip`, `/etc/bashrc`, `/etc/profile.d/colorls.sh` and `/etc/DIR_COLORS` | Paths copied into the jail with `jk_cp -f`, binaries together with their libraries. A path missing on the server is skipped, and one already in the jail costs no copy. A bare Jailkit tree has no `uname`, which a login profile script calls, and no `ll`, which `colorls.sh` defines. `rsync`, `tar`, `gzip` and `unzip` let a CI job deploy a site over SSH. An entry that is or holds private key material (a `private` directory, or a file named `*.key`, `ssh_host_*_key`, `privkey*.pem`, `*.p12`, `*.pfx` or `*.jks`) is refused, and enrolment fails before anything is built. Never list `/etc/pki/tls`. |
| `systemd_unit_dir` | `/etc/systemd/system` | Where the unit that bind mounts the home is written. |

On a CWP server the account check (`agent/helpers/account-check`) still decides first: an account that CWP does not hold, a suspended one (`usermod -L`) and a denied one are never enrolled. While the switch is on, an account that passes every check reports the shell as enabled even before it is jailed, because adding a key is what gives it SSH.

**On adding a key**, before the key is written (each step is skipped when it is already done, and a failure refuses the add with `internal_error` and writes no key):

1. `jk_init -f -j <jail_root>/<user> <jail_sections>` when the jail has no `etc/`.
2. The user is appended to the jail's own `etc/passwd` and `etc/group`.
3. `<jail>/home/<user>` is created and the real home (`/home/<user>`, which is where CWP keeps the site) is bind mounted onto it by a persistent systemd mount unit, then enabled and started. Customer files are never moved or copied.
4. `usermod -aG <jail_group> <user>`, and `usermod -s <jail_shell> <user>` when the shell was a disabled one.

**On revoking the last managed key**, when the account is in `jail_group` and holds no hand installed key either, the agent runs `gpasswd -d <user> <jail_group>`, and `usermod -s /sbin/nologin` when the shell is still `jail_shell`. The jail and its mount stay, so the next key turns SSH on again at once. Both events go to the audit log as `jail_enrol` and `jail_withdraw`.

**Removing a jail by hand.** While the bind mount is active, `<jail_root>/<user>/home/<user>` is the customer's website, and `rm -rf` on the jail would delete it. First run `findmnt -R <jail_root>/<user>` and continue only when it prints nothing. Then disable and stop the mount unit, delete its file, run `systemctl daemon-reload`, and remove the jail with `rm -rf --one-file-system <jail_root>/<user>`. The agent does this itself for a hosting account that was terminated on CWP (the `remove-jail` operation, agent 1.4.0 and later), and refuses while anything is still mounted inside the jail.

## Host version

`minHostVersion` in `plugin.json` is `0.12.0`. Host 0.10.0 is the first host version that knows the capability `provisioningPanelAccount` and the plugin SSH key agent profile named by `sshAgentProfile`. A host older than that refuses the package at install by its host version range, so the plugin never runs half supported. Host 0.12.0 is the first host release that ships `Hostpanel.Sdk` 3.19.0, the version this plugin is built against: the host refuses a plugin built on a newer SDK than it ships, so `minHostVersion` may not be lower. `sdkPackageVersion` in `plugin.json` names that pinned package, 3.19.0.

## Develop

Needs the .NET 9 SDK (it builds the net8.0 plugin as well; the tests target net9.0 because `Hostpanel.Sdk.Packaging`, which checks the agent files, does) and bash for the helper tests, and nothing else: no Hostpanel checkout, no running host and no panel. The panel is replaced by an in-process HTTP handler behind the transport in the tests.

```bash
dotnet build -c Release
dotnet test -c Release --no-build
bash tests/agent/test-helpers.sh
```

Layout:

```text
src/Innovayse.Hostpanel.Plugins.Cwp/         the plugin project: Domain, Application, Infrastructure
tests/Innovayse.Hostpanel.Plugins.Cwp.Tests/ tests that mirror the layers, plus the SDK contract checks, the agent package check and the architecture test
tests/agent/                                 the agent helpers run against a stand-in server tree (bash)
plugin.json                                  manifest version 2
assets/icon.png                              the plugin icon named by "icon" in plugin.json (the official PNG mark, at most 256 KiB)
screenshots/                                 the cover and the screenshots the marketplace shows (WebP, at most 2 MiB each), shipped in the package
design/                                      the editable SVG sources of the images (not packaged)
agent/                                       the SSH key agent profile (profile.conf) and helpers named by "sshAgentProfile" in plugin.json, shipped in the package
scripts/package.sh                           stages the folder that is signed and zipped
rules/                                       the house rules, read them before a change
.github/workflows/                           ci.yml and release.yml
```

Dependencies point inward only: Infrastructure uses Application and Domain, Application uses Domain. See [CONTRIBUTING.md](CONTRIBUTING.md) and [rules/README.md](rules/README.md).

## Signing and release

1. Bump `version` in `plugin.json` and `Version` in `src/Innovayse.Hostpanel.Plugins.Cwp/Innovayse.Hostpanel.Plugins.Cwp.csproj` (a test fails when they differ) and add a `CHANGELOG.md` section headed `## [X.Y.Z]` with at least 10 characters of notes: the file ships inside the package and the release stops without it.
2. Merge, then push a tag `v<version>` that equals the manifest version.
3. `release.yml` builds and tests without any secret, then a second job in the protected `release` environment signs the staged folder (the plugin assembly, `plugin.json`, `CHANGELOG.md`, `assets/icon.png`, `screenshots/`, `agent/` and `LICENSE` only) and attaches the signed zip and its checksum to a GitHub release. A third job uploads that signed zip to the plugin marketplace.

The signing tool is checked out from the public Hostpanel repository at the commit held in the repository variable `HOSTPANEL_SIGNER_REF`, so the format a package is signed in is the code the host verifies it with.

One-time repository setup, by name only:

* An environment named `release`, restricted to the `v*` tags, with a required reviewer.
* The environment secrets `PLUGIN_SIGNING_KEY` and `PLUGIN_SIGNING_KEY_ID`, and the repository variable `HOSTPANEL_SIGNER_REF`.
* The environment secret `HOSTPANEL_PLUGINS_API_KEY` and the variable `HOSTPANEL_PLUGINS_API_URL`, an `innovayse.com` https origin. The plugin id `cwp` must be reserved under the official publisher first.

## Brand assets

The CWP logo in `assets/icon.png` and on the marketplace cover is the official mark published by Control Web Panel, the site icon at https://control-webpanel.com/wp-content/uploads/2019/03/cropped-favicon.png (from https://control-webpanel.com), unaltered. The vendor publishes no vector version of the mark, so the icon is the PNG as published. The Control Web Panel name and logo belong to their owner. They are used here only to identify the integration, and they do not mean Control Web Panel endorses this plugin. The plugin is released under the licence below, which does not cover the logo.

## Licence

`AGPL-3.0`, the GNU Affero General Public License version 3, the same identifier as the `license` member of `plugin.json` and as the other Hostpanel plugins; the code continues Hostpanel's. See [LICENSE](LICENSE) and [NOTICE](NOTICE).

#!/usr/bin/env bash
# hp-common.sh: shared by the CWP ops helpers (ensure-website, remove-website, ensure-database, remove-database).
# Sourced, never run. It holds what all four need: the tool and tree paths, input validation, the root-owned
# registry of what the agent created, the backup/restore of edited files, and the one RESULT line the agent parses.
#
# Test seam: HP_ROOT prefixes every path and tool below (empty on a real server). The agent never forwards it from a
# request; it only reaches a helper through the agent's own fixed environment, so a unit test can point the helper at a
# stand-in tree with fake tools.
#
# Paths written into Apache or php-fpm configuration stay logical (no HP_ROOT); only the files the helper touches
# are prefixed.

ROOT="${HP_ROOT:-}"
BIN="$ROOT/usr/bin"
STATE="$ROOT/var/lib/hostpanel-ssh-key-agent"
VHOSTS="$ROOT/usr/local/apache/conf.d/vhosts"
APACHECTL="$ROOT/usr/local/apache/bin/apachectl"
NAMED_DIR="$ROOT/var/named"
RNDC="$ROOT/usr/sbin/rndc"
CHECKZONE="$ROOT/usr/sbin/named-checkzone"
DNS_TAG="; #hostpanel-ssh-key-agent"
# CWP's AutoSSL: acme.sh with its own home (root's crontab renews from it), the webroot of the global
# /.well-known/acme-challenge alias, and where CWP installs certificates. Logical paths (no HP_ROOT) go into vhosts.
OPENSSL="$BIN/openssl"
ACME="$ROOT/root/.acme.sh/acme.sh"
ACME_HOME="$ROOT/root/.acme.sh/cwp_certs"
ACME_WEBROOT="$ROOT/usr/local/apache/autossl_tmp/"
CERT_DIR_L="/etc/pki/tls/certs"
KEY_DIR_L="/etc/pki/tls/private"
# A certificate that expires within this many seconds is issued again (14 days).
CERT_MIN_LIFE=1209600
# Seconds a hostname waits after a failed certificate issue before ensure-website tries again.
TLS_RETRY_AFTER=3600
FPM_PREFIX="/opt/alt/php-fpm"
CLI_PREFIX="/opt/alt/php"
MARKER="# hostpanel-ssh-key-agent managed"
# The same marker for a php-fpm pool: its ini format only takes ';' comments, a '#' first line fails `php-fpm -t`.
POOL_MARKER="; hostpanel-ssh-key-agent managed"
PHP_BEGIN="# hostpanel-ssh-key-agent php begin"
PHP_END="# hostpanel-ssh-key-agent php end"
WEB_GROUP="nobody"
# What CWP copies into public_html when it creates an account (its default page); see hp_public_html_is_placeholder.
CWP_ACCOUNT_TPL="$ROOT/usr/local/cwpsrv/htdocs/resources/admin/tpl/new_account_tpl"
# The name a placeholder public_html is moved to when the main domain is pointed at another document root.
PUBLIC_HTML_BAK="public_html.hostpanel-bak-"

# The agent's configuration. The helpers read one key of it, shared_zones (hp_shared_zones), and nothing else.
AGENT_CONF="$ROOT/etc/hostpanel-ssh-key-agent/agent.conf"

ACCOUNT_RE='^[a-z][a-z0-9]{1,15}$'
HOSTNAME_RE='^([a-z0-9]([a-z0-9-]{0,61}[a-z0-9])?\.)+[a-z]{2,63}$'
DOCROOT_RE='^[A-Za-z0-9_-][A-Za-z0-9._-]{0,63}(/[A-Za-z0-9_-][A-Za-z0-9._-]{0,63}){0,5}$'
PHP_RE='^[0-9]\.[0-9]{1,2}$'
LABEL_RE='^[a-z][a-z0-9]{0,14}$'

# Exit codes the agent maps to its stable error codes.
EXIT_BAD_ARGS=2
EXIT_NOT_OWNED=3
EXIT_CONFLICT=4
EXIT_PHP_UNSUPPORTED=5
EXIT_LIMIT=6

ACCOUNT=""
HOME_L=""
HOME_DIR=""
BK=""
BK_N=0
DIRTY=0
WORK=""

# hp_say <text>: a progress line for whoever runs the helper by hand; the agent ignores everything but RESULT.
hp_say() { echo "[hostpanel] $*"; }

# hp_die <exit code> <text>: refuses with a reason on stderr (the agent discards it, an administrator reads it).
hp_die() { local code="$1"; shift; echo "$*" >&2; exit "$code"; }

# hp_result <json>: the single line the agent parses against its schema. Built only from validated values.
hp_result() { printf 'RESULT %s\n' "$1"; }

# hp_require_account <name>: sets ACCOUNT, HOME_L (the logical home) and HOME_DIR (the file path of it).
hp_require_account() {
  [[ "$1" =~ $ACCOUNT_RE ]] || hp_die "$EXIT_BAD_ARGS" "bad account"
  ACCOUNT="$1"
  HOME_L="/home/$ACCOUNT"
  HOME_DIR="$ROOT$HOME_L"
  [ -d "$HOME_DIR" ] && [ ! -L "$HOME_DIR" ] || hp_die "$EXIT_NOT_OWNED" "no home for $ACCOUNT"
}

# hp_shared_zones: the zones of shared_zones in agent.conf, one per line, lower case. A zone is a parent domain under
# which HostPanel gives several services one label each (intera.sites.example.com) and names a service's companion
# sites <label>-<suffix> beside it (intera-stage.sites.example.com). Strict: only a `shared_zones = a,b` line of the
# [agent] section counts, every entry must be a hostname (anything else is skipped), and the file is used only when it
# is a regular file, not a link, not writable by group or others and, on a real server, owned by root. Prints nothing
# when the key is missing or empty, so a server without it behaves as before.
hp_shared_zones() {
  local conf="$AGENT_CONF" value zone
  [ -f "$conf" ] && [ ! -L "$conf" ] || return 0
  [ -n "$ROOT" ] || [ "$(stat -c '%u' -- "$conf")" = 0 ] || return 0
  [ $(( 8#$(stat -c '%a' -- "$conf") & 8#022 )) -eq 0 ] || return 0
  value="$(awk '
    { sub(/\r$/, "") }
    /^[[:space:]]*\[/ { t = $0; gsub(/[[:space:]]/, "", t); section = t; next }
    section == "[agent]" && /^[[:space:]]*shared_zones[[:space:]]*=/ { sub(/^[^=]*=/, ""); print; exit }' "$conf")"
  local IFS=,
  for zone in $value; do
    zone="${zone#"${zone%%[![:space:]]*}"}"; zone="${zone%"${zone##*[![:space:]]}"}"
    zone="${zone,,}"
    if [[ "$zone" =~ $HOSTNAME_RE ]]; then
      printf '%s\n' "$zone"
    elif [ -n "$zone" ]; then
      echo "shared_zones entry skipped, not a hostname" >&2
    fi
  done
}

# hp_is_shared_zone_companion <hostname> <domain>: true when both are exactly one label under the same configured shared
# zone and one label is the other's followed by "-" and [a-z0-9]+, the name HostPanel gives a service's companion site
# (intera-stage.<zone> beside intera.<zone>). Both arguments are validated hostnames.
hp_is_shared_zone_companion() {
  local host="$1" domain="$2" zone a b
  while IFS= read -r zone; do
    [ -n "$zone" ] || continue
    [[ "$host" == *".$zone" ]] && [[ "$domain" == *".$zone" ]] || continue
    a="${host%".$zone"}"; b="${domain%".$zone"}"
    [[ "$a" != *.* ]] && [[ "$b" != *.* ]] && [ "$a" != "$b" ] || continue
    if { [[ "$a" == "$b"-* ]] && [[ "${a#"$b"-}" =~ ^[a-z0-9]+$ ]]; } \
      || { [[ "$b" == "$a"-* ]] && [[ "${b#"$a"-}" =~ ^[a-z0-9]+$ ]]; }; then
      return 0
    fi
  done < <(hp_shared_zones)
  return 1
}

# hp_mysql <sql...>: runs one statement as the MySQL administrator (root's client file, the one CWP itself uses).
# The statement is passed on stdin by callers that carry a secret, so it never shows in the process list.
hp_mysql() {
  HOME=/root "$BIN/mysql" --defaults-file="$ROOT/root/.my.cnf" -N -B "$@"
}

# ----------------------------------------------------------------------------- registry
# One root-owned file per thing the agent created: $STATE/<account>/<kind>.<name> holding key=value lines. A remove
# only touches what has an entry (or carries our marker), never what an administrator or the panel made.

# hp_reg_path <kind> <name>
hp_reg_path() { printf '%s/%s/%s.%s' "$STATE" "$ACCOUNT" "$1" "$2"; }

# hp_reg_has <kind> <name>
hp_reg_has() { [ -f "$(hp_reg_path "$1" "$2")" ]; }

# hp_reg_get <kind> <name> <key>: the value, empty when the entry or the key is missing.
hp_reg_get() {
  local file; file="$(hp_reg_path "$1" "$2")"
  [ -f "$file" ] || return 0
  sed -n "s/^$3=//p" "$file" | head -n 1
}

# hp_reg_count <kind>: how many entries of that kind the account has.
hp_reg_count() {
  local dir="$STATE/$ACCOUNT"
  [ -d "$dir" ] || { echo 0; return 0; }
  find "$dir" -maxdepth 1 -type f -name "$1.*" | wc -l | tr -d ' '
}

# hp_reg_write <kind> <name> <key=value>...: replaces the entry atomically; the directory is root-only.
hp_reg_write() {
  local kind="$1" name="$2"; shift 2
  local dir="$STATE/$ACCOUNT" file tmp
  (umask 077; mkdir -p "$dir")
  chmod 700 "$STATE" "$dir"
  file="$(hp_reg_path "$kind" "$name")"
  tmp="$file.new"
  (umask 077; printf '%s\n' "$@" > "$tmp")
  mv -f "$tmp" "$file"
}

# hp_reg_remove <kind> <name>
hp_reg_remove() { rm -f -- "$(hp_reg_path "$1" "$2")"; }

# ----------------------------------------------------------------------------- backup and restore
# Every file the helper edits is copied first; a file it creates is noted. If anything fails before the configuration
# tests pass, the EXIT trap puts everything back, so a half-applied change never stays on a server.

# hp_guard: starts the work directory and arms the restore-on-failure trap.
hp_guard() {
  WORK="$(mktemp -d)"
  trap hp_on_exit EXIT
}

hp_on_exit() {
  local code=$?
  if [ "$DIRTY" = 1 ] && [ "$code" -ne 0 ]; then
    hp_restore || true
  fi
  [ -z "$WORK" ] || rm -rf -- "$WORK"
  exit "$code"
}

# hp_stage: creates the backup directory on first use.
hp_stage() {
  if [ -z "$BK" ]; then
    BK="$STATE/backups/$ACCOUNT-$(date +%Y%m%d%H%M%S)-$$"
    (umask 077; mkdir -p "$BK/files")
    chmod 700 "$STATE" "$STATE/backups"
  fi
}

# hp_backup <file>: remembers the file's content (or that it did not exist) once per run.
hp_backup() {
  hp_stage
  DIRTY=1
  if grep -qsxF -- "$1" "$BK/seen"; then
    return 0
  fi
  printf '%s\n' "$1" >> "$BK/seen"
  if [ -e "$1" ]; then
    BK_N=$((BK_N + 1))
    cp -p -- "$1" "$BK/files/$BK_N"
    printf 'file\t%s\t%s\n' "$BK_N" "$1" >> "$BK/index"
  else
    printf 'new\t-\t%s\n' "$1" >> "$BK/index"
  fi
}

# hp_track_dir <dir>: a directory this run created, removed again (when empty) on failure.
hp_track_dir() {
  hp_stage
  DIRTY=1
  printf 'dir\t-\t%s\n' "$1" >> "$BK/index"
}

# hp_track_move <moved to> <moved from>: a directory this run renamed, renamed back on failure.
hp_track_move() {
  hp_stage
  DIRTY=1
  printf 'moved\t%s\t%s\n' "$1" "$2" >> "$BK/index"
}

# hp_restore: undoes the run, newest first.
hp_restore() {
  [ -f "$BK/index" ] || return 0
  local kind arg path
  while IFS=$'\t' read -r kind arg path; do
    case "$kind" in
      file) cat -- "$BK/files/$arg" > "$path" ;;
      new) rm -f -- "$path" ;;
      dir) rmdir -- "$path" 2>/dev/null || true ;;
      moved) [ -e "$path" ] || [ -L "$path" ] || mv -T -- "$arg" "$path" ;;
    esac
  done < <(tac "$BK/index")
  DIRTY=0
}

# hp_replace <new file> <target>: puts the new content in the target when it differs; returns 0 when it did.
hp_replace() {
  if [ -f "$2" ] && cmp -s "$1" "$2"; then
    return 1
  fi
  hp_backup "$2"
  cat -- "$1" > "$2" || hp_die 1 "cannot write $2"
}

# hp_remove_file <file>: removes a file this run is allowed to remove; returns 0 when it existed.
hp_remove_file() {
  [ -e "$1" ] || return 1
  hp_backup "$1"
  rm -f -- "$1"
}

# ----------------------------------------------------------------------------- Apache and php-fpm
# hp_strip_handler <file>: the file without our marked php block.
hp_strip_handler() {
  awk -v b="$PHP_BEGIN" -v e="$PHP_END" '
    { t = $0; gsub(/^[ \t]+|[ \t]+$/, "", t) }
    t == b { skip = 1; next }
    skip && t == e { skip = 0; next }
    !skip { print }' "$1"
}

# hp_insert_handler <socket>: stdin with our marked php block added before the first </VirtualHost>.
hp_insert_handler() {
  awk -v sock="$1" -v b="$PHP_BEGIN" -v e="$PHP_END" '
    !done && /^<\/VirtualHost>/ {
      print "\t" b
      print "\t<IfModule proxy_fcgi_module>"
      print "\t\t<FilesMatch \\.php$>"
      print "\t\t\tSetHandler \"proxy:unix:" sock "|fcgi://localhost\""
      print "\t\t</FilesMatch>"
      print "\t</IfModule>"
      print "\t" e
      done = 1
    }
    { print }'
}

# hp_apache_test / hp_fpm_test <nn>: the configuration tests every change must pass before a reload.
hp_apache_test() { "$APACHECTL" -t >/dev/null 2>&1; }
hp_fpm_test() { "$ROOT$FPM_PREFIX$1/usr/sbin/php-fpm" -t -y "$ROOT$FPM_PREFIX$1/usr/etc/php-fpm.conf" >/dev/null 2>&1; }

# ----------------------------------------------------------------------------- CWP's own DNS (BIND)
# CWP runs named and keeps one zone per domain in /var/named/<zone>.db. A record this helper adds carries DNS_TAG and
# the hostname at the end of its line, so remove-website takes back only its own line.

# hp_dns_present: named's tools are installed (CWP's DNS runs on this server).
hp_dns_present() { [ -x "$RNDC" ] && [ -x "$CHECKZONE" ] && [ -d "$NAMED_DIR" ]; }

# hp_dns_zone <hostname> <domain>: the longest zone with a zone file that the hostname is a strict subdomain of and that
# is the domain or lies under it (so it is the account's). Prints nothing when there is none.
hp_dns_zone() {
  local name="$1" zone
  while [[ "$name" == *.* ]]; do
    zone="${name#*.}"
    { [ "$zone" = "$2" ] || [[ "$zone" == *".$2" ]]; } || return 0
    if [ -f "$NAMED_DIR/$zone.db" ] && [ ! -L "$NAMED_DIR/$zone.db" ]; then
      printf '%s' "$zone"
      return 0
    fi
    name="$zone"
  done
}

# hp_zone_apex <file> <zone> <A|AAAA>: the addresses of the zone apex of that type, one per line.
hp_zone_apex() {
  awk -v apex="$2." -v type="$3" '
    /^[[:space:]]*;/ || /^[[:space:]]/ { next }
    tolower($1) == "@" || tolower($1) == tolower(apex) {
      for (i = 2; i < NF; i++) if (toupper($i) == "IN") { if (toupper($(i + 1)) == type) print $(i + 2); break }
    }' "$1"
}

# hp_zone_has_name <file> <zone> <relative name>: the zone holds any record for that name.
hp_zone_has_name() {
  awk -v rel="$3" -v fq="$3.$2." '
    /^[[:space:]]*;/ || /^[[:space:]]/ { next }
    tolower($1) == tolower(rel) || tolower($1) == tolower(fq) { found = 1 }
    END { exit !found }' "$1"
}

# hp_zone_bump_serial <in> <out>: copies the zone with the SOA serial raised the way CWP writes it, YYYYMMDDnn (today's
# date and a counter; a serial already at or past today is raised by one). Fails when the serial line is not found.
hp_zone_bump_serial() {
  awk -v today="$(date -u +%Y%m%d)" '
    !done && $0 ~ /^[[:space:]]*[0-9]+[[:space:]]*;[[:space:]]*serial/ {
      match($0, /[0-9]+/)
      old = substr($0, RSTART, RLENGTH) + 0
      new = today * 100 + 1
      if (old >= new) new = old + 1
      $0 = substr($0, 1, RSTART - 1) sprintf("%.0f", new) substr($0, RSTART + RLENGTH)
      done = 1
    }
    { print }
    END { exit !done }' "$1" > "$2"
}

# hp_zone_strip_own <file> <relative name> <hostname>: the zone without the lines this helper added for the hostname.
hp_zone_strip_own() {
  awk -v rel="$2" -v tag="$DNS_TAG $3" '
    $1 == rel && length($0) >= length(tag) && substr($0, length($0) - length(tag) + 1) == tag { next }
    { print }' "$1"
}

# hp_zone_test <zone> <file> / hp_zone_reload <zone>: named-checkzone before, rndc reload of that one zone after.
hp_zone_test() { "$CHECKZONE" -q "$1" "$2" >/dev/null 2>&1; }
hp_zone_reload() { "$RNDC" reload "$1" >/dev/null; }

# hp_php_versions: the installed PHP versions as "N.N<TAB>/abs/path/to/php", one per line, sorted (/opt/alt/php-fpm83 is
# 8.3). A version counts when its php-fpm binary and a CLI binary are both there. The CLI is the one CWP's PHP-FPM
# selector installs next to php-fpm (/opt/alt/php-fpm83/usr/bin/php); a server that only has it in the separate alt-php
# tree (/opt/alt/php83/usr/bin/php) is read from there. The one place that knows which versions this server offers: the
# php-versions helper prints it and ensure-website accepts nothing else. The path is the logical one, without HP_ROOT.
hp_php_versions() {
  local dir nn cli
  for dir in "$ROOT$FPM_PREFIX"[0-9][0-9]*; do
    [ -x "$dir/usr/sbin/php-fpm" ] || continue
    nn="${dir##*/php-fpm}"
    [[ "$nn" =~ ^[0-9]{2,3}$ ]] || continue
    cli="$FPM_PREFIX$nn/usr/bin/php"
    [ -x "$ROOT$cli" ] || cli="$CLI_PREFIX$nn/usr/bin/php"
    [ -x "$ROOT$cli" ] || continue
    printf '%s.%s\t%s\n' "${nn:0:1}" "${nn:1}" "$cli"
  done | sort -t. -k1,1n -k2,2n
}

# hp_php_cli <N.N>: the CLI binary of that version, empty when the server does not offer it.
hp_php_cli() { hp_php_versions | awk -F '\t' -v v="$1" '$1 == v { print $2 }'; }

# hp_well_known_rel <docroot> <link_root 0|1>: the home-relative directory shared by the main domain's releases for
# AutoSSL tokens: <first directory of the docroot>/.well-known (`sites/.well-known`), outside what a deployer switches.
# With link_root a first directory that is itself the link point (docroot of two components) cannot hold it, so it is
# `.well-known` in the home then.
hp_well_known_rel() {
  if [[ "$1" == */* ]] && { [ "$2" != 1 ] || [[ "${1#*/}" == */* ]]; }; then
    printf '%s/.well-known' "${1%%/*}"
  else
    printf '.well-known'
  fi
}

# hp_docroot_allowed <real path>: true when the path is inside the home (HOME_REAL, the real path of it) and never in
# .ssh or .conf.
hp_docroot_allowed() {
  case "$1" in
    "$HOME_REAL"/.ssh|"$HOME_REAL"/.ssh/*|"$HOME_REAL"/.conf|"$HOME_REAL"/.conf/*) return 1 ;;
    "$HOME_REAL"/*) return 0 ;;
    *) return 1 ;;
  esac
}

# hp_public_html_is_placeholder <dir>: true when the directory holds nothing but what CWP puts there itself, so moving
# it aside loses no customer file. Strict, entry by entry, never following a symlink:
#   - a regular file whose name and content equal a regular file of CWP's new-account template (its default page);
#   - an empty directory that the template also has, or an empty cgi-bin;
#   - .well-known holding only acme-challenge, which holds only regular files (AutoSSL's HTTP-01 tokens).
# Anything else (another file, a changed default page, a symlink, a non-empty directory) is the customer's.
hp_public_html_is_placeholder() {
  local dir="$1" entry name token
  for entry in "$dir"/* "$dir"/.[!.]* "$dir"/..?*; do
    [ -e "$entry" ] || [ -L "$entry" ] || continue
    name="${entry##*/}"
    [ ! -L "$entry" ] || return 1
    if [ -f "$entry" ]; then
      [ -f "$CWP_ACCOUNT_TPL/$name" ] && [ ! -L "$CWP_ACCOUNT_TPL/$name" ] && cmp -s -- "$entry" "$CWP_ACCOUNT_TPL/$name" || return 1
    elif [ -d "$entry" ] && [ "$name" = ".well-known" ]; then
      for token in "$entry"/* "$entry"/.[!.]* "$entry"/..?*; do
        [ -e "$token" ] || [ -L "$token" ] || continue
        [ "${token##*/}" = "acme-challenge" ] && [ -d "$token" ] && [ ! -L "$token" ] || return 1
        [ -z "$(find "$token" -mindepth 1 ! -type f -print -quit)" ] || return 1
        [ -z "$(find "$token" -mindepth 2 -print -quit)" ] || return 1
      done
    elif [ -d "$entry" ]; then
      { [ "$name" = "cgi-bin" ] || { [ -d "$CWP_ACCOUNT_TPL/$name" ] && [ ! -L "$CWP_ACCOUNT_TPL/$name" ]; }; } || return 1
      [ -z "$(ls -A -- "$entry")" ] || return 1
    else
      return 1
    fi
  done
  return 0
}

# hp_vhost_files <hostname>: the http and https vhost files that exist for the hostname.
hp_vhost_files() {
  local f
  for f in "$VHOSTS/$1.conf" "$VHOSTS/$1.ssl.conf"; do
    if [ -f "$f" ]; then
      echo "$f"
    fi
  done
}

# hp_vhost_account <file>: the account named by SuexecUserGroup in a vhost file, empty when absent.
hp_vhost_account() {
  sed -n 's/^[[:space:]]*SuexecUserGroup[[:space:]]\{1,\}\([^[:space:]]\{1,\}\)[[:space:]].*$/\1/p' "$1" | head -n 1
}

# hp_vhost_docroot <file>: the first DocumentRoot value, without a trailing slash.
hp_vhost_docroot() {
  sed -n 's/^[[:space:]]*DocumentRoot[[:space:]]\{1,\}"\{0,1\}\([^"[:space:]]\{1,\}\)"\{0,1\}[[:space:]]*$/\1/p' "$1" | head -n 1 | sed 's:/*$::'
}

# hp_is_managed <file>: true when the file starts with our marker (a vhost) or pool marker (a pool), so the helper made it.
hp_is_managed() {
  local first
  first="$(head -n 1 "$1")"
  [ "$first" = "$MARKER" ] || [ "$first" = "$POOL_MARKER" ]
}

# hp_vhost_addr <file> <port>: the address of the file's first <VirtualHost ADDR:port>, so a vhost of ours is matched
# on the same address as CWP's own (Apache 2.4 never offers a *:port vhost a connection on an address that has
# IP-based vhosts). Only an IPv4 address, a bracketed IPv6 address or * is accepted; anything else prints nothing.
hp_vhost_addr() {
  local spec addr
  [ -f "$1" ] || return 0
  spec="$(sed -n 's/^[[:space:]]*<VirtualHost[[:space:]]\{1,\}\([^[:space:]>]\{1,\}\).*$/\1/p' "$1" | head -n 1)"
  [ "${spec##*:}" = "$2" ] || return 0
  addr="${spec%:*}"
  if [[ "$addr" =~ ^([0-9]{1,3}\.){3}[0-9]{1,3}$ ]] || [[ "$addr" =~ ^\[[0-9A-Fa-f:.]{2,45}\]$ ]] || [ "$addr" = "*" ]; then
    printf '%s' "$addr"
  fi
}

# hp_cert_valid <cert> <key> <hostname>: the certificate and its key are installed, the certificate covers the hostname
# and does not expire within CERT_MIN_LIFE.
hp_cert_valid() {
  [ -f "$1" ] && [ ! -L "$1" ] && [ -f "$2" ] && [ ! -L "$2" ] || return 1
  "$OPENSSL" x509 -in "$1" -noout -checkend "$CERT_MIN_LIFE" >/dev/null 2>&1 || return 1
  "$OPENSSL" x509 -in "$1" -noout -checkhost "$3" 2>/dev/null | grep -qxF "Hostname $3 does match certificate"
}

# hp_acme_present: CWP's AutoSSL (acme.sh and its certificate home) is installed.
hp_acme_present() { [ -x "$ACME" ] && [ -d "$ACME_HOME" ] && [ ! -L "$ACME_HOME" ] && [ -d "$ACME_WEBROOT" ]; }

# ----------------------------------------------------------------------------- databases
MAX_DATABASES=10

# hp_db_count <sql>: runs a COUNT(*) query into HP_COUNT; a MySQL failure aborts instead of reading as "none".
# (A variable, not command substitution: an exit inside $(...) would only leave the subshell.)
HP_COUNT=0
hp_db_count() { HP_COUNT="$(hp_mysql -e "$1" </dev/null)" || hp_die 1 "mysql query failed"; }

# hp_db_exists <name>: true when a schema of that exact name exists (validated names only, so no quoting problem).
hp_db_exists() { hp_db_count "SELECT COUNT(*) FROM information_schema.SCHEMATA WHERE SCHEMA_NAME='$1'"; [ "$HP_COUNT" != 0 ]; }

# hp_db_user_exists <name>: true when a MySQL user of that name exists.
hp_db_user_exists() { hp_db_count "SELECT COUNT(*) FROM mysql.user WHERE User='$1'"; [ "$HP_COUNT" != 0 ]; }

# hp_db_drop <name>: drops the schema and both users (localhost and 127.0.0.1) the helper creates for it.
hp_db_drop() {
  hp_mysql <<SQL
DROP DATABASE IF EXISTS \`$1\`;
DROP USER IF EXISTS '$1'@'localhost';
DROP USER IF EXISTS '$1'@'127.0.0.1';
SQL
}

# ----------------------------------------------------------------------------- jail contents
# hp_logical <path>: the logical path (without HP_ROOT) of a file path; false when it lies outside HP_ROOT.
hp_logical() {
  [[ "$1" == "$ROOT"/* ]] || return 1
  printf '%s\n' "${1#"$ROOT"}"
}

# hp_tool_path <name>: the logical absolute path `command -v` finds for a tool in the standard directories; false when
# the tool is not installed.
hp_tool_path() {
  local found
  found="$(PATH="$ROOT/usr/local/bin:$ROOT/usr/bin:$ROOT/bin:$ROOT/usr/sbin:$ROOT/sbin" command -v -- "$1" 2>/dev/null)" || return 1
  hp_logical "$found"
}

# hp_php_dirs <cli>: the directories a PHP CLI reads at start: its ini directory, its directory of additional ini files
# (and the directories the symlinks in it lead to, which is where Debian keeps the module files) and its extension
# directory, as logical paths. Asked of the CLI itself so every layout (sury, Remi, AppStream) answers the same way;
# `-n` keeps it from loading anything.
hp_php_dirs() {
  local ini="" scan="" ext="" dir link target
  {
    read -r ini
    read -r scan
    read -r ext
  } < <("$ROOT$1" -n -r 'echo PHP_CONFIG_FILE_PATH, "\n", PHP_CONFIG_FILE_SCAN_DIR, "\n", PHP_EXTENSION_DIR, "\n";' </dev/null 2>/dev/null) || true
  for dir in "$ini" "$scan" "$ext"; do
    if [[ "$dir" =~ ^/[A-Za-z0-9._+/-]+$ ]] && [ -d "$ROOT$dir" ]; then
      printf '%s\n' "$dir"
    fi
  done
  if [[ "$scan" =~ ^/[A-Za-z0-9._+/-]+$ ]]; then
    for link in "$ROOT$scan"/*.ini; do
      if [ -L "$link" ] && target="$(readlink -f -- "$link")" && target="$(hp_logical "$target")"; then
        printf '%s\n' "${target%/*}"
      fi
    done
  fi
}

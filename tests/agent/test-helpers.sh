#!/usr/bin/env bash
#
# Tests the CWP helpers of the SSH key agent profile (agent/helpers): ensure-website, remove-website, ensure-database,
# remove-database, php-versions and jail-extras.
#
# The helpers run for real, one process each, the way the agent runs them, against a stand-in server tree in a
# temporary directory (HP_ROOT) with fake tools, so no root and no real Apache, php-fpm or MySQL is needed. A helper
# reports through its exit code and one `RESULT {...}` line; the tests read exactly those two. Every case gets a fresh
# tree with one account (alice, whose CWP domain is example.com).
#
# Usage: bash tests/agent/test-helpers.sh

set -u

HELPERS="$(cd "$(dirname "$0")/../../agent/helpers" && pwd)"
WORK="$(mktemp -d)"
trap 'rm -rf "${WORK:?}"' EXIT

PASSWORD="0123456789abcdef0123456789abcdef01234567"

# The exit codes the agent maps to its stable error codes (hp-common.sh).
EXIT_FAILED=1
EXIT_BAD_ARGS=2
EXIT_NOT_OWNED=3
EXIT_CONFLICT=4
EXIT_PHP_UNSUPPORTED=5
EXIT_LIMIT=6

MARKER="# hostpanel-ssh-key-agent managed"
PHP83_CLI="/opt/alt/php83/usr/bin/php"

FAILURES=0
CASES=0
CASE=""

# Records one check. $1 description, $2 expected value, $3 actual value.
expect() {
  if [ "$2" = "$3" ]; then
    printf 'ok    %s: %s\n' "$CASE" "$1"
  else
    printf 'FAIL  %s: %s (expected "%s", got "%s")\n' "$CASE" "$1" "$2" "$3"
    FAILURES=$((FAILURES + 1))
  fi
}

# yes when $2 contains $1, else no.
contains() { case "$2" in *"$1"*) echo yes ;; *) echo no ;; esac; }

# How often the fixed string $1 occurs in $2.
occurrences() { printf '%s' "$2" | grep -o -F -- "$1" | wc -l | tr -d ' '; }

# yes/no file tests: exists (follows links), is a directory, is a file, is a symlink, exists without following links.
exists() { if [ -e "$1" ]; then echo yes; else echo no; fi; }
isdir() { if [ -d "$1" ]; then echo yes; else echo no; fi; }
isfile() { if [ -f "$1" ]; then echo yes; else echo no; fi; }
islink() { if [ -L "$1" ]; then echo yes; else echo no; fi; }
lexists() { if [ -e "$1" ] || [ -L "$1" ]; then echo yes; else echo no; fi; }

# The names in a directory, one per line, empty when there are none.
listdir() { ls -A "$1"; }

# ----------------------------------------------------------------------------- fake tools

FAKE_APACHECTL='#!/bin/sh
echo "apachectl $*" >> "$HP_ROOT/calls.log"
if [ "$1" = "-t" ] && [ -e "$HP_ROOT/fail-apache" ]; then exit 1; fi
exit 0
'
FAKE_PHP_FPM='#!/bin/sh
echo "php-fpm $*" >> "$HP_ROOT/calls.log"
if [ -e "$HP_ROOT/fail-fpm" ]; then exit 1; fi
exit 0
'
FAKE_LOGGER='#!/bin/sh
echo "$(basename "$0") $*" >> "$HP_ROOT/calls.log"
'
FAKE_PHP_CLI='#!/bin/sh
exit 0
'
# `rand` prints the fixed password; `x509` reads a fake certificate (lines host=<name>, and `expiring` when it
# expires soon) for -checkend and -checkhost the way OpenSSL answers.
FAKE_OPENSSL='#!/bin/sh
if [ "$1" = x509 ]; then
  case "$*" in
    *-checkend*) if grep -qx expiring "$3"; then exit 1; fi; exit 0 ;;
    *-checkhost*) if grep -qx "host=$6" "$3"; then echo "Hostname $6 does match certificate"; else echo "Hostname $6 does NOT match certificate"; fi; exit 0 ;;
  esac
  exit 1
fi
echo '"$PASSWORD"'
'
# Knows just the statements the helpers send: the CWP domain lookup, the two existence checks and create/drop.
FAKE_MYSQL='#!/bin/sh
echo "mysql $*" >> "$HP_ROOT/calls.log"
sql="$* $(cat)"
state="$HP_ROOT/mysql"
case "$sql" in
  *"FROM root_cwp.user"*)
    user=$(echo "$sql" | sed -n "s/.*username='"'"'\([a-z0-9]*\)'"'"'.*/\1/p"); cat "$state/domain.$user" 2>/dev/null ;;
  *"information_schema.SCHEMATA"*)
    name=$(echo "$sql" | sed -n "s/.*SCHEMA_NAME='"'"'\([a-z0-9_]*\)'"'"'.*/\1/p"); [ -e "$state/db.$name" ] && echo 1 || echo 0 ;;
  *"FROM mysql.user"*)
    name=$(echo "$sql" | sed -n "s/.*User='"'"'\([a-z0-9_]*\)'"'"'.*/\1/p"); [ -e "$state/user.$name" ] && echo 1 || echo 0 ;;
  *"CREATE DATABASE"*)
    if [ -e "$HP_ROOT/fail-create" ]; then exit 1; fi
    name=$(echo "$sql" | sed -n "s/.*CREATE DATABASE \`\([a-z0-9_]*\)\`.*/\1/p"); touch "$state/db.$name" "$state/user.$name" ;;
  *"DROP DATABASE"*)
    name=$(echo "$sql" | sed -n "s/.*DROP DATABASE IF EXISTS \`\([a-z0-9_]*\)\`.*/\1/p"); rm -f "$state/db.$name" "$state/user.$name" ;;
esac
exit 0
'

# write_executable <path> <body>: writes a script and makes it executable.
write_executable() {
  mkdir -p "$(dirname "$1")"
  printf '%s' "$2" > "$1"
  chmod u+x "$1"
}

# ----------------------------------------------------------------------------- the stand-in server

R=""
HOME_A=""
VHOSTS=""
POOL=""
REGISTRY=""

# setup: a fresh server tree with the fake tools and alice's home.
setup() {
  R="$WORK/case-$CASES"
  HOME_A="$R/home/alice"
  VHOSTS="$R/usr/local/apache/conf.d/vhosts"
  POOL="$R/opt/alt/php-fpm83/usr/etc/php-fpm.d/users/alice.conf"
  REGISTRY="$R/var/lib/hostpanel-ssh-key-agent/alice"
  mkdir -p "$HOME_A/public_html" "$VHOSTS" "$R/mysql" "$R/opt/alt/php-fpm83/usr/etc/php-fpm.d/users" \
    "$R/opt/alt/php-fpm83/usr/var/sockets"
  write_executable "$R/usr/local/apache/bin/apachectl" "$FAKE_APACHECTL"
  write_executable "$R/opt/alt/php-fpm83/usr/sbin/php-fpm" "$FAKE_PHP_FPM"
  write_executable "$R/opt/alt/php83/usr/bin/php" "$FAKE_PHP_CLI"
  write_executable "$R/usr/bin/mysql" "$FAKE_MYSQL"
  write_executable "$R/usr/bin/openssl" "$FAKE_OPENSSL"
  local tool
  for tool in chown chgrp systemctl; do
    write_executable "$R/usr/bin/$tool" "$FAKE_LOGGER"
  done
  echo "example.com" > "$R/mysql/domain.alice"
}

CODE=""
RESULT=""
OUT=""

# run <helper> <args...>: runs one helper through bash (mode bits are not relied on); sets CODE, OUT (stdout) and
# RESULT (the JSON after `RESULT `, empty when it printed none).
run() {
  local name="$1"
  shift
  OUT="$(HP_ROOT="$R" bash "$HELPERS/$name" "$@" < /dev/null 2> /dev/null)"
  CODE=$?
  RESULT="$(printf '%s\n' "$OUT" | sed -n 's/^RESULT //p')"
}

# The recorded fake tool calls, empty when there were none.
calls() { cat "$R/calls.log" 2> /dev/null; }

# touch_marker <name>: a marker file the fake tools react to (fail-apache, fail-fpm, fail-create) or a MySQL object.
touch_marker() { : > "$R/$1"; }

# ensure_web [hostname] [docroot] [php] [link]: ensure-website for alice; an empty argument stays empty.
ensure_web() { run ensure-website alice "${1-app.example.com}" "${2-sites/app/current/public}" "${3-8.3}" "${4-1}"; }

# remove_web [hostname]: remove-website for alice.
remove_web() { run remove-website alice "${1-app.example.com}"; }

vhost() { cat "$VHOSTS/${1-app.example.com}.conf"; }
pool_text() { cat "$POOL"; }
webconf() { printf '%s' "$HOME_A/.conf/webservers/${1-app.example.com}.conf"; }

# cwp_vhost [file name] [docroot] [owner]: a vhost as CWP writes it for the account's own domain.
cwp_vhost() {
  local owner="${3-alice}"
  printf '<VirtualHost 1.2.3.4:80>\n\tServerName example.com\n\tDocumentRoot %s\n\tSuexecUserGroup %s %s\n</VirtualHost>\n' \
    "${2-/home/alice/public_html}" "$owner" "$owner" > "$VHOSTS/${1-example.com.conf}"
}

ensure_db() { run ensure-database alice "${1-shop}"; }
remove_db() { run remove-database alice "${1-shop}"; }
db_exists() { exists "$R/mysql/db.${1-alice_shop}"; }

# ----------------------------------------------------------------------------- website cases

test_ensure_creates_everything_and_is_idempotent() {
  ensure_web
  expect "first run" "0 {\"changed\":true,\"php_cli\":\"$PHP83_CLI\"}" "$CODE $RESULT"
  local text c
  text="$(vhost)"
  expect "vhost starts with the marker" "$MARKER" "$(head -n 1 "$VHOSTS/app.example.com.conf")"
  expect "docroot" yes "$(contains "DocumentRoot /home/alice/sites/app/current/public" "$text")"
  expect "suexec" yes "$(contains "SuexecUserGroup alice alice" "$text")"
  expect "suexec only when Apache loads mod_suexec" "<IfModule mod_suexec.c>" \
    "$(grep -B1 'SuexecUserGroup alice alice' "$VHOSTS/app.example.com.conf" | head -n 1 | sed 's/^[[:space:]]*//')"
  expect "handler" yes "$(contains "proxy:unix:/opt/alt/php-fpm83/usr/var/sockets/alice.sock|fcgi://localhost" "$text")"
  expect "sites made" yes "$(isdir "$HOME_A/sites")"
  expect "webconf php" yes "$(contains '"php-fpm_ver": "83"' "$(cat "$(webconf)")")"
  c="$(calls)"
  local call
  for call in "apachectl -t" "php-fpm -t" "systemctl reload php-fpm83" "apachectl graceful"; do
    expect "called $call" yes "$(contains "$call" "$c")"
  done
  local vhost_before pool_before
  vhost_before="$text"
  pool_before="$(pool_text)"
  ensure_web
  expect "second run" "0 {\"changed\":false,\"php_cli\":\"$PHP83_CLI\"}" "$CODE $RESULT"
  expect "vhost unchanged" "$vhost_before" "$(vhost)"
  expect "pool unchanged" "$pool_before" "$(pool_text)"
  expect "one graceful" 1 "$(occurrences graceful "$(calls)")"
}

POOL_LINES=("opcache.validate_timestamps] = 1" "opcache.revalidate_freq] = 0" "opcache.revalidate_path] = 1"
  "realpath_cache_size] = 0")

test_pool_lines_for_a_symlink_switch_only_with_link_root() {
  local line
  ensure_web app.example.com sites/app 8.3 0
  for line in "${POOL_LINES[@]}"; do
    expect "no $line" no "$(contains "$line" "$(pool_text)")"
  done
  ensure_web www.example.com releases/live/current
  expect "link root result" "{\"changed\":true,\"php_cli\":\"$PHP83_CLI\"}" "$RESULT"
  for line in "${POOL_LINES[@]}"; do
    expect "once $line" 1 "$(occurrences "$line" "$(pool_text)")"
  done
  ensure_web www.example.com releases/live/current
  for line in "${POOL_LINES[@]}"; do
    expect "still once $line" 1 "$(occurrences "$line" "$(pool_text)")"
  done
}

test_docroot_is_owned_by_the_account_group_nobody_and_left_to_the_symlink_with_link_root() {
  ensure_web app.example.com sites/app 8.3 0
  expect "docroot made" yes "$(isdir "$HOME_A/sites/app")"
  expect "chown to nobody" yes "$(contains "chown -h $(stat -c %u "$HOME_A"):nobody" "$(calls)")"
  expect "mode 2750" 2750 "$(stat -c %a "$HOME_A/sites/app")"
  ensure_web www.example.com releases/live/current
  expect "parent made" yes "$(isdir "$HOME_A/releases")"
  expect "link point not made" no "$(exists "$HOME_A/releases/live")"
}

test_a_written_pool_has_only_ini_comments() {
  ensure_web
  expect "result code" 0 "$CODE"
  expect "pool starts with the pool marker" "; hostpanel-ssh-key-agent managed" "$(head -n 1 "$POOL")"
  expect "no '#' line php-fpm would reject" 0 "$(grep -c '^[[:space:]]*#' "$POOL")"
  remove_web
  expect "own pool removed" no "$(exists "$POOL")"
}

test_without_php_there_is_no_pool_and_no_handler() {
  ensure_web app.example.com sites/app "" 0
  expect "result" '0 {"changed":true}' "$CODE $RESULT"
  expect "no handler" no "$(contains SetHandler "$(vhost)")"
  expect "no pool" no "$(exists "$POOL")"
}

test_switching_php_off_strips_the_handler_again() {
  ensure_web
  ensure_web app.example.com sites/app "" 0
  expect "no handler" no "$(contains SetHandler "$(vhost)")"
  expect "marker kept" "$MARKER" "$(head -n 1 "$VHOSTS/app.example.com.conf")"
}

test_a_link_root_without_php_is_refused() {
  ensure_web app.example.com sites/app "" 1
  expect "exit" "$EXIT_BAD_ARGS" "$CODE"
}

test_php_versions_lists_version_and_cli_path_separated_by_a_tab_and_sorted() {
  local nn
  for nn in 81 810; do
    write_executable "$R/opt/alt/php-fpm$nn/usr/sbin/php-fpm" "$FAKE_PHP_FPM"
    write_executable "$R/opt/alt/php$nn/usr/bin/php" "$FAKE_PHP_CLI"
  done
  write_executable "$R/opt/alt/php-fpm82/usr/sbin/php-fpm" "$FAKE_PHP_FPM" # no CLI: not offered
  mkdir -p "$R/opt/alt/php-fpm74/usr/sbin"                                 # no binary: not installed
  mkdir -p "$R/opt/alt/php-fpm-extra/usr/sbin"
  run php-versions
  expect "listing" "0 $(printf '8.1\t/opt/alt/php81/usr/bin/php\n8.3\t/opt/alt/php83/usr/bin/php\n8.10\t/opt/alt/php810/usr/bin/php')" \
    "$CODE $OUT"
}

test_php_versions_reads_the_cli_cwp_installs_next_to_php_fpm() {
  write_executable "$R/opt/alt/php-fpm83/usr/bin/php" "$FAKE_PHP_CLI"
  write_executable "$R/opt/alt/php-fpm84/usr/sbin/php-fpm" "$FAKE_PHP_FPM"
  write_executable "$R/opt/alt/php-fpm84/usr/bin/php" "$FAKE_PHP_CLI"
  write_executable "$R/opt/alt/php84/usr/bin/php" "$FAKE_PHP_CLI" # the php-fpm tree wins over /opt/alt/php84
  run php-versions
  expect "listing" "0 $(printf '8.3\t/opt/alt/php-fpm83/usr/bin/php\n8.4\t/opt/alt/php-fpm84/usr/bin/php')" "$CODE $OUT"
  ensure_web
  expect "ensure reports the php-fpm CLI" '0 {"changed":true,"php_cli":"/opt/alt/php-fpm83/usr/bin/php"}' "$CODE $RESULT"
}

# fake_php_cli <nn>: a CLI in CWP's php-fpm tree that answers the directories jail-extras asks it for, all present.
fake_php_cli() {
  local base="/opt/alt/php-fpm$1/usr"
  mkdir -p "$R$base/etc" "$R$base/etc/php.d" "$R$base/lib64/php/modules"
  write_executable "$R$base/bin/php" "#!/bin/sh
printf '%s\n' $base/etc $base/etc/php.d $base/lib64/php/modules
"
}

test_jail_extras_lists_each_php_cli_with_its_dirs_and_the_installed_tools() {
  write_executable "$R/opt/alt/php-fpm84/usr/sbin/php-fpm" "$FAKE_PHP_FPM"
  fake_php_cli 83
  fake_php_cli 84
  write_executable "$R/usr/bin/tar" "$FAKE_LOGGER"
  mkdir -p "$R/etc/pki/tls/certs"
  : > "$R/etc/pki/tls/certs/ca-bundle.crt"
  run jail-extras /etc/pki/tls/certs
  expect "exit" 0 "$CODE"
  local path
  for path in /usr/bin/tar /usr/bin/mysql \
    /opt/alt/php-fpm83/usr/bin/php /opt/alt/php-fpm83/usr/etc /opt/alt/php-fpm83/usr/etc/php.d \
    /opt/alt/php-fpm83/usr/lib64/php/modules \
    /opt/alt/php-fpm84/usr/bin/php /opt/alt/php-fpm84/usr/etc /opt/alt/php-fpm84/usr/etc/php.d \
    /opt/alt/php-fpm84/usr/lib64/php/modules /etc/pki/tls/certs/ca-bundle.crt; do
    expect "lists $path" 1 "$(printf '%s\n' "$OUT" | grep -c -x -F -- "$path")"
  done
  expect "no missing tool" 0 "$(printf '%s\n' "$OUT" | grep -c -x -F -- /usr/bin/rsync)"
  expect "no HP_ROOT" no "$(contains "$R" "$OUT")"
}

test_jail_extras_refuses_a_bad_trust_directory() {
  run jail-extras relative/dir
  expect "relative" "$EXIT_BAD_ARGS" "$CODE"
  run jail-extras /etc/../root
  expect "dot-dot" "$EXIT_BAD_ARGS" "$CODE"
  expect "nothing listed" "" "$OUT"
}

test_a_php_version_without_its_cli_is_refused() {
  rm "$R/opt/alt/php83/usr/bin/php"
  ensure_web
  expect "exit" "$EXIT_PHP_UNSUPPORTED" "$CODE"
  expect "no vhost" "" "$(listdir "$VHOSTS")"
}

# With link_root the docroot's parent directory is the link point the deployer switches (`current` of
# sites/live/current/public): never created, nor anything below it; only the directories above it are.
test_link_root_never_creates_the_link_point_or_anything_under_it() {
  ensure_web app.example.com sites/live/current/public
  expect "first run" "0 {\"changed\":true,\"php_cli\":\"$PHP83_CLI\"}" "$CODE $RESULT"
  expect "parents made" yes "$(isdir "$HOME_A/sites/live")"
  expect "link point not made" no "$(lexists "$HOME_A/sites/live/current")"
  ensure_web app.example.com sites/live/current/public
  expect "second run" "0 {\"changed\":false,\"php_cli\":\"$PHP83_CLI\"}" "$CODE $RESULT"
  expect "link point still not made" no "$(lexists "$HOME_A/sites/live/current")"
  ensure_web www.example.com current/public
  expect "top exit" 0 "$CODE"
  expect "top link point not made" no "$(lexists "$HOME_A/current")"
  ln -s "$HOME_A/releases/one" "$HOME_A/a-dangling"
  ensure_web x.example.com a-dangling/public
  expect "dangling exit" 0 "$CODE"
  expect "target not made" no "$(lexists "$HOME_A/releases")"
}

test_link_root_needs_at_least_two_components() {
  ensure_web app.example.com current 8.3 1
  expect "exit" "$EXIT_BAD_ARGS" "$CODE"
  expect "no vhost" "" "$(listdir "$VHOSTS")"
  expect "nothing made" no "$(exists "$HOME_A/current")"
}

test_link_root_accepts_an_existing_symlink_at_the_link_point() {
  mkdir -p "$HOME_A/sites/live/releases/one/public"
  ln -s releases/one "$HOME_A/sites/live/current"
  ensure_web app.example.com sites/live/current/public
  expect "exit" 0 "$CODE"
  expect "still a link" yes "$(islink "$HOME_A/sites/live/current")"
  expect "target kept" releases/one "$(readlink "$HOME_A/sites/live/current")"
  ensure_web app.example.com sites/live/current/public
  expect "rerun" "0 {\"changed\":false,\"php_cli\":\"$PHP83_CLI\"}" "$CODE $RESULT"
}

test_a_non_empty_directory_at_the_link_point_is_a_conflict_and_is_kept() {
  mkdir -p "$HOME_A/sites/live/current/public"
  printf 'kept' > "$HOME_A/sites/live/current/public/index.html"
  ensure_web app.example.com sites/live/current/public
  expect "exit" "$EXIT_CONFLICT" "$CODE"
  expect "file kept" yes "$(isfile "$HOME_A/sites/live/current/public/index.html")"
  # also when a registry entry of the same docroot exists: a non-empty directory is never removed
  mkdir -p "$REGISTRY"
  printf 'docroot=sites/live/current/public\nlink_root=1\n' > "$REGISTRY/website.app.example.com"
  ensure_web app.example.com sites/live/current/public
  expect "exit with entry" "$EXIT_CONFLICT" "$CODE"
  expect "file kept with entry" yes "$(isfile "$HOME_A/sites/live/current/public/index.html")"
  expect "no vhost" "" "$(listdir "$VHOSTS")"
  expect "no pool" no "$(exists "$POOL")"
  expect "no reload" no "$(contains reload "$(calls)")"
}

test_a_file_at_the_link_point_is_a_conflict_and_is_kept() {
  mkdir -p "$HOME_A/sites/live"
  printf 'kept' > "$HOME_A/sites/live/current"
  ensure_web app.example.com sites/live/current/public
  expect "exit" "$EXIT_CONFLICT" "$CODE"
  expect "file kept" kept "$(cat "$HOME_A/sites/live/current")"
}

test_an_empty_directory_at_the_link_point_the_helper_made_earlier_is_removed() {
  mkdir -p "$HOME_A/sites/live/current" "$REGISTRY"
  printf 'docroot=sites/live/current/public\nlink_root=1\n' > "$REGISTRY/website.app.example.com"
  ensure_web app.example.com sites/live/current/public
  expect "exit" 0 "$CODE"
  expect "link point gone" no "$(lexists "$HOME_A/sites/live/current")"
  expect "parent kept" yes "$(isdir "$HOME_A/sites/live")"
  ensure_web app.example.com sites/live/current/public
  expect "rerun" "0 {\"changed\":false,\"php_cli\":\"$PHP83_CLI\"}" "$CODE $RESULT"
}

test_an_empty_directory_at_the_link_point_the_helper_did_not_make_is_a_conflict() {
  mkdir -p "$HOME_A/sites/live/current"
  ensure_web app.example.com sites/live/current/public
  expect "exit" "$EXIT_CONFLICT" "$CODE"
  expect "directory kept" yes "$(isdir "$HOME_A/sites/live/current")"
  expect "no vhost" "" "$(listdir "$VHOSTS")"
}

test_php_version_that_is_not_installed_is_refused_and_changes_nothing() {
  ensure_web app.example.com sites/app 7.4
  expect "exit" "$EXIT_PHP_UNSUPPORTED" "$CODE"
  expect "no vhost" no "$(exists "$VHOSTS/app.example.com.conf")"
  expect "no sites" no "$(exists "$HOME_A/sites")"
}

test_foreign_hostnames_are_refused() {
  local hostname
  for hostname in other.com notexample.com example.com.evil.com example.org; do
    ensure_web "$hostname"
    expect "refused $hostname" "$EXIT_NOT_OWNED" "$CODE"
  done
  expect "no vhost" "" "$(listdir "$VHOSTS")"
  ensure_web example.com
  expect "own domain" 0 "$CODE"
  ensure_web a.b.example.com
  expect "own subdomain" 0 "$CODE"
}

# ----------------------------------------------------------------------------- shared zones (companion sites)

# shared_zones_conf <value> [mode]: alice's domain becomes intera.sites.example.com and agent.conf lists the zones.
shared_zones_conf() {
  echo "intera.sites.example.com" > "$R/mysql/domain.alice"
  mkdir -p "$R/etc/hostpanel-ssh-key-agent"
  printf '[agent]\nprovider = cwp\nshared_zones = %s\n' "$1" > "$R/etc/hostpanel-ssh-key-agent/agent.conf"
  chmod "${2-644}" "$R/etc/hostpanel-ssh-key-agent/agent.conf"
}

test_a_companion_beside_the_domain_in_a_shared_zone_is_allowed() {
  shared_zones_conf "other.org, sites.example.com"
  ensure_web intera-stage.sites.example.com sites/stage/current/public
  expect "stage companion" 0 "$CODE"
  expect "own vhost" "$MARKER" "$(head -n 1 "$VHOSTS/intera-stage.sites.example.com.conf")"
  ensure_web intera-pr42.sites.example.com sites/pr/current/public
  expect "digits suffix" 0 "$CODE"
  remove_web intera-stage.sites.example.com
  expect "remove companion" '0 {"changed":true}' "$CODE $RESULT"
  expect "vhost gone" no "$(exists "$VHOSTS/intera-stage.sites.example.com.conf")"
}

test_the_main_domain_beside_a_companion_account_is_allowed() {
  shared_zones_conf "sites.example.com"
  echo "intera-stage.sites.example.com" > "$R/mysql/domain.alice"
  ensure_web intera.sites.example.com sites/live/current/public
  expect "live beside stage" 0 "$CODE"
}

test_names_that_are_not_companions_in_a_shared_zone_are_refused() {
  shared_zones_conf "sites.example.com"
  local hostname
  for hostname in intera-.sites.example.com intera-Stage.sites.example.com; do
    ensure_web "$hostname"
    expect "not a hostname $hostname" "$EXIT_BAD_ARGS" "$CODE"
  done
  for hostname in other.sites.example.com interastage.sites.example.com \
    intera-stage-x.sites.example.com a.intera-stage.sites.example.com \
    intera-stage.other.example.com intera-stage.example.com inter-stage.sites.example.com; do
    ensure_web "$hostname"
    expect "refused $hostname" "$EXIT_NOT_OWNED" "$CODE"
  done
  expect "no vhost" "" "$(listdir "$VHOSTS")"
}

test_a_companion_is_refused_without_shared_zones() {
  shared_zones_conf ""
  ensure_web intera-stage.sites.example.com
  expect "empty key" "$EXIT_NOT_OWNED" "$CODE"
  rm "$R/etc/hostpanel-ssh-key-agent/agent.conf"
  ensure_web intera-stage.sites.example.com
  expect "no agent.conf" "$EXIT_NOT_OWNED" "$CODE"
  shared_zones_conf "example.com"
  ensure_web intera-stage.sites.example.com
  expect "two labels under the zone" "$EXIT_NOT_OWNED" "$CODE"
  shared_zones_conf "sites.example.com" 666
  ensure_web intera-stage.sites.example.com
  expect "world-writable agent.conf ignored" "$EXIT_NOT_OWNED" "$CODE"
  shared_zones_conf "sites.example.com/x,sites..example.com"
  ensure_web intera-stage.sites.example.com
  expect "bad entries skipped" "$EXIT_NOT_OWNED" "$CODE"
  printf '[other]\nshared_zones = sites.example.com\n' > "$R/etc/hostpanel-ssh-key-agent/agent.conf"
  ensure_web intera-stage.sites.example.com
  expect "other section ignored" "$EXIT_NOT_OWNED" "$CODE"
  expect "no vhost" "" "$(listdir "$VHOSTS")"
}

test_tls_is_issued_for_a_companion() {
  acme_setup
  shared_zones_conf "sites.example.com"
  ensure_web intera-stage.sites.example.com sites/stage/current/public
  expect "exit" 0 "$CODE"
  expect "issued" yes "$(contains "acme.sh --issue --server letsencrypt -d intera-stage.sites.example.com" "$(calls)")"
  expect "ssl vhost" yes "$(isfile "$(ssl_vhost intera-stage.sites.example.com)")"
}

test_docroot_cannot_leave_the_home_through_a_symlink() {
  ln -s /etc "$HOME_A/out"
  ensure_web app.example.com out/site
  expect "out refused" yes "$([ "$CODE" -ne 0 ] && echo yes || echo no)"
  ln -s "$HOME_A/.ssh" "$HOME_A/keys"
  ensure_web app.example.com keys
  expect "keys refused" yes "$([ "$CODE" -ne 0 ] && echo yes || echo no)"
  expect "no vhost" "" "$(listdir "$VHOSTS")"
}

test_vhost_of_another_account_is_not_the_accounts_own() {
  cwp_vhost app.example.com.conf /home/bob/app bob
  ensure_web
  expect "exit" "$EXIT_NOT_OWNED" "$CODE"
}

test_cwp_vhost_serving_another_docroot_is_a_conflict() {
  cwp_vhost example.com.conf /home/alice/elsewhere
  ensure_web example.com sites/app
  expect "main domain" "$EXIT_CONFLICT" "$CODE"
  cwp_vhost shop.example.com.conf
  ensure_web shop.example.com sites/app
  expect "public_html of a subdomain" "$EXIT_CONFLICT" "$CODE"
  expect "public_html untouched" no "$(islink "$HOME_A/public_html")"
}

test_cwp_vhost_keeps_its_content_and_only_gets_the_handler() {
  cwp_vhost
  local original text
  original="$(cat "$VHOSTS/example.com.conf")"
  ensure_web example.com public_html 8.3 0
  expect "exit" 0 "$CODE"
  text="$(vhost example.com)"
  expect "starts as CWP wrote it" "<VirtualHost 1.2.3.4:80>" "$(head -n 1 "$VHOSTS/example.com.conf")"
  expect "handler" yes "$(contains SetHandler "$text")"
  expect "one VirtualHost end" 1 "$(occurrences "</VirtualHost>" "$text")"
  remove_web example.com
  expect "remove result" '{"changed":true}' "$RESULT"
  expect "restored" "$original" "$(vhost example.com)"
}

test_a_failing_apache_test_restores_everything() {
  touch_marker fail-apache
  ensure_web
  expect "exit" "$EXIT_FAILED" "$CODE"
  expect "no vhost" "" "$(listdir "$VHOSTS")"
  expect "no pool" no "$(exists "$POOL")"
  expect "no sites" no "$(exists "$HOME_A/sites")"
  expect "no webconf" no "$(exists "$(webconf)")"
  expect "no registry" no "$(exists "$REGISTRY")"
  expect "no graceful" no "$(contains graceful "$(calls)")"
}

test_a_failing_pool_test_restores_the_pool_and_vhost_edits() {
  ensure_web app.example.com sites/app 8.3 0
  local pool_before vhost_before
  pool_before="$(pool_text)"
  vhost_before="$(vhost)"
  touch_marker fail-fpm
  ensure_web www.example.com releases/live/current
  expect "exit" "$EXIT_FAILED" "$CODE"
  expect "pool restored" "$pool_before" "$(pool_text)"
  expect "vhost restored" "$vhost_before" "$(vhost)"
  expect "no new vhost" no "$(exists "$VHOSTS/www.example.com.conf")"
}

test_remove_takes_back_only_what_ensure_made() {
  ensure_web
  remove_web
  expect "first remove" '0 {"changed":true}' "$CODE $RESULT"
  expect "no vhost" "" "$(listdir "$VHOSTS")"
  expect "no pool" no "$(exists "$POOL")"
  expect "no webconf" no "$(exists "$(webconf)")"
  expect "no website entries" "" "$(listdir "$REGISTRY" | grep '^website\.')"
  remove_web
  expect "second remove" '0 {"changed":false}' "$CODE $RESULT"
}

test_remove_deletes_the_docroot_it_made_when_it_is_empty() {
  ensure_web app.example.com sites/app 8.3 0
  remove_web
  expect "docroot gone" no "$(exists "$HOME_A/sites/app")"
}

test_remove_never_deletes_customer_files() {
  ensure_web app.example.com sites/app 8.3 0
  : > "$HOME_A/sites/app/index.html"
  remove_web
  expect "result" '{"changed":true}' "$RESULT"
  expect "page kept" yes "$(exists "$HOME_A/sites/app/index.html")"
}

test_remove_keeps_a_directory_the_customer_already_had() {
  mkdir -p "$HOME_A/mine"
  ensure_web app.example.com mine 8.3 0
  remove_web
  expect "kept" yes "$(isdir "$HOME_A/mine")"
}

test_remove_keeps_the_pool_while_another_website_uses_it() {
  ensure_web
  ensure_web two.example.com sites/two/current/public
  remove_web
  expect "pool kept" yes "$(exists "$POOL")"
  remove_web two.example.com
  expect "pool gone" no "$(exists "$POOL")"
}

test_remove_never_removes_a_pool_it_did_not_write() {
  printf '[alice]\nlisten = x\n' > "$POOL"
  ensure_web
  remove_web
  expect "pool kept" yes "$(exists "$POOL")"
}

test_remove_refuses_a_vhost_it_did_not_create() {
  cwp_vhost shop.example.com.conf
  remove_web shop.example.com
  expect "exit" "$EXIT_NOT_OWNED" "$CODE"
  expect "vhost kept" yes "$(exists "$VHOSTS/shop.example.com.conf")"
  remove_web never.example.com
  expect "unknown host" '{"changed":false}' "$RESULT"
}

test_remove_refuses_a_vhost_of_another_account() {
  ensure_web
  sed -i 's/SuexecUserGroup alice alice/SuexecUserGroup bob bob/' "$VHOSTS/app.example.com.conf"
  remove_web
  expect "exit" "$EXIT_NOT_OWNED" "$CODE"
}

test_remove_restores_when_the_apache_test_fails() {
  ensure_web
  touch_marker fail-apache
  remove_web
  expect "exit" "$EXIT_FAILED" "$CODE"
  expect "vhost kept" yes "$(exists "$VHOSTS/app.example.com.conf")"
  expect "entry kept" yes "$(exists "$REGISTRY/website.app.example.com")"
}

test_arguments_that_are_not_valid_are_refused_before_anything_changes() {
  run ensure-website Alice app.example.com sites/app 8.3 1
  expect "account" "$EXIT_BAD_ARGS" "$CODE"
  run ensure-website alice app_example sites/app 8.3 1
  expect "hostname" "$EXIT_BAD_ARGS" "$CODE"
  run ensure-website alice app.example.com ../up 8.3 1
  expect "docroot" "$EXIT_BAD_ARGS" "$CODE"
  run ensure-website alice app.example.com sites/app eight 1
  expect "php" "$EXIT_BAD_ARGS" "$CODE"
  run ensure-website alice app.example.com sites/app 8.3 2
  expect "link" "$EXIT_BAD_ARGS" "$CODE"
  run ensure-website alice
  expect "count" "$EXIT_BAD_ARGS" "$CODE"
  expect "no vhost" "" "$(listdir "$VHOSTS")"
  expect "no calls" "" "$(calls)"
}

# ----------------------------------------------------------------------------- main domain: public_html as a symlink

LIVE="sites/live/current/public"
TPL_PAGE="<html><body>Default page of a new account</body></html>"

# cwp_placeholder: CWP's new-account template on the server and the copy of it CWP put in alice's public_html.
cwp_placeholder() {
  local tpl="$R/usr/local/cwpsrv/htdocs/resources/admin/tpl/new_account_tpl"
  mkdir -p "$tpl"
  printf '%s\n' "$TPL_PAGE" > "$tpl/index.html"
  cp "$tpl/index.html" "$HOME_A/public_html/index.html"
}

# backups: the public_html.hostpanel-bak-* names in alice's home, one per line.
backups() { (cd "$HOME_A" && ls -d public_html.hostpanel-bak-* 2> /dev/null); }

test_main_domain_with_the_placeholder_links_public_html_and_keeps_the_placeholder() {
  cwp_vhost
  cwp_placeholder
  ensure_web example.com "$LIVE"
  expect "first run" "0 {\"changed\":true,\"php_cli\":\"$PHP83_CLI\"}" "$CODE $RESULT"
  expect "public_html is a link" yes "$(islink "$HOME_A/public_html")"
  expect "relative target" "$LIVE" "$(readlink "$HOME_A/public_html")"
  expect "link owned by the account" yes "$(contains "chown -h $(stat -c %u "$HOME_A"):$(stat -c %g "$HOME_A/$(backups)") $HOME_A/public_html" "$(calls)")"
  expect "one backup" 1 "$(backups | wc -l | tr -d ' ')"
  expect "backup name" yes "$(backups | grep -qE '^public_html\.hostpanel-bak-[0-9]{8}T[0-9]{6}Z$' && echo yes || echo no)"
  expect "placeholder kept" "$TPL_PAGE" "$(cat "$HOME_A/$(backups)/index.html")"
  expect "vhost docroot kept" yes "$(contains "DocumentRoot /home/alice/public_html" "$(vhost example.com)")"
  expect "vhost starts as CWP wrote it" "<VirtualHost 1.2.3.4:80>" "$(head -n 1 "$VHOSTS/example.com.conf")"
  expect "vhost keeps one end" 1 "$(occurrences "</VirtualHost>" "$(vhost example.com)")"
  expect "link point not made" no "$(lexists "$HOME_A/$LIVE")"
  ensure_web example.com "$LIVE"
  expect "second run" "0 {\"changed\":false,\"php_cli\":\"$PHP83_CLI\"}" "$CODE $RESULT"
  expect "still one backup" 1 "$(backups | wc -l | tr -d ' ')"
}

test_main_domain_link_root_leaves_current_to_the_deployer_and_public_html_resolves_once_it_makes_it() {
  cwp_vhost
  cwp_placeholder
  ensure_web example.com "$LIVE"
  expect "exit" 0 "$CODE"
  expect "current not made" no "$(lexists "$HOME_A/sites/live/current")"
  expect "public_html linked" "$LIVE" "$(readlink "$HOME_A/public_html")"
  expect "well-known beside the releases" yes "$(isdir "$HOME_A/sites/.well-known")"
  mkdir -p "$HOME_A/sites/live/releases/one/public"
  printf 'live' > "$HOME_A/sites/live/releases/one/public/index.html"
  ln -sfn releases/one "$HOME_A/sites/live/current.tmp"
  mv -T "$HOME_A/sites/live/current.tmp" "$HOME_A/sites/live/current"
  expect "public_html serves the release" live "$(cat "$HOME_A/public_html/index.html")"
  ensure_web example.com "$LIVE"
  expect "rerun" "0 {\"changed\":false,\"php_cli\":\"$PHP83_CLI\"}" "$CODE $RESULT"
}

test_main_domain_with_a_two_component_link_root_docroot_keeps_well_known_in_the_home() {
  cwp_vhost
  ensure_web example.com current/public
  expect "exit" 0 "$CODE"
  expect "current not made" no "$(lexists "$HOME_A/current")"
  expect "well-known in the home" yes "$(isdir "$HOME_A/.well-known")"
  remove_web example.com
  expect "well-known gone" no "$(exists "$HOME_A/.well-known")"
}

test_main_domain_with_customer_files_in_public_html_is_a_conflict_and_is_kept() {
  cwp_vhost
  cwp_placeholder
  local original
  original="$(cat "$VHOSTS/example.com.conf")"
  printf 'mine' > "$HOME_A/public_html/shop.php"
  ensure_web example.com "$LIVE"
  expect "extra file" "$EXIT_CONFLICT" "$CODE"
  rm "$HOME_A/public_html/shop.php"
  printf 'my own page' > "$HOME_A/public_html/index.html"
  ensure_web example.com "$LIVE"
  expect "changed default page" "$EXIT_CONFLICT" "$CODE"
  rm "$HOME_A/public_html/index.html"
  mkdir -p "$HOME_A/public_html/cgi-bin"
  : > "$HOME_A/public_html/cgi-bin/run.cgi"
  ensure_web example.com "$LIVE"
  expect "non-empty cgi-bin" "$EXIT_CONFLICT" "$CODE"
  expect "still a directory" no "$(islink "$HOME_A/public_html")"
  expect "files kept" yes "$(isfile "$HOME_A/public_html/cgi-bin/run.cgi")"
  expect "no backup" "" "$(backups)"
  expect "vhost untouched" "$original" "$(cat "$VHOSTS/example.com.conf")"
  expect "no sites" no "$(exists "$HOME_A/sites")"
  expect "no registry" no "$(exists "$REGISTRY")"
}

test_main_domain_accepts_an_empty_cgi_bin_and_autossl_tokens_as_placeholder() {
  cwp_vhost
  cwp_placeholder
  mkdir -p "$HOME_A/public_html/cgi-bin" "$HOME_A/public_html/.well-known/acme-challenge"
  : > "$HOME_A/public_html/.well-known/acme-challenge/token"
  ensure_web example.com "$LIVE"
  expect "exit" 0 "$CODE"
  expect "linked" yes "$(islink "$HOME_A/public_html")"
  expect "token kept in the backup" yes "$(isfile "$HOME_A/$(backups)/.well-known/acme-challenge/token")"
}

test_main_domain_already_linked_to_the_docroot_is_left_as_it_is() {
  cwp_vhost
  rmdir "$HOME_A/public_html"
  ln -s "$LIVE" "$HOME_A/public_html"
  ensure_web example.com "$LIVE"
  expect "exit" 0 "$CODE"
  expect "same link" "$LIVE" "$(readlink "$HOME_A/public_html")"
  expect "no backup" "" "$(backups)"
  expect "link not chowned" no "$(contains "$HOME_A/public_html" "$(calls)")"
  rm "$HOME_A/public_html"
  ln -s sites/other "$HOME_A/public_html"
  ensure_web example.com "$LIVE"
  expect "linked elsewhere" "$EXIT_CONFLICT" "$CODE"
  expect "other link kept" sites/other "$(readlink "$HOME_A/public_html")"
}

test_main_domain_docroot_inside_public_html_is_a_conflict() {
  cwp_vhost
  ensure_web example.com public_html/app 8.3 0
  expect "exit" "$EXIT_CONFLICT" "$CODE"
  expect "still a directory" no "$(islink "$HOME_A/public_html")"
}

test_main_domain_shares_one_well_known_directory_for_autossl() {
  cwp_vhost
  ensure_web example.com "$LIVE"
  expect "made" yes "$(isdir "$HOME_A/sites/.well-known")"
  expect "mode 2750" 2750 "$(stat -c %a "$HOME_A/sites/.well-known")"
  expect "owned by the account" yes "$(contains "chown -h $(stat -c %u "$HOME_A"):nobody $(realpath "$HOME_A")/sites/.well-known" "$(calls)")"
  expect "registry" yes "$(contains "well_known_created=1" "$(cat "$REGISTRY/website.example.com")")"
}

test_main_domain_with_a_file_at_the_well_known_point_is_a_conflict() {
  cwp_vhost
  cwp_placeholder
  mkdir -p "$HOME_A/sites"
  : > "$HOME_A/sites/.well-known"
  ensure_web example.com "$LIVE"
  expect "exit" "$EXIT_CONFLICT" "$CODE"
  expect "placeholder in place" "$TPL_PAGE" "$(cat "$HOME_A/public_html/index.html")"
}

test_main_domain_link_is_undone_when_the_apache_test_fails() {
  cwp_vhost
  cwp_placeholder
  touch_marker fail-apache
  ensure_web example.com "$LIVE"
  expect "exit" "$EXIT_FAILED" "$CODE"
  expect "directory again" no "$(islink "$HOME_A/public_html")"
  expect "placeholder back" "$TPL_PAGE" "$(cat "$HOME_A/public_html/index.html")"
  expect "no backup" "" "$(backups)"
  expect "no well-known" no "$(exists "$HOME_A/sites/.well-known")"
}

test_remove_restores_the_placeholder_of_the_main_domain() {
  cwp_vhost
  cwp_placeholder
  ensure_web example.com "$LIVE"
  remove_web example.com
  expect "result" '0 {"changed":true}' "$CODE $RESULT"
  expect "directory again" no "$(islink "$HOME_A/public_html")"
  expect "placeholder back" "$TPL_PAGE" "$(cat "$HOME_A/public_html/index.html")"
  expect "no backup left" "" "$(backups)"
  expect "well-known gone" no "$(exists "$HOME_A/sites/.well-known")"
}

test_remove_makes_an_empty_public_html_when_there_was_none() {
  cwp_vhost
  rmdir "$HOME_A/public_html"
  ensure_web example.com "$LIVE"
  expect "linked" yes "$(islink "$HOME_A/public_html")"
  remove_web example.com
  expect "empty directory" "yes no" "$(isdir "$HOME_A/public_html") $(islink "$HOME_A/public_html")"
  expect "empty" "" "$(listdir "$HOME_A/public_html")"
  expect "mode 750" 750 "$(stat -c %a "$HOME_A/public_html")"
}

test_remove_never_touches_a_public_html_that_is_not_its_link() {
  cwp_vhost
  cwp_placeholder
  ensure_web example.com "$LIVE"
  rm "$HOME_A/public_html"
  mkdir "$HOME_A/public_html"
  printf 'mine' > "$HOME_A/public_html/index.php"
  remove_web example.com
  expect "exit" 0 "$CODE"
  expect "customer file kept" mine "$(cat "$HOME_A/public_html/index.php")"
  expect "backup kept" 1 "$(backups | wc -l | tr -d ' ')"
}

test_a_subdomain_never_touches_public_html() {
  cwp_vhost
  cwp_placeholder
  ensure_web preview.example.com sites/preview/current/public
  expect "exit" 0 "$CODE"
  expect "own vhost" "$MARKER" "$(head -n 1 "$VHOSTS/preview.example.com.conf")"
  expect "public_html untouched" "no $TPL_PAGE" "$(islink "$HOME_A/public_html") $(cat "$HOME_A/public_html/index.html")"
  expect "no well-known" no "$(exists "$HOME_A/sites/.well-known")"
  expect "no main_link" yes "$(contains "main_link=0" "$(cat "$REGISTRY/website.preview.example.com")")"
}

# ----------------------------------------------------------------------------- database cases

test_create_returns_the_password_once_and_is_idempotent() {
  ensure_db
  expect "created" "0 {\"created\":true,\"database\":\"alice_shop\",\"username\":\"alice_shop\",\"password\":\"$PASSWORD\"}" \
    "$CODE $RESULT"
  expect "exists" yes "$(db_exists)"
  ensure_db
  expect "again" '0 {"created":false,"database":"alice_shop","username":"alice_shop"}' "$CODE $RESULT"
}

test_password_never_reaches_a_command_line_or_the_registry() {
  ensure_db
  expect "not in calls" no "$(contains "$PASSWORD" "$(calls)")"
  local entry
  for entry in "$REGISTRY"/*; do
    expect "not in ${entry##*/}" no "$(contains "$PASSWORD" "$(cat "$entry")")"
  done
}

test_a_database_that_was_not_created_by_the_helper_is_refused() {
  touch_marker mysql/db.alice_shop
  ensure_db
  expect "ensure" "$EXIT_NOT_OWNED" "$CODE"
  remove_db
  expect "remove" "$EXIT_NOT_OWNED" "$CODE"
  expect "kept" yes "$(db_exists)"
}

test_a_foreign_user_of_that_name_is_refused() {
  touch_marker mysql/user.alice_shop
  ensure_db
  expect "exit" "$EXIT_NOT_OWNED" "$CODE"
  expect "not created" no "$(db_exists)"
}

test_remove_drops_and_forgets_and_is_idempotent() {
  ensure_db
  remove_db
  expect "dropped" '0 {"changed":true}' "$CODE $RESULT"
  expect "gone" no "$(db_exists)"
  remove_db
  expect "again" '{"changed":false}' "$RESULT"
  ensure_db
  expect "created anew" yes "$(contains '"created":true' "$RESULT")"
}

test_database_limit() {
  local index
  for index in 0 1 2 3 4 5 6 7 8 9; do
    ensure_db "d$index"
    expect "d$index created" yes "$(contains '"created":true' "$RESULT")"
  done
  ensure_db extra
  expect "limit" "$EXIT_LIMIT" "$CODE"
  expect "extra not created" no "$(db_exists alice_extra)"
  ensure_db d3
  expect "d3 exists already" yes "$(contains '"created":false' "$RESULT")"
}

test_a_failed_creation_leaves_nothing_and_no_registry_entry() {
  touch_marker fail-create
  ensure_db
  expect "exit" "$EXIT_FAILED" "$CODE"
  expect "not created" no "$(db_exists)"
  expect "no entry" no "$(exists "$REGISTRY/database.shop")"
  rm "$R/fail-create"
  ensure_db
  expect "created after" yes "$(contains '"created":true' "$RESULT")"
}

test_a_label_that_is_not_valid_is_refused() {
  ensure_db Shop
  expect "ensure" "$EXIT_BAD_ARGS" "$CODE"
  remove_db 1shop
  expect "remove" "$EXIT_BAD_ARGS" "$CODE"
  expect "no calls" "" "$(calls)"
}

# ----------------------------------------------------------------------------- DNS cases (CWP's own named)

FAKE_CHECKZONE='#!/bin/sh
echo "named-checkzone $*" >> "$HP_ROOT/calls.log"
if [ -e "$HP_ROOT/fail-checkzone" ]; then exit 1; fi
exit 0
'
DNS_TAG="; #hostpanel-ssh-key-agent"
ZONE_DB=""

# named_zone [zone] [extra line]: named's tools and a zone as CWP writes it, apex A and AAAA.
named_zone() {
  local zone="${1-example.com}"
  write_executable "$R/usr/sbin/rndc" "$FAKE_LOGGER"
  write_executable "$R/usr/sbin/named-checkzone" "$FAKE_CHECKZONE"
  mkdir -p "$R/var/named"
  ZONE_DB="$R/var/named/$zone.db"
  {
    printf '; Generated by CWP\n$TTL 14400\n'
    printf '@    86400        IN      SOA     ns3.example.net. postmaster.%s. (\n' "$zone"
    printf '\t\t\t\t2020010101 ; serial, todays date+todays\n\t\t\t\t3600            ; refresh, seconds\n'
    printf '\t\t\t\t86400 )         ; minimum, seconds\n'
    printf '@\t86400\tIN\tNS\t\tns3.example.net.\n@ IN A 5.6.7.8\n@ IN AAAA 2001:db8::1\n'
    printf 'www 14400 IN CNAME %s.\n' "$zone"
    [ -z "${2-}" ] || printf '%s\n' "$2"
  } > "$ZONE_DB"
}
zone_serial() { sed -n 's/^[[:space:]]*\([0-9]*\) ; serial.*/\1/p' "$ZONE_DB"; }

test_dns_record_is_added_once_with_a_raised_serial_and_reloaded() {
  named_zone
  ensure_web
  expect "changed" "0" "$CODE"
  expect "A record" 1 "$(grep -cxF "app 14400 IN A 5.6.7.8 $DNS_TAG app.example.com" "$ZONE_DB")"
  expect "AAAA record" 1 "$(grep -cxF "app 14400 IN AAAA 2001:db8::1 $DNS_TAG app.example.com" "$ZONE_DB")"
  expect "serial" "$(date -u +%Y%m%d)01" "$(zone_serial)"
  expect "checked" yes "$(contains "named-checkzone -q example.com" "$(calls)")"
  expect "reloaded" 1 "$(occurrences "rndc reload example.com" "$(calls)")"
  expect "registry" yes "$(contains "dns_created=1" "$(cat "$REGISTRY/website.app.example.com")")"
  local before
  before="$(cat "$ZONE_DB")"
  ensure_web
  expect "second run" "0 {\"changed\":false,\"php_cli\":\"$PHP83_CLI\"}" "$CODE $RESULT"
  expect "zone unchanged" "$before" "$(cat "$ZONE_DB")"
  expect "one reload" 1 "$(occurrences "rndc reload" "$(calls)")"
}

test_dns_serial_already_today_is_raised_by_one() {
  named_zone
  sed -i "s/2020010101/$(date -u +%Y%m%d)07/" "$ZONE_DB"
  ensure_web
  expect "serial" "$(date -u +%Y%m%d)08" "$(zone_serial)"
}

test_dns_uses_the_longest_zone() {
  named_zone
  named_zone stage.example.com
  ensure_web preview.stage.example.com
  expect "record in the sub zone" 1 "$(grep -c "^preview 14400 IN A 5.6.7.8 " "$ZONE_DB")"
  expect "main zone untouched" 0 "$(grep -c hostpanel "$R/var/named/example.com.db")"
}

test_dns_existing_name_is_not_added() {
  named_zone example.com "app 300 IN A 9.9.9.9"
  local before
  before="$(cat "$ZONE_DB")"
  ensure_web
  expect "exit" 0 "$CODE"
  expect "zone unchanged" "$before" "$(cat "$ZONE_DB")"
  expect "no reload" no "$(contains rndc "$(calls)")"
  expect "registry" yes "$(contains "dns_created=0" "$(cat "$REGISTRY/website.app.example.com")")"
}

test_dns_without_a_zone_changes_nothing() {
  named_zone other.org
  local before
  before="$(cat "$ZONE_DB")"
  ensure_web
  expect "exit" 0 "$CODE"
  expect "zone unchanged" "$before" "$(cat "$ZONE_DB")"
  expect "no rndc" no "$(contains rndc "$(calls)")"
  expect "no checkzone" no "$(contains checkzone "$(calls)")"
}

test_dns_main_domain_gets_no_record() {
  named_zone
  cwp_vhost
  local before
  before="$(cat "$ZONE_DB")"
  ensure_web example.com public_html 8.3 0
  expect "zone unchanged" "$before" "$(cat "$ZONE_DB")"
}

test_dns_checkzone_failure_restores_everything() {
  named_zone
  touch_marker fail-checkzone
  local before
  before="$(cat "$ZONE_DB")"
  ensure_web
  expect "exit" "$EXIT_FAILED" "$CODE"
  expect "zone restored" "$before" "$(cat "$ZONE_DB")"
  expect "no vhost" "" "$(listdir "$VHOSTS")"
  expect "no reload" no "$(contains "rndc reload" "$(calls)")"
  expect "no registry" no "$(exists "$REGISTRY/website.app.example.com")"
}

test_dns_remove_deletes_only_its_own_record() {
  named_zone example.com "other 14400 IN A 5.6.7.8 ; #subdomain other"
  ensure_web
  remove_web
  expect "removed" '0 {"changed":true}' "$CODE $RESULT"
  expect "own lines gone" 0 "$(grep -c "app.example.com" "$ZONE_DB")"
  expect "other kept" 1 "$(grep -c "^other 14400 IN A" "$ZONE_DB")"
  expect "www kept" 1 "$(grep -c "^www " "$ZONE_DB")"
  expect "serial raised again" "$(date -u +%Y%m%d)02" "$(zone_serial)"
  expect "two reloads" 2 "$(occurrences "rndc reload example.com" "$(calls)")"
}

test_dns_remove_keeps_a_record_it_did_not_add() {
  named_zone example.com "app 300 IN A 9.9.9.9"
  ensure_web
  local before
  before="$(cat "$ZONE_DB")"
  remove_web
  expect "removed" 0 "$CODE"
  expect "zone unchanged" "$before" "$(cat "$ZONE_DB")"
  expect "no reload" no "$(contains rndc "$(calls)")"
}

test_dns_remove_restores_the_zone_when_checkzone_fails() {
  named_zone
  ensure_web
  local before
  before="$(cat "$ZONE_DB")"
  touch_marker fail-checkzone
  remove_web
  expect "exit" "$EXIT_FAILED" "$CODE"
  expect "zone restored" "$before" "$(cat "$ZONE_DB")"
  expect "registry kept" yes "$(exists "$REGISTRY/website.app.example.com")"
}


# ----------------------------------------------------------------------------- address binding

test_managed_vhost_listens_on_the_address_of_cwps_vhost() {
  cwp_vhost
  ensure_web
  expect "exit" 0 "$CODE"
  expect "same address as CWP" "<VirtualHost 1.2.3.4:80>" "$(sed -n 2p "$VHOSTS/app.example.com.conf")"
}

test_without_cwps_vhost_the_managed_vhost_listens_on_any_address() {
  ensure_web
  expect "any address" "<VirtualHost *:80>" "$(sed -n 2p "$VHOSTS/app.example.com.conf")"
}

test_a_bad_address_in_cwps_vhost_falls_back_to_any_address() {
  printf '<VirtualHost 1.2.3.4;Include/etc:80>\n\tServerName example.com\n\tDocumentRoot /home/alice/public_html\n\tSuexecUserGroup alice alice\n</VirtualHost>\n' \
    > "$VHOSTS/example.com.conf"
  ensure_web
  expect "any address" "<VirtualHost *:80>" "$(sed -n 2p "$VHOSTS/app.example.com.conf")"
}

test_a_bracketed_ipv6_address_is_used() {
  printf '<VirtualHost [2001:db8::5]:80>\n\tServerName example.com\n\tDocumentRoot /home/alice/public_html\n\tSuexecUserGroup alice alice\n</VirtualHost>\n' \
    > "$VHOSTS/example.com.conf"
  ensure_web
  expect "ipv6 address" "<VirtualHost [2001:db8::5]:80>" "$(sed -n 2p "$VHOSTS/app.example.com.conf")"
}

test_an_older_managed_vhost_on_any_address_is_rendered_again() {
  ensure_web
  cwp_vhost
  ensure_web
  expect "changed" "{\"changed\":true,\"php_cli\":\"$PHP83_CLI\"}" "$RESULT"
  expect "moved to CWP's address" "<VirtualHost 1.2.3.4:80>" "$(sed -n 2p "$VHOSTS/app.example.com.conf")"
}

# ----------------------------------------------------------------------------- TLS (CWP's acme.sh)

# Issues and installs a fake certificate (host=<name>) where --cert-file, --key-file and --ca-file say.
FAKE_ACME='#!/bin/sh
echo "acme.sh $*" >> "$HP_ROOT/calls.log"
case "$1" in
  --issue)
    if [ -e "$HP_ROOT/fail-acme" ]; then exit 1; fi
    mkdir -p "$HP_ROOT/root/.acme.sh/cwp_certs/$3_ecc" ;;
  --install-cert)
    host="$3"
    while [ $# -gt 0 ]; do
      case "$1" in
        --cert-file) printf "host=%s\n" "$host" > "$2" ;;
        --key-file) echo key > "$2" ;;
        --ca-file) echo chain > "$2" ;;
      esac
      shift
    done ;;
esac
exit 0
'
CERTS=""
KEYS=""

# acme_setup: CWP's AutoSSL as it is installed: acme.sh, its certificate home, the webroot and the certificate dirs.
acme_setup() {
  write_executable "$R/root/.acme.sh/acme.sh" "$FAKE_ACME"
  CERTS="$R/etc/pki/tls/certs"
  KEYS="$R/etc/pki/tls/private"
  mkdir -p "$R/root/.acme.sh/cwp_certs" "$R/usr/local/apache/autossl_tmp" "$CERTS" "$KEYS"
}
ssl_vhost() { printf '%s' "$VHOSTS/${1-app.example.com}.ssl.conf"; }

test_tls_is_issued_and_an_ssl_vhost_written() {
  acme_setup
  cwp_vhost
  ensure_web
  expect "result" "0 {\"changed\":true,\"php_cli\":\"$PHP83_CLI\"}" "$CODE $RESULT"
  local c text
  c="$(calls)"
  expect "issued" yes "$(contains "acme.sh --issue --server letsencrypt -d app.example.com -w $R/usr/local/apache/autossl_tmp/ --home $R/root/.acme.sh/cwp_certs --keylength ec-384" "$c")"
  expect "not forced" no "$(contains "--force" "$c")"
  expect "installed" yes "$(contains "--cert-file $CERTS/app.example.com.cert --key-file $KEYS/app.example.com.key --ca-file $CERTS/app.example.com.bundle --reloadcmd $R/usr/local/apache/bin/apachectl graceful" "$c")"
  expect "key mode" 640 "$(stat -c %a "$KEYS/app.example.com.key")"
  expect "ssl vhost marker" "$MARKER" "$(head -n 1 "$(ssl_vhost)")"
  text="$(cat "$(ssl_vhost)")"
  expect "on CWP's address" "<VirtualHost 1.2.3.4:443>" "$(sed -n 2p "$(ssl_vhost)")"
  expect "ssl engine" yes "$(contains "SSLEngine on" "$text")"
  expect "cert" yes "$(contains "SSLCertificateFile /etc/pki/tls/certs/app.example.com.cert" "$text")"
  expect "key" yes "$(contains "SSLCertificateKeyFile /etc/pki/tls/private/app.example.com.key" "$text")"
  expect "chain" yes "$(contains "SSLCertificateChainFile /etc/pki/tls/certs/app.example.com.bundle" "$text")"
  expect "docroot" yes "$(contains "DocumentRoot /home/alice/sites/app/current/public" "$text")"
  expect "suexec" yes "$(contains "SuexecUserGroup alice alice" "$text")"
  expect "handler" yes "$(contains "proxy:unix:/opt/alt/php-fpm83/usr/var/sockets/alice.sock|fcgi://localhost" "$text")"
  expect "registry" yes "$(contains "tls_created=1" "$(cat "$REGISTRY/website.app.example.com")")"
  expect "http vhost kept" "<VirtualHost 1.2.3.4:80>" "$(sed -n 2p "$VHOSTS/app.example.com.conf")"
}

test_tls_uses_the_address_of_cwps_ssl_vhost() {
  acme_setup
  cwp_vhost
  printf '<VirtualHost 9.8.7.6:443>\n\tServerName example.com\n\tSuexecUserGroup alice alice\n</VirtualHost>\n' > "$VHOSTS/example.com.ssl.conf"
  ensure_web
  expect "ssl address" "<VirtualHost 9.8.7.6:443>" "$(sed -n 2p "$(ssl_vhost)")"
}

test_tls_is_not_issued_again() {
  acme_setup
  ensure_web
  local before
  before="$(cat "$(ssl_vhost)")"
  ensure_web
  expect "second run" "0 {\"changed\":false,\"php_cli\":\"$PHP83_CLI\"}" "$CODE $RESULT"
  expect "one issue" 1 "$(occurrences "acme.sh --issue" "$(calls)")"
  expect "ssl vhost unchanged" "$before" "$(cat "$(ssl_vhost)")"
}

test_tls_failure_keeps_the_website_on_http_and_retries() {
  acme_setup
  touch_marker fail-acme
  ensure_web
  expect "exit" 0 "$CODE"
  expect "http vhost" yes "$(isfile "$VHOSTS/app.example.com.conf")"
  expect "no ssl vhost" no "$(exists "$(ssl_vhost)")"
  expect "no install" no "$(contains "--install-cert" "$(calls)")"
  expect "registry" yes "$(contains "tls_created=0" "$(cat "$REGISTRY/website.app.example.com")")"
  expect "failure time noted" yes "$(grep -qE '^tls_failed_at=[0-9]+$' "$REGISTRY/website.app.example.com" && echo yes || echo no)"
  rm -f "$R/fail-acme"
  local issues
  issues="$(calls | grep -c -- "--issue" || true)"
  ensure_web
  expect "no retry within the wait" "$issues" "$(calls | grep -c -- "--issue" || true)"
  expect "still no ssl vhost" no "$(exists "$(ssl_vhost)")"
  sed -i 's/^tls_failed_at=.*/tls_failed_at=1/' "$REGISTRY/website.app.example.com"
  ensure_web
  expect "retry after the wait" "0 {\"changed\":true,\"php_cli\":\"$PHP83_CLI\"}" "$CODE $RESULT"
  expect "ssl vhost" yes "$(isfile "$(ssl_vhost)")"
  expect "failure time cleared" yes "$(contains "tls_failed_at=" "$(cat "$REGISTRY/website.app.example.com")")"
  expect "no failure time left" no "$(grep -qE '^tls_failed_at=[0-9]' "$REGISTRY/website.app.example.com" && echo yes || echo no)"
}

test_tls_apache_failure_removes_the_ssl_vhost_only() {
  acme_setup
  ensure_web
  rm -f "$(ssl_vhost)"
  touch_marker fail-apache
  ensure_web
  expect "exit" 0 "$CODE"
  expect "no ssl vhost" no "$(exists "$(ssl_vhost)")"
  expect "http vhost kept" yes "$(isfile "$VHOSTS/app.example.com.conf")"
}

test_tls_expiring_own_certificate_is_issued_again() {
  acme_setup
  ensure_web
  echo expiring >> "$CERTS/app.example.com.cert"
  ensure_web
  expect "forced issue" yes "$(contains "--keylength ec-384 --force" "$(calls)")"
  expect "fresh cert" 0 "$(grep -c expiring "$CERTS/app.example.com.cert")"
}

test_tls_certificate_it_did_not_install_is_left_alone() {
  acme_setup
  printf 'host=other.example.com\n' > "$CERTS/app.example.com.cert"
  ensure_web
  expect "exit" 0 "$CODE"
  expect "no acme" no "$(contains acme.sh "$(calls)")"
  expect "cert kept" "host=other.example.com" "$(cat "$CERTS/app.example.com.cert")"
  expect "no ssl vhost" no "$(exists "$(ssl_vhost)")"
}

test_tls_main_domain_is_left_to_cwp() {
  acme_setup
  cwp_vhost
  ensure_web example.com public_html 8.3 0
  expect "exit" 0 "$CODE"
  expect "no acme" no "$(contains acme.sh "$(calls)")"
  expect "no ssl vhost" no "$(exists "$(ssl_vhost example.com)")"
}

test_tls_without_acme_changes_nothing() {
  ensure_web
  expect "exit" 0 "$CODE"
  expect "no ssl vhost" no "$(exists "$(ssl_vhost)")"
}

test_tls_remove_takes_back_the_certificate() {
  acme_setup
  printf 'host=example.com\n' > "$CERTS/example.com.cert"
  echo key > "$KEYS/example.com.key"
  ensure_web
  remove_web
  expect "removed" '0 {"changed":true}' "$CODE $RESULT"
  expect "acme remove" yes "$(contains "acme.sh --remove -d app.example.com --home $R/root/.acme.sh/cwp_certs --ecc" "$(calls)")"
  expect "acme home entry gone" no "$(exists "$R/root/.acme.sh/cwp_certs/app.example.com_ecc")"
  expect "ssl vhost gone" no "$(exists "$(ssl_vhost)")"
  expect "cert gone" no "$(exists "$CERTS/app.example.com.cert")"
  expect "key gone" no "$(exists "$KEYS/app.example.com.key")"
  expect "bundle gone" no "$(exists "$CERTS/app.example.com.bundle")"
  expect "CWP's cert kept" yes "$(isfile "$CERTS/example.com.cert")"
  expect "CWP's key kept" yes "$(isfile "$KEYS/example.com.key")"
}

test_tls_remove_without_own_certificate_calls_no_acme() {
  acme_setup
  touch_marker fail-acme
  ensure_web
  remove_web
  expect "removed" 0 "$CODE"
  expect "no acme remove" no "$(contains "acme.sh --remove" "$(calls)")"
}

# ----------------------------------------------------------------------------- run

for CASE in $(declare -F | awk '$3 ~ /^test_/ { print $3 }'); do
  CASES=$((CASES + 1))
  setup
  "$CASE"
done

printf '\n%d cases, %d failed checks\n' "$CASES" "$FAILURES"
[ "$FAILURES" -eq 0 ] || exit 1

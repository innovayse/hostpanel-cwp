#!/usr/bin/env bash
#
# Tests the CWP helpers of the SSH key agent profile (agent/helpers): ensure-website, remove-website, ensure-database,
# remove-database and php-versions.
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
FAKE_OPENSSL="#!/bin/sh
echo $PASSWORD
"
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
ensure_web() { run ensure-website alice "${1-app.example.com}" "${2-sites/app}" "${3-8.3}" "${4-1}"; }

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
  expect "docroot" yes "$(contains "DocumentRoot /home/alice/sites/app" "$text")"
  expect "suexec" yes "$(contains "SuexecUserGroup alice alice" "$text")"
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
  ensure_web www.example.com releases/live
  expect "link root result" "{\"changed\":true,\"php_cli\":\"$PHP83_CLI\"}" "$RESULT"
  for line in "${POOL_LINES[@]}"; do
    expect "once $line" 1 "$(occurrences "$line" "$(pool_text)")"
  done
  ensure_web www.example.com releases/live
  for line in "${POOL_LINES[@]}"; do
    expect "still once $line" 1 "$(occurrences "$line" "$(pool_text)")"
  done
}

test_docroot_is_owned_by_the_account_group_nobody_and_left_to_the_symlink_with_link_root() {
  ensure_web app.example.com sites/app 8.3 0
  expect "docroot made" yes "$(isdir "$HOME_A/sites/app")"
  expect "chown to nobody" yes "$(contains "chown -h $(stat -c %u "$HOME_A"):nobody" "$(calls)")"
  expect "mode 2750" 2750 "$(stat -c %a "$HOME_A/sites/app")"
  ensure_web www.example.com releases/live
  expect "parent made" yes "$(isdir "$HOME_A/releases")"
  expect "link point not made" no "$(exists "$HOME_A/releases/live")"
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

test_a_php_version_without_its_cli_is_refused() {
  rm "$R/opt/alt/php83/usr/bin/php"
  ensure_web
  expect "exit" "$EXIT_PHP_UNSUPPORTED" "$CODE"
  expect "no vhost" "" "$(listdir "$VHOSTS")"
}

test_link_root_never_creates_the_link_point_or_anything_under_it() {
  ensure_web app.example.com a/b/current
  expect "nested exit" 0 "$CODE"
  expect "parent made" yes "$(isdir "$HOME_A/a/b")"
  expect "link point not made" no "$(lexists "$HOME_A/a/b/current")"
  ensure_web www.example.com live
  expect "top exit" 0 "$CODE"
  expect "top link point not made" no "$(lexists "$HOME_A/live")"
  ln -s "$HOME_A/releases/one" "$HOME_A/a/b/dangling"
  ensure_web x.example.com a/b/dangling
  expect "dangling exit" 0 "$CODE"
  expect "target not made" no "$(lexists "$HOME_A/releases")"
}

test_link_root_accepts_an_existing_symlink_at_the_link_point() {
  mkdir -p "$HOME_A/releases/one"
  ln -s "$HOME_A/releases/one" "$HOME_A/current"
  ensure_web app.example.com current
  expect "exit" 0 "$CODE"
  expect "still a link" yes "$(islink "$HOME_A/current")"
}

test_an_existing_directory_at_the_link_point_is_a_conflict_and_is_kept() {
  mkdir -p "$HOME_A/sites/app"
  printf 'kept' > "$HOME_A/sites/app/index.html"
  ensure_web
  expect "exit" "$EXIT_CONFLICT" "$CODE"
  expect "file kept" yes "$(isfile "$HOME_A/sites/app/index.html")"
  expect "no vhost" "" "$(listdir "$VHOSTS")"
  expect "no pool" no "$(exists "$POOL")"
  expect "no reload" no "$(contains reload "$(calls)")"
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
  cwp_vhost
  ensure_web example.com sites/app
  expect "exit" "$EXIT_CONFLICT" "$CODE"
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
  ensure_web www.example.com releases/live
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
  ensure_web two.example.com sites/two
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

# ----------------------------------------------------------------------------- run

for CASE in $(declare -F | awk '$3 ~ /^test_/ { print $3 }'); do
  CASES=$((CASES + 1))
  setup
  "$CASE"
done

printf '\n%d cases, %d failed checks\n' "$CASES" "$FAILURES"
[ "$FAILURES" -eq 0 ] || exit 1

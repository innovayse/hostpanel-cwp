"""
Tests for the CWP helpers of the SSH key agent profile (agent/helpers): ensure-website, remove-website,
ensure-database, remove-database and php-versions. Run: python3 -m unittest discover -s tests/agent

The helpers run for real, one process each, the way the agent runs them, against a stand-in server tree in a
temporary directory (HP_ROOT) with fake tools, so no root and no real Apache, php-fpm or MySQL is needed. A helper
reports through its exit code and one `RESULT {...}` line; the tests read exactly those two.
"""

import json
import os
import shutil
import stat
import subprocess
import tempfile
import unittest

HELPERS = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "agent", "helpers")
PASSWORD = "0123456789abcdef0123456789abcdef01234567"

# The exit codes the agent maps to its stable error codes (hp-common.sh).
EXIT_BAD_ARGS = 2
EXIT_NOT_OWNED = 3
EXIT_CONFLICT = 4
EXIT_PHP_UNSUPPORTED = 5
EXIT_LIMIT = 6
EXIT_FAILED = 1

MARKER = "# hostpanel-ssh-key-agent managed\n"
PHP83_CLI = "/opt/alt/php83/usr/bin/php"

FAKE_APACHECTL = """#!/bin/sh
echo "apachectl $*" >> "$HP_ROOT/calls.log"
if [ "$1" = "-t" ] && [ -e "$HP_ROOT/fail-apache" ]; then exit 1; fi
exit 0
"""
FAKE_PHP_FPM = """#!/bin/sh
echo "php-fpm $*" >> "$HP_ROOT/calls.log"
if [ -e "$HP_ROOT/fail-fpm" ]; then exit 1; fi
exit 0
"""
FAKE_LOGGER = """#!/bin/sh
echo "$(basename "$0") $*" >> "$HP_ROOT/calls.log"
"""
FAKE_PHP_CLI = """#!/bin/sh
exit 0
"""
FAKE_OPENSSL = """#!/bin/sh
echo %s
""" % PASSWORD
# Knows just the statements the helpers send: the CWP domain lookup, the two existence checks and create/drop.
FAKE_MYSQL = r"""#!/bin/sh
echo "mysql $*" >> "$HP_ROOT/calls.log"
sql="$* $(cat)"
state="$HP_ROOT/mysql"
case "$sql" in
  *"FROM root_cwp.user"*)
    user=$(echo "$sql" | sed -n "s/.*username='\([a-z0-9]*\)'.*/\1/p"); cat "$state/domain.$user" 2>/dev/null ;;
  *"information_schema.SCHEMATA"*)
    name=$(echo "$sql" | sed -n "s/.*SCHEMA_NAME='\([a-z0-9_]*\)'.*/\1/p"); [ -e "$state/db.$name" ] && echo 1 || echo 0 ;;
  *"FROM mysql.user"*)
    name=$(echo "$sql" | sed -n "s/.*User='\([a-z0-9_]*\)'.*/\1/p"); [ -e "$state/user.$name" ] && echo 1 || echo 0 ;;
  *"CREATE DATABASE"*)
    if [ -e "$HP_ROOT/fail-create" ]; then exit 1; fi
    name=$(echo "$sql" | sed -n 's/.*CREATE DATABASE `\([a-z0-9_]*\)`.*/\1/p'); touch "$state/db.$name" "$state/user.$name" ;;
  *"DROP DATABASE"*)
    name=$(echo "$sql" | sed -n 's/.*DROP DATABASE IF EXISTS `\([a-z0-9_]*\)`.*/\1/p'); rm -f "$state/db.$name" "$state/user.$name" ;;
esac
exit 0
"""


def write_executable(path, body):
    """Writes a script and makes it executable."""
    os.makedirs(os.path.dirname(path), exist_ok=True)
    with open(path, "w", newline="\n") as handle:
        handle.write(body)
    os.chmod(path, os.stat(path).st_mode | stat.S_IXUSR)


class Outcome:
    """What one helper run ended in: its exit code and the parsed RESULT line (None when it printed none)."""

    def __init__(self, code, stdout):
        self.code = code
        self.result = None
        for line in stdout.splitlines():
            if line.startswith("RESULT "):
                self.result = json.loads(line[len("RESULT "):])


class HelperTestCase(unittest.TestCase):
    """A stand-in CWP server in a temporary directory, with one account (alice, whose CWP domain is example.com)."""

    def setUp(self):
        """Builds the server tree, the fake tools and the account's home."""
        self.tmp = tempfile.TemporaryDirectory()
        self.root = self.tmp.name
        self.home = os.path.join(self.root, "home", "alice")
        self.vhosts = os.path.join(self.root, "usr/local/apache/conf.d/vhosts")
        self.pool = os.path.join(self.root, "opt/alt/php-fpm83/usr/etc/php-fpm.d/users/alice.conf")
        self.registry = os.path.join(self.root, "var/lib/hostpanel-ssh-key-agent/alice")
        self.log = os.path.join(self.root, "calls.log")
        os.makedirs(os.path.join(self.home, "public_html"))
        os.makedirs(self.vhosts)
        os.makedirs(os.path.join(self.root, "mysql"))
        os.makedirs(os.path.join(self.root, "opt/alt/php-fpm83/usr/etc/php-fpm.d/users"))
        os.makedirs(os.path.join(self.root, "opt/alt/php-fpm83/usr/var/sockets"))
        write_executable(os.path.join(self.root, "usr/local/apache/bin/apachectl"), FAKE_APACHECTL)
        write_executable(os.path.join(self.root, "opt/alt/php-fpm83/usr/sbin/php-fpm"), FAKE_PHP_FPM)
        write_executable(os.path.join(self.root, "opt/alt/php83/usr/bin/php"), FAKE_PHP_CLI)
        write_executable(os.path.join(self.root, "usr/bin/mysql"), FAKE_MYSQL)
        write_executable(os.path.join(self.root, "usr/bin/openssl"), FAKE_OPENSSL)
        for tool in ("chown", "chgrp", "systemctl"):
            write_executable(os.path.join(self.root, "usr/bin", tool), FAKE_LOGGER)
        with open(os.path.join(self.root, "mysql/domain.alice"), "w") as handle:
            handle.write("example.com\n")

    def tearDown(self):
        """Removes the temporary server tree."""
        self.tmp.cleanup()

    def run_helper(self, name, *args):
        """Runs one helper through bash (mode bits are not relied on) and returns its Outcome."""
        env = dict(os.environ, HP_ROOT=self.root)
        done = subprocess.run(["bash", os.path.join(HELPERS, name), *args], env=env, capture_output=True, text=True,
                              stdin=subprocess.DEVNULL, check=False)
        return Outcome(done.returncode, done.stdout)

    def calls(self):
        """The recorded fake tool calls, empty when there were none."""
        if not os.path.exists(self.log):
            return ""
        return self.read(self.log)

    def touch(self, name):
        """Creates a marker file the fake tools react to (fail-apache, fail-fpm, fail-create) or a fake MySQL object."""
        open(os.path.join(self.root, name), "w").close()

    @staticmethod
    def read(path):
        """The text of a file."""
        with open(path) as handle:
            return handle.read()


class WebsiteHelperTests(HelperTestCase):
    """ensure-website and remove-website against the stand-in server."""

    def ensure(self, account="alice", hostname="app.example.com", docroot="sites/app", php="8.3", link="1"):
        """Runs ensure-website with the five arguments it takes."""
        return self.run_helper("ensure-website", account, hostname, docroot, php, link)

    def remove(self, hostname="app.example.com", account="alice"):
        """Runs remove-website."""
        return self.run_helper("remove-website", account, hostname)

    def vhost(self, hostname="app.example.com"):
        """The text of a vhost file."""
        return self.read(os.path.join(self.vhosts, hostname + ".conf"))

    def pool_text(self):
        """The text of the account's php-fpm pool."""
        return self.read(self.pool)

    def webconf(self, hostname="app.example.com"):
        """The path of CWP's own per-domain record."""
        return os.path.join(self.home, ".conf/webservers", hostname + ".conf")

    def cwp_vhost(self, name="example.com.conf", docroot="/home/alice/public_html", owner="alice"):
        """A vhost as CWP writes it for the account's own domain."""
        with open(os.path.join(self.vhosts, name), "w") as handle:
            handle.write("<VirtualHost 1.2.3.4:80>\n\tServerName example.com\n\tDocumentRoot %s\n"
                         "\tSuexecUserGroup %s %s\n</VirtualHost>\n" % (docroot, owner, owner))

    def test_ensure_creates_everything_and_is_idempotent(self):
        first = self.ensure()
        self.assertEqual((first.code, first.result), (0, {"changed": True, "php_cli": PHP83_CLI}))
        vhost = self.vhost()
        self.assertTrue(vhost.startswith(MARKER))
        self.assertIn("DocumentRoot /home/alice/sites/app", vhost)
        self.assertIn("SuexecUserGroup alice alice", vhost)
        self.assertIn("proxy:unix:/opt/alt/php-fpm83/usr/var/sockets/alice.sock|fcgi://localhost", vhost)
        self.assertTrue(os.path.isdir(os.path.join(self.home, "sites")))
        self.assertIn('"php-fpm_ver": "83"', self.read(self.webconf()))
        calls = self.calls()
        self.assertIn("apachectl -t", calls)
        self.assertIn("php-fpm -t", calls)
        self.assertIn("systemctl reload php-fpm83", calls)
        self.assertIn("apachectl graceful", calls)
        before = (vhost, self.pool_text())
        again = self.ensure()
        self.assertEqual((again.code, again.result), (0, {"changed": False, "php_cli": PHP83_CLI}))
        self.assertEqual((self.vhost(), self.pool_text(), self.calls().count("graceful")), (before[0], before[1], 1))

    def test_pool_lines_for_a_symlink_switch_only_with_link_root(self):
        lines = ("opcache.validate_timestamps] = 1", "opcache.revalidate_freq] = 0", "opcache.revalidate_path] = 1",
                 "realpath_cache_size] = 0")
        self.ensure(link="0")
        for line in lines:
            self.assertNotIn(line, self.pool_text())
        self.assertEqual(self.ensure(hostname="www.example.com", docroot="releases/live").result, {"changed": True, "php_cli": PHP83_CLI})
        for line in lines:
            self.assertEqual(self.pool_text().count(line), 1, line)
        self.ensure(hostname="www.example.com", docroot="releases/live")
        for line in lines:
            self.assertEqual(self.pool_text().count(line), 1, line)

    def test_docroot_is_owned_by_the_account_group_nobody_and_left_to_the_symlink_with_link_root(self):
        self.ensure(link="0")
        self.assertTrue(os.path.isdir(os.path.join(self.home, "sites/app")))
        self.assertIn("chown -h %d:nobody" % os.stat(self.home).st_uid, self.calls())
        self.assertEqual(os.stat(os.path.join(self.home, "sites/app")).st_mode & 0o7777, 0o2750)
        self.ensure(hostname="www.example.com", docroot="releases/live")
        self.assertTrue(os.path.isdir(os.path.join(self.home, "releases")))
        self.assertFalse(os.path.exists(os.path.join(self.home, "releases/live")))

    def test_without_php_there_is_no_pool_and_no_handler(self):
        outcome = self.ensure(php="", link="0")
        self.assertEqual((outcome.code, outcome.result), (0, {"changed": True}))
        self.assertNotIn("SetHandler", self.vhost())
        self.assertFalse(os.path.exists(self.pool))

    def test_switching_php_off_strips_the_handler_again(self):
        self.ensure()
        self.ensure(php="", link="0")
        self.assertNotIn("SetHandler", self.vhost())
        self.assertTrue(self.vhost().startswith(MARKER))

    def test_a_link_root_without_php_is_refused(self):
        self.assertEqual(self.ensure(php="", link="1").code, EXIT_BAD_ARGS)

    def test_php_versions_lists_version_and_cli_path_separated_by_a_tab_and_sorted(self):
        for nn in ("81", "810"):
            write_executable(os.path.join(self.root, "opt/alt", "php-fpm" + nn, "usr/sbin/php-fpm"), FAKE_PHP_FPM)
            write_executable(os.path.join(self.root, "opt/alt", "php" + nn, "usr/bin/php"), FAKE_PHP_CLI)
        write_executable(os.path.join(self.root, "opt/alt/php-fpm82/usr/sbin/php-fpm"), FAKE_PHP_FPM)  # no CLI: not offered
        os.makedirs(os.path.join(self.root, "opt/alt/php-fpm74/usr/sbin"))  # no binary: not installed
        os.makedirs(os.path.join(self.root, "opt/alt/php-fpm-extra/usr/sbin"))
        done = subprocess.run(["bash", os.path.join(HELPERS, "php-versions")], env=dict(os.environ, HP_ROOT=self.root),
                              capture_output=True, text=True, stdin=subprocess.DEVNULL, check=False)
        self.assertEqual((done.returncode, done.stdout), (0, "8.1\t/opt/alt/php81/usr/bin/php\n"
                                                           "8.3\t/opt/alt/php83/usr/bin/php\n"
                                                           "8.10\t/opt/alt/php810/usr/bin/php\n"))

    def test_php_versions_reads_the_cli_cwp_installs_next_to_php_fpm(self):
        # CWP's PHP-FPM selector puts the CLI in the php-fpm tree; it wins over the separate alt-php tree.
        write_executable(os.path.join(self.root, "opt/alt/php-fpm84/usr/sbin/php-fpm"), FAKE_PHP_FPM)
        write_executable(os.path.join(self.root, "opt/alt/php-fpm84/usr/bin/php"), FAKE_PHP_CLI)
        write_executable(os.path.join(self.root, "opt/alt/php-fpm83/usr/bin/php"), FAKE_PHP_CLI)
        done = subprocess.run(["bash", os.path.join(HELPERS, "php-versions")], env=dict(os.environ, HP_ROOT=self.root),
                              capture_output=True, text=True, stdin=subprocess.DEVNULL, check=False)
        self.assertEqual((done.returncode, done.stdout), (0, "8.3\t/opt/alt/php-fpm83/usr/bin/php\n"
                                                           "8.4\t/opt/alt/php-fpm84/usr/bin/php\n"))

    def test_a_php_version_without_its_cli_is_refused(self):
        os.remove(os.path.join(self.root, "opt/alt/php83/usr/bin/php"))
        self.assertEqual(self.ensure().code, EXIT_PHP_UNSUPPORTED)
        self.assertEqual(os.listdir(self.vhosts), [])

    def test_link_root_never_creates_the_link_point_or_anything_under_it(self):
        self.assertEqual(self.ensure(docroot="a/b/current").code, 0)
        self.assertTrue(os.path.isdir(os.path.join(self.home, "a/b")))
        self.assertFalse(os.path.lexists(os.path.join(self.home, "a/b/current")))
        self.assertEqual(self.ensure(hostname="www.example.com", docroot="live").code, 0)
        self.assertFalse(os.path.lexists(os.path.join(self.home, "live")))
        os.symlink(os.path.join(self.home, "releases/one"), os.path.join(self.home, "a/b/dangling"))
        self.assertEqual(self.ensure(hostname="x.example.com", docroot="a/b/dangling").code, 0)
        self.assertFalse(os.path.lexists(os.path.join(self.home, "releases")))

    def test_link_root_accepts_an_existing_symlink_at_the_link_point(self):
        os.makedirs(os.path.join(self.home, "releases/one"))
        os.symlink(os.path.join(self.home, "releases/one"), os.path.join(self.home, "current"))
        self.assertEqual(self.ensure(docroot="current").code, 0)
        self.assertTrue(os.path.islink(os.path.join(self.home, "current")))

    def test_an_existing_directory_at_the_link_point_is_a_conflict_and_is_kept(self):
        os.makedirs(os.path.join(self.home, "sites/app"))
        with open(os.path.join(self.home, "sites/app/index.html"), "w") as handle:
            handle.write("kept")
        self.assertEqual(self.ensure().code, EXIT_CONFLICT)
        self.assertTrue(os.path.isfile(os.path.join(self.home, "sites/app/index.html")))
        self.assertEqual(os.listdir(self.vhosts), [])
        self.assertFalse(os.path.exists(self.pool))
        self.assertNotIn("reload", self.calls())

    def test_php_version_that_is_not_installed_is_refused_and_changes_nothing(self):
        self.assertEqual(self.ensure(php="7.4").code, EXIT_PHP_UNSUPPORTED)
        self.assertFalse(os.path.exists(os.path.join(self.vhosts, "app.example.com.conf")))
        self.assertFalse(os.path.exists(os.path.join(self.home, "sites")))

    def test_foreign_hostnames_are_refused(self):
        for hostname in ("other.com", "notexample.com", "example.com.evil.com", "example.org"):
            self.assertEqual(self.ensure(hostname=hostname).code, EXIT_NOT_OWNED, hostname)
        self.assertEqual(os.listdir(self.vhosts), [])
        self.assertEqual(self.ensure(hostname="example.com").code, 0)
        self.assertEqual(self.ensure(hostname="a.b.example.com").code, 0)

    def test_docroot_cannot_leave_the_home_through_a_symlink(self):
        os.symlink("/etc", os.path.join(self.home, "out"))
        self.assertNotEqual(self.ensure(docroot="out/site").code, 0)
        os.symlink(os.path.join(self.home, ".ssh"), os.path.join(self.home, "keys"))
        self.assertNotEqual(self.ensure(docroot="keys").code, 0)
        self.assertEqual(os.listdir(self.vhosts), [])

    def test_vhost_of_another_account_is_not_the_accounts_own(self):
        self.cwp_vhost("app.example.com.conf", docroot="/home/bob/app", owner="bob")
        self.assertEqual(self.ensure().code, EXIT_NOT_OWNED)

    def test_cwp_vhost_serving_another_docroot_is_a_conflict(self):
        self.cwp_vhost()
        self.assertEqual(self.ensure(hostname="example.com", docroot="sites/app").code, EXIT_CONFLICT)

    def test_cwp_vhost_keeps_its_content_and_only_gets_the_handler(self):
        self.cwp_vhost()
        original = self.read(os.path.join(self.vhosts, "example.com.conf"))
        self.assertEqual(self.ensure(hostname="example.com", docroot="public_html", link="0").code, 0)
        text = self.vhost("example.com")
        self.assertTrue(text.startswith("<VirtualHost 1.2.3.4:80>"))
        self.assertIn("SetHandler", text)
        self.assertEqual(text.count("</VirtualHost>"), 1)
        self.assertEqual(self.remove("example.com").result, {"changed": True})
        self.assertEqual(self.vhost("example.com"), original)

    def test_a_failing_apache_test_restores_everything(self):
        self.touch("fail-apache")
        self.assertEqual(self.ensure().code, EXIT_FAILED)
        self.assertEqual(os.listdir(self.vhosts), [])
        self.assertFalse(os.path.exists(self.pool))
        self.assertFalse(os.path.exists(os.path.join(self.home, "sites")))
        self.assertFalse(os.path.exists(self.webconf()))
        self.assertFalse(os.path.exists(self.registry))
        self.assertNotIn("graceful", self.calls())

    def test_a_failing_pool_test_restores_the_pool_and_vhost_edits(self):
        self.ensure(link="0")
        pool_before, vhost_before = self.pool_text(), self.vhost()
        self.touch("fail-fpm")
        self.assertEqual(self.ensure(hostname="www.example.com", docroot="releases/live").code, EXIT_FAILED)
        self.assertEqual((self.pool_text(), self.vhost()), (pool_before, vhost_before))
        self.assertFalse(os.path.exists(os.path.join(self.vhosts, "www.example.com.conf")))

    def test_remove_takes_back_only_what_ensure_made(self):
        self.ensure()
        first = self.remove()
        self.assertEqual((first.code, first.result), (0, {"changed": True}))
        self.assertEqual(os.listdir(self.vhosts), [])
        self.assertFalse(os.path.exists(self.pool))
        self.assertFalse(os.path.exists(self.webconf()))
        self.assertEqual([n for n in os.listdir(self.registry) if n.startswith("website.")], [])
        again = self.remove()
        self.assertEqual((again.code, again.result), (0, {"changed": False}))

    def test_remove_deletes_the_docroot_it_made_when_it_is_empty(self):
        self.ensure(link="0")
        self.remove()
        self.assertFalse(os.path.exists(os.path.join(self.home, "sites/app")))

    def test_remove_never_deletes_customer_files(self):
        self.ensure(link="0")
        page = os.path.join(self.home, "sites/app", "index.html")
        open(page, "w").close()
        self.assertEqual(self.remove().result, {"changed": True})
        self.assertTrue(os.path.exists(page))

    def test_remove_keeps_a_directory_the_customer_already_had(self):
        os.makedirs(os.path.join(self.home, "mine"))
        self.ensure(docroot="mine", link="0")
        self.remove()
        self.assertTrue(os.path.isdir(os.path.join(self.home, "mine")))

    def test_remove_keeps_the_pool_while_another_website_uses_it(self):
        self.ensure()
        self.ensure(hostname="two.example.com", docroot="sites/two")
        self.remove()
        self.assertTrue(os.path.exists(self.pool))
        self.remove("two.example.com")
        self.assertFalse(os.path.exists(self.pool))

    def test_remove_never_removes_a_pool_it_did_not_write(self):
        with open(self.pool, "w") as handle:
            handle.write("[alice]\nlisten = x\n")
        self.ensure()
        self.remove()
        self.assertTrue(os.path.exists(self.pool))

    def test_remove_refuses_a_vhost_it_did_not_create(self):
        self.cwp_vhost("shop.example.com.conf")
        self.assertEqual(self.remove("shop.example.com").code, EXIT_NOT_OWNED)
        self.assertTrue(os.path.exists(os.path.join(self.vhosts, "shop.example.com.conf")))
        self.assertEqual(self.remove("never.example.com").result, {"changed": False})

    def test_remove_refuses_a_vhost_of_another_account(self):
        self.ensure()
        path = os.path.join(self.vhosts, "app.example.com.conf")
        text = self.read(path).replace("SuexecUserGroup alice alice", "SuexecUserGroup bob bob")
        with open(path, "w") as handle:
            handle.write(text)
        self.assertEqual(self.remove().code, EXIT_NOT_OWNED)

    def test_remove_restores_when_the_apache_test_fails(self):
        self.ensure()
        self.touch("fail-apache")
        self.assertEqual(self.remove().code, EXIT_FAILED)
        self.assertTrue(os.path.exists(os.path.join(self.vhosts, "app.example.com.conf")))
        self.assertTrue(os.path.exists(os.path.join(self.registry, "website.app.example.com")))

    def test_arguments_that_are_not_valid_are_refused_before_anything_changes(self):
        for args in (("Alice", "app.example.com", "sites/app", "8.3", "1"),
                     ("alice", "app_example", "sites/app", "8.3", "1"),
                     ("alice", "app.example.com", "../up", "8.3", "1"),
                     ("alice", "app.example.com", "sites/app", "eight", "1"),
                     ("alice", "app.example.com", "sites/app", "8.3", "2")):
            self.assertEqual(self.run_helper("ensure-website", *args).code, EXIT_BAD_ARGS, args)
        self.assertEqual(self.run_helper("ensure-website", "alice").code, EXIT_BAD_ARGS)
        self.assertEqual(os.listdir(self.vhosts), [])
        self.assertEqual(self.calls(), "")


class DatabaseHelperTests(HelperTestCase):
    """ensure-database and remove-database against the stand-in MySQL."""

    def ensure(self, label="shop"):
        """Runs ensure-database."""
        return self.run_helper("ensure-database", "alice", label)

    def remove(self, label="shop"):
        """Runs remove-database."""
        return self.run_helper("remove-database", "alice", label)

    def exists(self, name="alice_shop"):
        """Whether the fake MySQL holds the schema."""
        return os.path.exists(os.path.join(self.root, "mysql", "db." + name))

    def test_create_returns_the_password_once_and_is_idempotent(self):
        created = self.ensure()
        self.assertEqual((created.code, created.result),
                         (0, {"created": True, "database": "alice_shop", "username": "alice_shop", "password": PASSWORD}))
        self.assertTrue(self.exists())
        again = self.ensure()
        self.assertEqual((again.code, again.result),
                         (0, {"created": False, "database": "alice_shop", "username": "alice_shop"}))

    def test_password_never_reaches_a_command_line_or_the_registry(self):
        self.ensure()
        self.assertNotIn(PASSWORD, self.calls())
        for name in os.listdir(self.registry):
            self.assertNotIn(PASSWORD, self.read(os.path.join(self.registry, name)))

    def test_a_database_that_was_not_created_by_the_helper_is_refused(self):
        self.touch("mysql/db.alice_shop")
        self.assertEqual(self.ensure().code, EXIT_NOT_OWNED)
        self.assertEqual(self.remove().code, EXIT_NOT_OWNED)
        self.assertTrue(self.exists())

    def test_a_foreign_user_of_that_name_is_refused(self):
        self.touch("mysql/user.alice_shop")
        self.assertEqual(self.ensure().code, EXIT_NOT_OWNED)
        self.assertFalse(self.exists())

    def test_remove_drops_and_forgets_and_is_idempotent(self):
        self.ensure()
        dropped = self.remove()
        self.assertEqual((dropped.code, dropped.result), (0, {"changed": True}))
        self.assertFalse(self.exists())
        self.assertEqual(self.remove().result, {"changed": False})
        self.assertTrue(self.ensure().result["created"])

    def test_database_limit(self):
        for index in range(10):
            self.assertTrue(self.ensure("d%d" % index).result["created"])
        self.assertEqual(self.ensure("extra").code, EXIT_LIMIT)
        self.assertFalse(self.exists("alice_extra"))
        self.assertFalse(self.ensure("d3").result["created"])

    def test_a_failed_creation_leaves_nothing_and_no_registry_entry(self):
        self.touch("fail-create")
        self.assertEqual(self.ensure().code, EXIT_FAILED)
        self.assertFalse(self.exists())
        self.assertFalse(os.path.exists(os.path.join(self.registry, "database.shop")))
        os.unlink(os.path.join(self.root, "fail-create"))
        self.assertTrue(self.ensure().result["created"])

    def test_a_label_that_is_not_valid_is_refused(self):
        self.assertEqual(self.ensure("Shop").code, EXIT_BAD_ARGS)
        self.assertEqual(self.remove("1shop").code, EXIT_BAD_ARGS)
        self.assertEqual(self.calls(), "")


if __name__ == "__main__":
    unittest.main()

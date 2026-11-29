"""The supported Garmin login, exercised through the sync command at the Garmin boundary."""

import io
import json
import os
import sys
import tempfile
import types
import unittest
from contextlib import redirect_stderr, redirect_stdout
from datetime import date
from pathlib import Path
from unittest.mock import patch


ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "src" / "sync"))

from garmin_client import GarminAbort, GarminActivityClient, interactive_login, load_token_client  # noqa: E402
from sync_activities import main, run  # noqa: E402
from sync_slot import sync_slot  # noqa: E402
from watermark import Watermark  # noqa: E402


class Garmin:
    """The external Garmin client, accepting only the fixture's credentials and MFA code."""

    def __init__(self):
        self.client = self
        self.is_authenticated = False
        self.refresh_token = None
        self._connectapi = "https://garmin.example"
        self._api_session = self
        self.responses = iter([
            (200, b"[]"), (200, b'{"displayName":"fixture-athlete"}'),
            (204, b""), (204, b""), (204, b""),
        ])

    def login(self, email, password, prompt_mfa):
        if (email, password, prompt_mfa()) != ("athlete@example.invalid", "fixture-password", "123456"):
            raise RuntimeError("Garmin refused the login")
        self.is_authenticated = True
        self.refresh_token = "fixture-refresh"

    def dump(self, path):
        if not self.is_authenticated:
            raise RuntimeError("Garmin has no authenticated token to save")
        directory = Path(path)
        directory.mkdir(parents=True, exist_ok=True)
        (directory / "garmin_tokens.json").write_text(
            json.dumps({"refresh_token": self.refresh_token}), encoding="utf-8")

    def load(self, path):
        saved = json.loads((Path(path) / "garmin_tokens.json").read_text(encoding="utf-8"))
        self.refresh_token = saved.get("refresh_token")
        self.is_authenticated = self.refresh_token == "fixture-refresh"

    def _token_expires_soon(self):
        return False

    def get_api_headers(self):
        if not self.is_authenticated:
            raise RuntimeError("Garmin needs a saved login")
        return {"Authorization": "Bearer fixture-access"}

    def request(self, method, url, **kwargs):
        if kwargs["headers"] != {"Authorization": "Bearer fixture-access"}:
            raise RuntimeError("Garmin refused the saved login")
        status, content = next(self.responses)
        return types.SimpleNamespace(status_code=status, content=content)


class GarminLoginTests(unittest.TestCase):
    def setUp(self):
        self.directory = tempfile.TemporaryDirectory()
        self.addCleanup(self.directory.cleanup)
        self.token_dir = Path(self.directory.name) / "garmin"
        self.slot_file = Path(self.directory.name) / "sync.lock"
        package = types.ModuleType("garminconnect")
        package.Garmin = Garmin
        client = types.ModuleType("garminconnect.client")
        client.token_file_path = lambda path: Path(path) / "garmin_tokens.json"
        self.enterContext(patch.dict(sys.modules, {
            "garminconnect": package, "garminconnect.client": client}))

    def command(self, *arguments, answers=None, environment=None):
        output, errors = io.StringIO(), io.StringIO()
        settings = {key: value for key, value in os.environ.items()
                    if not key.startswith("COACH_") and key != "GARMINTOKENS"}
        settings.update(environment or {})
        with patch.dict(os.environ, settings, clear=True), \
                patch.object(sys, "argv", ["sync_activities.py", "--slot-file", str(self.slot_file),
                                          *arguments]), \
                patch("builtins.input", side_effect=answers if answers is not None else
                      [" athlete@example.invalid ", " 123456 "]), \
                patch("getpass.getpass", return_value="fixture-password"), \
                redirect_stdout(output), redirect_stderr(errors):
            result = main()
        return result, output.getvalue(), errors.getvalue()

    def test_interactive_garmin_login_enables_a_later_sync_without_prompting_again(self):
        result, output, errors = self.command("--garmin-login", "--token-dir", str(self.token_dir))

        self.assertEqual(0, result)
        saved = json.loads((self.token_dir / "garmin_tokens.json").read_text(encoding="utf-8"))
        self.assertEqual("fixture-refresh", saved["refresh_token"])
        self.assertIn(str(self.token_dir), output)
        self.assertNotIn("fixture-password", output + errors)
        self.assertNotIn("123456", output + errors)
        self.assertNotIn("fixture-refresh", output + errors)

        posted = []
        with patch("builtins.input", side_effect=AssertionError("a saved login must be unattended")), \
                patch("getpass.getpass", side_effect=AssertionError("a password was requested")):
            saved_client = load_token_client(str(self.token_dir))
            garmin = GarminActivityClient(saved_client.client._api_session,
                                          saved_client.client._connectapi,
                                          saved_client.client.get_api_headers, sleep=lambda _: None)
            day = date(2026, 9, 21)
            run(day, day, day, 1, Watermark(Path(self.directory.name) / "watermark.json"),
                garmin, posted.append)

        (batch,) = posted
        self.assertEqual(4, batch["version"])
        self.assertEqual({"fromDate": "2026-09-21", "toDate": "2026-09-21"}, batch["activityRange"])
        self.assertEqual([], batch["activities"])

    def test_garmin_login_waits_for_the_sync_slot_before_prompting_or_saving(self):
        with sync_slot(self.slot_file):
            result, output, errors = self.command(
                "--garmin-login", "--token-dir", str(self.token_dir),
                answers=AssertionError("credentials were requested while a sync was running"))

        self.assertEqual(1, result)
        self.assertIn("wait for it to finish", errors)
        self.assertFalse(self.token_dir.exists())

    def test_the_two_interactive_sign_ins_cannot_be_requested_together(self):
        with self.assertRaises(SystemExit) as refused:
            self.command("--garmin-login", "--login", "--token-dir", str(self.token_dir))

        self.assertEqual(2, refused.exception.code)
        self.assertFalse(self.token_dir.exists())

    def test_the_explicit_token_directory_takes_precedence_over_garmintokens(self):
        other = Path(self.directory.name) / "other-athlete"

        result, _, _ = self.command("--garmin-login", "--token-dir", str(self.token_dir),
                                    environment={"GARMINTOKENS": str(other)})

        self.assertEqual(0, result)
        self.assertTrue((self.token_dir / "garmin_tokens.json").is_file())
        self.assertFalse(other.exists())

    def test_garmintokens_selects_the_saved_token_directory(self):
        result, _, _ = self.command("--garmin-login",
                                    environment={"GARMINTOKENS": str(self.token_dir)})

        self.assertEqual(0, result)
        self.assertTrue((self.token_dir / "garmin_tokens.json").is_file())

    def test_the_default_token_location_is_in_the_user_profile(self):
        written = []
        with patch.object(Garmin, "dump", lambda client, path: written.append(path)):
            result, _, _ = self.command("--garmin-login")

        self.assertEqual(0, result)
        self.assertEqual([str(Path("~/.garminconnect").expanduser())], written)

    def test_a_refused_login_keeps_the_saved_token_and_releases_the_sync_slot(self):
        self.token_dir.mkdir()
        token_file = self.token_dir / "garmin_tokens.json"
        token_file.write_text("existing-token", encoding="utf-8")

        with self.assertRaisesRegex(RuntimeError, "Garmin refused"):
            self.command("--garmin-login", "--token-dir", str(self.token_dir),
                         answers=["athlete@example.invalid", "654321"])

        self.assertEqual("existing-token", token_file.read_text(encoding="utf-8"))
        with sync_slot(self.slot_file):
            pass

    def test_a_token_write_failure_is_reported_and_releases_the_sync_slot(self):
        with patch.object(Garmin, "dump", side_effect=OSError("disk full")), \
                self.assertRaisesRegex(OSError, "disk full"):
            self.command("--garmin-login", "--token-dir", str(self.token_dir))

        self.assertFalse(self.token_dir.exists())
        with sync_slot(self.slot_file):
            pass

    def test_a_blocked_login_exits_cleanly_and_tells_the_athlete_to_stop_retrying(self):
        with patch.object(Garmin, "login", side_effect=GarminAbort(429)):
            result, output, errors = self.command("--garmin-login", "--token-dir", str(self.token_dir))

        self.assertEqual(1, result)
        self.assertIn("429", errors)
        self.assertIn("Do not retry now", errors)
        self.assertNotIn("Traceback", errors)
        self.assertNotIn("saved", output)
        with sync_slot(self.slot_file):
            pass


class GarminLoginHttpTests(unittest.TestCase):
    """The real SDK with fixture HTTP responses; no Garmin socket can be opened."""

    def test_login_loads_the_sign_in_page_before_sending_credentials(self):
        calls = []

        def blocked_page(session, method, url, **kwargs):
            calls.append((method, bool(kwargs.get("json"))))
            return types.SimpleNamespace(status_code=429, ok=False)

        with tempfile.TemporaryDirectory() as directory, \
                patch("requests.sessions.Session.request", blocked_page), \
                patch("curl_cffi.requests.Session.request", blocked_page), \
                patch("socket.socket.connect", side_effect=AssertionError("live HTTP is forbidden")), \
                patch("builtins.input", return_value="athlete@example.invalid"), \
                patch("getpass.getpass", return_value="fixture-password"):
            with self.assertRaises(GarminAbort):
                interactive_login(directory)

        self.assertEqual([("GET", False)], calls)

    def test_a_blocked_login_stops_after_one_request_without_saving_a_token(self):
        for http_status, payload, expected in (
                (429, {}, 429), (403, {}, 403), (401, {}, 401), (427, {}, 427),
                (200, {"error": {"status-code": "429"}}, 429)):
            with self.subTest(http_status=http_status, expected=expected):
                self.assert_stopped(http_status, payload, expected)

    def assert_stopped(self, http_status, payload, expected):
        calls = []

        def refused(session, method, url, **kwargs):
            calls.append(method)
            return types.SimpleNamespace(status_code=http_status, ok=http_status == 200,
                                         text="fixture refusal", json=lambda: payload)

        with tempfile.TemporaryDirectory() as directory, \
                patch("requests.sessions.Session.request", refused), \
                patch("curl_cffi.requests.Session.request", refused), \
                patch("socket.socket.connect", side_effect=AssertionError("live HTTP is forbidden")), \
                patch("time.sleep"), \
                patch("builtins.input", return_value="athlete@example.invalid"), \
                patch("getpass.getpass", return_value="fixture-password"):
            with self.assertRaises(GarminAbort) as stopped:
                interactive_login(directory)

            self.assertEqual(expected, stopped.exception.status)
            self.assertEqual(["GET"], calls)
            self.assertFalse(Path(directory, "garmin_tokens.json").exists())
            import requests
            from curl_cffi import requests as cffi_requests
            for factory in (requests.Session, cffi_requests.Session):
                with factory() as session:
                    self.assertEqual(http_status, session.request("GET", "https://garmin.example").status_code)

    def test_the_real_sdk_completes_mfa_and_saves_its_token_with_the_guard_enabled(self):
        replies = iter([
            {},
            {"responseStatus": {"type": "MFA_REQUIRED"},
             "customerMfaInfo": {"mfaLastMethodUsed": "email"}},
            {"responseStatus": {"type": "SUCCESSFUL"}, "serviceTicketId": "fixture-ticket"},
            {"access_token": "eyJhbGciOiJSUzI1NiJ9.eyJjbGllbnRfaWQiOiJmaXh0dXJlLWNsaWVudCJ9.fixture",
             "refresh_token": "fixture-refresh"},
            {"displayName": "fixture-athlete"},
        ])
        verified_codes = []
        calls = []

        def accepted(session, method, url, **kwargs):
            calls.append((method, url, kwargs))
            if url.endswith("/mfa/verifyCode"):
                verified_codes.append(kwargs["json"]["mfaVerificationCode"])
            payload = next(replies)
            return types.SimpleNamespace(status_code=200, ok=True, text="fixture response",
                                         json=lambda: payload)

        with tempfile.TemporaryDirectory() as directory, \
                patch("requests.sessions.Session.request", accepted), \
                patch("curl_cffi.requests.Session.request", accepted), \
                patch("socket.socket.connect", side_effect=AssertionError("live HTTP is forbidden")), \
                patch("time.sleep"), \
                patch("builtins.input", side_effect=["athlete@example.invalid", "123456"]), \
                patch("getpass.getpass", return_value="fixture-password"):
            token_file = interactive_login(directory)

            self.assertEqual(["123456"], verified_codes)
            self.assertEqual(["GET", "POST", "POST", "POST", "GET"],
                             [method for method, _, _ in calls])
            self.assertTrue(calls[0][1].endswith("/mobile/sso/en_US/sign-in"))
            self.assertTrue(calls[1][1].endswith("/mobile/api/login"))
            self.assertTrue(calls[1][2]["headers"]["Referer"].startswith(calls[0][1]))
            saved = json.loads(token_file.read_text(encoding="utf-8"))
            self.assertEqual("fixture-refresh", saved["di_refresh_token"])
            self.assertNotIn("fixture-password", token_file.read_text(encoding="utf-8"))
            self.assertNotIn("123456", token_file.read_text(encoding="utf-8"))

    def test_mfa_token_exchange_and_verification_stop_at_the_first_blocked_response(self):
        for blocked_at in (2, 3, 4):
            with self.subTest(blocked_at=blocked_at):
                calls = []
                replies = [
                    {},
                    {"responseStatus": {"type": "MFA_REQUIRED"}},
                    {"responseStatus": {"type": "SUCCESSFUL"}, "serviceTicketId": "fixture-ticket"},
                    {"access_token": "eyJhbGciOiJSUzI1NiJ9.eyJjbGllbnRfaWQiOiJmaXh0dXJlLWNsaWVudCJ9.fixture",
                     "refresh_token": "fixture-refresh"},
                ]

                def response(session, method, url, **kwargs):
                    position = len(calls)
                    calls.append(method)
                    if position == blocked_at:
                        return types.SimpleNamespace(status_code=429, ok=False)
                    payload = replies[position]
                    return types.SimpleNamespace(status_code=200, ok=True, json=lambda: payload)

                with tempfile.TemporaryDirectory() as directory, \
                        patch("requests.sessions.Session.request", response), \
                        patch("curl_cffi.requests.Session.request", response), \
                        patch("socket.socket.connect", side_effect=AssertionError("live HTTP is forbidden")), \
                        patch("time.sleep"), \
                        patch("builtins.input", side_effect=["athlete@example.invalid", "123456"]), \
                        patch("getpass.getpass", return_value="fixture-password"):
                    with self.assertRaises(GarminAbort) as stopped:
                        interactive_login(directory)
                    self.assertEqual(429, stopped.exception.status)
                    self.assertEqual(blocked_at + 1, len(calls))
                    self.assertFalse(Path(directory, "garmin_tokens.json").exists())


if __name__ == "__main__":
    unittest.main()

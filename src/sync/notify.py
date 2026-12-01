"""Sends SyncAlerts by email from the home machine (ADR 0001)."""

from __future__ import annotations

import os
import sys
from dataclasses import dataclass
from datetime import datetime
from collections.abc import Mapping
from typing import Any, Callable
from urllib.request import Request, urlopen

from garmin_client import GarminReauthRequired
from sync_sign_in import SyncSignInRequired


REAUTH_TITLE = "Garmin sync needs its annual login"
COACH_REAUTH_TITLE = "Coach sign-in needs renewing"
FAILURE_TITLE = "Garmin sync failed"
DEFAULT_SERVER = "https://ntfy.sh"


@dataclass(frozen=True)
class SyncAlert:
    """One message about a run that gave up, named for what the athlete must do."""
    title: str
    body: str
    priority: str
    tags: str


def local_time(when: datetime) -> str:
    return when.strftime("%Y-%m-%d %H:%M (UTC%z)")


def alert_for(error: BaseException, when: datetime) -> SyncAlert:
    if isinstance(error, GarminReauthRequired):
        return SyncAlert(
            REAUTH_TITLE,
            f"{error}, so the roughly annual interactive login is due. On the home machine,"
            f" run .\\src\\sync\\run-sync.ps1 --garmin-login from the repository root and"
            f" complete Garmin's MFA prompt; the sync stays stopped until you do."
            f"\nFound {local_time(when)}.",
            # Only this one waits on the athlete, so only this one interrupts them.
            priority="urgent", tags="key")
    if isinstance(error, SyncSignInRequired):
        # The two sign-ins fall due independently and are renewed differently, so the
        # message names which one rather than sending the athlete to the wrong place.
        return SyncAlert(
            COACH_REAUTH_TITLE,
            f"{error}. Run the sync's sign-in on the home machine; nothing reaches the"
            f" coach until you do.\nFound {local_time(when)}.",
            priority="urgent", tags="key")
    return SyncAlert(FAILURE_TITLE, f"{error}\nStopped {local_time(when)}.",
                     priority="high", tags="warning")


def post_to_ntfy(url: str, headers: dict[str, str], body: bytes) -> None:
    with urlopen(Request(url, data=body, method="POST", headers=headers), timeout=30) as response:
        if response.status >= 300:
            raise RuntimeError(f"Notification service returned HTTP {response.status}")


class NtfyNotifier:
    """Emails a SyncAlert to the ntfy account's verified primary address."""

    def __init__(
        self,
        server: str,
        topic: str,
        token: str,
        send: Callable[[str, dict[str, str], bytes], None] = post_to_ntfy,
    ) -> None:
        if not server.startswith("https://"):
            raise ValueError("notification server must use HTTPS; the topic travels in the URL")
        if not topic:
            raise ValueError("notification topic must not be empty")
        if not token or not token.strip():
            raise ValueError("notification email requires an ntfy account token")
        if topic == token:
            raise ValueError("notification topic must differ from the account token")
        self._url = f"{server.rstrip('/')}/{topic}"
        self._topic = topic
        self._token = token
        self._send = send

    def redacted(self, text: str) -> str:
        """Keep the topic and account token out of delivery errors."""
        return text.replace(self._token, "<token>").replace(self._topic, "<topic>")

    def __call__(self, alert: SyncAlert) -> None:
        headers = {"Title": alert.title, "Priority": alert.priority, "Tags": alert.tags,
                   "Content-Type": "text/plain; charset=utf-8",
                   "Authorization": f"Bearer {self._token}", "Email": "yes"}
        try:
            self._send(self._url, headers, alert.body.encode("utf-8"))
        except Exception as error:
            # Provider failures may quote the request URL or authorization header.
            raise RuntimeError(self.redacted(f"{error}")) from None


def notifier_from_environment(
    environ: Mapping[str, str] | None = None,
    warn: Callable[[str], None] = lambda text: print(text, file=sys.stderr),
    send: Callable[[str, dict[str, str], bytes], None] = post_to_ntfy,
) -> Callable[[SyncAlert], None]:
    """The home machine's notification settings. A machine whose settings are missing
    or unusable still syncs, and says so: training data is worth more than the message
    the run may never need to send."""
    environ = os.environ if environ is None else environ
    topic = environ.get("COACH_NTFY_TOPIC")
    if not topic:
        warn("No COACH_NTFY_TOPIC is configured, so a failed run will send no email.")
        return lambda alert: None
    token = environ.get("COACH_NTFY_TOKEN")
    if not token:
        warn("No COACH_NTFY_TOKEN is configured, so a failed run will send no email.")
        return lambda alert: None
    try:
        return NtfyNotifier(environ.get("COACH_NTFY_SERVER") or DEFAULT_SERVER, topic,
                            token, send)
    except ValueError as unusable:
        warn(f"{unusable}, so a failed run will send no email.")
        return lambda alert: None


def run_notifying_failures(
    sync: Callable[[], Any],
    notify: Callable[[SyncAlert], None],
    now: Callable[[], datetime] = lambda: datetime.now().astimezone(),
    warn: Callable[[str], None] = lambda text: print(text, file=sys.stderr),
) -> int:
    """Run the sync, sending one SyncAlert if it gives up; returns an exit code."""
    try:
        sync()
    except Exception as error:
        alert = alert_for(error, now())
        warn(f"{alert.title}: {alert.body}")
        try:
            notify(alert)
        except Exception as undelivered:
            # Delivery failure must preserve the sync failure that caused the email.
            warn(f"The notification could not be sent: {undelivered}")
        return 1
    return 0

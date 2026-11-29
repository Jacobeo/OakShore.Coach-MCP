"""Read local SyncStatus over MCP; optionally prove an ExportImport with synthetic data."""

import argparse
import json
import os
import sys
import tempfile
from pathlib import Path
from urllib.error import HTTPError
from urllib.parse import urlparse
from urllib.request import Request, urlopen

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT / "src" / "sync"))

from import_export_archive import import_export_archive  # noqa: E402
from sync_activities import add_machine_arguments, ingest_token, post_to_ingest  # noqa: E402
from sync_slot import sync_slot  # noqa: E402


def read_status(base_url, token):
    body = {"jsonrpc": "2.0", "id": 1, "method": "tools/call",
            "params": {"name": "get_sync_status", "arguments": {}}}
    request = Request(base_url + "/mcp", data=json.dumps(body).encode(), headers={
        "Authorization": "Bearer " + token(), "Content-Type": "application/json",
        "Accept": "application/json, text/event-stream", "MCP-Protocol-Version": "2025-11-25",
    })
    with urlopen(request, timeout=30) as response:
        text = response.read().decode()
        if response.headers.get_content_type() == "text/event-stream":
            text = next(line[6:] for line in text.splitlines() if line.startswith("data: "))
    result = json.loads(text)
    if "error" in result or result["result"].get("isError"):
        raise RuntimeError("get_sync_status failed")
    return result["result"]["structuredContent"]


def reject_invalid_tokens(base_url):
    for path in ("/ingest", "/mcp"):
        for token in (None, "invalid"):
            headers = {"Content-Type": "application/json"}
            if token:
                headers["Authorization"] = "Bearer " + token
            try:
                with urlopen(Request(base_url + path, data=b"{}", headers=headers), timeout=30):
                    raise RuntimeError(path + " accepted an invalid or missing token")
            except HTTPError as error:
                if error.code != 401:
                    raise RuntimeError(path + " did not reject the token with 401") from None


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    add_machine_arguments(parser)
    parser.add_argument("--import-synthetic", action="store_true",
                        help="store one synthetic Activity in the local database and check replay")
    args = parser.parse_args()
    args.ingest_url = args.ingest_url or "http://127.0.0.1:5180/ingest"
    url = urlparse(args.ingest_url)
    if (url.scheme != "http" or url.hostname != "127.0.0.1" or url.port != 5180
            or url.path != "/ingest" or url.query or url.fragment or url.username):
        parser.error("this check only accepts http://127.0.0.1:5180/ingest")
    base_url = "http://127.0.0.1:5180"
    token = ingest_token(parser, args)
    reject_invalid_tokens(base_url)
    with sync_slot(Path(args.slot_file).expanduser()):
        before = read_status(base_url, token)
        if args.import_synthetic:
            existing = {row["name"]: row["count"] for row in before["collections"] if row["count"]}
            if existing and (existing != {"Activity": 1} or before["latestActivity"]["activityId"]
                             != 910000000000000001):
                raise RuntimeError("Run the synthetic smoke against a fresh local database")
            with tempfile.TemporaryDirectory() as directory:
                archive = Path(directory)
                (archive / "summarizedActivities.json").write_text(json.dumps([{
                    "activityId": 910000000000000001, "name": "Local authentication smoke",
                    "startTimeGmt": 1577880000000, "activityType": "running", "duration": 60000,
                }]), encoding="utf-8")
                post = lambda batch: post_to_ingest(args.ingest_url, token, batch)
                if import_export_archive(archive, post) != (1, 1, 0):
                    raise RuntimeError("The synthetic ExportImport did not post one Activity")
                after = read_status(base_url, token)
                if {row["name"]: row["count"] for row in after["collections"] if row["count"]} != {"Activity": 1}:
                    raise RuntimeError("The synthetic ExportImport did not store exactly one Activity")
                if after["latestActivity"]["activityId"] != 910000000000000001:
                    raise RuntimeError("Run the synthetic smoke against a fresh local database")
                if after["lastSyncedAt"] != before["lastSyncedAt"]:
                    raise RuntimeError("The Backfill changed freshness")
                if any(row["lastSyncedAt"] is not None for row in after["collections"]):
                    raise RuntimeError("The Backfill changed a collection's freshness")
                import_export_archive(archive, post)
                if read_status(base_url, token) != after:
                    raise RuntimeError("Replaying the synthetic ExportImport changed SyncStatus")
        status = read_status(base_url, token)
    print(json.dumps(status, indent=2))
    source = "COACH_ACCESS_TOKEN override" if os.environ.get("COACH_ACCESS_TOKEN") else "saved SyncSignIn"
    print(f"Local authentication passed using {source}; missing and invalid tokens returned 401.")


if __name__ == "__main__":
    main()

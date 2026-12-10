"""Local SyncRun history, recording only delivery dates, counts and outcomes."""

import json
import os
import sys
from datetime import datetime, timedelta, timezone
from pathlib import Path

from atomic_file import write_replacing


class SyncRun:
    def __init__(self, directory: Path, source: str):
        self.directory = directory
        started = datetime.now(timezone.utc)
        self.path = directory / "runs" / f"{started:%Y%m%dT%H%M%S%f}-{os.getpid()}.json"
        self.record = {
            "startedAt": started.isoformat(),
            "finishedAt": None,
            "source": source,
            "status": "Running",
            "detail": "Sync started.",
            "deliveries": [],
        }

    def start(self):
        self._save(self.path)
        cutoff = datetime.now(timezone.utc) - timedelta(days=30)
        try:
            for path in self.path.parent.glob("*.json"):
                if datetime.fromtimestamp(path.stat().st_mtime, timezone.utc) < cutoff:
                    path.unlink()
        except OSError:
            self._warn()

    def delivered(self, batch):
        collections = {
            "Activities": len(batch["activities"]),
            "ExerciseSets": sum(len(a.get("exerciseSets", [])) for a in batch["activities"]),
            "SportProfiles": len(batch.get("sportProfiles", [])),
            "SleepNights": len(batch.get("sleepNights", [])),
            "DailySummaries": len(batch.get("dailySummaries", [])),
            "TrainingLoads": len(batch.get("trainingLoads", [])),
            "VO2max": len(batch.get("vo2maxEstimates", [])),
        }
        delivery = {
            "date": batch["activityRange"]["fromDate"],
            "acceptedAt": datetime.now(timezone.utc).isoformat(),
            "counts": collections,
        }
        self.record["deliveries"].append(delivery)
        self._save(self.path)
        self._save(self.directory / "last-delivery.json")

    def finish(self, failure, days_left):
        status = "Failed" if failure else "Data delivered" if self.record["deliveries"] else "No new data"
        self.record.update(
            status=status,
            finishedAt=datetime.now(timezone.utc).isoformat(),
            detail=failure or f"{days_left} dates remaining in this catch-up.",
        )
        self._save(self.path)
        if not failure:
            self._save(self.directory / "last-success.json")

    def _save(self, path):
        try:
            write_replacing(path, json.dumps(self.record))
        except OSError:
            self._warn()

    @staticmethod
    def _warn():
        print("Could not update local Coach sync history.", file=sys.stderr)

import io
import json
import shutil
import subprocess
import sys
import tempfile
import unittest
import zipfile
from pathlib import Path, PurePosixPath


ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "src" / "sync"))

from import_export_archive import import_export_archive  # noqa: E402
from sync_activities import activity_from_garmin  # noqa: E402


ARCHIVE = ROOT / "tests" / "python" / "fixtures" / "garmin-export" / "archive"
# What the importer posts for ARCHIVE. The .NET ingest tests post the same file.
INGEST_BATCHES = ROOT / "tests" / "python" / "fixtures" / "garmin-export" / "ingest-batches.json"
# What the ExportFit extractor writes for ARCHIVE, asserted on the .NET side to be exactly that.
EXPORT_SET_INDEX = ROOT / "tests" / "python" / "fixtures" / "garmin-export" / "export-set-index.json"
LIST_ENTRIES = json.loads((ROOT / "fixtures" / "garmin" / "activitylist-service--search-activities__page-00.json")
                          .read_text(encoding="utf-8"))


def imported(archive=ARCHIVE, export_set_index=None):
    posted = []
    if export_set_index is None:
        export_set_index = json.loads(EXPORT_SET_INDEX.read_text(encoding="utf-8"))
    import_export_archive(archive, posted.append, export_set_index)
    return posted


def posted_activities(posted):
    return {activity["activityId"]: activity for batch in posted for activity in batch["activities"]}


class ExportArchiveImportTests(unittest.TestCase):
    def test_the_fixture_archive_posts_exactly_the_committed_ingest_batches(self):
        self.assertEqual(json.loads(INGEST_BATCHES.read_text(encoding="utf-8")), imported())

    def test_an_activity_also_synced_from_the_api_is_posted_with_the_identity_and_units_the_sync_posts(self):
        activities = posted_activities(imported())

        # Two strength, one running and one indoor cycling Activity sit in both corpora.
        for activity_id in (23898645459, 24272601315, 24313465171, 24174672446):
            api_entry = next(entry for entry in LIST_ENTRIES if entry["activityId"] == activity_id)
            posted = {key: value for key, value in activities[activity_id].items() if key != "exerciseSets"}
            synced = activity_from_garmin(api_entry)
            # The API supplied a flag, while these exported records supplied no interval groups.
            self.assertIs(synced.pop("intervalMarker"), False)
            self.assertEqual(synced, posted)

    def test_archive_interval_groups_and_ratings_are_reduced_to_summary_values(self):
        with tempfile.TemporaryDirectory() as directory:
            archive = Path(directory)
            base = {"activityType": "running", "startTimeGmt": 1577880000000, "duration": 60000}
            # Keep the active and recovery type codes from a known interval Activity in the export.
            active = {"type": 3, "latitude": 55}
            recovery = {"type": 7, "longitude": 12}
            records = [
                {**base, "activityId": 10, "splitSummaries": [active, recovery],
                 "workoutRpe": 4, "workoutFeel": 0},
                {**base, "activityId": 11, "splitSummaries": [active]},
            ]
            (archive / "athlete_1_summarizedActivities.json").write_text(
                json.dumps([{"summarizedActivitiesExport": records}]), encoding="utf-8")
            activities = posted_activities(imported(archive, export_set_index={}))
            self.assertEqual({
                "activityId": 10,
                "activityName": None,
                "startTimeUtc": "2020-01-01T12:00:00Z",
                "typeKey": "running",
                "durationSeconds": 60.0,
                "distanceMeters": None,
                "totalSets": None,
                "activeSets": None,
                "totalReps": None,
                "intervalMarker": True,
                "perceivedEffort": 4,
                "feeling": 0,
            }, activities[10])
        self.assertNotIn("intervalMarker", activities[11])

    def test_the_strength_activitys_fit_exercise_sets_ride_in_the_same_backfill_as_the_activity(self):
        activities = posted_activities(imported())

        # A backfill drops everything for an Activity already stored, so per-set detail
        # posted in a later batch would never land (ADR 0014).
        self.assertEqual(32, len(activities[24272601315]["exerciseSets"]))
        self.assertEqual({"EXPORT_FIT"}, {row["source"] for row in activities[24272601315]["exerciseSets"]})
        self.assertNotIn("exerciseSets", activities[24313465171])

    def test_the_bodyweight_activitys_sets_ride_as_fit_wrote_them_neither_claiming_bodyweight(self):
        sets = posted_activities(imported())[23898645459]["exerciseSets"]

        # Garmin wrote this Activity's three bodyweight calf raises as one stating no weight
        # and two stating zero; FIT can state neither as a bodyweight load (ADR 0016).
        calf_raises = [row for row in sets if (row.get("exercise") or {}).get("name") == "STANDING_CALF_RAISE"]
        self.assertEqual([None, 0, 0], [row.get("weightKg") for row in calf_raises])
        self.assertEqual([5, 10, 10], [row["repetitions"] for row in calf_raises])
        self.assertEqual([None, None, None], [row.get("bodyweight") for row in calf_raises])

    def test_an_activity_the_export_dates_to_the_whole_minute_still_takes_its_fit_exercise_sets(self):
        index = json.loads(EXPORT_SET_INDEX.read_text(encoding="utf-8"))
        # Another Activity's sets, recorded in the same hour but a different minute.
        index["2026-09-07T14:58:40Z"] = [{"setType": "REST", "source": "EXPORT_FIT"}]
        with tempfile.TemporaryDirectory() as directory:
            archive = Path(directory, "archive")
            shutil.copytree(ARCHIVE, archive)
            activities = next(archive.rglob("*_1_summarizedActivities.json"))
            chunks = json.loads(activities.read_text(encoding="utf-8"))
            for record in chunks[0]["summarizedActivitiesExport"]:
                if record["activityId"] == 24272601315:
                    # As a twelfth of the real export's strength Activities read.
                    record["startTimeGmt"] -= 13_000
            activities.write_text(json.dumps(chunks), encoding="utf-8")

            posted = posted_activities(imported(archive, index))

        self.assertEqual("2026-09-07T14:51:00Z", posted[24272601315]["startTimeUtc"])
        self.assertEqual(32, len(posted[24272601315]["exerciseSets"]))

    def test_a_start_minute_holding_two_fit_files_leaves_the_activity_unenriched(self):
        index = json.loads(EXPORT_SET_INDEX.read_text(encoding="utf-8"))
        index["2026-09-07T14:51:40Z"] = [{"setType": "REST", "source": "EXPORT_FIT"}]
        with tempfile.TemporaryDirectory() as directory:
            archive = Path(directory, "archive")
            shutil.copytree(ARCHIVE, archive)
            activities = next(archive.rglob("*_1_summarizedActivities.json"))
            chunks = json.loads(activities.read_text(encoding="utf-8"))
            for record in chunks[0]["summarizedActivitiesExport"]:
                if record["activityId"] == 24272601315:
                    record["startTimeGmt"] -= 13_000
            activities.write_text(json.dumps(chunks), encoding="utf-8")

            posted = posted_activities(imported(archive, index))

        self.assertNotIn("exerciseSets", posted[24272601315])

    def test_an_archive_imported_without_an_export_set_index_posts_its_activities_unenriched(self):
        activities = posted_activities(imported(export_set_index={}))

        self.assertNotIn("exerciseSets", activities[24272601315])

    def test_each_month_holding_a_record_is_one_version_3_backfill_batch_spanning_the_month(self):
        posted = imported()

        self.assertEqual([(3, True)] * 5, [(batch["version"], batch["backfill"]) for batch in posted])
        self.assertEqual([
            ("2024-06-01", "2024-06-30", [16155825735], [], []),
            ("2024-08-01", "2024-08-31", [16867435216], [], []),
            ("2026-06-01", "2026-06-30", [], ["2026-06-08", "2026-06-09"], ["2026-06-08", "2026-06-09"]),
            ("2026-08-01", "2026-08-31", [23898645459, 24174672446], [], []),
            ("2026-09-01", "2026-09-30", [24272601315, 24313465171],
             ["2026-09-15", "2026-09-16"], ["2026-09-15", "2026-09-16"]),
        ], [(batch["activityRange"]["fromDate"], batch["activityRange"]["toDate"],
             [activity["activityId"] for activity in batch["activities"]],
             [night["calendarDate"] for night in batch["sleepNights"]],
             [summary["calendarDate"] for summary in batch["dailySummaries"]]) for batch in posted])

    def test_an_activity_in_any_chunk_of_the_activity_files_is_posted_in_seconds_and_metres(self):
        activities = posted_activities(imported())

        self.assertEqual({
            "activityId": 16155825735,
            "activityName": "walking",
            "startTimeUtc": "2024-06-29T11:41:13Z",
            "typeKey": "walking",
            "durationSeconds": 1486.427001953125,
            "distanceMeters": 494.0899963378906,
            "totalSets": None,
            "activeSets": None,
            "totalReps": None,
            "elapsedSeconds": 1487.2869873046875,
            "movingSeconds": 168.0,
            "averageSpeedMetersPerSecond": 0.3319999873638153,
            "averageHeartRateBpm": 93.0,
            "peakHeartRateBpm": 114.0,
            "elevationGainMeters": 4.680471420288086,
            "elevationLossMeters": 5.577676773071289,
            "aerobicTrainingEffect": 0.5,
            "anaerobicTrainingEffect": 0.0,
            "averageRunningCadenceStepsPerMinute": 11.046875,
            "averageStrideLengthMeters": 1.805403522913875,
        }, activities[16155825735])
        self.assertIsNone(activities[16867435216]["distanceMeters"])

    def test_the_zip_garmin_sends_imports_as_its_unpacked_folder_does_with_nested_zips_opened(self):
        sleep_chunk = "DI_CONNECT/DI-Connect-Wellness/2026-03-02_2026-06-10_1_sleepData.json"
        nested = io.BytesIO()
        with zipfile.ZipFile(nested, "w") as inner:
            inner.write(ARCHIVE / sleep_chunk, PurePosixPath(sleep_chunk).name)
        with tempfile.TemporaryDirectory() as directory:
            archive = Path(directory, "export.zip")
            with zipfile.ZipFile(archive, "w", zipfile.ZIP_DEFLATED) as outer:
                for path in sorted(ARCHIVE.rglob("*")):
                    name = path.relative_to(ARCHIVE).as_posix()
                    if path.is_file() and name != sleep_chunk:
                        outer.write(path, name)
                outer.writestr("DI_CONNECT/DI-Connect-Wellness/moved.zip", nested.getvalue())

            self.assertEqual(imported(), imported(archive))

    def test_reimporting_the_same_archive_posts_identical_batches(self):
        self.assertEqual(imported(), imported())

    def test_a_record_the_archive_holds_twice_is_posted_once(self):
        with tempfile.TemporaryDirectory() as directory:
            archive = Path(directory, "archive")
            shutil.copytree(ARCHIVE, archive)
            for pattern in ("*_1_summarizedActivities.json", "*_sleepData.json", "UDSFile_*.json"):
                for path in archive.rglob(pattern):
                    shutil.copy(path, path.with_name("copy-" + path.name))

            self.assertEqual(imported(), imported(archive))

    def test_a_trimmed_archive_is_imported_with_what_it_holds_and_its_missing_figures_unknown(self):
        def trim(records, *fields):
            return [{key: value for key, value in record.items() if key not in fields} for record in records]

        with tempfile.TemporaryDirectory() as directory:
            archive = Path(directory, "archive")
            shutil.copytree(ARCHIVE, archive)
            for path in archive.rglob("UDSFile_2026-06-10_*.json"):
                path.unlink()
            activities = next(archive.rglob("*_301_summarizedActivities.json"))
            chunks = json.loads(activities.read_text(encoding="utf-8"))
            chunks[0]["summarizedActivitiesExport"] = trim(chunks[0]["summarizedActivitiesExport"], "name", "distance")
            activities.write_text(json.dumps(chunks), encoding="utf-8")
            sleep = next(archive.rglob("2026-06-10_*_sleepData.json"))
            sleep.write_text(json.dumps(trim(json.loads(sleep.read_text(encoding="utf-8")),
                                             "remSleepSeconds", "spo2SleepSummary")), encoding="utf-8")
            summaries = next(archive.rglob("UDSFile_2026-03-02_*.json"))
            summaries.write_text(json.dumps(trim(json.loads(summaries.read_text(encoding="utf-8")),
                                                 "bodyBattery")), encoding="utf-8")

            posted = imported(archive)

        walk = posted_activities(posted)[16155825735]
        self.assertEqual((None, None, 1486.427001953125),
                         (walk["activityName"], walk["distanceMeters"], walk["durationSeconds"]))
        nights = {night["calendarDate"]: night for batch in posted for night in batch["sleepNights"]}
        # Asleep is the stages the night states; REM the export left out is unknown, never zero.
        self.assertEqual((318, None), (nights["2026-09-15"]["sleepMinutes"], nights["2026-09-15"]["remSleepMinutes"]))
        summaries = {summary["calendarDate"]: summary for batch in posted for summary in batch["dailySummaries"]}
        self.assertEqual(["2026-06-08", "2026-06-09"], sorted(summaries))
        self.assertEqual({"charged": None, "drained": None, "highest": None, "lowest": None},
                         summaries["2026-06-08"]["bodyBattery"])
        self.assertEqual(26, summaries["2026-06-08"]["stressLevel"]["average"])

    def test_a_day_with_no_measurable_stress_posts_its_stress_level_unknown_rather_than_negative(self):
        with tempfile.TemporaryDirectory() as directory:
            archive = Path(directory, "archive")
            shutil.copytree(ARCHIVE, archive)
            summaries = next(archive.rglob("UDSFile_2026-03-02_*.json"))
            records = json.loads(summaries.read_text(encoding="utf-8"))
            # As the real export's first day reads: one minute, too active to measure.
            records[0]["allDayStress"]["aggregatorList"][0].update(averageStressLevel=-2, maxStressLevel=-2)
            summaries.write_text(json.dumps(records), encoding="utf-8")

            posted = imported(archive)

        summary = next(summary for batch in posted for summary in batch["dailySummaries"]
                       if summary["calendarDate"] == "2026-06-08")
        self.assertEqual((None, None, 52560), (summary["stressLevel"]["average"], summary["stressLevel"]["maximum"],
                                               summary["stressLevel"]["restSeconds"]))

    def test_a_record_ingest_could_not_store_is_left_out_and_counted_while_the_rest_import(self):
        with tempfile.TemporaryDirectory() as directory:
            archive = Path(directory, "archive")
            shutil.copytree(ARCHIVE, archive)
            activities = next(archive.rglob("*_301_summarizedActivities.json"))
            chunks = json.loads(activities.read_text(encoding="utf-8"))
            del chunks[0]["summarizedActivitiesExport"][0]["duration"]
            activities.write_text(json.dumps(chunks), encoding="utf-8")
            posted = []

            summary = import_export_archive(archive, posted.append)

        self.assertEqual((5, 14, 0), import_export_archive(ARCHIVE, [].append))
        self.assertEqual((4, 13, 1), summary)
        self.assertNotIn(16155825735, posted_activities(posted))
        self.assertEqual("2024-08-01", posted[0]["activityRange"]["fromDate"])

    def test_the_importer_never_loads_the_garmin_client(self):
        script = (f"import sys; sys.path.insert(0, {str(ROOT / 'src' / 'sync')!r});"
                  "import import_export_archive as importer;"
                  f"importer.import_export_archive(importer.Path({str(ARCHIVE)!r}), [].append);"
                  "print(sorted(name for name in sys.modules if name.startswith('garmin')))")

        loaded = subprocess.run([sys.executable, "-I", "-c", script], capture_output=True, text=True, check=True)

        self.assertEqual("[]", loaded.stdout.strip())

    def test_an_archive_lacking_any_one_file_or_any_one_field_is_still_imported(self):
        def field_names(value):
            if isinstance(value, dict):
                return set(value).union(*map(field_names, value.values()))
            if isinstance(value, list):
                return set().union(*map(field_names, value))
            return set()

        def without(value, field):
            if isinstance(value, dict):
                return {key: without(item, field) for key, item in value.items() if key != field}
            if isinstance(value, list):
                return [without(item, field) for item in value]
            return value

        with tempfile.TemporaryDirectory() as directory:
            archive = Path(directory, "archive")
            shutil.copytree(ARCHIVE, archive)
            files = sorted(path for path in archive.rglob("*") if path.is_file())
            for path in files:
                original = path.read_bytes()
                path.unlink()
                with self.subTest(missing=path.name):
                    self.assertTrue(imported(archive))
                path.write_bytes(original)
            contents = {path: json.loads(path.read_text(encoding="utf-8")) for path in files if path.suffix == ".json"}
            fields = {path: field_names(content) for path, content in contents.items()}
            # Removed from every record at every depth, as an export from another version
            # of Garmin's exporter could omit it.
            for field in sorted(set().union(*fields.values())):
                holding = [path for path in contents if field in fields[path]]
                for path in holding:
                    path.write_text(json.dumps(without(contents[path], field)), encoding="utf-8")
                with self.subTest(missing=field):
                    self.assertTrue(imported(archive))
                for path in holding:
                    path.write_text(json.dumps(contents[path]), encoding="utf-8")


class ExportArchiveWellnessTests(unittest.TestCase):
    def test_every_date_chunked_sleep_file_is_read_and_its_nights_are_posted_in_minutes(self):
        sleep_nights = {night["calendarDate"]: night for batch in imported() for night in batch["sleepNights"]}

        self.assertEqual(["2026-06-08", "2026-06-09", "2026-09-15", "2026-09-16"], sorted(sleep_nights))
        night = sleep_nights["2026-09-15"]
        self.assertEqual({
            "calendarDate": "2026-09-15",
            "startTimeUtc": "2026-09-14T19:34:00Z",
            "endTimeUtc": "2026-09-15T04:07:00Z",
            # The export states no total; asleep is deep, light and REM, as Garmin's sleepTimeSeconds is.
            "sleepMinutes": 496,
            "deepSleepMinutes": 33,
            "lightSleepMinutes": 285,
            "remSleepMinutes": 178,
            "awakeSleepMinutes": 17,
            "unmeasurableSleepMinutes": 0,
        }, {key: value for key, value in night.items() if key != "garminResponse"})
        self.assertEqual(91.74, night["garminResponse"]["spo2SleepSummary"]["averageSPO2"])

    def test_every_date_chunked_daily_rollup_is_read_as_the_days_daily_summary(self):
        daily_summaries = {summary["calendarDate"]: summary
                           for batch in imported() for summary in batch["dailySummaries"]}

        self.assertEqual(["2026-06-08", "2026-06-09", "2026-09-15", "2026-09-16"], sorted(daily_summaries))
        summary = daily_summaries["2026-06-08"]
        self.assertEqual({"charged": 76, "drained": 43, "highest": 64, "lowest": 5}, summary["bodyBattery"])
        # The whole day's figures, not the awake or asleep share of it.
        self.assertEqual({"average": 26, "maximum": 96, "restSeconds": 52560, "lowSeconds": 14760,
                          "mediumSeconds": 5880, "highSeconds": 2880}, summary["stressLevel"])
        archived = summary["garminResponse"]
        self.assertEqual(4018, archived["totalSteps"])
        self.assertNotIn("aggregatorList", archived["allDayStress"])


if __name__ == "__main__":
    unittest.main()

# 11: ExportImport, rehearsed locally, then run in production

**What to build:** An ExportImport of the athlete's real ExportArchive into the hosted
store. It is rehearsed first against a local copy of the whole system in Docker
Desktop, where the result can be debugged and the stored data inspected, and the
production run happens only on a deployment known to carry the Backfill rules.

**Blocked by:** 09 Export archive backfill; 10 Export FIT parsing for historic
per-set detail; [12.1 Home-machine setup before the ExportImport](12.1-home-machine-setup-before-export-import.md).
The rehearsal and production run wait for these tickets; the local environment
can be built now.

**Status:** done

**Source:** [Garmin sync](../../03-garmin-sync.md), [ADR 0014](../../../docs/adr/0014-export-data-is-backfill-only.md),
[ADR 0001](../../../docs/adr/0001-sync-runs-at-home.md),
[ADR 0006](../../../docs/adr/0006-garmin-token-file-location.md),
README sections "Run the API", "Deploy the body-weight slice" and "Export archive backfill".

## Where this runs

Every step below belongs on the one home machine ticket 12.1 sets up. The
rehearsal exists to predict the production run, and both read the same
ExportArchive: proving the import on one machine and running it from another
proves nothing about the run that matters. The deploy goes there too, because
that machine is the one carrying the Azure and GitHub credentials. Decided
2026-11-29.

That machine needs Docker with Linux containers, dotnet, Python 3, Azure CLI
and Bicep, and a GitHub token for image publication.

- [x] The ExportArchive is on that machine. A fresh export request allows Garmin
  thirty days, so a copy held elsewhere is moved across rather than re-requested.
  `garmin dump/` is gitignored and cannot travel by git.
- [x] The Garmin token file is created there by ticket 12.1's interactive login,
  which writes it where ADR 0006 puts it, and any copy on another machine is
  deleted. Under ADR 0001 the Garmin credentials stay at home.

The local environment below is the exception: it is ordinary code with no Azure
or GitHub in it, so it can be written and proven on any machine with Docker in
Linux mode and then pushed, leaving the home machine to pull an environment that
already works. Everything from the rehearsal onward happens at home.

## Local environment

Nothing documented today runs the API against a database you can open. `dotnet
test` starts a throwaway SQL Server container per run, and "Run the API" assumes
a database that already exists.

- [x] A committed, documented Docker Desktop setup starts SQL Server with a
  persistent volume and creates the Coach database. The API runs from Visual
  Studio or `dotnet run` against it, so it can be debugged with breakpoints, or
  in a container built from the repository's `Dockerfile`.
- [x] The importer can post to the local API with a token the local API accepts,
  and no change to production auth. A likely route is to configure the local API
  with the hosted WorkOS authority and audience, so the sync's saved sign-in
  works unchanged. That route is to be confirmed, not assumed.
- [x] The stored data can be inspected: a documented connection from Visual
  Studio's SQL Server Object Explorer (or SSMS), and `get_sync_status` read
  through an MCP client against the local API.
- [x] Every new file is in `coach-mcp.sln`, and the README documents starting,
  resetting and stopping the environment. No real data or secrets are committed.

## Local rehearsal

- [x] With the nightly sync's behaviour reproduced locally (some recent days and
  Activities synced first), an ExportImport of the real `garmin dump/` runs, and
  the results are recorded below as a comment:
  - the importer's closing counts, and how many records were left out;
  - the row counts by kind;
  - spot checks of a few historic Activities and days against Garmin Connect;
  - confirmation that the synced days and Activities kept their values, and
    that `get_sync_status` sync times did not move.
- [x] A second ExportImport changes nothing.
- [x] Any defect found is fixed in its own change before the production run.

## Production run

- [x] `main` is pushed, and the image is built from a clean checkout of that
  commit (`publish-image.ps1` builds from the working tree).
- [x] That image is deployed with `deploy.ps1`. It is confirmed live by comparing
  the active revision's image digest with the one just published, then by a
  read-only `smoke.ps1` run. The image deployed in ticket 12.1 can be reused if
  its recorded commit and digest still match the required commit and active
  revision. An older server would ignore `"backfill": true` and
  treat the ExportImport as a sync, which is exactly what ADR 0014 rules out, so this
  check is the gate.
- [x] Before the ExportImport, the time is noted for Azure SQL point-in-time restore,
  and `get_sync_status` is recorded.
- [x] The ExportImport runs against the hosted ingest. Afterwards, `get_sync_status`
  sync times are unchanged and the counts have grown by what the rehearsal
  predicted.

## Handoff to unattended runs

[Ticket 12.2](12.2-unattended-sync-after-export-import.md) follows the production
ExportImport. It owns task registration and verification that the next scheduled
sync succeeds, including missed-start recovery and a week of nightly runs. Those
checks do not block this ticket's completion.

## Why this waits for ticket 10

Under ADR 0014, a Backfill drops everything for an Activity the store already
holds, ExerciseSets included. Had this ExportImport run first, ticket 10's FIT-derived
ExerciseSets for every historic strength Activity would arrive too late and be
dropped. Decided 2026-11-06: the rehearsal and the production run wait for
ticket 10, so each historic Activity is imported once, together with its
per-set detail, and ticket 10 needs no rule for filling in missing ExerciseSets.

## Comments

### 2026-11-29 — Local environment

The Local environment section is implemented by `compose.yaml`,
`infra/local.ps1`, the API's Local launch profile and Development user secrets,
and `infra/local-smoke.py`. The README documents host and container startup,
SQL Server Object Explorer/SSMS inspection, MCP inspection, stop/restart and reset.
New files are included in `coach-mcp.sln`. The ticket's overall status remains
ready-for-human: neither the real ExportArchive rehearsal nor production run
was performed here, and Step 4's full-history reconciliation is not claimed.

Demonstrated on Docker Desktop in Linux mode:

- SQL Server creates `coach`; API startup creates its 12 tables. The host SQL
  login at `127.0.0.1,14330` succeeded with encryption and trust of the local
  server certificate. The generated password is in ignored `.local/compose.env`
  and Development user secrets, never in tracked files.
- The Dockerfile-built API and `dotnet run --launch-profile Local` both accepted
  the existing saved SyncSignIn. The public settings were loaded from Windows
  User environment variables because the running process had an older snapshot.
  No new login, Azure deployment or production auth change was needed.
- WorkOS authority and audience can match hosted ingest, but this machine's
  configured resource indicator must also be sent when refreshing. Omitting it
  issued a different audience and correctly returned `401`. Including the
  hosted `/mcp` resource succeeded with the unchanged bearer validator.
- The importer posted one synthetic Activity through local `/ingest`, and the
  smoke command read it using `get_sync_status` over MCP. Replaying it preserved
  the one Activity and all null freshness fields. Both `/ingest` and `/mcp`
  rejected missing and malformed tokens with `401`.
- Stopping/removing the containers without removing the volume preserved the
  Activity; recreating them and running the host API read it again. Removing
  this Compose project's volume and restarting produced zero records in SQL
  and MCP, with the saved SyncSignIn still working.

The sync/importer's transport permits HTTP only to literal `127.0.0.1`, because
the local API uses HTTP. Remote endpoints still require HTTPS, and ingest
redirects are rejected. Python boundary tests cover an actual loopback POST,
remote HTTP rejection before requesting a token, and rejection of a redirect
without forwarding the bearer header. No Garmin calls or real archive were
needed for these checks.

Final validation: `dotnet test coach-mcp.sln --no-restore` passed 150 MCP/API
boundary tests and 19 architecture tests. The existing sync virtual environment's
`python -m unittest discover -s tests/python` passed all 112 tests. Standards and
Spec reviews have no remaining findings; the one test-lifecycle duplication
suggestion was resolved. The importer CLI itself posted 1 record in 1 monthly
Backfill with 0 records left out. Local containers were stopped and the
synthetic-only volume removed after verification; the next start is fresh.

### 2026-11-29T18:03:55.8988884+00:00 - ExportImport rehearsal and production run

- Same home machine used throughout: LAPTOP-35Q6LF9C.
- ExportArchive SHA256: `8b575b77f28877faaecdd57f5fdefb0313844ff95edfe0adf0caeadaf74a8243`; ExportSetIndex SHA256: `0A22FB8DAE9A592AEA15336ABD0C3867DFEC5579F73F1FAA2F9BB57C3AAE5B65`.
- Local sync range: 2026-03-19 through 2026-03-23; separate local Watermark.
- Local first import: 3885 records, 55 batches, 0 left out.
- Seeded SQL values and MCP freshness preserved; second import changed no SQL row or SyncStatus.
- Garmin Connect spot checks: Checked Activities 14064063271, 18424365465 and 24272601315, plus wellness on 2024-06-18 and 2026-09-16; values match Garmin Connect.
- Clean pushed main: `81e98e58bdb10b78213b6959b64fae1899a9dfce`; active digest: `ghcr.io/jacobeo/oakshore-coach-api@sha256:b1c9869452c34324817737ff7f494b8493af14f06e505dc1238e75dfed652d79`; revision: `oakshore-coach-api--0000005`.
- Read-only smoke: 2026-11-29T19:01:18.9447090+01:00. Restore reference UTC: 2026-11-29T18:02:43.0905849+00:00.
- Production: 3885 records, 55 batches, 0 left out.
- Reviewed production predictions: {"ExerciseSet":4629,"SportProfile":0,"AthleteProfile":1,"Activity":606,"VO2max":1,"TrainingLoad":1,"DailySummary":1641,"SleepNight":1641}. Hosted Activity and wellness day are outside the archive. Expect all 605 Activities, 4629 ExerciseSets, 1640 SleepNights and 1640 DailySummaries to be added.
- Production collection counts match reviewed predictions; sync times and latest synced date unchanged.

#### baseline-status.json

| Collection | Count | Last synced |
| --- | ---: | --- |
| AthleteProfile | 0 |  |
| Activity | 3 | 2026-11-29T16:12:18.7346768+00:00 |
| ExerciseSet | 34 | 2026-11-29T16:12:18.7346768+00:00 |
| SportProfile | 1 | 2026-11-29T16:12:18.7346768+00:00 |
| SleepNight | 4 | 2026-11-29T16:12:18.7346768+00:00 |
| DailySummary | 5 | 2026-11-29T16:12:18.7346768+00:00 |
| TrainingLoad | 5 | 2026-11-29T16:12:18.7346768+00:00 |
| VO2max | 2 | 2026-11-29T16:12:18.7346768+00:00 |

#### local-import-status.json

| Collection | Count | Last synced |
| --- | ---: | --- |
| AthleteProfile | 0 |  |
| Activity | 605 | 2026-11-29T16:12:18.7346768+00:00 |
| ExerciseSet | 4627 | 2026-11-29T16:12:18.7346768+00:00 |
| SportProfile | 1 | 2026-11-29T16:12:18.7346768+00:00 |
| SleepNight | 1640 | 2026-11-29T16:12:18.7346768+00:00 |
| DailySummary | 1640 | 2026-11-29T16:12:18.7346768+00:00 |
| TrainingLoad | 5 | 2026-11-29T16:12:18.7346768+00:00 |
| VO2max | 2 | 2026-11-29T16:12:18.7346768+00:00 |

#### local-replay-status.json

| Collection | Count | Last synced |
| --- | ---: | --- |
| AthleteProfile | 0 |  |
| Activity | 605 | 2026-11-29T16:12:18.7346768+00:00 |
| ExerciseSet | 4627 | 2026-11-29T16:12:18.7346768+00:00 |
| SportProfile | 1 | 2026-11-29T16:12:18.7346768+00:00 |
| SleepNight | 1640 | 2026-11-29T16:12:18.7346768+00:00 |
| DailySummary | 1640 | 2026-11-29T16:12:18.7346768+00:00 |
| TrainingLoad | 5 | 2026-11-29T16:12:18.7346768+00:00 |
| VO2max | 2 | 2026-11-29T16:12:18.7346768+00:00 |

#### production-before.json

| Collection | Count | Last synced |
| --- | ---: | --- |
| AthleteProfile | 1 | 2026-09-27T09:07:43.7162998+00:00 |
| Activity | 1 | 2026-11-29T15:09:14.9036159+00:00 |
| ExerciseSet | 0 | 2026-11-29T15:09:14.9036159+00:00 |
| SportProfile | 0 |  |
| SleepNight | 1 | 2026-11-29T15:09:14.9036159+00:00 |
| DailySummary | 1 | 2026-11-29T15:09:14.9036159+00:00 |
| TrainingLoad | 1 | 2026-11-29T15:09:14.9036159+00:00 |
| VO2max | 1 | 2026-11-29T15:09:14.9036159+00:00 |

#### production-after.json

| Collection | Count | Last synced |
| --- | ---: | --- |
| AthleteProfile | 1 | 2026-09-27T09:07:43.7162998+00:00 |
| Activity | 606 | 2026-11-29T15:09:14.9036159+00:00 |
| ExerciseSet | 4629 | 2026-11-29T15:09:14.9036159+00:00 |
| SportProfile | 0 |  |
| SleepNight | 1641 | 2026-11-29T15:09:14.9036159+00:00 |
| DailySummary | 1641 | 2026-11-29T15:09:14.9036159+00:00 |
| TrainingLoad | 1 | 2026-11-29T15:09:14.9036159+00:00 |
| VO2max | 1 | 2026-11-29T15:09:14.9036159+00:00 |

Ticket 12.2 owns task registration and unattended-run evidence.

### 2026-11-29 — Acceptance review and completion

Reviewed the production-run report above against every acceptance check. The
ExportArchive and both sign-ins were used on the home machine proven in ticket
12.1. The archive and FIT index fingerprints bind the local and production runs
to the same inputs. The athlete's recorded Garmin Connect spot checks passed.

A separate audit of the saved SQL snapshots confirms every seeded row retained
its values after the first ExportImport and the complete row sets were identical
after replay. The local SyncStatus was identical after replay. Production counts
match the reviewed predictions, with all collection sync times, overall freshness
and the latest synced day unchanged.

No importer or server defect was found during the rehearsal. The one-off wizard's
empty-table snapshot handling and saved registry-credential lookup were corrected
before the production run. The wizard and private snapshots remain ignored local
artifacts; the reviewed report records the acceptance evidence.

Ticket 11's Local environment, Local rehearsal and Production run checks are
complete. This closure records the verified run from source commit
`81e98e58bdb10b78213b6959b64fae1899a9dfce`; it changes ticket documentation only.
Ticket 12.2 owns notification setup, task registration, first unattended-run
verification, missed-start recovery and the week of observations.

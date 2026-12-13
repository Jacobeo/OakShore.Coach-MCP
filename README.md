# Coach MCP

[Coach user guide](docs/user-guide.md) covers ChatGPT conversations, the
Macrocycle creation Skill, the MCP tools, and the Windows sync dashboard.

The local AthleteProfile slice exposes `get_athlete_profile` and
`update_athlete_profile` at `/mcp`, with authenticated writes through `/ingest`.
It implements [ticket 01](.scratch/02-athlete-profile-vertical-slice/issues/01-body-weight-through-mcp.md),
[ticket 04](.scratch/02-athlete-profile-vertical-slice/issues/04-stable-facts-and-goal.md),
and [ticket 05](.scratch/02-athlete-profile-vertical-slice/issues/05-temporary-constraints.md).

## Verify locally

Install a .NET SDK that supports .NET 8, the .NET 8 ASP.NET runtime, and Docker
with Linux containers. From the repository root:

```powershell
dotnet test coach-mcp.sln
```

Tests start and remove a real SQL Server 2022 container. The first run downloads
the image. No Garmin account, external identity provider, or existing database
is needed. Tests use signed JWTs with a local issuer key; the production bearer
validator still checks the signature, issuer, audience, expiry, and subject.
Only the issuer's discovery metadata and the HTTP transport into the in-process
test host are supplied by the harness. Repositories and SQL Server are real.

The Python sync's tests, with `src/sync/requirements.txt` installed:

```powershell
python -m unittest discover -s tests/python
```

## Run the API

For a persistent database you can inspect and an API you can debug, use the
[local Docker Desktop environment](#local-docker-desktop-environment) below.
To supply your own database instead, set these environment variables before
running the API:

```powershell
dotnet run --project src/OakShore.Coach.Api --urls http://127.0.0.1:5180
```

| Variable | Value |
| --- | --- |
| `Authentication__Authority` | HTTPS URL of the hosted OIDC issuer |
| `Authentication__Audience` | Public MCP URL, ending in `/mcp`; must match the access token audience |
| `Server__PublicUrl` | Public server origin, without `/mcp`; used for authorization discovery |
| `Persistence__ConnectionString` | SQL Server connection string for a dedicated Coach database |
| `Ingest__BaseUrl` | Reachable URL of this API, e.g. `http://127.0.0.1:5180`; defaults to the public server origin |

The Infrastructure project applies its idempotent AthleteProfile migrations
on startup. The database login needs schema-creation rights for this local
slice. The database must already exist. The migrations preserve existing body
weights and convert a saved single Goal into the first prioritized Goal.

`/health` is anonymous and returns `{ "status": "ok" }` without calling MCP.
`/.well-known/oauth-protected-resource` publishes the configured resource and
issuer. Unauthenticated MCP and ingest requests return `401` with a
`WWW-Authenticate` challenge pointing to that metadata. CORS permits browser
origins using explicit bearer headers; cookie credentials are not enabled.

The MCP HTTP transport is explicitly stateless. Both initialization-based
clients and protocol `2026-07-28` clients can use it without a session ID. The
[C# SDK transport documentation](https://github.com/modelcontextprotocol/csharp-sdk/blob/main/docs/concepts/stateless/stateless.md)
describes the two protocol paths.

Hosted token issuance was exercised during deployment. ChatGPT connected
through WorkOS Staging on desktop and phone on 2026-09-27, and read a persisted
body-weight update with freshness on both. The athlete reported no repeat
sign-in or per-read approval prompt. A ChatGPT read from zero Azure replicas
returned the saved value in about 42 seconds without either prompt. Claude
acceptance remains separate from this ChatGPT pass.

## Local Docker Desktop environment

Use Docker Desktop in **Linux containers** mode, the .NET prerequisites above,
and PowerShell. Run these commands from the repository root. SQL Server uses
the same pinned SQL Server 2022 image as the tests, with a persistent Docker
volume named `oakshore-coach-local_sql-data`. SQL and the optional API container
publish ports on `127.0.0.1` only; this environment needs no Azure or GitHub login.

### Start and debug

```powershell
.\infra\local.ps1
dotnet run --project src/OakShore.Coach.Api --launch-profile Local
```

The setup waits for SQL Server, creates `coach` if absent, and saves the host
API settings in .NET user secrets for `OakShore.Coach.Api.Local`. It generates
the SQL password once in the gitignored `.local/compose.env`; subsequent starts
reuse it. Keep that file while keeping the volume. User secrets are outside the
repository and load only in **Development**. The checked-in launch profile sets
that environment for both Visual Studio and `dotnet run`. These are local
development credentials, not a production database login.

Alternatively, after the setup, open `coach-mcp.sln` in Visual Studio, select
`OakShore.Coach.Api` as the startup project and **Local** as its launch profile,
and press **F5**. This profile listens on `http://127.0.0.1:5180`, matching the
local settings and smoke command. Set a breakpoint in an MCP tool or `/ingest`, then
run the smoke below. Do not run a host API and the API container on port 5180
at the same time.

Environment variables override user secrets. Remove any shell or Visual Studio
overrides for `Authentication__Authority`, `Authentication__Audience`,
`Server__PublicUrl`, `Ingest__BaseUrl` and `Persistence__ConnectionString` before
using this setup. The API applies its idempotent schema migrations on startup.
Check readiness with `Invoke-RestMethod http://127.0.0.1:5180/health`.

To run the API in Docker instead, stop the host API and run:

```powershell
.\infra\local.ps1 -ApiContainer
docker compose --env-file .local/compose.env --profile api logs --tail 50 api
```

This builds the repository's `Dockerfile` and serves the API at
`http://127.0.0.1:5180`. The container sends its internal ingest calls to itself
on port 8080; the host API sends them to itself on port 5180.

### Inspect and verify authentication

In Visual Studio, open **View → SQL Server Object Explorer → Add SQL Server**,
or connect with SSMS. Use server `127.0.0.1,14330`, **SQL Server Authentication**,
login `sa`, and the password after `COACH_LOCAL_SQL_PASSWORD=` in
`.local/compose.env`. Select database `coach`, enable encryption and **Trust
server certificate** for this local SQL instance. Expand **Databases → coach →
Tables** to inspect rows, including `UserId`. For example:

```sql
SELECT UserId, COUNT(*) AS ActivityCount FROM dbo.Activities GROUP BY UserId;
SELECT UserId, COUNT(*) AS SleepNightCount FROM dbo.SleepNights GROUP BY UserId;
SELECT UserId, COUNT(*) AS DailySummaryCount FROM dbo.DailySummaries GROUP BY UserId;
```

`infra/local-smoke.py` is a small bearer-authenticated MCP HTTP client. It calls
`get_sync_status` at the **local** `/mcp` endpoint and prints collection counts
and freshness. Python 3 is sufficient; it makes no Garmin calls. Use the same
WorkOS settings and saved SyncSignIn as the sync:

```powershell
$env:COACH_INGEST_AUTHORITY = 'https://proficient-steam-61-staging.authkit.app'
$env:COACH_INGEST_CLIENT_ID = '<the sync public client id>'
$env:COACH_INGEST_RESOURCE = 'https://oakshore-coach-api.yellowpond-6d7fb869.northeurope.azurecontainerapps.io/mcp'
python infra/local-smoke.py --ingest-url http://127.0.0.1:5180/ingest
```

Ticket 12.1 saves these public settings in Windows **User** environment
variables. In a terminal opened before that setup, load the saved values first:

```powershell
foreach ($name in @('COACH_INGEST_AUTHORITY', 'COACH_INGEST_CLIENT_ID', 'COACH_INGEST_RESOURCE')) {
    Set-Item -Path "Env:$name" -Value ([Environment]::GetEnvironmentVariable($name, 'User'))
}
```

On a fresh local database, add `--import-synthetic` to prove the importer can
post an accepted Backfill, read its Activity through MCP, and replay it without
changing counts or freshness. This stores one synthetic Activity (ID
`910000000000000001`, dated 2020-01-01). The command also verifies that missing
and malformed bearer tokens receive `401` at both `/ingest` and `/mcp`. It
takes the same SyncSlot as the sync because refreshing rotates the saved
sign-in. If `COACH_ACCESS_TOKEN` is set, that token overrides the saved sign-in;
clear it when verifying the saved SyncSignIn. Tokens are never printed.

The local API uses the hosted **authority and audience**, so WorkOS can issue
the same token as for hosted ingest. The resource indicator above is required
for this machine's saved sign-in: omitting it produced a different audience
and `401` in the local check. `Server:PublicUrl` and `Ingest:BaseUrl`
point locally; the audience remains the hosted `/mcp` URL. A loopback audience
would reject the hosted token. The bearer validator and production deployment
configuration are unchanged. Use the explicit bearer client above; this setup
does not register a separate localhost OAuth resource or connect a cloud chat
client to localhost. The result of the live sign-in check is recorded in
[ticket 11](.scratch/03-garmin-sync/issues/11-export-import-rehearsal-and-production-run.md).

For the later home-machine rehearsal, point the existing importer at the local
ingest URL explicitly, keeping its saved sign-in settings:

```powershell
python src/sync/import_export_archive.py 'garmin dump' --export-set-index export-set-index.json --ingest-url http://127.0.0.1:5180/ingest
```

That real ExportImport belongs to the ticket's **Local rehearsal** section and
waits for its home-machine prerequisites. No real archive is needed to build
or verify this local environment.

The sync and importer permit HTTP only to the literal address `127.0.0.1`
for this local environment; remote ingest endpoints still require HTTPS.
Ingest redirects are rejected so a bearer token stays on its intended endpoint.

### Stop, restart and reset

Stop a host API with **Shift+F5** or **Ctrl+C**, then stop the containers:

```powershell
docker compose --env-file .local/compose.env --profile api down
```

This removes the containers and network and keeps the SQL volume. Run the
start command again to reuse the stored data. To switch from the container to
Visual Studio, run `docker compose --env-file .local/compose.env stop api`
first, then start the host API.

To erase **all local Coach data**, stop the host API, remove this Compose
project's volume, then start again:

```powershell
docker compose --env-file .local/compose.env --profile api down --volumes
.\infra\local.ps1
```

The next API startup recreates an empty schema. This affects only the local
Compose project, never Azure SQL. It keeps the generated password and the
saved WorkOS and Garmin sign-ins. To remove the API's local settings too, run
`dotnet user-secrets clear --project src/OakShore.Coach.Api`; the next setup
recreates them. Do not delete `.local/compose.env` while retaining its SQL
volume: SQL Server keeps its original password in that volume.

## Set up sign-in

The selected sign-in service is [WorkOS AuthKit](https://workos.com/docs/authkit/mcp).
It provides the login page and issues access tokens for the Coach MCP endpoint.
The Coach API validates each token's signature, issuer, and audience before it
reads or changes an AthleteProfile. No WorkOS API key is needed in the API.

1. Create a WorkOS account at <https://dashboard.workos.com> and select the
   **Staging** environment. Keep passwords, API keys, and billing details out
   of this repository and chat.
2. In the WorkOS dashboard, open **Connect → Configuration**. Enable **Client ID
   Metadata Document** and **Dynamic Client Registration**. The second setting
   supports MCP clients that do not yet use client metadata documents.
3. The Coach MCP URL is
   `https://oakshore-coach-api.yellowpond-6d7fb869.northeurope.azurecontainerapps.io/mcp`.
   It is registered in WorkOS Staging as the default **Resource Indicator**.
   The URL must exactly
   match `Authentication__Audience` in the deployed app. WorkOS puts that URL
   in the access token's `aud` claim.
4. Use `https://proficient-steam-61-staging.authkit.app` as
   `AuthenticationAuthority` for Staging deployment. Its
   `/.well-known/openid-configuration` document must return the same `issuer`
   and a working `jwks_uri`. The domain is public configuration, not a secret.
5. Sign in once through WorkOS, then open **Authentication → Features →
   Sign-up → Manage** and disable sign-up in Staging so that this personal
   project does not accept new users. Preserve the client registrations in
   **Connect** across app redeployments; deleting one breaks that client's
   existing connection.

[WorkOS staging is free](https://workos.com/docs/authkit/environments).
Production requires billing details, although AuthKit is free below its
published monthly active user allowance. A custom WorkOS domain is a paid
option and is unnecessary here. Verify these terms before switching to
Production. Staging is for setup and testing, not permanent live use.

## Connect ChatGPT

### Create a Macrocycle

Connect Coach using the setup below. In an eligible ChatGPT workspace, open
**Plugins → Skills → Add → Upload from your computer** and upload an archive
of [the `create-macrocycle` Skill folder](docs/skills/create-macrocycle/).
Run this command from the repository root in PowerShell.

```powershell
Compress-Archive -Path docs/skills/create-macrocycle -DestinationPath "$env:TEMP/create-macrocycle.zip" -Force
```

In a new ChatGPT chat with Coach selected, ask “Use create-macrocycle to
interview me for a new Macrocycle.” The interview ends with a complete
suggestion to approve or reject. See the [ChatGPT Skills guide](https://help.openai.com/en/articles/20001066-skills-in-chatgpt)
and the [worked example](docs/example-session.md#1-initial-creation-through-the-chatgpt-skill).

### Prescribe a week

Package the [prescribe-week Skill](docs/skills/prescribe-week/) and upload it
using the same Skills menu. Run this command from the repository root.

```powershell
Compress-Archive -Path docs/skills/prescribe-week -DestinationPath "$env:TEMP/prescribe-week.zip" -Force
```

In a ChatGPT chat with Coach selected, ask “Use prescribe-week to prescribe
my week.” To revise an existing Microcycle, ask “Use prescribe-week to revise
the rest of this week. I only have Thursday and Sunday evenings free.”

### Set up Coach

Use the athlete's ChatGPT account on desktop. In **Settings → Security and login**,
enable **Developer mode**. Open **ChatGPT Plugins**, add a connection named
**Coach**, and enter
`https://oakshore-coach-api.yellowpond-6d7fb869.northeurope.azurecontainerapps.io/mcp`
as its server URL. ChatGPT's [MCP setup guide](https://developers.openai.com/plugins/build/app-quickstart)
describes this flow. The connector should expose the ten tools listed in
the [user guide](docs/user-guide.md#mcp-tools).

The WorkOS Staging issuer advertises Client ID Metadata Document support,
Dynamic Client Registration, and PKCE `S256`. Its OAuth metadata does not
advertise issuer identification, so current
[OpenAI authentication guidance](https://developers.openai.com/plugins/build/auth)
calls for a callback-specific redirect URI. If a future connection setup asks
for a redirect URI, use the one shown for that connection; do not substitute
the stable callback URL from older instructions. If the connection uses
Dynamic Client Registration, preserve its registered client and credentials
in WorkOS across Coach redeployments. Deleting that registration breaks the
existing ChatGPT connection.

The athlete's ChatGPT management page shows OAuth but does not expose which
registration method or callback it used. No callback URI was entered manually
while connecting Coach on 2026-09-27. Record those details from ChatGPT or
WorkOS if either later makes them available; do not infer them from a working
sign-in.

After linking through WorkOS, verify the connection in a desktop conversation:

1. Ask "What body weight do you have saved, and when was it last synced?" The
   answer should come from `get_athlete_profile` and include `lastSyncedAt`.
   Reading should not require per-call approval.
2. Tell ChatGPT a body weight that the athlete actually wants saved. Check that
   it calls `update_athlete_profile`, confirms the saved value in words, and
   returns a freshness timestamp. Read again in a later turn.
3. Start a new conversation and read again. Confirm that WorkOS does not ask for
   another sign-in. Open ChatGPT on the athlete's phone, select the same
   connection, and repeat the read there. Record the date, client surface,
   observed value and freshness, and any sign-in or approval prompt in
   [ticket 03](.scratch/02-athlete-profile-vertical-slice/issues/03-connect-chatgpt-and-claude.md).

The app scales to zero, so the first request after an idle period may take over
a minute. If the first attempt times out, retry after the revision is healthy
and record both attempts; a successful retry alone does not prove ChatGPT's
cold-start behavior is acceptable. Refresh the ChatGPT connection after any
change to its tools or metadata.

If Coach is selectable in ChatGPT but its details say no tools are available,
open Coach's connected account and choose **Reconnect**. Check that both
profile tools appear before testing a conversation.

## Deploy the body-weight slice

[Ticket 02](.scratch/02-athlete-profile-vertical-slice/issues/02-provision-and-deploy.md)
uses the two Bicep templates and PowerShell scripts in [`infra/`](infra/).
The target subscription needs permission to create resource groups, managed
identities, Azure SQL, and Container Apps, and to set a Microsoft Entra
administrator on the SQL server. Use Azure CLI, Bicep CLI, Docker with Linux
containers, and Windows PowerShell. The database grant uses a short-lived SQL
access token from the Azure CLI sign-in.

The chosen low-cost network design uses the SQL public endpoint and the Azure
services firewall rule. [Its reachability and cost trade-off](docs/hosting-cost-decision.md)
is explicit: the firewall accepts network attempts from other Azure
subscriptions, while Entra-only authentication limits database access to the
app identity and the server administrator. No private endpoint or customer VNet
is provisioned. The SQL database requests the free offer with `AutoPause` at
its monthly limit, and deployment stops if Azure does not report those settings.
Check the target subscription's free-offer eligibility and usage before running
the deployment; the templates do not create a paid database as a fallback.

Create a GitHub **personal access token (classic)** at
[Settings → Developer settings → Personal access tokens → Tokens (classic)](https://github.com/settings/tokens/new?scopes=write:packages).
Give it a descriptive name and an expiration date, select `write:packages`
(which also permits package downloads), and generate it. GitHub may select the
broader `repo` scope automatically; remove it if it is not needed for your
package. If the package belongs to an organization that requires SSO, authorize
the token for that organization. Copy the token once into the current PowerShell
process. It publishes the image and is supplied to Container Apps as a secret
for private GHCR pulls. Do not commit or paste it into command history:

```powershell
$secret = Read-Host 'GHCR token' -AsSecureString
$env:COACH_GHCR_TOKEN = [System.Net.NetworkCredential]::new('', $secret).Password
.\infra\publish-image.ps1 -GitHubUsername 'your-github-user'
```

Use the printed image digest and the same GitHub username. This project's
WorkOS Staging issuer is `https://proficient-steam-61-staging.authkit.app`;
its default OAuth resource is the app's `/mcp` URL:

```powershell
az login --scope https://management.core.windows.net//.default
.\infra\deploy.ps1 -AuthenticationAuthority 'https://proficient-steam-61-staging.authkit.app' `
  -Image 'ghcr.io/<github-user>/oakshore-coach-api@sha256:<digest>' `
  -RegistryUsername '<github-user>'
```

The GitHub token is needed before image publication. The Azure foundation was
deployed on 2026-09-23: the `coach` SQL database reports `useFreeLimit: true`
and `freeLimitExhaustionBehavior: AutoPause`; the Container Apps environment
and managed identity exist. The app identity has been granted database access.
The published image is deployed at
`https://oakshore-coach-api.yellowpond-6d7fb869.northeurope.azurecontainerapps.io`.
The health endpoint and OAuth metadata respond, and protected routes reject
unauthenticated requests. A WorkOS user token passed authenticated ingest,
MCP update, and MCP read checks. The 80.1 kg sample and its sync timestamp
survived a deployment with a new image digest.
Azure later reported the active revision at zero replicas; the next
authenticated read cold-started it and returned the same profile.

The script uses a separate resource group and a Container Apps environment in
North Europe by default. SQL uses West Europe because this subscription could
not create a new SQL server in North Europe on 2026-09-23. Traffic between the
app and SQL can incur cross-region transfer charges. The script
deploys the foundation, checks SQL's free offer and Entra-only authentication,
temporarily allows the deploying computer's IP to grant the app identity
database access, removes that firewall rule, and deploys the app. Its SQL
grant is repeatable. The app applies its idempotent schema migration on
startup. Re-running deployment with a new image digest updates the app without
replacing the database.

For the authenticated smoke check, set a valid bearer token for the deployed
audience in `COACH_ACCESS_TOKEN`. Choose body-weight values that are safe to
store for that token's athlete; the write check changes the actual profile:

```powershell
$secret = Read-Host 'Access token' -AsSecureString
$env:COACH_ACCESS_TOKEN = [System.Net.NetworkCredential]::new('', $secret).Password
.\infra\smoke.ps1 -AppUrl 'https://<app-host>' -WriteWeightKg 80.0 -ExpectedWeightKg 80.1
```

After a redeployment, run the smoke script with `-ExpectedWeightKg 80.1` and
omit `-WriteWeightKg`; it reads the saved profile without changing it. WorkOS
access tokens expire quickly, so use a fresh token for each smoke run.

The check requires 401 responses without a token, then verifies authenticated
ingest, MCP update, MCP read, and freshness. After publishing and deploying a
new image digest, run `smoke.ps1` again with `-ExpectedWeightKg` and no
`-WriteWeightKg` to verify stored data survived redeployment. Azure
Container Apps' replica metrics and a request after a quiet period provide
the scale-to-zero and cold-start evidence. Clear the two process variables
when finished.
With zero minimum replicas, an idle app can take more than 60 seconds to answer
its first request; retry after Azure reports a healthy running replica.

## Ingest version 1

Send an access token for the same audience and issuer as MCP:

```http
POST /ingest
Authorization: Bearer <access-token>
Content-Type: application/json

{"version":1,"athleteProfiles":[{"bodyWeightKg":82.5,"availableEquipment":["Full gym","Stationary bike"],"intendedTrainingFrequencyPerWeek":3,"intendedTrainingDurationMinutes":60,"lastingLimitations":["Weak ankles"],"goals":[{"description":"Play 7-a-side football"},{"description":"Improve VO2max"}],"goalsTargetDate":"2099-04-01"}]}
```

`sub` determines `UserId`; neither endpoint accepts a caller-selected athlete.
The subject must be nonblank, at most 255 characters, and have no surrounding
whitespace. Database comparisons are case-sensitive. Unexpected ingest fields,
including supplied `userId` fields, are rejected.

Contract rules:

- Body weight is positive kilograms, with at most one decimal place. Values
  must fit `decimal(18,1)` (less than 10^17 kg); there is no medical range rule.
- `availableEquipment` and `lastingLimitations` are free-text lists with at most
  50 entries. Each entry has 1–200 nonblank characters and no surrounding
  whitespace. An empty list clears that list. Lasting limitations are stable
  facts; temporary Constraints are separate.
- `intendedTrainingFrequencyPerWeek` is an integer from 1 to 21 times per week.
  `intendedTrainingDurationMinutes` is an integer from 1 to 1440 minutes.
- `goals` is an ordered list, highest priority first, with at most 20 distinct
  descriptions of 1–500 nonblank characters without surrounding whitespace.
  Duplicate descriptions are rejected without regard to case. An empty list
  clears all Goals and their shared date.
- `goalsTargetDate` is one shared ISO `YYYY-MM-DD` date, today or later in UTC
  when saved. It is the intended end date of the future Macrocycle; individual
  Goals have no dates. Existing version 1 ingest payloads with a single `goal`
  object remain accepted and become the first Goal plus the shared date. A
  payload cannot supply both `goal` and `goals` or `goalsTargetDate`.
- `constraint` appends one temporary Constraint per change. Its `description`
  has 1–500 nonblank characters without surrounding whitespace. `validFrom`
  and `validUntil` are UTC timestamps ending in `Z`, such as
  `2030-04-10T00:00:00Z`. Fractional seconds up to seven digits are accepted.
  The period is `[validFrom, validUntil)`: the start applies, the end does not.
  Both timestamps are required and the start must precede the end. Past and
  future periods can be saved. Profile reads include only Constraints active
  at the server's current UTC time; stored Constraints are not deleted at expiry.
- Every supplied stable fact replaces its saved value. Constraints append.
  Omitted facts and existing Constraints remain unchanged.
  An initial update may create a profile without body weight. A null field
  behaves like an omitted field; use an empty array to clear a list.
- A batch has 1–100 changes for the authenticated athlete. All changes validate
  before writing. Changes apply in list order in one transaction. Unsupported
  versions and invalid batches leave all facts and freshness unchanged.
- `lastSyncedAt` is the server's UTC acceptance time for the saved batch.
  An empty store returns a null `profile` and `lastSyncedAt`. Profile reads
  carry active Constraints and keep the stored freshness even as time changes.
  An update response also includes `savedConstraints`, including future ones,
  so the agent can confirm what was stored immediately.
- MCP success responses have `structuredContent` and an empty `content` array.
  Update returns the saved facts. Validation errors report no data freshness;
  protocol/binding errors use the SDK's error format.

The update tool sends its batch over HTTP to `/ingest`, forwarding the current
bearer token. The target URL comes from configuration, never the incoming Host
header; redirects are disabled. A boundary test denies ingest authorization
and verifies that the tool cannot persist a value through another route.

## Ingest version 2 and manual Activity sync

Version 2 adds an inclusive `activityRange` and an `activities` array. The array
may be empty when Garmin reports no Activities. `athleteProfiles` is optional;
when present, profile changes and Activities commit in one transaction. Version 1
retains its existing contract.

```json
{"version":2,"activityRange":{"fromDate":"2026-09-21","toDate":"2026-09-22"},"activities":[{"activityId":24444892080,"activityName":"Sunday strength","startTimeUtc":"2026-09-21T14:34:01Z","typeKey":"strength_training","durationSeconds":2820.37890625,"distanceMeters":0,"totalSets":14,"activeSets":14,"totalReps":82}]}
```

Activity IDs must be positive and distinct within a batch; timestamps must be
UTC with `Z`. Duration and distance are in seconds and metres, and strength
totals are nonnegative. Invalid input leaves all collections unchanged. The
optional `activityName` carries Garmin's Activity name (up to 500 characters);
omitting it from a later batch preserves the stored name. `typeKey` identifies
the Activity type, such as running, indoor cycling, or strength training. The
store identifies a version 2 batch by its validated content: reposting the same
batch preserves records and sync times. The `get_sync_status` read-only MCP tool
returns a count and `lastSyncedAt` for each collection, plus the most recent
Activity summary, including its name and type. A null time means no
successful sync; a zero count with a time means a successful empty ActivityRange.

An Activity may carry its ExerciseSets:

```json
{"activityId":24444892080,"startTimeUtc":"2026-09-21T14:34:01Z","typeKey":"strength_training","durationSeconds":2820.4,"exerciseSets":[{"setType":"ACTIVE","repetitions":8,"weightKg":75.0,"bodyweight":false,"exercise":{"category":"BENCH_PRESS","name":null},"candidateCount":3,"topProbability":99.609375,"startTimeUtc":"2026-09-21T14:41:27.0Z","durationSeconds":62.711,"wktStepIndex":4}]}
```

ExerciseSet contract rules:

- The canonical weight unit is kilograms: `weightKg` is nonnegative, below
  1000000, with at most four decimal places. The sync converts Garmin's grams before posting, so
  grams never reach the store, and the export's FIT path converts to the same
  unit at the same boundary.
- A bodyweight working set states `bodyweight: true` and omits `weightKg`.
  `weightKg: 0` is a set performed with no external load, and neither field at
  all means no load was recorded. The three are stored distinctly and never
  collapsed.
- `exercise` is the movement's `category` (required, 1–100 characters) with an
  optional `name`; a category with a null name, such as the flat bench press,
  is a complete Exercise. `candidateCount` (0–999) and `topProbability` (0–100)
  describe Garmin's classification of the movement.
- `setType` is Garmin's value, `ACTIVE` or `REST`, 1–50 nonblank characters.
  An `ACTIVE` set with zero repetitions is a CancelledExerciseSet: stored,
  identifiable in responses, and excluded from volume and per-set averages.
- `repetitions` (0–99999), `startTimeUtc`, `durationSeconds` and `wktStepIndex`
  (0–99999) are optional. At most 1000 ExerciseSets per Activity; list entries
  cannot be null. An invalid ExerciseSet rejects the whole batch.
- `source` is the ExerciseSetSource, `GARMIN_API` or `EXPORT_FIT`, and says which
  delivery the row was read from. Omitting it states `GARMIN_API`, so every batch
  the sync posts is unchanged. It matters because FIT cannot state a bodyweight
  load and carries no classification probability
  ([ADR 0016](docs/adr/0016-fit-cannot-state-a-bodyweight-load.md)); any other
  value is rejected.
- `EXPORT_FIT` arrives in a backfill only. Export data reaches the store as a
  Backfill, which leaves a stored Activity's sets alone
  ([ADR 0014](docs/adr/0014-export-data-is-backfill-only.md)); outside one it
  would overwrite the API's reading of the same sets, so the batch is rejected.
- Omitting `exerciseSets` from a later batch preserves the stored sets, the way
  an omitted `activityName` preserves the name; an empty array clears them.
- `get_sync_status` reports an `ExerciseSet` collection and, when the most
  recent Activity has stored sets, `latestActivityStrengthDetail`: the rows in
  recorded order plus `workingExerciseSets`, `cancelledExerciseSets`,
  `volumeKg`, and `averageRepetitions`, the figures excluding
  CancelledExerciseSets and counting no stated kilograms for bodyweight sets.

A Cardio Activity may carry its time in each HeartRateZone, and the batch then
carries the SportProfiles those zones are measured against:

```json
{"version":2,"activityRange":{"fromDate":"2026-09-17","toDate":"2026-09-17"},"sportProfiles":[{"name":"DEFAULT","trainingMethod":"HR_RESERVE","restingHeartRateBpm":51,"maxHeartRateBpm":180,"lactateThresholdHeartRateBpm":null,"heartRateZones":[{"zoneNumber":1,"lowBoundaryBpm":116},{"zoneNumber":2,"lowBoundaryBpm":128}]}],"activities":[{"activityId":24399329227,"startTimeUtc":"2026-09-17T17:19:25Z","typeKey":"running","durationSeconds":2300.68994140625,"timeInHeartRateZones":[{"zoneNumber":1,"seconds":591.39},{"zoneNumber":2,"seconds":378.007}]}]}
```

Time in zones contract rules:

- `timeInHeartRateZones` holds at most 20 entries, each a distinct `zoneNumber`
  (1–20) with finite `seconds` from 0 to 1000000000. An absent zone is unknown,
  never zero seconds, and the seconds need not sum to the Activity's duration.
- An Activity carrying time in zones requires `sportProfiles` in the same batch.
  It holds at most 20 profiles with distinct `name`s (1–50 characters), and
  must include `DEFAULT`. Each has 1–20 `heartRateZones` with distinct
  `zoneNumber`s whose `lowBoundaryBpm` (1–300) rises with the zone number.
  `trainingMethod` and the resting, maximum and lactate-threshold heart rates
  (1–300 bpm) are optional.
- An Activity is measured against the override for its sport (`RUNNING`,
  `CYCLING` or `SWIMMING`, matched from its `typeKey`) when the batch carries
  one, and against `DEFAULT` otherwise.
- Boundaries that differ from a profile's latest stored ones are stored
  alongside them as a new revision, observed at the batch's acceptance time.
  An Activity keeps the revision it was first stored with time in zones
  against: re-sending it after the boundaries change updates its seconds but
  not its boundaries. Only a changed `typeKey` moves it to the current revision
  of its new sport's SportProfile.
- Omitting `timeInHeartRateZones` preserves the stored seconds; an empty array
  clears them but keeps the revision for when seconds are sent again.
- Time in zones is accepted for any `typeKey`; the sync sends it for Cardio
  Activities only.
- `get_sync_status` reports a `SportProfile` collection, its time being the last
  batch that delivered boundaries, and, when the most recent Activity has time in
  zones, `latestActivityCardioDetail`: its `sportProfile` with boundaries,
  `sportProfileObservedAt`, and `timeInHeartRateZones`. The seconds are Garmin's,
  measured against the boundaries observed on that date.

Run the manual sync on the home machine after completing the sync's
[Garmin login](#log-in-to-garmin), which saves the token at
`~/.garminconnect/garmin_tokens.json`. An explicit
`--token-dir` overrides `$GARMINTOKENS` and that default. Set an access token
for the same audience as MCP in `COACH_ACCESS_TOKEN`, then:

```powershell
$env:COACH_INGEST_URL = 'https://<app-host>/ingest'
python src/sync/sync_activities.py --from-date 2026-09-21 --to-date 2026-09-22
```

The sync works through the requested dates one day at a time, most recent
first, and posts each day as its own version 4 batch, described under Watermark
runs below. It syncs days the Watermark has already completed, records each
finished day in it, stops at the same `--max-days` ceiling, and refuses a
`--to-date` after today. It enriches each strength Activity with one further
call for its exercise sets, waits at least three seconds between Garmin
requests, and converts weights to kilograms. Cardio Activities, including any unanticipated sport, cost no further
call: their time in zones is read off the Activity list, and the zone
boundaries are fetched at most once per run, only when an Activity carries
time in zones. A 401, 403, or 429
stops it without retrying; network errors and 5xx responses retry up to three
times with backoff. A missing or refused saved Garmin token requires
`.\src\sync\run-sync.ps1 --garmin-login` on the home machine before this command runs.
No automated test contacts Garmin.

## Ingest version 3 and daily wellness

Version 3 is version 2 plus the range's `sleepNights` and `dailySummaries`. Both
lists are required and either may be empty: a version 3 batch states that every
date in its `activityRange` was synced, so a date with neither record is one
Garmin held nothing for, not one never attempted. Version 2 batches carrying
either list are rejected.

```json
{"version":3,"activityRange":{"fromDate":"2026-09-21","toDate":"2026-09-21"},"activities":[],"sleepNights":[{"calendarDate":"2026-09-21","startTimeUtc":"2026-09-20T20:54:00Z","endTimeUtc":"2026-09-21T04:08:00Z","sleepMinutes":434,"deepSleepMinutes":46,"lightSleepMinutes":227,"remSleepMinutes":161,"awakeSleepMinutes":0,"unmeasurableSleepMinutes":0,"garminResponse":{"dailySleepDTO":{"calendarDate":"2026-09-21"}}}],"dailySummaries":[{"calendarDate":"2026-09-21","bodyBattery":{"charged":55,"drained":54,"highest":99,"lowest":37},"stressLevel":{"average":22,"maximum":92,"restSeconds":44100,"lowSeconds":16500,"mediumSeconds":1980,"highSeconds":660},"garminResponse":{"calendarDate":"2026-09-21"}}]}
```

Daily wellness contract rules:

- Each entry's `calendarDate` (`YYYY-MM-DD`) falls within the `activityRange`,
  and names a date at most once per list. Each list holds at most 1000 entries
  and cannot contain null.
- A SleepNight is dated by the morning it ends on. `startTimeUtc` and
  `endTimeUtc` are UTC with `Z`, the end no earlier than the start and within 48
  hours of it. `sleepMinutes` is Garmin's sleep time, which excludes awake time;
  it and the deep, light, REM, awake and unmeasurable stage minutes are optional,
  whole minutes from 0 to 2880. The sync converts Garmin's seconds to minutes
  before posting, so seconds never reach the store.
- A DailySummary carries `bodyBattery` (`highest` and `lowest` from 0 to 100,
  `charged` and `drained` from 0 to 1000) and `stressLevel` (`average` and
  `maximum` from 0 to 100; `restSeconds`, `lowSeconds`, `mediumSeconds` and
  `highSeconds` from 0 to 90000). Every figure is optional.
- `garminResponse` is Garmin's response archived verbatim with every
  array-valued member removed: a JSON object of at most 65536 characters, refused
  if any member at any depth is an array. It is optional, and no tool ever reads
  it ([ADR 0010](docs/adr/0010-wellness-reads-sleep-and-the-daily-summary.md)).
- A re-sent date replaces that record's figures. A batch that leaves a date's
  record out keeps the stored one, and an omitted `garminResponse` keeps the
  archived one.
- `get_sync_status` reports `SleepNight` and `DailySummary` collections — the
  count of dates stored, and the time of the last version 3 or 4 batch — and
  `latestWellnessDay`: the latest date a version 3 or 4 batch reached, with
  `holds` listing which of `SleepNight`, `DailySummary`, `BodyBattery`,
  `StressLevel` and `TrainingLoad` that date has. An empty `holds` is a date
  Garmin held nothing for. No tool returns a wellness figure.

## Ingest version 4 and daily form

Version 4 is version 3 plus the range's `trainingLoads` and the
`vo2maxEstimates` read with them. Both lists are required and either may be
empty: a version 4 batch states that every date in its `activityRange` was
synced for daily form as well as wellness. Version 1 to 3 batches carrying
either list are rejected.

```json
{"version":4,"activityRange":{"fromDate":"2026-09-21","toDate":"2026-09-21"},"activities":[],"sleepNights":[],"dailySummaries":[],"trainingLoads":[{"calendarDate":"2026-09-21","weeklyTrainingLoad":140,"loadTunnelMin":67,"loadTunnelMax":218,"garminResponse":{"mostRecentTrainingStatus":{"latestTrainingStatusData":{"1":{"calendarDate":"2026-09-21","trainingStatus":0}}}}}],"vo2maxEstimates":[{"sport":"generic","calendarDate":"2026-09-02","mlPerKgMin":39.3},{"sport":"cycling","calendarDate":"2026-08-30","mlPerKgMin":32.0}]}
```

Daily form contract rules:

- A TrainingLoad is the systemic axis only: Garmin's `weeklyTrainingLoad`
  against its load tunnel, `loadTunnelMin` to `loadTunnelMax`, as Garmin sent
  them ([ADR 0009](docs/adr/0009-trainingload-has-two-axes.md)). Each figure is
  optional, a whole number from 0 to 100000. Its `calendarDate` falls within
  the `activityRange` and names a date at most once per batch. Nothing is recomputed. A weekly load
  of 0 is stored; a date without a TrainingLoad stores nothing.
- `garminResponse` archives the training status payload as the version 3
  archives do, and is read by no tool. Garmin's `trainingStatus`,
  `loadLevelTrend` and `fitnessTrend` codes live only there until their
  meaning is known.
- A VO2max estimate names its `sport`, `generic` or `cycling`, the
  `calendarDate` Garmin computed it on, and `mlPerKgMin`, greater than 0 and at
  most 100. Its date may precede the `activityRange` but never follow it. One is
  stored per sport and date, so the same estimate read on later days adds
  nothing and a re-sent one replaces its value; a day carrying none stores none,
  never a zero.
- At most 1000 entries per list, none null.
- `get_sync_status` reports `TrainingLoad` (dates stored) and `VO2max`
  (estimates stored) collections, both timed by the last version 4 batch. No
  tool returns a TrainingLoad or VO2max figure; `get_current_form` in build
  step 6 is where they first appear.

## Watermark runs

A run without dates continues from the Watermark, the sync's local record of
completed days:

```powershell
$env:COACH_INGEST_URL = 'https://<app-host>/ingest'
$env:COACH_SYNC_EARLIEST_DATE = '2026-09-01'
python src/sync/sync_activities.py
```

Each pending day is fetched most recent first and posted as its own single-day
version 4 batch: the day's Activities, its SleepNight, its DailySummary, its
TrainingLoad and the VO2max estimates read with it. A day costs four calls, the
Activity list, sleep, the daily summary and training status, plus the
enrichment calls above; BodyBattery and StressLevel are read off the daily
summary, and neither the dedicated body battery and stress endpoints nor HRV
are called ([ADR 0010](docs/adr/0010-wellness-reads-sleep-and-the-daily-summary.md),
[ADR 0011](docs/adr/0011-this-watch-records-no-hrv.md)). Training status
carries both the weekly load against its tunnel and the VO2max estimates, so no
TrainingReadiness, VO2max, load-focus or FTP call is made
([ADR 0012](docs/adr/0012-daily-form-is-one-training-status-call.md)). Sleep and
the summary are addressed by the athlete's display name, read from the social
profile once per run. A day Garmin holds nothing for is posted with empty lists
and completed like any other, so it is never fetched again; so is a day whose
training status Garmin dates earlier, which is the last status it holds rather
than one of that day's own. A privacy-protected summary, a training status
dated after the day requested, a VO2max estimate dated after it, or a training
status from more than one device stops the run instead.
The Watermark records a day once its batch is accepted, so an
interrupted run keeps everything already fetched and the next run continues
where it stopped. The current day is synced but never recorded as completed, so
an evening run picks up that day's session and the next run syncs the day again.
A run processes at most `--max-days` days (default 30, or `COACH_SYNC_MAX_DAYS`),
so a long gap closes over several runs, most recent days first. A first run
reaches back to `--earliest-date` (or `COACH_SYNC_EARLIEST_DATE`), which a run
without dates requires; days before it are left to the export backfill. The
Watermark lives at `~/.coach-sync/watermark.json` (`--watermark-file`, or
`COACH_SYNC_WATERMARK`) and an unreadable file stops the run rather than
resyncing everything. Re-running over an already-synced period re-posts only the
current day's identical batch, which the store treats as the same delivery.

An ingest POST retries network failures and HTTP 5xx up to three attempts, with
one- and two-second backoff. Each attempt waits up to 60 seconds for the hosted
API and obtains a current access token. This lets a cold API recover without
fetching the day's Garmin data again. The same IngestBatch bytes are replayed,
so ingest's idempotence also covers a request accepted before its response timed
out. The Watermark advances only after acceptance. Redirects, authentication
failures, rate limits and other client errors stop the run immediately.

Failure messages identify Garmin reads, Garmin token refresh, the WorkOS token
endpoint or hosted ingest. A WorkOS refresh timeout is not automatically retried:
the issuer may already have rotated the token before its response was lost.

## Failure notifications

A run that gives up sends one email to the athlete through
[ntfy](https://ntfy.sh), from the home machine. Azure sends nothing: it cannot
tell a failed sync from a machine that is switched off
([ADR 0001](docs/adr/0001-sync-runs-at-home.md)). The agent-facing signal is
separate, and is the freshness time every MCP response already carries.

1. Open [ntfy Account](https://ntfy.sh/account), create an account or sign in,
   and add and verify the email address that should receive SyncAlerts. Select
   it as the primary address if the account has more than one.
2. In **Account**, create an access token for the home sync. Record its expiry
   and choose a lifetime covering the intended unattended period.
3. Choose a long, unpredictable topic name. Save the topic and access token as
   **Windows User environment variables** using the settings below, then open
   a new terminal. Keep both values outside this repository.

The sender requests delivery to the authenticated account's verified primary
address with `Email: yes`; no recipient address is stored on the home machine.
Use the existing mail client to read the messages. ntfy documents a free limit
of five emails per day; delivery must be confirmed in the inbox, since an
accepted publish is not proof of receipt.
See [ntfy email delivery](https://docs.ntfy.sh/publish/#e-mail-notifications) and
[access tokens](https://docs.ntfy.sh/publish/#access-tokens).

| Variable | Value |
| --- | --- |
| `COACH_NTFY_TOPIC` | Required ntfy publishing topic. Treat it as a secret: anyone holding an unreserved topic name can read its messages and publish to it |
| `COACH_NTFY_SERVER` | Base URL of the ntfy server, HTTPS only. Defaults to `https://ntfy.sh` |
| `COACH_NTFY_TOKEN` | Required access token for the ntfy account whose verified primary address receives the email. Keep it secret |

Three messages, kept distinct so one is never mistaken for another:

- **"Garmin sync failed"**, at high priority, names what stopped the run and
  when. A 403 bot challenge, a 429 rate limit, a network error or 5xx that
  outlived its three retries, an ingest rejection, or an unusable Garmin payload
  all produce this one.
- **"Garmin sync needs its annual login"**, at urgent priority, says the saved
  token is gone or refused and the roughly annual interactive login is due. It
  names `.\src\sync\run-sync.ps1 --garmin-login`, run from the repository root
  on the home machine, to complete the credential and MFA prompts. It
  is sent when no token file is saved, when the saved token is not
  authenticated, when Garmin rejects its refresh with a 401, and when a 401
  answers a read. A 403 is a bot challenge rather than an expired login
  (spec 03) and never produces this message.
- **"Coach sign-in needs renewing"**, at urgent priority, says the saved WorkOS
  sign-in is spent and `--login` is due. It is sent when no sign-in is saved on
  the machine and when WorkOS answers a refresh with `invalid_grant`. Any other
  answer from the sign-in service is a fault and produces the failure message
  instead. This is a different credential from Garmin's, renewed in a different
  place, so it never borrows the Garmin wording.

A run turned away because another is already going sends nothing and exits zero:
an overlap is the design working, and paging the athlete for it would teach them
to ignore the one message that matters.

A transient failure that succeeds on retry sends nothing, because the run did
not give up. Both messages are also written to stderr, so a run on a machine
whose notification settings are missing or unusable still records why it
stopped. Such a run warns at startup and syncs as normal rather than refusing to
start: training data is worth more than a message the run may never need to
send. A notification that cannot
be delivered never masks the failure that caused it: the run still exits
non-zero with the original error.

The topic and account token stay in the home machine's private configuration.
They are never written to this repository or printed. Delivery errors replace
them with `<topic>` and `<token>` before reporting them, because provider
responses can quote the request URL or authorization header. The server must
be HTTPS for the same reason.

Every case above is asserted at the Python seam against a fake sender, so no
automated test sends a real message or contacts a notification service.

## Home-machine setup

Follow this order on the home machine that will also run the ExportImport:

1. [Install Python and the sync requirements](#log-in-to-garmin). Install the
   [deployment prerequisites](#deploy-the-body-weight-slice) on this machine too.
2. [Choose the earliest sync date](#watermark-runs) to meet or overlap the end
   of the ExportArchive used in ticket 11.
3. [Log in to Garmin](#log-in-to-garmin) on this machine. Create its token here;
   remove any copy on another machine rather than transferring it.
4. [Register the WorkOS OAuth client](#sign-in-once-so-a-run-needs-nobody),
   using a public client with PKCE and the loopback redirect.
5. [Run `--login`](#sign-in-once-so-a-run-needs-nobody) to save this machine's
   SyncSignIn. Use the same athlete identity as the connected chat client.
6. [Set the required user environment variables](#sign-in-once-so-a-run-needs-nobody):
   `COACH_INGEST_URL`, `COACH_SYNC_EARLIEST_DATE`, `COACH_INGEST_AUTHORITY` and
   `COACH_INGEST_CLIENT_ID`. Open a new terminal after changing user variables.
7. [Publish and deploy](#deploy-the-body-weight-slice) from a clean checkout
   of pushed `main`. Compare the active revision's image digest with the
   published digest and run the read-only smoke check before the first hosted sync.
8. [Run a manual sync](#run-it-by-hand) using the saved SyncSignIn, with no
   `COACH_ACCESS_TOKEN` override.
9. [Read `get_sync_status`](#confirm-the-last-successful-run-from-a-chat-client)
   and record the run's dates, result, counts and sync times in
   [ticket 12.1](.scratch/03-garmin-sync/issues/12.1-home-machine-setup-before-export-import.md).
   Record the deployed commit and image digest there too; keep secrets out of the comment.
10. Continue with [ticket 11's rehearsal and ExportImport](.scratch/03-garmin-sync/issues/11-export-import-rehearsal-and-production-run.md),
    completing the production ExportImport before registering unattended runs.
11. [Configure email notifications](#failure-notifications), including the
    required ntfy account token, and confirm a test email arrives.
12. [Register the daily task](#register-the-daily-task). After its first scheduled
    run, [read SyncStatus from a chat client](#confirm-the-last-successful-run-from-a-chat-client)
    and record the task result and freshness in
    [ticket 12.2](.scratch/03-garmin-sync/issues/12.2-unattended-sync-after-export-import.md).
13. [Observe missed-start recovery](#register-the-daily-task) and a week of nightly
    runs, using [SyncStatus](#confirm-the-last-successful-run-from-a-chat-client)
    to record catch-up, failures, emails and the Watermark's position in ticket 12.2.

Publication can use a separate clean checkout of pushed `main` while the home
sync's setup changes remain uncommitted. Check that the hosted API's build
inputs match that source; the sync continues running from the home machine's
working checkout.

## Scheduled and manual runs

The sync runs itself each evening on the home machine, catches up on its own
after the machine has been off, and can be triggered by hand straight after an
Activity.

### Log in to Garmin

Install Python 3.12 or later on the home machine, then install the sync's
requirements and log in from the repository root:

```powershell
python -m pip install -r src/sync/requirements.txt
.\src\sync\run-sync.ps1 --garmin-login
```

Enter the Garmin email, password and MFA code when prompted. The password is
hidden and is not saved. The command saves Garmin's token at
`~/.garminconnect/garmin_tokens.json` (`%USERPROFILE%\.garminconnect\garmin_tokens.json`
on Windows), then exits without fetching training data or posting to ingest.
It needs no WorkOS or ingest settings. Later syncs load that token without
prompting. Run the same command when Garmin requires its roughly annual login.

The sync pins `garminconnect` 0.3.20, whose
[mobile-login fix](https://github.com/cyberjunky/python-garminconnect/pull/479)
loads the sign-in page before sending credentials. An older client can receive
429 responses because its login flow is rejected, even without a rate limit.
Login stops at the first 401, 403, 427 or 429 response. Check the client before
repeating a blocked login; these responses do not establish an IP-wide block.

`--token-dir <directory>` overrides `GARMINTOKENS`, which overrides
`~/.garminconnect`, for both login and sync. Use the same location for both.
The token stays on this machine; moving the sync means logging in on the new
home machine ([ADR 0006](docs/adr/0006-garmin-token-file-location.md)).

This is separate from the WorkOS `--login` below. Both commands take the
SyncSlot; if another run holds it, login exits non-zero before prompting.
Wait for that run to finish, then run the login command again. The two login
flags cannot be used together.

### Sign in once, so a run needs nobody

An access token for the ingest audience lasts minutes, so one obtained by hand
cannot drive a scheduled run and would expire part-way through a long catch-up.
The athlete signs in through WorkOS once per machine; the rotating refresh token
that produces lets every later run issue its own access tokens.

Register the sync as a **Public OAuth application** in WorkOS Staging first,
following the [OAuth application guide](https://workos.com/docs/authkit/connect/oauth#public-applications).
Use the authorization code grant with PKCE, offline access, and the loopback
redirect `http://127.0.0.1:8765/callback`. This sync sends no client secret.
Then:

```powershell
$env:COACH_INGEST_AUTHORITY = 'https://proficient-steam-61-staging.authkit.app'
$env:COACH_INGEST_CLIENT_ID = '<the sync client id>'
python src/sync/sync_activities.py --login
```

That opens the WorkOS sign-in page, catches the redirect on the loopback
address, and saves the refresh token to `~/.coach-sync/workos_tokens.json`
(`--sign-in-file`, or `COACH_SYNC_SIGNIN`). Nothing else is stored. The file is
a credential and lives in the user profile for the reasons in
[ADR 0006](docs/adr/0006-garmin-token-file-location.md): outside the working
tree, protected by the Windows account, never in this repository.

| Variable | Value |
| --- | --- |
| `COACH_INGEST_AUTHORITY` | The WorkOS issuer that signs ingest access tokens. Public configuration, not a secret |
| `COACH_INGEST_CLIENT_ID` | The OAuth client the sync signs in as. Public |
| `COACH_INGEST_RESOURCE` | Resource indicator, only when the issuer's default is not the ingest audience. Optional |
| `COACH_INGEST_REDIRECT_PORT` | Loopback port the sign-in redirect returns to. Defaults to `8765`; must match the registered redirect URI |
| `COACH_SYNC_SIGNIN` | Where the saved sign-in is kept. Defaults to `~/.coach-sync/workos_tokens.json` |

A run without dates also requires `COACH_SYNC_EARLIEST_DATE` (see
[Watermark runs](#watermark-runs)) and `COACH_INGEST_URL`. Both must be set as
user environment variables before the task is registered: without them a
scheduled run exits 2 having fetched nothing, and nobody is there to see why.

Each run exchanges the saved refresh token for an access token and asks for a
new one whenever the current one is within a minute of expiring, so a catch-up
of many days is not cut short by a token's lifetime. WorkOS retires a refresh
token as it is used, so the replacement is written back before the access token
is handed out; losing it would cost an interactive sign-in. Setting
`COACH_ACCESS_TOKEN` overrides all of this with one static token, which is the
escape hatch for a one-off manual run, never for a scheduled one.

### Register the daily task

```powershell
.\src\sync\register-scheduled-task.ps1
```

That registers a task named **Coach Garmin sync** which runs
[run-sync.ps1](src/sync/run-sync.ps1) daily at 21:30. Pass `-At 22:15` for a
different time, `-TaskName` for a different name, or `-Unregister` to remove it.
Running the script again replaces the task, so it is safe to re-run after
changing the time or moving the repository.

The task is registered with **start as soon as possible after a missed start**,
which is what makes an evening schedule survive a machine that is off: a day
missed while the machine was down runs when it next comes up, rather than
waiting for the athlete. Windows coalesces several missed occurrences into one
run, so a fortnight away produces a single catch-up rather than fourteen. The
sync does not depend on that — its Watermark and per-run ceiling make the number
of runs irrelevant — but it is why a long absence cannot produce a burst of
traffic.

The task is registered with no restart-on-failure. A run that aborts on a 401,
403 or 429 exits non-zero, and restarting it would contact Garmin again inside
the block it was told to back off from, which is what the circuit breaker exists
to prevent ([ADR 0005](docs/adr/0005-bounded-resumable-sync.md)). A failed run
waits for tomorrow, and the Watermark means it loses nothing by waiting.

The task runs as the current user, interactive, with no stored password. It
therefore inherits that user's environment variables and reaches the saved
sign-in and the Garmin token in the user profile. Set the `COACH_*` variables
above as **user** environment variables so a scheduled run sees them; no secret
is written into the task definition, which is readable on the machine.

### Run it by hand

The scheduler and the athlete use the same entry point, so a manual run cannot
differ from a scheduled one in some way nobody notices until a scheduled run
fails:

```powershell
.\src\sync\run-sync.ps1
```

A run with no arguments is driven by the Watermark and is bounded, so it is safe
at any time of day: with nothing new to fetch it posts nothing and changes
nothing. Arguments are passed through, so `.\src\sync\run-sync.ps1 --from-date
2026-10-01 --to-date 2026-10-07` re-syncs an explicit range. The scheduled task
can also be started on demand with
`Start-ScheduledTask -TaskName 'Coach Garmin sync'`.

### Two runs at once

A manual run straight after an Activity can land on top of the evening
catch-up.
Both write the same Watermark and post the same days, so only one may proceed:
the second takes no work, says so on stderr and exits zero, leaving the
Watermark and the store untouched. The run already going covers the same days.

The slot is an operating-system lock on `~/.coach-sync/sync.lock` (`--slot-file`,
or `COACH_SYNC_SLOT`) rather than a flag written into a file: the system drops it
when the process ends, however it ends, so a run killed part-way cannot lock the
machine out until a reboot. The scheduled task is registered with
`-MultipleInstances IgnoreNew` as well, so the scheduler does not start a second
copy of its own either. `--login` and `--garmin-login` take the slot too: each
writes a token file a running sync may refresh, so an overlapping login is
refused before it prompts or writes.

### Confirm the last successful run from a chat client

Ask the connected chat client "when was my training data last synced?". The
`get_sync_status` tool answers with the last sync time and what the store holds,
and every other response carries its own freshness time
([ADR 0002](docs/adr/0002-own-datastore-is-the-system-of-record.md)), so the
agent can qualify an answer rather than reasoning confidently over a gap. That
is the agent-facing signal; the email is the athlete-facing one.

On the machine itself, `Get-ScheduledTaskInfo -TaskName 'Coach Garmin sync'`
reports the last run time and its result, and the run prints how many days it
synced and how many remain.

## Export archive backfill

Years of history come from Garmin's own data export, the ExportArchive, rather
than from the API: it costs no Garmin calls at all, so it carries no blocking risk
([ADR 0005](docs/adr/0005-bounded-resumable-sync.md)). The sync's
`COACH_SYNC_EARLIEST_DATE` then only needs to reach back to where the export ends.

### Request the export

Sign in at [account.garmin.com](https://account.garmin.com), open **Data
Management → Export Your Data**, and choose **Request Data Export**. Garmin emails
a download link, usually within two days though it allows itself up to thirty. The
download is one zip. Keep it, or the folder you unpack it to, outside this working
tree; a folder named `garmin dump/` at the repository root is gitignored for this.
The export is the athlete's own health data and is never committed. Only a
trimmed, anonymised sample of it is, under
[tests/python/fixtures/garmin-export](tests/python/fixtures/garmin-export/README.md).

### Read the archive's per-set detail

The export carries per-ExerciseSet detail only in the raw FIT files inside its
nested `UploadedFiles_*.zip` archives — thousands of them, of which only a few
hundred are Activities. `OakShore.Coach.ExportFit` reads them with Garmin's
official .NET FIT SDK and writes an ExportSetIndex: the sets of each strength
Activity, keyed by the Activity's start time, which is the only thing linking a
FIT file to an Activity ([ADR 0015](docs/adr/0015-export-fit-files-join-activities-by-start-time.md)).

```powershell
dotnet run --project src/OakShore.Coach.ExportFit -- "$HOME\Downloads\<the export>.zip" export-set-index.json
```

It reads nothing but the archive, writes nothing but that file, and opens no
database. A file whose `file_id` says it is not an Activity — a weight scale's,
a device's, a day of monitoring — is skipped, as is one that fails to decode, so
an archive the download truncated still yields what it holds. A start time two
Activity FIT files state is left out of the index altogether rather than letting
one of them win, the same way the importer leaves a shared start minute
unmatched. A `set` message whose `set_type` FIT leaves unstated — its only value
besides Active and Rest, and one the real export's 4629 sets never carry — is
left out, because a set with no stated type cannot become an ExerciseSet without
inventing one.

Weight arrives as a count of sixteenths of a kilogram and duration as a count of
milliseconds, so both land exactly on the kilograms and seconds the contract
names and match the figures the API reports for the same set. What FIT does not
carry is left unstated rather than invented
([ADR 0016](docs/adr/0016-fit-cannot-state-a-bodyweight-load.md)).

### Run an ExportImport

An ExportImport is one run of the importer over the archive, started by hand;
nothing schedules it. It uses the same settings and the same saved sign-in as the sync (see
[Sign in once](#sign-in-once-so-a-run-needs-nobody)), so a machine that already
runs the sync needs nothing new:

```powershell
$env:COACH_INGEST_URL = 'https://<app-host>/ingest'
python src/sync/import_export_archive.py "$HOME\Downloads\<the export>.zip" --export-set-index export-set-index.json
```

The archive supplies Activity summaries with or without `--export-set-index`.
With the index, ExerciseSets travel with their Activity in the same Backfill.
On an existing Activity, ingest fills unknown summary fields and preserves its
ExerciseSets.

Point it at the zip as downloaded or at the folder it was unpacked to; both import
alike. It never imports or constructs the Garmin client and makes no call to
Garmin, only to ingest. It takes the SyncSlot, because the saved sign-in it
shares with the sync rotates on use: while a sync is running the import stops at
once, and can simply be run again afterwards.

What it reads, from wherever in the archive the files lie, nested zips included,
reading every date-chunked file of each kind:

| Files | Becomes |
| --- | --- |
| `*summarizedActivities*.json` | Activities with base fields, summary measurements, interval evidence and SelfEvaluation ratings |
| `*sleepData*.json` | SleepNights |
| `UDSFile*.json` | DailySummaries, with BodyBattery and StressLevel |
| `*.fit`, through the ExportSetIndex | the ExerciseSets of the strength Activities among them |

The export counts milliseconds, centimetres and epoch milliseconds where the API
counts seconds, metres and GMT text, and names its sleep and stress fields
differently. Each record is translated into the API's names and units and built
by the sync's own code, so an Activity or day synced both ways posts the same
values. It is posted as version 3 Backfill batches, marked `"backfill": true`, one
per calendar month that holds a record, oldest first. What the importer posts for
the fixture archive is committed as
[ingest-batches.json](tests/python/fixtures/garmin-export/ingest-batches.json), and
both runtimes' tests hold it to that.

Not imported: time in zones, because the export's zone seconds are split
differently from the Activity list's; and TrainingLoad and VO2max.

Where the export and the sync meet, ingest decides
([ADR 0014](docs/adr/0014-export-data-is-backfill-only.md)):

- A Backfill inserts missing Activities, SleepNights and DailySummaries. On an
  existing Activity it fills unknown summary measurements and ratings while
  preserving base fields, ExerciseSets and time in HeartRateZones. API values
  take precedence. Existing SleepNights and DailySummaries keep their values.
- A Backfill is not a sync. No sync time in `get_sync_status` moves, nor its
  latest wellness day; a store holding only imported history reports the counts
  with no sync time.
- Running the import again changes nothing, because everything it posts is
  already held.

Every field is optional. A missing field is posted as unknown, never zero, and a
missing file costs only what it held. A record that holds nothing ingest can
store — an Activity without its id, start, type or duration, or a day without
its date — is left out, and the closing line reports how many were. A day whose
stress Garmin could not measure, which the export writes as a negative level, is
posted with its level unknown.

### Fill the Activity summary gap

Once normal sync succeeds against an API that accepts the expanded Activity
summaries, import the ExportArchive using the offline importer above. Use the
same archive with the saved Coach and Garmin sign-ins for the gap pass.

```powershell
.\src\sync\run-sync.ps1 --activity-summary-gap "C:\path\to\GarminExport.zip"
```

The report gives the inclusive bounds, dates checked, unique Activities processed
and pending SelfEvaluation checks. The command resumes from its checkpoint
under the SyncSlot directory. Run it again after an interruption or when days
remain. The cutover day is checked again after it ends to capture late
Activities. Regular daily coverage and the Watermark come from normal sync.

## Project boundaries

`OakShore.Coach.Domain` owns profile rules and repository/gateway interfaces and uses
only the BCL. `OakShore.Coach.Infrastructure` owns SQL Server mapping, persistence, and
the ingest HTTP gateway. `OakShore.Coach.Api` owns authentication, endpoint/tool mapping,
and composition in `Program.cs`. Tests assert these dependency directions with
NetArchTest. The Python spike is independent of this slice.

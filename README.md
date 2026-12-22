# Boarding

Boarding is a ticket validation service for a city bus operator. A bus reader sends a ticket code and a vehicle code. The API decides whether the passenger may board, gives a reason when they may not, and records every attempt. When a passenger complains, customer support looks up the ticket's history on a web page.

It handles single-use tickets, 90-minute tickets and monthly passes. All data is fictional.

The full HTTP reference and a description of the code are in [docs/documentation.md](docs/documentation.md).

## Running it

Install the [.NET 10 SDK](https://dotnet.microsoft.com/download). From the repository root:

```sh
dotnet test Boarding.slnx
dotnet run --project src/Boarding.Api --no-launch-profile -- --urls http://127.0.0.1:5180
```

The API and the support page run in one process. Open:

| URL | What it is |
|---|---|
| http://127.0.0.1:5180/ | Customer support page: look up a ticket's validation history |
| http://127.0.0.1:5180/swagger | Swagger UI: read the API and try it out |
| http://127.0.0.1:5180/openapi/v1.json | OpenAPI description, e.g. to import into Postman |

In Visual Studio, open `Boarding.slnx` and run the `Boarding.Api` profile. It uses the same URL and opens the support page.

While everything works, the console stays empty: only warnings and errors are logged. On Windows they also go to the Windows Event Log (Application log, source `.NET Runtime`).

### Data

On first start the service creates a SQLite database, `src/Boarding.Api/boarding.db`, and adds the sample tickets. Both `dotnet run` and Visual Studio start the app in `src/Boarding.Api`, so relative database paths point there. Data survives restarts. SQLite keeps recent writes in `boarding.db-wal` and `boarding.db-shm` next to the database, so keep the three files together.

For fresh sample data, point `ConnectionStrings__Boarding` at a new file, or stop the app and delete the three files.

### Settings

| Setting | Default | Purpose |
|---|---|---|
| `ConnectionStrings__Boarding` | `Data Source=boarding.db` | The SQLite database. A new file name gives a fresh database with the sample tickets. |
| `Demo__ClockFile` | not set: the system clock | Absolute path to a text file holding one UTC timestamp, e.g. `2026-04-12T06:00:00Z`. Read on every validation. |
| `Operator__TimeZone` | `Europe/Zagreb` | Decides calendar months for monthly passes. An unknown time zone stops startup. |

PowerShell:

```powershell
Set-Content C:\demo\clock.txt '2026-04-12T06:00:00Z'
$env:ConnectionStrings__Boarding = 'Data Source=another.db'
$env:Demo__ClockFile = 'C:\demo\clock.txt'
dotnet run --project src/Boarding.Api --no-launch-profile -- --urls http://127.0.0.1:5180
```

bash:

```sh
echo 2026-04-12T06:00:00Z > /tmp/clock.txt
ConnectionStrings__Boarding='Data Source=another.db' Demo__ClockFile=/tmp/clock.txt \
  dotnet run --project src/Boarding.Api --no-launch-profile -- --urls http://127.0.0.1:5180
```

### The demo clock

With `Demo__ClockFile` set, "now" is whatever the file says, so the time rules can be shown without waiting 90 minutes or a month.

- Write the time in ISO 8601, e.g. `2026-04-12T06:00:00Z`. A time without an offset counts as UTC. For local time add the offset, e.g. `2026-04-12T08:00:00+02:00` is 08:00 in Zagreb in summer. Don't use day-first dates such as `12.04.2026`: they're read month first, as 4 December.
- The clock doesn't move on its own. Every tap gets the time in the file until you change it, and a change applies from the next tap, without a restart.
- Moving the clock back is allowed, and taps are recorded with that time. A 90-minute ticket is then allowed again at any time before its 90 minutes are up, and the history sorts by the recorded time, not by the order of the taps.
- If the file is missing, empty or holds something that isn't a time, a tap returns HTTP 500 and isn't recorded.

## Sample tickets

| Ticket codes | Type | Rule |
|---|---|---|
| `J-01` to `J-40` | Single-use | One boarding. |
| `V-01`, `V-02` | 90-minute | Valid until 90 minutes after the first successful validation, with any number of transfers. |
| `M-04`, `M-12` | Monthly pass | Unlimited travel in April 2026 (`M-04`) and December 2026 (`M-12`), by the calendar in the operator's time zone. |

## HTTP API in short

| Request | Purpose |
|---|---|
| `POST /api/v1/validations` | A reader asks whether a ticket may board. Body `{"ticketCode":"J-01","vehicleCode":"17"}`, answer `{"allowed":true,"reason":null}` with HTTP 200. |
| `GET /api/v1/validations/{ticketCode}` | Support reads a ticket's attempts, newest first: `[{"vehicleCode":"17","atUtc":"2026-04-12T06:00:00Z","allowed":true,"reason":null}]`. Optional `page`, `pageSize` (10, 50 or 100) and `order` (`desc` or `asc`). |

| Decline reason | When |
|---|---|
| `unknown` | No ticket has that code. |
| `used` | The single-use ticket has already boarded. |
| `expired` | A 90-minute ticket's 90 minutes have passed, or a monthly pass's month is over. |
| `not_yet_valid` | A monthly pass's month hasn't started. |

A missing or blank code, a code longer than 64 characters, or an invalid or empty `page`, `pageSize` or `order` returns HTTP 400 with the validation errors. Times are UTC and end in `Z`. [docs/documentation.md](docs/documentation.md#http-api) lists every field, status and example.

The readers' side of the interface hasn't changed: the same request, the same answer fields, HTTP 200 for every decision and 400 for a missing code. The history keeps its item format and newest-first order. Existing callers will notice that it now pages: without parameters it returns the newest 10 attempts, not all of them.

### The complaint, step by step

> "I tapped my ticket, but nothing appeared on the reader. When I tried again, it said my ticket had already been used."

With the demo clock at `2026-04-12T06:00:00Z`, validate `J-01` on vehicle `17`: it's allowed. Set the clock to `06:01:00Z` and validate it again: it's declined as `used`. Look up `J-01` on the support page. It shows both taps with their times and vehicles: the first one let the passenger board, and the reader's answer to it was lost.

## Main decisions

- **Plain structure.** Controller → handler → EF Core, in four projects: Api → Infrastructure → Application → Core. No mediator, validation library or result types.
- **Every attempt is recorded**, allowed or declined, unknown codes included. An attempt and a ticket's first use are saved together, in one database save.
- **Concurrent readers.** A ticket's first-use time is checked when it's saved. If two readers validate the same ticket at once, the second save fails, and that request decides again on fresh data. A single-use ticket boards at most once.
- **Time comes from the server**, in UTC, never from the reader.
- **Codes.** Ticket codes match ignoring surrounding spaces and case. Vehicle codes are trimmed and otherwise stored as sent; there's no list of vehicles. Both are limited to 64 characters.
- **90-minute tickets** are valid while `now < first use + 90 minutes`. At exactly 90:00 the answer is `expired`.
- **Monthly passes** follow the calendar month in the operator's time zone (`Europe/Zagreb`, configurable): `2026-03-31T22:30:00Z` is already 1 April. Before the month the answer is `not_yet_valid`, after it `expired`.
- **History** is paged (`pageSize` 10, 50 or 100, no "all") and sorted in the database, newest first unless `order=asc`. Attempts with the same time keep the order they were recorded in.
- **No schema change** for the new rules. Tickets already had a kind, a month and a first-use time. Attempts store the ticket code as plain text, so unknown codes can be recorded.
- **Support page:** one static HTML file with plain JavaScript, served by the API, so there's no build step, separate process or cross-origin setup. It shows times in the viewer's browser time zone and inserts API values as text only, because vehicle codes come from the readers.
- **API description:** the built-in OpenAPI generator serves `/openapi/v1.json`, and Swagger UI shows it at `/swagger`. Both are on in every environment, so the run command above shows them too.
- **No global exception handler.** Declines are normal answers and bad input gets the automatic 400, so only unexpected failures throw. They're logged and return an empty HTTP 500.
- **The Visual Studio profile** listens on the same URL, without HTTPS.

## How it was checked

- **Automated tests** (`dotnet test Boarding.slnx`, 25 tests):
  - the ticket rules on their own: single-use, the 90-minute limit at 89:59 and 90:00, monthly passes at the Zagreb month boundaries in summer and winter time, and a different time zone;
  - the use cases on a real SQLite database in memory: every attempt recorded, one ticket's history not hidden by other tickets, paging and order in both directions, attempts with the same time, code matching, two readers racing for one single-use ticket, and repeat rides on 90-minute tickets and monthly passes.
- **The HTTP interface end to end**, after each change, by running the API on a fresh database with a demo clock:
  - status codes and JSON shapes, `"reason":null`, and UTC times ending in `Z`;
  - the 400s: missing and over-long codes, invalid and empty paging and order values;
  - ten parallel taps on one single-use ticket: one allowed, ten recorded;
  - `V-01` at exactly 90 minutes, and `M-04` across the Zagreb month boundary;
  - paging and order;
  - the OpenAPI description, Swagger UI and the support page being served.

  These checks ran from a local script that isn't part of the repository. [docs/documentation.md](docs/documentation.md#checking-it-by-hand) shows how to repeat them by hand.
- **Build, formatting and dependencies:** `dotnet build Boarding.slnx` without warnings, `dotnet format whitespace --folder --verify-no-changes`, and `dotnet list Boarding.slnx package --vulnerable --include-transitive`, which reports no vulnerable packages.

## Known limitations

- **No access control.** Anyone who can reach the API can validate a code, which uses up a single-use ticket, and read any ticket's history: which vehicle, and when. The readers' interface is fixed, so they have to be protected at network level. The support page and the history could get a login.
- **A lost reader answer still counts.** If the reader doesn't show the answer, a second tap on a single-use ticket is declined as `used`. The history shows what happened. There's no grace period for repeat taps.
- **Failed taps aren't recorded.** If the database is locked, for example by an uncommitted edit in a database tool, or the demo clock file can't be read, the tap returns an empty HTTP 500. The reader shows nothing and no attempt is stored.
- **The history has no total.** The response is a plain array, so a caller only knows it has reached the end when a page comes back with fewer items than `pageSize`.
- **No migrations.** The schema is created at startup with `EnsureCreated`, which doesn't change an existing database file. After a model change, use a new database file.
- **Codes containing `/`** can be validated but not looked up, because the history URL doesn't accept an encoded `/`.
- **Attempts are kept forever.** There's no retention or archiving.
- **Vehicle codes aren't checked** against a list of vehicles.
- **The sample monthly passes are for 2026.** Without a demo clock, both are `expired` from 1 January 2027, Zagreb time.
- **The repository's tests don't go through HTTP.** They test the rules and the use cases directly. Status codes, defaults and JSON shapes were checked end to end, as described above.
- **The support page has no automated tests.**
- **Logs** go only to the console and, on Windows, the Event Log.

## Project structure

```text
src/
  Boarding.Core               entities and ticket rules, no dependencies
  Boarding.Application        use cases: validate a ticket, read its history
  Boarding.Infrastructure     EF Core with SQLite, sample tickets
  Boarding.Api                HTTP endpoints, support page, OpenAPI, demo clock
tests/
  Boarding.Application.Tests  ticket rules and use cases on SQLite in memory
docs/
  documentation.md            HTTP reference and how the code works
```

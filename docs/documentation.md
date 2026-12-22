# Boarding: API and code

How to run the service is in the [README](../README.md). This document describes the HTTP API, the support page and how the code works.

- [HTTP API](#http-api)
- [Support page](#support-page)
- [How the code works](#how-the-code-works)
- [Checking it by hand](#checking-it-by-hand)

## HTTP API

### Conventions

- The examples use `http://127.0.0.1:5180`, the address from the README.
- Bodies are JSON with camelCase names. Request names are matched ignoring case. Null values are written out: `"reason":null`.
- Times are UTC in ISO 8601 and end in `Z`, e.g. `2026-04-12T06:00:00Z`. Fractions of a second appear when the clock has them: `2026-12-22T17:44:15.752506Z`.
- Ticket codes are trimmed and upper-cased before they're looked up or stored, in both endpoints, so ` j-01 ` and `J-01` are the same ticket. Vehicle codes are trimmed and otherwise stored as sent.
- There's no authentication.
- A 400 has a problem details body (`application/problem+json`) with the errors listed by field. A 500 has an empty body.

```json
{
  "type": "https://tools.ietf.org/html/rfc9110#section-15.5.1",
  "title": "One or more validation errors occurred.",
  "status": 400,
  "errors": { "VehicleCode": ["The VehicleCode field is required."] },
  "traceId": "00-…"
}
```

### POST /api/v1/validations

A reader asks whether a ticket may board. The service decides using its own clock and records the attempt.

Request, with `Content-Type: application/json`:

```json
{"ticketCode":"J-01","vehicleCode":"17"}
```

| Field | Type | Rules |
|---|---|---|
| `ticketCode` | string | Required, not blank, at most 64 characters. Matched ignoring surrounding spaces and case. |
| `vehicleCode` | string | Required, not blank, at most 64 characters. Stored trimmed, otherwise as sent. |

Both codes are JSON strings: `"vehicleCode":"17"`. A number such as `"vehicleCode":17` is a 400.

Responses:

| Status | Body | When |
|---|---|---|
| 200 | `{"allowed":true,"reason":null}` | Boarding is allowed. |
| 200 | `{"allowed":false,"reason":"used"}` | Boarding is declined, with one of the reasons below. |
| 400 | problem details | A code is missing, blank or longer than 64 characters, or the body isn't valid JSON. |
| 500 | empty | An unexpected failure, such as a locked database or an unreadable demo clock file. |

| Reason | When |
|---|---|
| `unknown` | No ticket has this code. |
| `used` | A single-use ticket that has already boarded once. |
| `expired` | A 90-minute ticket at or after 90 minutes from its first successful validation. A monthly pass after its month, in the operator's local time, or a pass without a month. |
| `not_yet_valid` | A monthly pass before its month starts, in the operator's local time. |

The reader shows `allowed` and `reason`. It can display any non-empty reason, so new reasons don't need a reader update.

Every request that passes validation records exactly one attempt: the cleaned-up codes, the server's time, the decision and the reason. That includes declined taps and unknown codes. A 400 records nothing, because there's no valid code to record it under, and neither does a 500.

```sh
curl -s -H "Content-Type: application/json" \
  -d '{"ticketCode":"J-01","vehicleCode":"17"}' \
  http://127.0.0.1:5180/api/v1/validations
```

```powershell
Invoke-RestMethod -Method Post http://127.0.0.1:5180/api/v1/validations `
  -ContentType 'application/json' -Body '{"ticketCode":"J-01","vehicleCode":"17"}'
```

### GET /api/v1/validations/{ticketCode}

Support reads a ticket's validation attempts, one page at a time.

| Parameter | In | Default | Rules |
|---|---|---|---|
| `ticketCode` | path | | At most 64 characters, URL-encoded. Matched ignoring surrounding spaces and case. |
| `page` | query | `1` | A whole number from 1 to 1,000,000. |
| `pageSize` | query | `10` | `10`, `50` or `100`. |
| `order` | query | `desc` | `desc` for newest first, `asc` for oldest first. Lower case only. |

A missing parameter takes its default. An empty one (`?order=`) or any other value returns 400.

The 200 response is a JSON array of attempts:

```json
[
  {"vehicleCode":"23","atUtc":"2026-04-12T06:01:00Z","allowed":false,"reason":"used"},
  {"vehicleCode":"17","atUtc":"2026-04-12T06:00:00Z","allowed":true,"reason":null}
]
```

| Field | Type | Meaning |
|---|---|---|
| `vehicleCode` | string | The vehicle the reader reported. |
| `atUtc` | string, date-time | When the service decided, in UTC. |
| `allowed` | boolean | Whether boarding was allowed. |
| `reason` | string or null | The decline reason; `null` when allowed. |

- The database sorts attempts by `atUtc` in the requested direction before taking the page, so `order=asc&page=1` holds the oldest attempts. Attempts with the same time keep the order they were recorded in. With the demo clock, many attempts share a time.
- An empty array means there are no attempts on that page: either none at all, or the page is past the last one.
- An unknown code has a history too: its attempts, each declined as `unknown`.
- There's no total count. When a page holds fewer items than `pageSize`, it's the last one.

The 400 messages name the parameter:

| Request | Error |
|---|---|
| `?pageSize=7` | `"pageSize": ["The PageSize field does not equal any of the values specified in AllowedValuesAttribute."]` |
| `?order=ASC` | `"order": ["The Order field does not equal any of the values specified in AllowedValuesAttribute."]` |
| `?page=0` | `"page": ["The field Page must be between 1 and 1000000."]` |
| a 65-character code | `"TicketCode": ["The field TicketCode must be a string with a maximum length of 64."]` |

```sh
curl -s "http://127.0.0.1:5180/api/v1/validations/J-01?page=1&pageSize=10&order=desc"
```

```powershell
Invoke-RestMethod 'http://127.0.0.1:5180/api/v1/validations/J-01?page=1&pageSize=10&order=desc'
```

### OpenAPI and Swagger UI

- `GET /openapi/v1.json` is an OpenAPI 3.1 description that the service generates from its code at runtime. It lists both endpoints with summaries, their parameters with limits and descriptions, the request and response schemas, and the 200, 400 and 500 responses. To use it in Postman, choose Import, then Link.
- `/swagger` is Swagger UI showing that description. "Try it out" sends real requests, so a POST there records a tap.
- Both are served in every environment.
- The description types `page` and `pageSize` as integer or string, because the service's JSON settings also accept numbers written as strings. Send plain numbers.

### Compatibility with the original interface

- **Unchanged:**
  - the routes and the request body;
  - the decision fields, HTTP 200 for every decision, and 400 for a missing code;
  - the history item fields, newest-first order, and `[]` for no records.
- **Added:**
  - the reasons `expired` and `not_yet_valid`;
  - 400 for codes over 64 characters;
  - the `page`, `pageSize` and `order` parameters;
  - `/openapi/v1.json` and `/swagger`.
- **Behaves differently:**
  - The history without parameters returns the newest 10 attempts, not all of them.
  - Codes match ignoring surrounding spaces and case. ` j-01 ` used to be `unknown`.
  - Declined taps and unknown codes appear in the history. Before, only allowed boardings were stored, and the history could miss even those.

## Support page

The page is served at `/` from `src/Boarding.Api/wwwroot/index.html`: one file with its HTML, CSS and JavaScript, with no build step and no libraries.

- Type a ticket code, in any case and with or without spaces, choose 10, 50 or 100 per page, and select **Search**.
- The table shows each attempt's time, vehicle, result (**Allowed** or **Declined**) and reason. Times are in the browser's time zone, and the Time header names that zone. Known reasons get a readable label with the code after it, e.g. "Single-use ticket already used (used)". Any other reason is shown as sent.
- **Previous** and **Next** move between pages. **Next** is disabled when a page isn't full. The status line says which attempts are shown, e.g. "Showing attempts 1–10, newest first."
- The **Time** header is a button that switches between newest and oldest first. It starts again from page 1, because the API sorts before paging. The arrow and the header's `aria-sort` follow the order.
- When the API returns 400, the page shows its message. Other errors and an unreachable service get a plain message. A slow, older response never replaces a newer one.
- Values from the API are inserted as text, never as HTML, because vehicle codes come from the readers.
- The page only reads. It never validates a ticket.

## How the code works

### Projects

Dependencies point inward: Api → Infrastructure → Application → Core.

| Project | Responsibility | Main files |
|---|---|---|
| `Boarding.Core` | Entities and ticket rules. No dependencies. | `Tickets/Ticket.cs`, `Validations/Attempt.cs` |
| `Boarding.Application` | Use cases. References Core and EF Core. | `Validations/Commands/ValidateTicketCommand.cs`, `Validations/Queries/GetHistoryQuery.cs`, `Interfaces/IBoardingDbContext.cs` |
| `Boarding.Infrastructure` | EF Core with SQLite, sample tickets. | `Persistence/BoardingDbContext.cs`, `Persistence/DemoData.cs` |
| `Boarding.Api` | HTTP, composition root, demo clock, support page. | `Program.cs`, `Validations/` (controller and request records), `DemoTimeProvider.cs`, `wwwroot/index.html` |
| `Boarding.Application.Tests` | xUnit tests for the rules and the use cases. | `TicketTests.cs`, `ValidateTicketTests.cs` |

Each use case is one file holding its request record, response record and handler. Handlers are plain classes that the controller receives through dependency injection; there's no mediator. The Api project groups its code the same way: `Validations/` holds the controller and its request records.

### Startup

`Program.cs`:

1. Reads the connection string, `Data Source=boarding.db` by default.
2. Registers the services:
   - the SQLite database context, which Application also sees as `IBoardingDbContext`;
   - the two handlers, one instance per request;
   - the clock: `TimeProvider.System`, or `DemoTimeProvider` when `Demo:ClockFile` is set;
   - the operator's time zone from `Operator:TimeZone`. An unknown id stops startup;
   - the controllers and the OpenAPI generator.
3. Creates the database if it doesn't exist (`DemoData.InitializeAsync`), and adds the sample tickets when there are none.
4. Serves the support page at `/`, the controller endpoints, `/openapi/v1.json` and Swagger UI at `/swagger`.

### Validating a tap

1. **Binding.** The JSON body binds to `PassRequest` (`Validations/PassRequest.cs`). `[ApiController]` checks its `[Required]` and `[StringLength(64)]` attributes and returns 400 before the action runs.
2. **Controller.** `ValidationsController.Validate` turns the request into a `ValidateTicketCommand` and calls `ValidateTicketCommandHandler`.
3. **Handler** (`ValidateTicketCommand.cs`):
   1. Cleans up the codes: `Ticket.NormalizeCode` trims and upper-cases the ticket code; the vehicle code is trimmed.
   2. Reads the time once from `TimeProvider`.
   3. Loads the ticket. Without a ticket the reason is `unknown`. Otherwise it calls `ticket.Board(now, operatorTimeZone)`.
   4. Adds an `Attempt` in every case and saves. The attempt and a changed first-use time go into one `SaveChangesAsync`, so either both are stored or neither is.
   5. Returns a `Decision`, which is written as `{"allowed":…,"reason":…}`.

### Ticket rules

`Ticket.Board(nowUtc, operatorTimeZone)` in `Tickets/Ticket.cs` returns the decline reason, or `null` when boarding is allowed. It's one `switch` on the ticket's kind:

| Kind | Allowed when | Otherwise |
|---|---|---|
| `Single` | `FirstUseUtc` is empty | `used` |
| `Timed` (90-minute) | `FirstUseUtc` is empty, or `now < FirstUseUtc + 90 minutes` | `expired` |
| `Monthly` | `now`, converted to the operator's time zone, falls in the pass's `Year` and `Month` | `not_yet_valid` before that month, `expired` after it, or when the pass has no month |

On the first allowed boarding, `Board` sets `FirstUseUtc`. Later rides don't move it. The time zone only decides which calendar month it is. Converting UTC to local time always has exactly one answer, so daylight saving changes don't affect the rule. Everything else is compared in UTC.

### Concurrent readers

`FirstUseUtc` is an EF Core concurrency token (`BoardingDbContext.OnModelCreating`). When a request sets it, EF Core updates the ticket only if `FirstUseUtc` still has the value the request read, which for a first use means it's still empty.

1. Two readers load `J-01` at the same moment. Both see it unused, and both decide "allowed".
2. The first save sets `FirstUseUtc` and stores its attempt.
3. The second save finds `FirstUseUtc` already set, updates nothing, and EF Core throws `DbUpdateConcurrencyException`. The transaction is rolled back, including that request's attempt.
4. The handler clears its tracked entities and decides once more with the same time and fresh data. The ticket is now used, so the answer is `used`, and that attempt is stored.

One retry is enough, because `FirstUseUtc` changes only once per ticket. Repeat rides on a 90-minute ticket or a monthly pass don't change the ticket, so they never conflict.

### Reading the history

1. The route and query values bind to `HistoryRequest` (`Validations/HistoryRequest.cs`). A missing value keeps its default; an empty or invalid one fails validation and returns 400.
2. The controller maps `order=asc` to `GetHistoryQuery.OldestFirst` and calls `GetHistoryQueryHandler`.
3. The handler cleans up the code and filters `Attempts` by it. It orders by `AtUtc`, then by `Id` in the same direction, then applies `Skip` and `Take`. All of that runs in SQLite, so a request reads at most 100 rows. The index on `(TicketCode, AtUtc)` serves it.
4. SQLite returns times without a kind, so the query marks them as UTC (`DateTime.SpecifyKind`), and they're written with a `Z`.

The page limit of 1,000,000 keeps `(page - 1) * pageSize` within the range of an `int`.

### Time

- The code asks `TimeProvider` for the time and never uses `DateTime.Now`. Readers can't send a time.
- `DemoTimeProvider` (`src/Boarding.Api/DemoTimeProvider.cs`) reads the clock file on every call and parses it as UTC, converting a value with an offset. A missing or malformed file throws, so the request fails with 500.
- The operator's time zone is a `TimeZoneInfo` created once at startup and passed into `Ticket.Board`. Core never reads configuration.

### Data

The database has two tables, created from the EF Core model.

`Tickets`:

| Column | Type | Notes |
|---|---|---|
| `Code` | text, primary key | Upper case, e.g. `J-01`. |
| `Kind` | integer | `0` single-use, `1` 90-minute, `2` monthly. |
| `FirstUseUtc` | text, nullable | The first allowed boarding, in UTC. Concurrency token. |
| `Year`, `Month` | integer, nullable | The month a monthly pass is valid for. |

`Attempts`:

| Column | Type | Notes |
|---|---|---|
| `Id` | integer, primary key | Increases with each attempt; breaks ties between equal times. |
| `TicketCode` | text | The cleaned-up code as sent, even when no ticket has it. Not a foreign key. |
| `VehicleCode` | text | Trimmed. |
| `AtUtc` | text | When the service decided, in UTC. |
| `Allowed` | integer | `1` allowed, `0` declined. |
| `Reason` | text, nullable | The decline reason. |

Index: `(TicketCode, AtUtc)`.

- SQLite runs in WAL mode, so `boarding.db` comes with `boarding.db-wal` and `boarding.db-shm`. Recent writes can live only in the `-wal` file.
- `EnsureCreated` builds the schema in a new file. It doesn't change an existing one, and there are no migrations.
- If you open the database in a tool such as DBeaver, keep auto-commit on. An uncommitted edit holds the write lock, and taps then fail with "database is locked".

### Configuration

| Setting | Default | Notes |
|---|---|---|
| `ConnectionStrings:Boarding` | `Data Source=boarding.db` | In `appsettings.json`. Relative paths resolve in `src/Boarding.Api`. Environment variable `ConnectionStrings__Boarding`. |
| `Demo:ClockFile` | not set | Environment variable `Demo__ClockFile`. |
| `Operator:TimeZone` | `Europe/Zagreb` | In `appsettings.json`. Environment variable `Operator__TimeZone`. |
| `Logging:LogLevel` | `Default: Information`, `Microsoft: Warning` | All logging comes from the framework, so in practice only warnings and errors appear. |
| `--urls` | | The address to listen on; the Visual Studio profile uses `http://127.0.0.1:5180`. |

### Errors and logging

- Validation errors become 400 automatically, through `[ApiController]` and the data annotations on the request records.
- There's no exception handler. An unexpected exception is logged, to the console and, on Windows, the Event Log, and the response is an empty 500. The Visual Studio profile runs in the Development environment, where ASP.NET Core shows its developer exception page instead.

### Request records and the OpenAPI description

- `PassRequest` and `HistoryRequest` are records with `init` properties rather than positional parameters, because the OpenAPI generator reads attributes from properties only.
- `PassRequest`'s codes default to `""`. A missing code then fails `[Required]` with the usual "field is required" message.
- The `[FromRoute]` and `[FromQuery]` attributes have lowercase names, so the description shows `ticketCode`, `page`, `pageSize` and `order`. `[Description]` states what the generator can't show on its own: allowed values, defaults and how codes are matched.
- The GET action takes `[FromQuery] HistoryRequest`. Without `[FromQuery]`, `[ApiController]` would expect a JSON body on a GET and return 415. `TicketCode`'s own `[FromRoute]` takes the code from the path.
- Each action declares `[EndpointSummary]` and its 200, 400 and 500 responses. Declaring any response stops the generator from inferring the 200, so it's declared too.
- `Microsoft.AspNetCore.OpenApi` generates the description, and `Swashbuckle.AspNetCore.SwaggerUI` only displays it.

### Tests

The tests are in `tests/Boarding.Application.Tests` and run with `dotnet test Boarding.slnx`.

| File | What it covers |
|---|---|
| `TicketTests.cs` | `Ticket.Board` on its own: single-use once, the 90-minute limit (allowed at 89:59, `expired` at 90:00, first use kept), monthly passes at the Zagreb month boundaries in summer and winter time, repeated rides, and another time zone. |
| `ValidateTicketTests.cs` | The handlers on a SQLite database in memory, seeded with the sample tickets: first boarding, a second use declined, unknown codes, every attempt recorded, one ticket's history not hidden by others, newest and oldest first with equal times, paging both ways, code matching, two readers racing for one ticket, a 90-minute ticket's first use kept between requests, and repeated monthly rides. |

Each test gets a fresh database. Time comes from a small test clock with a settable `Now`. The tests call the handlers directly, so HTTP binding (status codes, defaults) isn't covered by them.

### Extending

- **A new ticket kind:**
  1. Add a value to `TicketKind` and a case to the `switch` in `Ticket.Board`, with its decline reason.
  2. Add cases to `TicketTests` and a sample ticket to `DemoData`.
  3. Document the reason.

  If the rule needs new data on the ticket, the model changes, which needs a new database file (no migrations).
- **A new endpoint:**
  1. Add a use case file under `Boarding.Application/<Feature>/Commands` or `Queries`.
  2. Register its handler in `Program.cs`.
  3. Put the controller and its request records in `Boarding.Api/<Feature>/`, with a summary and the declared responses.

## Checking it by hand

These steps repeat the end-to-end checks. Start the service with a fresh database and a demo clock file, as in the README, then define two helpers.

PowerShell:

```powershell
$api = 'http://127.0.0.1:5180/api/v1/validations'
function Clock($utc) { Set-Content C:\demo\clock.txt $utc }
function Tap($ticket, $vehicle = '17') {
  Invoke-RestMethod -Method Post $api -ContentType 'application/json' `
    -Body (@{ ticketCode = "$ticket"; vehicleCode = "$vehicle" } | ConvertTo-Json)
}
```

bash:

```sh
api=http://127.0.0.1:5180/api/v1/validations
clock() { echo "$1" > /tmp/clock.txt; }
tap() { curl -s -H 'Content-Type: application/json' -d "{\"ticketCode\":\"$1\",\"vehicleCode\":\"${2:-17}\"}" "$api"; echo; }
```

| Step | Commands | Expected |
|---|---|---|
| The complaint | `Clock 2026-04-12T06:00:00Z`, `Tap J-01`, then `Clock 2026-04-12T06:01:00Z`, `Tap J-01 23` | Allowed, then `used`. The support page shows both taps for `J-01`. |
| Code matching | `Tap ' j-02 '`, then `Tap J-02` | Allowed, then `used`: it's the same ticket. |
| Unknown code | `Tap X-99` | `unknown`; the history of `X-99` shows it. |
| 90-minute ticket | `Clock 2026-04-12T06:00:00Z`, `Tap V-01`; `Clock 2026-04-12T07:29:59Z`, `Tap V-01`; `Clock 2026-04-12T07:30:00Z`, `Tap V-01` | Allowed, allowed, `expired`. |
| Monthly pass at the month boundary | `Clock 2026-03-31T21:59:59Z`, `Tap M-04`; `Clock 2026-03-31T22:00:00Z`, `Tap M-04`; `Clock 2026-04-30T22:00:00Z`, `Tap M-04` | `not_yet_valid` (23:59:59 on 31 March in Zagreb), allowed (midnight, 1 April), `expired` (1 May). |
| Paging and order | Tap `PAGE-1` 12 times with vehicles `1` to `12`, then read `PAGE-1`, `PAGE-1?page=2` and `PAGE-1?order=asc` | Vehicles 12 to 3, then 2 and 1, then 1 to 10. |
| Validation | POST without `vehicleCode`; read `J-01?pageSize=7`, `J-01?order=ASC` and `J-01?order=` | 400 each time, with the field named in `errors`. |
| Parallel taps | bash: `for i in $(seq 1 10); do tap J-05 $i & done; wait` | The answers arrive mixed up; the history of `J-05` then has all ten attempts, one allowed and nine `used`. |
| API description | Open `/swagger` and `/openapi/v1.json` | Both endpoints, with their parameters and the 200, 400 and 500 responses. |

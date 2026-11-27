# Meeting Room Booking

Book one of three meeting rooms for a time slot on a given UTC day. The backend guarantees that active bookings for the same room never overlap, including under concurrent requests.

- Backend: ASP.NET Core (.NET 11) minimal API, EF Core, Npgsql
- Database: PostgreSQL 16
- Frontend: Vue 3 + Vite
- Tests: xUnit + `WebApplicationFactory` + Testcontainers (backend), Vitest + Vue Test Utils (frontend)

## Prerequisites

- .NET SDK 11
- Node.js 20+
- Docker (for the local database and for the backend tests)

## Run locally

```sh
docker compose up -d                         # Postgres on localhost:5450
dotnet run --project backend/MeetingRooms.Api # API on http://localhost:5080, applies migrations on startup
cd frontend && npm install && npm run dev    # UI on http://localhost:5173 (proxies /api to the backend)
```

Sample data: migrations seed Room A, B and C. In the Development environment, a few bookings for the current UTC day are inserted if the bookings table is empty (`SeedSampleBookings` in `appsettings.Development.json`).

## Test

```sh
dotnet test                 # backend integration tests, starts a throwaway Postgres container
cd frontend && npm test     # frontend interaction test
```

## API

| Method | Path | Description |
| --- | --- | --- |
| GET | `/api/rooms` | List rooms |
| GET | `/api/bookings?date=yyyy-MM-dd[&roomId=1][&includeCancelled=true]` | Bookings starting on that UTC day (active only by default) |
| GET | `/api/bookings/{id}` | Single booking |
| POST | `/api/bookings` | Create: `{ "roomId": 1, "bookerName": "Alice", "startUtc": "2030-01-15T10:00:00Z", "endUtc": "2030-01-15T11:00:00Z" }` |
| POST | `/api/bookings/{id}/cancel` | Cancel (soft delete) |

Responses: `201` created, `400` validation problem with per-field `errors`, `409` when the room is already booked (with a readable `detail` and the conflicting bookings), `404` unknown booking. Times must carry an explicit UTC designator (`Z` or `+00:00`); end must be after start; a booking must end no later than midnight of its start day.

## Concurrency approach

Overlap prevention lives in the database, not in application code:

```sql
EXCLUDE USING gist (
  room_id WITH =,
  tstzrange(start_utc, end_utc, '[)') WITH &&
) WHERE (cancelled_at_utc IS NULL)
```

- The constraint (`btree_gist` extension) rejects any active booking whose range intersects another active booking for the same room. Postgres enforces it atomically, so two simultaneous inserts cannot both commit, regardless of how many API instances run.
- `'[)'` ranges are half-open, so 10:00-11:00 and 11:00-12:00 are adjacent, not overlapping.
- The partial `WHERE` clause means cancelled bookings free their slot without being deleted.
- The API inserts directly (no "check then insert") and maps the constraint violation (`23P01`) to `409`, then looks up the conflicting booking to build the message.
- When two conflicting inserts race, Postgres sometimes aborts one with a deadlock (`40P01`) instead of `23P01`, because each waits on the other's uncommitted row. The API retries the insert (up to 3 attempts); the retry sees the committed winner and returns a proper `409`. The concurrency test surfaced this case.

The concurrency test fires two overlapping requests released by the same gate, 25 times, and asserts exactly one `201` and one `409` per round and one saved booking per slot.

## Tradeoffs

- Postgres-specific: the guarantee depends on exclusion constraints, so the app does not port to databases without them (SQLite, SQL Server) without a different strategy such as per-room locking.
- Migrations run on application startup for simplicity. In production they would run as a separate deployment step.
- Bookings are limited to one UTC day. The UI cannot express an end of 24:00 (the API accepts `endUtc` at the next midnight).
- Cancelling is a `POST .../cancel` rather than `DELETE`, since the row is kept for history.
- Past bookings are allowed, which keeps tests deterministic.
- Frontend validation is left to the server so messages have one source of truth; there is no client-side pre-check.

## What I would improve next

- Show the day as a timeline with free slots, and refresh it periodically or via server push so users see bookings made by others.
- Configurable business hours and minimum slot granularity (e.g. 15 minutes).
- Idempotency keys on create, so a client retry after a timeout does not produce a confusing `409` against its own booking.
- Browser end-to-end test (Playwright) against the real backend, in addition to the mocked component test.
- Structured logging and metrics for conflicts and retries; CI pipeline running both test suites.

## Use of AI tools

This project was built with the help of Claude Code (Anthropic) for scaffolding, implementation and tests. All code was reviewed and is understood by the author.

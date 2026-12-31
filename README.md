# OBD Fault-Code API

A small ASP.NET Core API that explains generic OBD-II diagnostic trouble
codes (DTCs) in plain language — in English and Hebrew: what the code
means, how urgent it is, the common causes, and whether it is sensible to
keep driving.

Built as a portfolio project by **Or Shua**, Practical Software Engineer
(Ruppin Technological Center, 2024–2026). It grows out of
[CarStats](https://github.com/SkilledMango/CarStats), a two-person graduation
project (Or was an equal co-builder) that reads fault codes from a car over
OBD-II — this repo extracts the fault-dictionary idea into a standalone,
tested API.

## Why

A scanner that just says `P0420` helps nobody. Drivers need three things:
what is wrong, how bad it is, and what to do next. This API returns exactly
that, and it is honest about its limits: only generic, SAE-standardised
codes are included. Manufacturer-specific codes (P1xxx and friends) mean
different things on different makes, so the API returns a 404 with an
explanation instead of guessing.

## Stack

- ASP.NET Core 8 Web API (controllers, Swagger/OpenAPI in Development)
- EF Core 8 + SQLite persistence: 40 generic codes across the Powertrain,
  Body, Chassis and Network families, seeded from `Data/fault-codes.json`
- React 19 + TypeScript lookup UI (Vite): code lookup, catalogue browsing
  with search/system/severity filters, English/עברית toggle (Hebrew renders
  right-to-left), shareable `?code=` / `?lang=he` links
- xUnit tests: catalogue tests against real in-memory SQLite + API
  integration tests through `WebApplicationFactory` (throwaway DB file);
  Vitest tests for the UI's API client
- GitHub Actions CI (backend build + test, frontend test + build)

## Architecture

```
frontend/                                   # React + TypeScript lookup UI
├── src/App.tsx                             # lookup + browse/filter page
├── src/api.ts                              # typed API client (problem-detail aware)
└── src/components/                         # detail panel, severity badge
backend/
├── ObdFaultCode.Api/
│   ├── Controllers/FaultCodesController.cs   # HTTP surface
│   ├── Models/FaultCode.cs                   # DTO + Severity enum
│   ├── Services/FaultCodeCatalogue.cs        # normalisation + EF queries
│   └── Data/
│       ├── fault-codes.json                  # seed data (source of truth)
│       ├── FaultCodeEntity.cs                # persistence shape
│       ├── ObdDbContext.cs                   # EF model (SQLite)
│       └── FaultCodeSeeder.cs                # seed-file → DB sync
└── ObdFaultCode.Tests/
    ├── FaultCodeCatalogueTests.cs            # catalogue + seeder tests
    └── ApiIntegrationTests.cs                # end-to-end HTTP tests
```

Design choices worth noting:

- **Input normalisation**: `p0300`, ` P0300 ` and `P0300` all resolve,
  because codes arrive from scanners and handwriting. Malformed input is a
  clean 404 problem detail, never a crash and never a guessed answer.
- **Severity as a first-class field** (`Low` / `Medium` / `High` /
  `Critical`), serialised as a string, so clients can sort and warn
  sensibly.
- **Every entry is complete by test**: a test fails if any catalogue
  entry lacks a title, explanation, causes or drive advice, or if codes
  are duplicated. The seeder validates the same rules at startup and
  fails fast on a bad seed file instead of serving a broken catalogue.
- **Seed file is the source of truth**: on startup the API syncs
  `Data/fault-codes.json` (embedded in the assembly) into SQLite —
  inserts, updates and removals — so catalogue edits are a data-file
  change plus a restart. The schema uses `EnsureCreated`, not
  migrations: this is reference data with nothing user-owned to migrate.
  Severity is stored as readable text and common causes as a JSON array,
  so the database file stays inspectable by hand.
- **Every entry names its definition source**: each code carries a
  `source` field (currently the SAE J2012 generic DTC definition for all
  40 entries), enforced by the seeder and by tests, so no entry can ship
  without provenance. The plain-language explanation, causes and drive
  advice are written for this project — they are guidance, not a
  substitute for the manufacturer's service manual. (An earlier
  manufacturer-specific B1xxx entry was removed for exactly this reason:
  it did not belong in a generic-only catalogue.)
- **Every entry is bilingual, enforced by the seeder**: each code carries
  Hebrew title, explanation, causes and drive advice alongside the English
  (`titleHe`, `plainExplanationHe`, `commonCausesHe`, `driveAdviceHe`).
  The seeder fails fast if any Hebrew field is missing, and Hebrew causes
  must mirror the English ones 1:1 so a translation cannot silently drift.
  Free-text search matches both languages, so searching `הצתה` finds the
  misfire codes just as `misfire` does. Databases created before the
  Hebrew (or `Source`) columns existed are upgraded in place on startup.
- **Search wildcards are literal**: free-text search uses SQLite `LIKE`
  with `%`/`_` escaped, so searching for `%` does not match everything.
- **The UI surfaces the API's honesty**: an unknown or
  manufacturer-specific code shows the API's problem-detail explanation
  verbatim instead of a generic error, and if the API is not running the
  page says exactly how to start it. In development Vite proxies `/api`
  to the backend, so no CORS configuration is needed.

## Endpoints

| Endpoint | Returns |
|----------|---------|
| `GET /api/fault-codes` | All codes; filter with `?system=`, `?severity=`, `?search=` (English or Hebrew text) |
| `GET /api/fault-codes/{code}` | One code (case-insensitive), or 404 problem detail |
| `GET /api/fault-codes/systems` | The systems present in the catalogue |

Example:

```bash
curl http://localhost:5000/api/fault-codes/p0300
```

```json
{
  "code": "P0300",
  "system": "Powertrain",
  "title": "Random/multiple cylinder misfire detected",
  "titleHe": "זוהתה החטאת הצתה אקראית/במספר צילינדרים",
  "plainExplanation": "One or more cylinders are misfiring at random rather than one cylinder consistently, so combustion is uneven.",
  "plainExplanationHe": "צילינדר אחד או יותר מחטיאים הצתה באופן אקראי ולא צילינדר אחד באופן קבוע, ולכן הבעירה אינה אחידה.",
  "severity": "High",
  "commonCauses": ["Worn spark plugs or ignition coils", "Fuel delivery problem", "Vacuum leak or low compression"],
  "commonCausesHe": ["מצתים או סלילי הצתה שחוקים", "בעיית אספקת דלק", "דליפת ואקום או דחיסה נמוכה"],
  "driveAdvice": "Avoid high load and long drives; a flashing check-engine light means slow down and stop safely.",
  "driveAdviceHe": "יש להימנע מעומס גבוה ומנסיעות ארוכות; נורת מנוע מהבהבת פירושה להאט ולעצור בבטחה.",
  "source": "SAE J2012 generic DTC definition"
}
```

## How to run

Prerequisite: .NET 8 SDK.

```bash
dotnet run --project backend/ObdFaultCode.Api
# Swagger UI: http://localhost:5000/swagger
```

On first start this creates `fault-codes.db` (SQLite) in the working
directory and seeds it from `Data/fault-codes.json`; later starts re-sync
the seed file into it. Override the location with the
`ConnectionStrings:FaultCodes` setting.

For the lookup UI (Node.js required), with the API running:

```bash
cd frontend
npm install
npm run dev
# UI: http://localhost:5173  (a code can be shared as ?code=P0300)
```

## Tests

```bash
dotnet test backend/ObdFaultCode.sln
cd frontend && npm test && npm run build
```

Catalogue tests run against real in-memory SQLite seeded from the shipped
seed file, covering code normalisation, malformed/unknown input, catalogue
completeness in both languages (including a definition source on every
entry and Hebrew causes mirroring English 1:1), filtering, Hebrew text
search, literal-wildcard search, seeder idempotency / drift repair, and
upgrading a database created before the `Source`/Hebrew columns existed. Integration tests boot the real app against a throwaway
SQLite file and check the HTTP contract (200 with a plain-language entry,
lowercase codes, 404 problem detail, severity filtering, systems list,
seeded catalogue). The Vitest suite covers the UI's API client: filter URL
building, code encoding, problem-detail surfacing and the unreachable-API
case.

## Roadmap

- Keep growing coverage of generic codes (40 so far, each with its definition source, in English and Hebrew)

## License

MIT — see [LICENSE](LICENSE).

# OBD Fault-Code API

A small ASP.NET Core API that explains generic OBD-II diagnostic trouble
codes (DTCs) in plain language: what the code means, how urgent it is, the
common causes, and whether it is sensible to keep driving.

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
- In-memory catalogue service (26 generic codes across the Powertrain, Body,
  Chassis and Network families) — persistence is a planned next step
- xUnit tests: catalogue unit tests + API integration tests through
  `WebApplicationFactory`
- GitHub Actions CI (build + test)

## Architecture

```
backend/
├── ObdFaultCode.Api/
│   ├── Controllers/FaultCodesController.cs   # HTTP surface
│   ├── Models/FaultCode.cs                   # DTO + Severity enum
│   └── Services/FaultCodeCatalogue.cs        # seed data, normalisation, search
└── ObdFaultCode.Tests/
    ├── FaultCodeCatalogueTests.cs            # unit tests
    └── ApiIntegrationTests.cs                # end-to-end HTTP tests
```

Design choices worth noting:

- **Input normalisation**: `p0300`, ` P0300 ` and `P0300` all resolve,
  because codes arrive from scanners and handwriting. Malformed input is a
  clean 404 problem detail, never a crash and never a guessed answer.
- **Severity as a first-class field** (`Low` / `Medium` / `High` /
  `Critical`), serialised as a string, so clients can sort and warn
  sensibly.
- **Every entry is complete by test**: a unit test fails if any catalogue
  entry lacks a title, explanation, causes or drive advice, or if codes
  are duplicated.

## Endpoints

| Endpoint | Returns |
|----------|---------|
| `GET /api/fault-codes` | All codes; filter with `?system=`, `?severity=`, `?search=` |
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
  "plainExplanation": "One or more cylinders are misfiring at random rather than one cylinder consistently, so combustion is uneven.",
  "severity": "High",
  "commonCauses": ["Worn spark plugs or ignition coils", "Fuel delivery problem", "Vacuum leak or low compression"],
  "driveAdvice": "Avoid high load and long drives; a flashing check-engine light means slow down and stop safely."
}
```

## How to run

Prerequisite: .NET 8 SDK.

```bash
dotnet run --project backend/ObdFaultCode.Api
# Swagger UI: http://localhost:5000/swagger
```

## Tests

```bash
dotnet test backend/ObdFaultCode.sln
```

Unit tests cover code normalisation, malformed/unknown input, catalogue
completeness, and filtering; integration tests boot the real app and check
the HTTP contract (200 with a plain-language entry, lowercase codes, 404
problem detail, severity filtering, systems list).

## Roadmap

- Persist the catalogue with EF Core + SQLite and seed it from data files
- Grow coverage of generic codes, with a source noted per entry
- A small React/TypeScript lookup UI on top of the API
- Hebrew explanations alongside the English ones

## License

MIT — see [LICENSE](LICENSE).

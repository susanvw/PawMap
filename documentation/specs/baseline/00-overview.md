# PawMap system baseline: overview

- **Status:** Proposed baseline, awaiting Susan's approval
- **Reconstructed:** 2026-12-16 by Claude, from `main` at `aff62cd` (code, tests, configuration, specs 0001–0014, website pages and store listing)
- **Companion audit:** [audit-2026-12-16](../../audit-2026-12-16.md)

> **Updated 2026-12-25:** requirement rows were checked against the code after [spec 0015](../0015-audit-remediation.md). Line numbers in rows that didn't change may be out of date. Open work is in the [backlog](../../backlog.md); finding history is in the [register](../../audit-2026-12-16.md).
>
> **Updated 2026-12-26** for [0016](../0016-backlog-remediation.md), [0017](../0017-block-posters-and-terms.md) and [0018](../0018-report-list.md). Tests named `screens.test.tsx` are now in `ReportScreen.test.tsx` and `MapScreen.test.tsx`.

## How this baseline fits the existing spec process

PawMap already has a spec-driven workflow ([specs README](../README.md)): every change is a numbered feature spec (`NNNN-*.md`) that is drafted, approved and implemented. Those feature specs are **change records**. Each one describes a delta, and several have been partly superseded (0002 by 0009/0010, 0008 by 0010, the `Status` values of 0001 by 0013).

This baseline is the **consolidated current-state specification**: what the whole system is required to do today, in one place, with stable requirement IDs. It does not replace the feature-spec workflow:

1. New work still starts as a numbered feature spec.
2. When a feature spec is implemented, the affected baseline files are updated in the same commit, and the feature spec's requirement IDs are added to the traceability matrix.
3. If the baseline and a feature spec disagree, the later approved document wins, and the disagreement is logged in the [findings register](../../audit-2026-12-16.md).

### Files

| File | Contents |
| --- | --- |
| [00-overview.md](00-overview.md) | Product, roles, system context, inventories, glossary, coverage |
| [01-mobile-app.md](01-mobile-app.md) | Mobile app: screens, journeys, functional, UX and accessibility requirements, states, edge cases |
| [02-api.md](02-api.md) | API: endpoint contracts, validation, errors, rate limits, API requirements |
| [03-data-model.md](03-data-model.md) | Entities, columns, indexes, lifecycle, retention, migrations |
| [04-security-and-privacy.md](04-security-and-privacy.md) | Identity model, authorisation, threat model, security and privacy requirements, published privacy statements |
| [05-platform-and-operations.md](05-platform-and-operations.md) | Integrations, configuration, environments, deployment, CI/CD, observability |
| [06-non-functional.md](06-non-functional.md) | Performance, reliability, accessibility, compatibility, maintainability (with explicit unknowns) |
| [Findings register](../../audit-2026-12-16.md) | Findings with status and tests, decisions and open questions (the planned files 07 and 08 were never written) |

### Classification legend

Every requirement carries one classification:

| Code | Meaning |
| --- | --- |
| **D·V** | Documented in an approved feature spec **and** verified in the current code (and tests where noted). |
| **D** | Documented in an approved feature spec or published page, but **not** (or not fully) met by the code. A gap. |
| **V** | Verified current behaviour with no approved spec behind it. Needs approval or rejection. |
| **I** | Inferred requirement: strongly suggested by the product, code or published statements, not yet approved. |
| **O** | Open: cannot be decided from the evidence; see the open questions. |

"Verified" means read in the code, and, where a test is cited, covered by that test. In this audit the API tests were built but **not run** (no Postgres was running), and nothing was run on a device. See the audit's coverage section.

Priority: **Must**, **Should**, **Could**, **Won't (now)**. For D·V items the priority is taken from the approved spec (acceptance criteria are Must). For I and O items the priority is a proposal.

Requirement ID prefixes:

| Prefix | Area |
| --- | --- |
| `MOB-FR`, `MOB-UX`, `MOB-A11Y` | Mobile app functional, UX, accessibility |
| `API-FR` | API behaviour and contracts |
| `API-BR` | Business rules enforced by the API |
| `DATA` | Data model and lifecycle |
| `SEC`, `PRIV` | Security and privacy |
| `INT` | External integrations |
| `OPS` | Configuration, deployment, CI/CD, observability |
| `NFR` | Non-functional |

## Product overview

PawMap helps reunite lost pets with their owners as quickly as possible (README). Anyone can, without an account:

- post a **found** pet (photo, species, optional comment, pinned at their current GPS position);
- post a **lost** pet (photo from camera or library, species, optional name and description, pinned where it was last seen);
- optionally add a public **phone number and/or email** so others can call, text or email them;
- browse lost and found pets on a **map** of the visible area, filtered by kind and species;
- **flag** a report that looks wrong;
- from the phone that posted it, **mark a report reunited** or **delete** it.

An operator moderates reports through key-protected `/admin` endpoints with `curl`.

Distribution: Google Play (internal testing track) and TestFlight via EAS (spec 0011). Market signals in the code point at South Africa (POPIA in the privacy policy, the lost-pet map's fallback region over South Africa), but no target market is documented (see Q-10).

## Users, roles and permissions

There are no accounts. Identity is limited to an anonymous per-install **device id** (spec 0013) and an operator **admin key** (spec 0007).

| Role | Who | How identified | Can |
| --- | --- | --- | --- |
| Viewer | Anyone with the app (or anyone calling the API) | Nobody: anonymous | See open, non-hidden reports from the last 30 days (found) or 60 days (lost); see any non-hidden report by id; see public contact details; flag a report |
| Poster | Someone who submitted a report (finder or owner) | `X-Device-Id` header, matched on its SHA-256 hash | Everything a viewer can, plus list own reports (including reunited), mark own report reunited, delete own report |
| Operator | Susan | `X-Admin-Key` header equal to `ADMIN_API_KEY` | List all reports with flags (500 newest), hide or unhide, delete any report and its photo |

Permission matrix (verified in `api/FoundPetEndpoints.cs`, `api/AdminEndpoints.cs`):

| Action | Endpoint | Viewer | Poster (own report) | Operator |
| --- | --- | --- | --- | --- |
| Create report | `POST /found-pets` | Yes (rate limited) | n/a | (no admin create) |
| List reports in an area | `GET /found-pets` | Yes | Yes | Yes |
| Get one report | `GET /found-pets/{id}` | Yes, unless hidden | Same | via admin list |
| Flag | `POST /found-pets/{id}/flags` | Yes, unless hidden | Yes (no self-flag check) | n/a |
| List own reports | `GET /my-reports` | n/a | Yes, except hidden | n/a |
| Mark reunited | `PATCH /found-pets/{id}` | No (404) | Yes, unless hidden | No admin equivalent |
| Delete | `DELETE /found-pets/{id}` | No (404) | Yes, unless hidden | `DELETE /admin/found-pets/{id}` |
| Hide / unhide | `PATCH /admin/found-pets/{id}` | No | No | Yes |

## System context

```mermaid
flowchart LR
  subgraph Phone["Phone (iOS / Android)"]
    App["PawMap app<br/>Expo SDK 57, RN 0.86"]
    SS[("Secure store:<br/>device id")]
    Maps["Apple Maps (iOS)<br/>Google Maps SDK (Android)"]
  end
  App --> SS
  App --> Maps
  App -- "HTTPS JSON + multipart" --> API
  App -- "HTTPS image GET" --> CDN
  App -- "open in browser" --> Web["svwdesign.com/pawmap<br/>privacy, support, deletion"]
  subgraph Render["Render (Docker web service)"]
    API["PawMap API<br/>ASP.NET Core .NET 10 Minimal API"]
  end
  API -- "EF Core 10 / Npgsql" --> DB[("Neon Postgres")]
  API -- "upload / destroy" --> CDN["Cloudinary<br/>pawmap/found-pets"]
  Admin["Operator (curl)"] -- "X-Admin-Key" --> API
  GH["GitHub Actions"] -- "ci.yml: build, test, tsc" --> GH
  GH -- "release.yml: eas build --auto-submit" --> EAS["Expo EAS"] --> Stores["Play internal track / TestFlight"]
  GHRepo["GitHub main"] -- "autoDeploy" --> Render
```

## Application and component inventory

| ID | Component | Path | Technology (verified versions) | Purpose | Deployed to |
| --- | --- | --- | --- | --- | --- |
| C1 | Mobile app | `app/` | Expo `~57.0.34`, React Native `0.86.3`, React `19.2.3`, TypeScript `~6.0.3` (strict), `react-native-maps 1.27.2`, `expo-image-picker`, `expo-location`, `expo-secure-store` `~57` | The only client | iOS (TestFlight), Android (Play internal) via EAS |
| C2 | API | `api/` | .NET `net10.0` Minimal API, EF Core 10 (`Microsoft.EntityFrameworkCore.Design 10.0.10`), `Npgsql.EntityFrameworkCore.PostgreSQL 10.0.4` (relational), `CloudinaryDotNet 1.29.3` | All server behaviour | Render, Docker (`api/Dockerfile`) |
| C3 | API tests | `api.Tests/` | xUnit 2.x, `Microsoft.AspNetCore.Mvc.Testing 10.0.*`, real Postgres per test | Integration tests | CI only |
| C4 | Database | `api/Migrations/` | PostgreSQL (Neon in production, `postgres:17` locally and in CI) | Reports and flags | Neon |
| C5 | Photo storage | `api/PhotoStorage.cs` | Cloudinary (production), local `wwwroot/photos` (development) | Report photos | Cloudinary |
| C6 | Website pages | `public/pawmap/` in the `website` repository | Static HTML | Privacy policy, support, data deletion (store requirements) | svwdesign.com (uploaded by hand) |
| C7 | CI/CD | `.github/workflows/`, `render.yaml`, `app/eas.json` | GitHub Actions, Render Blueprint, EAS Build/Submit | Build, test, release | GitHub, Render, Expo |
| C8 | Local dev infra | `docker-compose.yml` | `postgres:17` on port 5433 | Local database | Developer machine |

The API runs one background job, the daily deletion of old reports (`RetentionService.cs`). There are no shared libraries, queues, schedulers, push notifications or web frontends. The API has no OpenAPI/Swagger document.

## Feature inventory

| Feature | Feature spec(s) | Mobile reqs | API reqs | Data | Status |
| --- | --- | --- | --- | --- | --- |
| F1 Report a found pet | 0001, 0005, 0006, 0012 | MOB-FR-001–014 | API-FR-001–012 | DATA-001 | Implemented |
| F2 Report a lost pet | 0012 | MOB-FR-015–019 | API-FR-001–012 | DATA-001 | Implemented |
| F3 Contact details | 0014 | MOB-FR-020–023 | API-FR-030–032 | DATA-001 | Implemented |
| F4 Map of reports | 0002, 0009, 0010, 0012 | MOB-FR-030–045 | API-FR-013–022 | DATA-004 | Implemented |
| F5 Flag a report / moderation | 0007 | MOB-FR-050–053 | API-FR-040–046, API-FR-060–066 | DATA-002 | Implemented; blocking and alerts in 0016 and 0017 |
| F6 Manage own reports | 0013 | MOB-FR-060–067 | API-FR-050–056 | DATA-001 | Implemented |
| F7 Slow or sleeping server | 0005 | MOB-FR-070–076 | API-FR-070 | — | Implemented |
| F8 Abuse limits | 0006 | MOB-FR-074 | API-FR-080–086 | — | Implemented; client IP unverified |
| F9 App shell and accessibility | 0003 | MOB-UX-*, MOB-A11Y-* | — | — | Implemented |
| F10 Store release, legal pages, CI | 0011 | MOB-FR-080–081 | — | — | Implemented; pages live (checked 2026-12-27) |
| F11 Platform and deployment | 0004, 0010 | — | — | — | Implemented; **not deployed** (OPS-006) |

## Glossary

| Term | Meaning |
| --- | --- |
| Report | A lost or found pet post. Stored in table `FoundPets` (entity `FoundPet`) for both kinds. |
| Kind | `Found` or `Lost`. |
| Status | `Open` or `Reunited` (string column). |
| Hidden | Removed from all public endpoints by moderation (auto-hide or operator). |
| Flag | A viewer's "Report a problem" on a report. Table `ReportFlags`. |
| Device id | Random 32-hex-character id generated per app install and stored in the platform secure store. Sent as `X-Device-Id` (owner actions) and in the flag body. |
| Owner device hash | SHA-256 hex of the device id, stored on reports created with the header. |
| Review | An operator `PATCH /admin/found-pets/{id}` with `hidden`; sets `ReviewedAt` and restarts the auto-hide count. |
| Listing window | 30 days for found, 60 days for lost, by `CreatedAt`, unless `since` is given. |
| Cold start | Render free tier sleeping; first request can take about a minute. |

## Specification coverage matrix

| Area | Mobile | API | Data | Security | Ops | NFR | Tests | Notes |
| --- | --- | --- | --- | --- | --- | --- | --- | --- |
| F1 Found report | ✔ | ✔ | ✔ | ✔ | — | ✔ | API and app | |
| F2 Lost report | ✔ | ✔ | ✔ | ✔ | — | ✔ | API only | |
| F3 Contact | ✔ | ✔ | ✔ | ✔ | — | — | API only | Retention: 0015 |
| F4 Map | ✔ | ✔ | ✔ | ✔ | — | ✔ | API only | |
| F5 Moderation | ✔ | ✔ | ✔ | ✔ | ✔ | — | API only | Abuse model: 0015 |
| F6 Own reports | ✔ | ✔ | ✔ | ✔ | — | — | API only | |
| F7 Slow server | ✔ | ✔ | — | — | ✔ | ✔ | None | Retry tested in the app |
| F8 Rate limits | ✔ | ✔ | — | ✔ | ✔ | — | API only | Proxy IP unverified |
| F9 Shell / a11y | ✔ | — | — | — | — | ✔ | None | |
| F10 Release / legal | ✔ | — | — | ✔ | ✔ | — | None | |
| F11 Platform | — | ✔ | ✔ | ✔ | ✔ | ✔ | Partial | |
| Admin | — | ✔ | ✔ | ✔ | ✔ | — | API only | No admin UI (by decision) |

Nothing in the repository is outside this matrix. Not specified anywhere and recorded as open: backups and restore, monitoring and alerting, target markets and localisation, minimum OS versions, performance targets.

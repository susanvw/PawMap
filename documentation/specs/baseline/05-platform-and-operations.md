# PawMap platform, integrations and operations

- **Status:** Proposed baseline, 2026-12-16. Classification legend in [00-overview](00-overview.md#classification-legend).
- **Evidence:** `render.yaml`, `api/Dockerfile`, `api/Program.cs`, `api/Database.cs`, `docker-compose.yml`, `.github/workflows/*`, `app/eas.json`, `app/app.config.js`, README.

## 1. Environments

| Environment | API | Database | Photos | App | Config source |
| --- | --- | --- | --- | --- | --- |
| Local development | `dotnet run`, `http://localhost:5288` | docker-compose `postgres:17` on 5433 (or a Neon branch via user secrets) | `api/wwwroot/photos` | `npx expo start`, API from `EXPO_PUBLIC_API_URL` or LAN IP fallback `192.168.1.103:5288` (`config.ts:9`) | `appsettings.Development.json`, user secrets |
| Test (CI) | `WebApplicationFactory`, environment `Testing` | Postgres service container, one database per test | `FakePhotoStorage` | `tsc --noEmit` only | `PAWMAP_TEST_DB` |
| Preview builds | Production API | Production | Production | EAS `preview` profile (internal distribution) | `eas.json` |
| Production | Render web service `pawmap-api` (Docker, `ASPNETCORE_ENVIRONMENT=Production`) | Neon | Cloudinary | EAS `production`, Play internal track / TestFlight | Render env vars, EAS env vars |

There is no staging environment: preview builds talk to production data (Q-12).

## 2. Configuration

| Setting | Where | Required | Default | Purpose |
| --- | --- | --- | --- | --- |
| `ConnectionStrings:Default` / `DATABASE_URL` | env / user secrets | Yes (startup fails without) | — | Postgres; URL form converted, `channel_binding` dropped |
| `CLOUDINARY_URL` | env | Yes in production (**not enforced**) | unset → local disk | Photo storage |
| `ADMIN_API_KEY` | env (Render-generated) | No | unset → admin 404 | Moderation |
| `PORT` | Render | No | — | Listen on `0.0.0.0:$PORT`; else `ASPNETCORE_HTTP_PORTS=8080` (Dockerfile) |
| `RateLimits:*` | env | No | 5 / 20 / 120 / 10 / 30 | Spec 0006, 0013 |
| `Moderation:AutoHideFlagCount` | env | No | 3 | Spec 0007 |
| `FoundPetsList:MaxResults`, `DefaultDays`, `LostDefaultDays` | env | No | 200 / 30 / 60 | Specs 0009, 0012 |
| `ForwardedHeaders:ForwardLimit` | env | No | 1 | Spec 0006 |
| `EXPO_PUBLIC_API_URL` | `eas.json` | Yes for builds | LAN IP | App API base |
| `GOOGLE_MAPS_ANDROID_API_KEY` | EAS env var | Yes for Android | — | Spec 0010 |
| `EXPO_TOKEN`, `EXPO_ASC_*`, `EXPO_APPLE_TEAM_ID` | GitHub secrets | `EXPO_TOKEN` yes | — | Spec 0011 |
| `submit.production.ios.ascAppId` | `eas.json` | Yes for iOS submit | **missing** | Spec 0011 |

Options are bound with `Configure<T>` / `Get<T>` without validation; invalid values (e.g. `MaxResults = 0`) are accepted.

## 3. Integrations

| ID | Provider | Purpose | Data exchanged | Auth | Failure behaviour (verified) | Timeouts / retries |
| --- | --- | --- | --- | --- | --- | --- |
| INT-RENDER | Render | Hosts the API; TLS termination; health checks | All API traffic | Dashboard | Free tier sleeps ~15 min idle; first request ~1 min (spec 0005) | n/a |
| INT-NEON | Neon Postgres | Reports and flags | All report data | Connection string with password | Unhandled exception → 500; startup migration failure stops the app | Npgsql defaults; no retry strategy (`EnableRetryOnFailure` not set) |
| INT-CLOUD | Cloudinary | Store, serve and delete photos | Photo bytes, public id | `CLOUDINARY_URL` (key + secret) | Upload or delete error → `InvalidOperationException` → 500; create leaves nothing, delete keeps the row | SDK defaults; no cancellation |
| INT-MAPS-IOS | Apple Maps | Map tiles on iOS | Map viewport (by the OS) | None | Native | n/a |
| INT-MAPS-AND | Google Maps SDK for Android | Map tiles | Map viewport | API key restricted to package + SHA-1 (spec 0010) | Without key: blank map (not handled in app) | n/a |
| INT-EAS | Expo EAS Build/Submit | Builds and store submission | Source, credentials | `EXPO_TOKEN`, ASC key | Workflow fails | n/a |
| INT-STORES | Google Play, App Store Connect | Distribution | Builds, listing | Service account / ASC key | — | — |
| INT-WEB | svwdesign.com | Legal and help pages | None (links) | — | Browser shows error | — |
| INT-OS | `tel:`, `sms:`, `mailto:` | Contact | Phone/email | — | Errors swallowed | — |

Integration requirements:

| ID | Requirement | Class | Pri |
| --- | --- | --- | --- |
| INT-001 | Photos shall be stored in Cloudinary in production and survive redeploys. | D·V | Must (0004 AC4) |
| INT-002 | The Android build shall include a Google Maps key from an EAS env var, never committed. | D·V | Must (0010 AC1) |
| INT-003 | Cloudinary and database failures shall return a problem-details 5xx and be logged with context. | I | Should |
| INT-004 | Deleting a photo shall make it unavailable at its public URL within [time]. | O | Must (SEC-004) |
| INT-005 | Provider free-tier limits (Render hours, Neon storage/compute, Cloudinary credits) shall be monitored. | O | Should (Q-09) |

## 4. Build, deploy and release

| Pipeline | Trigger | Steps | Gate |
| --- | --- | --- | --- |
| `ci.yml` | Push to `main`, manual | API: `dotnet test` against Postgres 17. App: `npm ci`, `tsc --noEmit` | None downstream |
| Render auto-deploy | Push to `main` (`autoDeploy: true`) | Docker build, start, `Migrate()`, health check `/health` | **Not gated on CI** (OPS-001) |
| `release.yml` | Tag `release-*`, manual (any ref) | Matrix android/ios: `npm ci`, `eas build --profile production --non-interactive [--auto-submit]` | Not gated on CI (OPS-004) |

| ID | Requirement | Class | Pri | Evidence |
| --- | --- | --- | --- | --- |
| OPS-REQ-001 | Every push to `main` shall run the API tests and the app type check. | D·V | Must | 0011 AC5 |
| OPS-REQ-002 | A `release-*` tag shall build both apps on EAS and submit Android to the internal track (draft) and iOS to TestFlight. | D·V (iOS submit blocked by missing `ascAppId`) | Must | 0011 AC4, AC6 |
| OPS-REQ-003 | The API shall deploy to production only after CI passes. | I | Should | OPS-001 |
| OPS-REQ-004 | Migrations shall run once per deploy and be compatible with the previous version. | I | Should | DATA-REQ-011 |
| OPS-REQ-005 | Dependencies (NuGet, npm, Actions) shall be pinned or locked, and checked for known vulnerabilities. | I | Should | Test packages float (`10.0.*`, `2.*`), `eas-version: latest`, Actions by tag; no Dependabot |
| OPS-REQ-006 | The health check shall reflect database availability [or stay liveness-only]. | O | Could | `/health` is liveness only |

## 5. Observability

| Item | Current state | Requirement | Class |
| --- | --- | --- | --- |
| API logs | Default console logging; rate-limit warnings with IP | Structured logs with request id, no PII beyond IP | I |
| Unhandled exceptions | Logged by the host; empty 500 | Problem details + correlation id (API-FR-071) | I |
| Metrics / alerting | None | Alert on 5xx rate, auto-hidden reports, quota use | O (Q-05, Q-09) |
| App crash reporting | None (0011 out of scope) | Decide on a crash reporter compatible with the privacy policy | O (Q-13) |
| Audit trail | `ReviewedAt` only; no record of who/when deleted | Admin action log | O |

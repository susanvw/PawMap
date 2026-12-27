# PawMap

Help reunite lost pets with their owners as quickly as possible.

Post a lost or found pet with a photo and a place, see reports near you on a map or in a list, contact the person who posted, and mark a pet as home. There are no accounts. PawMap has not been released yet: the [backlog](documentation/backlog.md) says what is left.

## Projects

- `app/` — React Native (Expo) mobile app
- `api/` — ASP.NET 10 Minimal API, Postgres via EF Core
- `api.Tests/` — API integration tests (xUnit)
- `docker-compose.yml` — local Postgres
- `render.yaml` — Render Blueprint for deploying the API

## Branches

All work is committed directly to `main`.

## How we work

PawMap uses spec-driven development: every feature starts as an approved spec in [`documentation/specs/`](documentation/specs/README.md) before any code is written.

## Documentation

More docs, including the latest audit, are in [`documentation/`](documentation/README.md).

## Running locally

Start Postgres:

```bash
docker compose up -d
```

Run the API (from `api/`):

```bash
dotnet run
```

In Development the API connects to the docker-compose database (see `appsettings.Development.json`). To use a Neon branch instead, set the connection string in user secrets; either Npgsql format or Neon's `postgresql://` URL works:

```bash
dotnet user-secrets set ConnectionStrings:Default "postgresql://user:pass@ep-xxx.neon.tech/pawmap?sslmode=require"
```

If you still have the old SQL Server connection string in user secrets, remove it with `dotnet user-secrets remove ConnectionStrings:Default`, since user secrets override `appsettings.Development.json`.

Check it's up:

```bash
curl http://localhost:5288/health
```

The API applies EF Core migrations automatically on startup, so `dotnet run` is enough — no manual migration step. Photos are saved to `api/wwwroot/photos` unless `CLOUDINARY_URL` is set.

## Deploying the API (Render + Neon + Cloudinary)

1. Create a Neon project and copy its connection string.
2. Create a Cloudinary account and copy the `CLOUDINARY_URL` from its dashboard. Render's disk is wiped on every deploy, so photos must live in Cloudinary.
3. In Render, choose **New > Blueprint** and point it at this repo. It reads `render.yaml`, builds `api/Dockerfile`, and asks for `DATABASE_URL` (the Neon string), `CLOUDINARY_URL` and `Moderation__AlertWebhookUrl` (optional: a Slack or Discord webhook that tells you when a report is hidden).
4. The service URL should be `https://pawmap-svw-api.onrender.com`. If Render gives it a different name, update `EXPO_PUBLIC_API_URL` in `app/eas.json`. (The plain `pawmap-api.onrender.com` name is taken by a different app, which is why the map failed to load in December 2026.) After deploying, open `/health` on the new address and check it says `"status":"healthy"`, then check `/health/ready`, which also needs the database. Point uptime monitoring at `/health/ready`; Render itself uses `/health`.

The app reads its API address from `EXPO_PUBLIC_API_URL`, which `app/eas.json` sets for the preview and production builds. In local development it falls back to the LAN IP in `app/config.ts`.

## Releasing to Google Play and TestFlight

Releases are started by hand (spec 0016): on GitHub, open **Actions > Release > Run workflow**. [`release.yml`](.github/workflows/release.yml) runs all API and app checks, builds both apps on EAS and sends them to TestFlight and the Play internal testing track (as a draft). A push never builds the app, which saves the monthly builds of the free Expo plan.

Every push to `main` and every pull request runs [`ci.yml`](.github/workflows/ci.yml): API tests, a start of the API's Docker image, and the app's type check, lint and tests. Render deploys the API only after it passes.

One-off setup:

1. **Expo:** create an access token (expo.dev > Account settings > Access tokens) and add it on GitHub as the repository secret `EXPO_TOKEN`.
2. **Google Maps (Android):** add the key as an EAS environment variable `GOOGLE_MAPS_ANDROID_API_KEY` for the production environment (see spec 0010).
3. **Google Play:** create the app in Play Console with package `com.svwdesign.pawmap` and upload the first `.aab` by hand (Google doesn't accept the first one through its API). Give the service account release access to the app, and make sure its JSON key is in expo.dev > project > Credentials > Android > Google Service Account Key.
4. **Apple:** done. Signing credentials are in EAS and the App Store Connect app id is in `app/eas.json`.

Build numbers increase automatically. Store listing text and privacy answers are in [`documentation/store-listing.md`](documentation/store-listing.md). The privacy policy and support pages the stores link to live on svwdesign.com; their HTML is in `public/pawmap/` in the `website` repository (privacy, support, terms and account-deletion pages).

## API

Behaviour is specified in [`documentation/specs/`](documentation/specs/README.md).

- `GET /health`: health check (not rate limited). `GET /health/ready` also checks the database (503 when it can't be reached)
- `POST /found-pets`: multipart form: `kind` (Found/Lost, default Found), `species` (Dog/Cat/Other), `petName` (optional, max 50), `latitude`, `longitude`, `photo` (JPEG/PNG/WebP/HEIC, max 10 MB), `comment` (optional, max 500 chars), `contactPhone` and `contactEmail` (optional, public). Send the `X-Device-Id` header so the poster can manage the report later, and an `Idempotency-Key` so a resend doesn't create a duplicate. Invalid input returns a 400 validation problem. Limited to 5 per 10 minutes and 20 per day per IP (429 with `Retry-After`).
- `GET /found-pets?minLat=&minLng=&maxLat=&maxLng=&since=&kind=&species=`: open (not reunited) reports in a map area (all four box values or none), from the last 30 days for found and 60 days for lost unless `since` is given, newest first, at most 200. `X-Truncated: true` means more matched. `hasContact` says whether there are contact details, which are only in the single report. With `X-Device-Id`, posters hidden by that device are left out.
- `GET /found-pets/{id}`: a single report with its contact details (404 if hidden)
- `POST /found-pets/{id}/hide-poster` and `DELETE /hidden-posters`: stop or start showing a poster's reports to this `X-Device-Id`
- `GET /my-reports`, `PATCH /found-pets/{id}` with `{ "status": "Reunited" }`, `DELETE /found-pets/{id}`: the poster's own reports, identified by the `X-Device-Id` header (404 for anyone else's). `/my-reports` returns 100 at a time; `?before=<id>` gets older ones. Limited to 30 changes per hour per IP.
- `POST /found-pets/{id}/flags`: JSON `{ "reason": "Spam|Inappropriate|WrongLocation|Other", "deviceId": "..." }`. Flags from three different networks hide the report until it's reviewed.

### Moderation

The `/admin` endpoints need the `X-Admin-Key` header to match `ADMIN_API_KEY` (Render generates it; without it they return 404).

```bash
export KEY=...   # from Render > pawmap-svw-api > Environment
curl -H "X-Admin-Key: $KEY" "https://pawmap-svw-api.onrender.com/admin/found-pets?flagged=true"
curl -X PATCH -H "X-Admin-Key: $KEY" -H "Content-Type: application/json" -d '{"hidden":false}' https://pawmap-svw-api.onrender.com/admin/found-pets/123
curl -X DELETE -H "X-Admin-Key: $KEY" https://pawmap-svw-api.onrender.com/admin/found-pets/123

# Stop the poster of a report from posting again. Do this before deleting the report.
curl -X POST -H "X-Admin-Key: $KEY" https://pawmap-svw-api.onrender.com/admin/found-pets/123/block-poster
curl -H "X-Admin-Key: $KEY" https://pawmap-svw-api.onrender.com/admin/blocked-posters
curl -X DELETE -H "X-Admin-Key: $KEY" https://pawmap-svw-api.onrender.com/admin/blocked-posters/1   # unblock
# All reports from one poster: use the "poster" value from the list.
curl -H "X-Admin-Key: $KEY" "https://pawmap-svw-api.onrender.com/admin/found-pets?poster=..."
```

### Settings

Optional environment variables on Render (defaults in brackets): `RateLimits__ReportsPer10Minutes` (5), `RateLimits__ReportsPerDay` (20), `RateLimits__ReadsPerMinute` (120), `RateLimits__FlagsPerHour` (10), `Moderation__AutoHideFlagCount` (3), `FoundPetsList__MaxResults` (200), `FoundPetsList__DefaultDays` (30), `FoundPetsList__LostDefaultDays` (60), `FoundPetsList__MyReportsPageSize` (100), `Moderation__AlertWebhookUrl` (none), `RateLimits__OwnerActionsPerHour` (30), `RateLimits__AdminPerMinute` (30), `Retention__DaysAfterListing` (90), `Retention__Enabled` (true), `ForwardedHeaders__ForwardLimit` (1).

### Tests

The API tests in `api.Tests/` run against a real Postgres, creating and dropping a database per test. With `docker compose up -d` running:

```bash
cd api.Tests && dotnet test
```

Set `PAWMAP_TEST_DB` to use another server (a connection string without `Database=`).

Run the app (from `app/`):

```bash
npm install
npx expo start
```

Check it with `npm run typecheck`, `npm run lint` and `npm test`.

The map uses native maps (spec 0010): Apple Maps on iOS, and Google Maps on Android. Android builds need `GOOGLE_MAPS_ANDROID_API_KEY`, which is stored as an EAS environment variable and never committed. See spec 0010 for how to create the key.

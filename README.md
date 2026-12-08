# PawMap

Help reunite lost pets with their owners as quickly as possible.

## Milestone 1

Prove the core workflow: report a found pet (photo + GPS + optional comment) and see it on a map.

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
3. In Render, choose **New > Blueprint** and point it at this repo. It reads `render.yaml`, builds `api/Dockerfile`, and asks for `DATABASE_URL` (the Neon string) and `CLOUDINARY_URL`.
4. The service URL should be `https://pawmap-api.onrender.com`. If Render gives it a different name, update `EXPO_PUBLIC_API_URL` in `app/eas.json`.

The app reads its API address from `EXPO_PUBLIC_API_URL`, which `app/eas.json` sets for the preview and production builds. In local development it falls back to the LAN IP in `app/config.ts`.

## API

Behaviour is specified in [`documentation/specs/`](documentation/specs/README.md).

- `GET /health`: health check (not rate limited)
- `POST /found-pets`: multipart form: `species` (Dog/Cat/Other), `latitude`, `longitude`, `photo` (JPEG/PNG/WebP/HEIC, max 10 MB), `comment` (optional, max 500 chars). Invalid input returns a 400 validation problem. Limited to 5 per 10 minutes and 20 per day per IP (429 with `Retry-After`).
- `GET /found-pets?minLat=&minLng=&maxLat=&maxLng=&since=`: reports in a map area (all four box values or none), from the last 30 days unless `since` is given, newest first, at most 200. `X-Truncated: true` means more matched.
- `GET /found-pets/{id}`: a single report (404 if hidden)
- `POST /found-pets/{id}/flags`: JSON `{ "reason": "Spam|Inappropriate|WrongLocation|Other", "deviceId": "..." }`. Three flags hide the report until it's reviewed.

### Moderation

The `/admin` endpoints need the `X-Admin-Key` header to match `ADMIN_API_KEY` (Render generates it; without it they return 404).

```bash
export KEY=...   # from Render > pawmap-api > Environment
curl -H "X-Admin-Key: $KEY" "https://pawmap-api.onrender.com/admin/found-pets?flagged=true"
curl -X PATCH -H "X-Admin-Key: $KEY" -H "Content-Type: application/json" -d '{"hidden":false}' https://pawmap-api.onrender.com/admin/found-pets/123
curl -X DELETE -H "X-Admin-Key: $KEY" https://pawmap-api.onrender.com/admin/found-pets/123
```

### Settings

Optional environment variables on Render (defaults in brackets): `RateLimits__ReportsPer10Minutes` (5), `RateLimits__ReportsPerDay` (20), `RateLimits__ReadsPerMinute` (120), `RateLimits__FlagsPerHour` (10), `Moderation__AutoHideFlagCount` (3), `FoundPetsList__MaxResults` (200), `FoundPetsList__DefaultDays` (30), `ForwardedHeaders__ForwardLimit` (1).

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

Type-check with `npm run typecheck`. The map uses a bundled copy of Leaflet (`app/vendor/leaflet.ts`); after changing the `leaflet` version, run `npm run vendor:leaflet`. Production map tiles are set with `EXPO_PUBLIC_MAP_TILE_URL` and `EXPO_PUBLIC_MAP_ATTRIBUTION` (see spec 0008).

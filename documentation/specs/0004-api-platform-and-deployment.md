# 0004: API platform, configuration and deployment

- **Status:** Implemented in code; first production deploy not yet done
- **Later changes:** since [0015](0015-audit-remediation.md), production needs `CLOUDINARY_URL` and `NETWORK_HASH_KEY` to start. Still not deployed on 2026-12-25 (OPS-006 in the [backlog](../backlog.md)).
- **Author / date:** Written after the fact, 2026-12-08, from the existing code
- **Approved by / date:** Susan (database choice 2026-11-21; PR #6 merged 2026-11-22)
- **Milestone:** 1

## Problem

The API has to run locally for development and on hosted infrastructure for real users, with photos stored somewhere that survives redeploys.

## Acceptance criteria

1. The API is an ASP.NET (.NET 10) Minimal API using EF Core with Postgres (Npgsql).
2. The connection string is read from `ConnectionStrings:Default`, falling back to `DATABASE_URL`. Both Npgsql `key=value` strings and `postgres://` / `postgresql://` URLs work; URL query options such as `sslmode` are kept, and `channel_binding` is dropped. With neither set, startup fails with a message saying what to set.
3. EF Core migrations are applied automatically on startup.
4. When `CLOUDINARY_URL` is set, photos are uploaded to Cloudinary (folder `pawmap/found-pets`) and stored as HTTPS URLs. Otherwise they're saved to `api/wwwroot/photos` and served as `/photos/...` (development only).
5. When `PORT` is set (Render), the API listens on `0.0.0.0:$PORT`.
6. `GET /health` returns `200 {"status":"healthy"}` and is Render's health check.
7. Local development: `docker compose up -d` starts Postgres 17 on port 5433, and `appsettings.Development.json` points at it. The API runs on `http://localhost:5288`.
8. Production: `render.yaml` defines the `pawmap-svw-api` web service built from `api/Dockerfile`, with `DATABASE_URL` (Neon) and `CLOUDINARY_URL` as secrets.
9. The app reads its API address from `EXPO_PUBLIC_API_URL`. `app/eas.json` sets it to `https://pawmap-svw-api.onrender.com` for the preview and production builds; local development falls back to the LAN IP in `app/config.ts`. Photo URLs that are already absolute are used as-is; relative ones are prefixed with the API address.
10. Enums are serialised as strings in JSON.

## Design

Hosting: Render (Docker) for the API, Neon for Postgres, Cloudinary for photos, EAS for app builds. Setup steps are in the root README.

## Out of scope

CI/CD beyond Render's auto-deploy, staging environments, monitoring and alerting, backups beyond Neon's defaults.

## Open questions

- Render free tier sleeps when idle. See the draft spec on handling a slow or sleeping server.

## Implementation notes

`api/Program.cs`, `api/Database.cs`, `api/PhotoStorage.cs`, `api/Dockerfile`, `render.yaml`, `docker-compose.yml`, `app/config.ts`, `app/eas.json`. Landed in PR #6. As of 2026-12-08 the Neon/Cloudinary accounts and the Render Blueprint deploy are still to be done by Susan, so acceptance criteria 6 and 8 haven't been checked against a live service.

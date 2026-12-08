# 0006: Rate limit report uploads

- **Status:** Draft
- **Author / date:** Claude, 2026-12-08
- **Approved by / date:**
- **Milestone:** Launch readiness

## Problem

Anyone who finds the API address can post unlimited reports and photos. That could fill the map with junk and use up the Cloudinary and Neon free allowances, which would break the app for real users.

## User stories

- As the operator, I want to cap how fast reports can be created so that one person or script can't flood the service.
- As a real finder, I never want to hit the limit during normal use.

## Acceptance criteria

1. `POST /found-pets` allows at most **5 reports per 10 minutes and 20 per day per client IP**. Further requests get `429 Too Many Requests` with a `Retry-After` header and a problem-details body.
2. Read endpoints (`GET /found-pets`, `GET /found-pets/{id}`) allow at most 120 requests per minute per IP. `/health` is not limited.
3. The client IP is read correctly behind Render's proxy (forwarded headers), so all users don't share one limit.
4. The limits are configurable (appsettings / environment variables) without a code change.
5. The app shows a clear message on 429: "You've sent several reports in a short time. Please wait a few minutes and try again." The form is kept.
6. Request body size for `POST /found-pets` is capped at the server level just above the 10 MB photo limit, so oversized uploads are rejected before they're read into memory.
7. Rate-limited requests are logged with the IP and endpoint.

## Design

### API

- ASP.NET Core's built-in rate limiter (`AddRateLimiter`) with fixed- or sliding-window policies partitioned by IP.
- `UseForwardedHeaders` configured for Render.
- `[RequestSizeLimit]` (or Kestrel options) on the upload endpoint.

### App

Handle 429 in the report error messages (builds on spec 0005 if that's done first).

## Out of scope

- User accounts or device identity (a later spec, needed for editing reports and contact).
- CAPTCHA or app attestation (App Check / Play Integrity / App Attest). Worth revisiting if abuse happens despite limits.

## Open questions

- Are 5 per 10 minutes and 20 per day the right numbers? A rescue volunteer might report many pets in one day.

## Implementation notes

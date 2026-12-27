# 0006: Rate limit report uploads

- **Status:** Implemented (verify the client IP on Render after the first deploy)
- **Later changes:** [0015](0015-audit-remediation.md) limits `/admin` to 30 a minute and reads the client address from `CF-Connecting-IP` on Render, so the `ForwardLimit` advice below no longer applies there. [0016](0016-backlog-remediation.md) counts one IPv6 /64 as one client.
- **Author / date:** Claude, 2026-12-08
- **Approved by / date:** Susan, 2026-12-08 ("lets start with the new items"), with the defaults in this spec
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

Decided on approval, 2026-12-08: keep 5 per 10 minutes and 20 per day; they're configurable if rescue volunteers hit them.

Original questions:

- Are 5 per 10 minutes and 20 per day the right numbers? A rescue volunteer might report many pets in one day.

## Implementation notes

Implemented 2026-12-08.

- `api/RateLimiting.cs`: ASP.NET Core rate limiter with a chained global limiter, fixed windows partitioned by client IP: reports 5 / 10 min and 20 / day, flags 10 / hour, reads 120 / min. `/health` and `/admin` are not limited. 429 responses are problem details with `Retry-After`, and are logged with IP and path.
- Limits are set in config (`RateLimits:ReportsPer10Minutes`, `RateLimits:ReportsPerDay`, `RateLimits:ReadsPerMinute`, `RateLimits:FlagsPerHour`, or `RateLimits__...` environment variables).
- Forwarded headers: `X-Forwarded-For` is trusted for the last hop only (`ForwardedHeaders:ForwardLimit`, default 1). Render's own feedback board suggests it appends to `X-Forwarded-For`, so **after the first deploy, check the logged IP on a 429 is your phone's public IP**, not a Render address. If it isn't, change `ForwardedHeaders__ForwardLimit`.
- `POST /found-pets` request size is capped at 11 MB (`RequestSizeLimit` and multipart limit).
- App: a 429 shows "You've sent several reports in a short time…" and keeps the form (`app/errors.ts`).
- Tests: `api.Tests/RateLimitTests.cs`.

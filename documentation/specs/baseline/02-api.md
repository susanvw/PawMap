# PawMap API specification (`api/`)

- **Status:** Proposed baseline, 2026-12-16. Classification legend in [00-overview](00-overview.md#classification-legend).
- **Feature specs consolidated:** 0001, 0004, 0006, 0007, 0009, 0012, 0013, 0014.
- **Evidence:** `api/Program.cs`, `api/FoundPetEndpoints.cs`, `api/AdminEndpoints.cs`, `api/RateLimiting.cs`, `api/FoundPet.cs`, `api/ReportFlag.cs`, `api/PawMapOptions.cs`, `api.Tests/*`.

> **Updated 2026-12-25:** requirement rows were checked against the code after [spec 0015](../0015-audit-remediation.md). Line numbers in rows that didn't change may be out of date. Open work is in the [backlog](../../backlog.md); finding history is in the [register](../../audit-2026-12-16.md).
>
> **Updated 2026-12-26** for [0016](../0016-backlog-remediation.md), [0017](../0017-block-posters-and-terms.md) and [0018](../0018-report-list.md). Tests named `screens.test.tsx` are now in `ReportScreen.test.tsx` and `MapScreen.test.tsx`.

## 1. Conventions

| Item | Current behaviour (verified) |
| --- | --- |
| Style | ASP.NET Core Minimal API, endpoints in static classes, EF Core `AppDbContext` injected per request |
| Base URL | `https://pawmap-svw-api.onrender.com` (production, from `app/eas.json`); `http://localhost:5288` locally |
| Versioning | None. Backwards compatibility is kept by defaults (e.g. `kind` defaults to `Found`) and by keeping the `/found-pets` path for both kinds |
| Formats | JSON (camelCase, enums as strings); `POST /found-pets` is `multipart/form-data` |
| Errors | `400` validation problem (`application/problem+json`, `errors` keyed by field); `401`/`404` with empty body; `429` problem details with `Retry-After`; unhandled exceptions → `500` problem details with a trace id (0015 AC17) |
| Auth | None for public endpoints; `X-Device-Id` for owner endpoints; `X-Admin-Key` for `/admin` |
| OpenAPI | None |
| CORS | Not configured (native app only) |

### Report response (`FoundPetResponse`)

```json
{
  "id": 42,
  "kind": "Lost",
  "species": "Dog",
  "petName": "Bella",
  "photoUrl": "https://res.cloudinary.com/<cloud>/image/upload/v1/pawmap/found-pets/<guid>.jpg",
  "comment": "Brown, red collar",
  "latitude": -33.9249,
  "longitude": 18.4241,
  "status": "Open",
  "createdAt": "2026-12-14T09:30:00+00:00",
  "contactPhone": "021 555 0100",
  "contactEmail": "owner@example.org"
}
```

`petName`, `contactPhone` and `contactEmail` are omitted when null. Contact fields are also omitted when `status` is `Reunited`, except in `/my-reports`, and always in the public list. `hasContact` says whether the single report has them. `/my-reports` adds `listed`. `photoUrl` is absolute for Cloudinary and relative (`/photos/<guid>.<ext>`) for local development storage.

## 2. Endpoint inventory

| Op ID | Method and route | Caller | Auth | Rate limit (per IP) | Spec |
| --- | --- | --- | --- | --- | --- |
| `health` | `GET /health` | App start, Render health check | None | None | 0004, 0005 |
| `ready` | `GET /health/ready` | Uptime monitoring | None | 120 / min (reads) | 0016 |
| `createReport` | `POST /found-pets` | Report screen | None (optional `X-Device-Id`) | 5 / 10 min and 20 / day | 0001, 0006, 0012, 0013, 0014 |
| `listReports` | `GET /found-pets` | Map | None | 120 / min (reads) | 0009, 0012 |
| `getReport` | `GET /found-pets/{id}` | Details sheet, for the contact details | None | 120 / min | 0002, 0013, 0016 |
| `flagReport` | `POST /found-pets/{id}/flags` | Report a problem | None (device id in body) | 10 / hour | 0007 |
| `listOwnReports` | `GET /my-reports` | My reports, Map | `X-Device-Id` | 120 / min (reads) | 0013 |
| `markReunited` | `PATCH /found-pets/{id}` | My reports, details sheet | `X-Device-Id` | 30 / hour (owner) | 0013 |
| `deleteOwnReport` | `DELETE /found-pets/{id}` | My reports, details sheet | `X-Device-Id` | 30 / hour (owner) | 0013 |
| `hidePoster` | `POST /found-pets/{id}/hide-poster` | Details sheet | `X-Device-Id` | 30 / hour (owner) | 0017 |
| `showHiddenPosters` | `DELETE /hidden-posters` | My reports | `X-Device-Id` | 30 / hour (owner) | 0017 |
| `adminList` | `GET /admin/found-pets[?flagged=true]` | Operator (curl) | `X-Admin-Key` | None | 0007 |
| `adminUpdate` | `PATCH /admin/found-pets/{id}` | Operator | `X-Admin-Key` | None | 0007 |
| `adminDelete` | `DELETE /admin/found-pets/{id}` | Operator | `X-Admin-Key` | None | 0007 |
| `adminBlockPoster` | `POST /admin/found-pets/{id}/block-poster` | Operator | `X-Admin-Key` | 30 / min | 0017 |
| `adminListBlocks` | `GET /admin/blocked-posters` | Operator | `X-Admin-Key` | 30 / min | 0017 |
| `adminUnblock` | `DELETE /admin/blocked-posters/{id}` | Operator | `X-Admin-Key` | 30 / min | 0017 |
| static | `GET /photos/{file}` | App (development only) | None | None | 0004 |

## 3. Endpoint contracts

### 3.1 `POST /found-pets`

Request: `multipart/form-data`, body at most 11 MB (`MaxUploadRequestBytes`), antiforgery disabled. Optional header `X-Device-Id` (1–100 characters after trim; otherwise ignored).

| Field | Rule (verified, `FoundPetValidation.Validate`) | Error key |
| --- | --- | --- |
| `kind` | Optional. `Found` (default) or `Lost`, case-insensitive | `kind` |
| `species` | Required. `Dog`, `Cat`, `Other`, case-insensitive | `species` |
| `petName` | Optional. Trimmed length ≤ 50; blank → null | `petName` |
| `comment` | Optional. Raw length ≤ 500; trimmed; blank → null | `comment` |
| `latitude` | Required number, −90..90, not NaN | `latitude` |
| `longitude` | Required number, −180..180, not NaN | `longitude` |
| `contactPhone` | Optional. Only digits, spaces, `+ - ( )`; 7–20 digits; at most 30 characters | `contactPhone` |
| `contactEmail` | Optional. Trimmed, ≤ 254, matches `^[^@\s]+@[^@\s]+\.[^@\s]+$` | `contactEmail` |
| `photo` | Required file, 1 byte to 10 MB, JPEG, PNG, WebP or HEIC by content as well as declared type; stored extension comes from the content | `photo` |

Responses: `201 Created`, `Location: /found-pets/{id}`, body `FoundPetResponse` with `status: "Open"`. `400` validation problem. `413` when the body exceeds the size limit. `429`. `500` on storage or database failure.

Side effects: photo stored before the database insert, and deleted again if the insert fails; `OwnerDeviceHash` = SHA-256 hex of the trimmed device id, or null.

### 3.2 `GET /found-pets`

Query: `minLat`, `minLng`, `maxLat`, `maxLng` (all four or none), `since` (ISO 8601 date-time), `kind`, `species`.

Validation (`ListFoundPetsQuery.Validate`): partial box → `box`; latitudes outside −90..90 → `latitude`; longitudes outside −180..180 → `longitude`; `min > max` → `box`; unknown `kind` / `species` → that key. Kind and species must be names, not numbers.

Selection: not hidden, not reunited; `CreatedAt ≥ since` when given, else `CreatedAt ≥ now − 30 days` for found and `now − 60 days` for lost; optional kind, species and box filters; without the posters hidden by the given `X-Device-Id` (0017); newest first; at most `MaxResults` (200).

Response: `200` JSON array of `FoundPetResponse`; header `X-Truncated: true|false`. `400`, `429`.

`since` accepts any UTC offset. `minLng` greater than `maxLng` means a box across the 180° meridian (0015 AC10, AC13).

### 3.3 `GET /found-pets/{id}`

Returns `200 FoundPetResponse` for any report that is not hidden, **including reunited and expired ones** (outside the listing window, without contact details, until they are deleted 90 days later). `404` otherwise. Ids are sequential integers.

### 3.4 `POST /found-pets/{id}/flags`

Body JSON `{ "reason": "Spam|Inappropriate|WrongLocation|Other", "deviceId": "<1-100 chars>" }`.

1. Invalid reason or device id → `400`.
2. Report missing or hidden → `404`.
3. Same `(report, deviceId)` already flagged → `204`, no change. The unique index catches simultaneous repeats (`DbUpdateException` → `204`).
4. Otherwise insert flag (hashed device id and keyed network hash), then count different networks among flags with `CreatedAt > ReviewedAt` (or all, if never reviewed); if the count ≥ `AutoHideFlagCount` (3), set `Hidden = true`. → `204`.

Flagging an own report or a reunited report is allowed.

### 3.5 `GET /my-reports`

Header `X-Device-Id` required (else `400` with key `deviceId`). Returns 100 reports at a time (`X-Truncated`, `?before=<id>`) whose `OwnerDeviceHash` matches, newest first, including reunited and hidden ones (`hidden: true`), with contact details always included.

### 3.6 `PATCH /found-pets/{id}`

Header `X-Device-Id`; body `{ "status": "Reunited" }`. Any other status → `400` (checked before ownership). Report not found, ownerless, or owned by another device → `404`. Otherwise sets `Status = Reunited` (idempotent) → `200 FoundPetResponse` (contact omitted because reunited).

### 3.7 `DELETE /found-pets/{id}`

Header `X-Device-Id`. Same `404` rules as PATCH; hidden reports can be deleted. Deletes the row (flags cascade) and the photo in one transaction → `204`. A storage error → `500` and the row is kept.

### 3.8 Admin (`/admin`)

All admin routes: if `ADMIN_API_KEY` is empty → `404`; header `X-Admin-Key` compared in constant time (length difference returns early) → `401` on mismatch.

| Route | Behaviour |
| --- | --- |
| `GET /admin/found-pets[?flagged=true][&poster=]` | Newest 500 reports (with `flagged=true`: those with any flag, ever), including hidden and reunited, with `hidden`, `reviewedAt`, contact details and flags (`reason`, `createdAt`; device id not returned), plus `poster` (the stored hash) and `posterBlocked`. No paging. |
| `PATCH /admin/found-pets/{id}` | Body `{ "hidden": true|false }`. When `hidden` is present: set it and `ReviewedAt = now`. Missing body field → no change, `200`. `404` if missing. |
| `DELETE /admin/found-pets/{id}` | Same transactional delete → `204`; `404` if missing. |
| `POST /admin/found-pets/{id}/block-poster` | Blocks the poster's device → `204`; `404` if missing or without a poster. Blocked devices get `403` from `POST /found-pets`. |
| `GET`, `DELETE /admin/blocked-posters[/{id}]` | List and remove blocks. |

### 3.9 `GET /health`

`200 {"status":"healthy"}`. Does not check the database. `GET /health/ready` does: `200 {"status":"ready"}` or `503`.

## 4. Requirements

### 4.1 Create (F1, F2, F3)

| ID | Requirement | Class | Pri | Evidence | Tests |
| --- | --- | --- | --- | --- | --- |
| API-FR-001 | `POST /found-pets` shall create a report from a multipart form and return `201` with the report and its `Location`. | D·V | Must | 0001; `FoundPetEndpoints.cs:106-138` | `FoundPetTests.Created_report_is_listed_and_fetchable` |
| API-FR-002 | `kind` shall default to `Found` and accept only `Found`/`Lost`. | D·V | Must | 0012 AC5 | `ReuniteTests.Lost_report_keeps_kind_and_pet_name`, `Invalid_new_fields_are_rejected` |
| API-FR-003 | `species` shall be required and one of Dog, Cat, Other. | D·V | Must | 0001 | `FoundPetTests.Invalid_report_is_rejected` |
| API-FR-004 | Coordinates shall be required and within valid ranges. | D·V | Must | 0001 | `FoundPetTests.Invalid_report_is_rejected` (lat 91, lng 181) |
| API-FR-005 | `comment` shall be at most 500 characters, trimmed, blank stored as null. | D·V | Must | 0001 | `FoundPetTests.Comment_over_500_characters_is_rejected` |
| API-FR-006 | `petName` shall be at most 50 characters after trimming. | D·V | Must | 0012 AC3 | `ReuniteTests.Invalid_new_fields_are_rejected` |
| API-FR-007 | The photo shall be required, non-empty, at most 10 MB, and an image of an allowed type; its stored extension shall never come from the client file name. | D·V | Must | 0001, 0015 AC7; type and extension come from the content (`FoundPetValidation.DetectExtension`) | `AuditRemediationTests.Photo_type_is_checked_by_content` |
| API-FR-008 | The whole upload request shall be capped at 11 MB before it is read. | D·V | Must | 0006 AC6 | `FoundPetTests.Upload_over_the_server_size_cap_is_rejected` |
| API-FR-009 | New reports shall have status `Open` and `CreatedAt` = server UTC time. | D·V | Must | 0013 | `FoundPetTests.Created_report_is_listed_and_fetchable` |
| API-FR-010 | When `X-Device-Id` is present and 1–100 characters, the report shall store its SHA-256 hash, never the raw id, and never return it. | D·V | Must | 0013 AC1 | `ReuniteTests.Owner_sees_own_reports_only` |
| API-FR-011 | Any valid input shall either be saved completely or rejected with a `4xx`; it shall never produce a `5xx` because of a database length limit. | D·V | Must | 0015 AC11 (BUG-004 fixed) | `AuditRemediationTests.Phone_longer_than_the_column_is_rejected_not_a_500` |
| API-FR-012 | A failed create shall not leave an orphaned photo in storage. | D·V | Should | 0015 AC14 (DATA-001 fixed) | `AuditRemediationTests.Failed_insert_removes_the_photo_and_returns_a_clean_problem` |

### 4.2 Read (F4)

| ID | Requirement | Class | Pri | Evidence | Tests |
| --- | --- | --- | --- | --- | --- |
| API-FR-013 | `GET /found-pets` shall return only reports that are not hidden and not reunited. | D·V | Must | 0007 AC6, 0013 AC6 | `FoundPetTests.Hidden_reports_are_not_public`, `ReuniteTests.Owner_can_mark_reunited_which_hides_it_and_its_contact` |
| API-FR-014 | By default it shall return found reports from the last 30 days and lost reports from the last 60 days; `since` shall replace both windows. | D·V | Must | 0009 AC4, 0012 open question | `FoundPetTests.Only_last_30_days_by_default_and_since_overrides`, `ReuniteTests.Lost_reports_stay_listed_longer_than_found_reports` |
| API-FR-015 | `since` shall accept any ISO 8601 offset and compare in UTC. | D·V | Must | 0015 AC10 (BUG-003 fixed) | `AuditRemediationTests.Since_accepts_any_utc_offset` |
| API-FR-016 | A bounding box shall be all four values or none, within range and not inverted; otherwise `400`. | D·V | Must | 0009 AC6 | `FoundPetTests.Invalid_box_is_rejected`, `Box_returns_only_reports_inside_it` |
| API-FR-017 | `kind` and `species` filters shall be optional and validated. | D·V | Must | 0012 AC6 | `ReuniteTests.List_filters_by_kind_and_species` |
| API-FR-018 | Results shall be newest first, capped at 200, with `X-Truncated` saying whether more matched. | D·V | Must | 0009 AC3 | `FoundPetTests.List_is_capped_newest_first_and_flags_truncation` |
| API-FR-019 | Requests without a box shall still work and be capped. | D·V | Must | 0009 AC5 | `FoundPetTests.Created_report_is_listed_and_fetchable` |
| API-FR-020 | `GET /found-pets/{id}` shall return a non-hidden report (including reunited) or `404`. | D·V | Must | 0007 AC6, 0013 notes | `FoundPetTests.Hidden_reports_are_not_public`, `ReuniteTests.Owner_can_mark_reunited…` |
| API-FR-021 | `GET /found-pets/{id}` shall return reports older than the listing window without contact details, until they are deleted. | D·V | Must | 0015 AC3, AC4 (SEC-003 fixed) | `AuditRemediationTests.Contact_details_are_private_once_a_report_leaves_the_map` |
| API-FR-022 | Public responses shall use `FoundPetResponse` and never expose `hidden`, `reviewedAt`, `photoPublicId`, `ownerDeviceHash` or flags. | D·V | Must | 0007 notes | `FoundPetTests.Created_report_is_listed_and_fetchable` (partial) |

### 4.3 Contact details (F3)

| ID | Requirement | Class | Pri | Evidence | Tests |
| --- | --- | --- | --- | --- | --- |
| API-FR-030 | Contact phone and email shall be validated as in §3.1. | D·V | Must | 0014 AC2 | `ReuniteTests.Invalid_new_fields_are_rejected` |
| API-FR-031 | Contact fields shall be returned only for a single report and only when set, and not once a report is reunited, except to the poster in `/my-reports`. | D·V | Must | 0014 AC5, AC6 | `ReuniteTests.Contact_details_are_public_only_when_set`, `Owner_can_mark_reunited…` |
| API-FR-032 | Contact details shall be deleted with the report. | D·V | Must | 0014 AC6 | `ReuniteTests.Owner_can_delete_report_and_photo` (row gone) |

### 4.4 Flags and auto-hide (F5)

| ID | Requirement | Class | Pri | Evidence | Tests |
| --- | --- | --- | --- | --- | --- |
| API-FR-040 | `POST /found-pets/{id}/flags` shall accept one of four reasons and a device id, and return `204`. | D·V | Must | 0007 AC2 | `ModerationTests.Flag_is_accepted_and_repeat_from_same_device_counts_once` |
| API-FR-041 | Invalid reason or device id shall get `400`; missing or hidden report `404`. | D·V | Must | 0007 | `ModerationTests.Invalid_flag_is_rejected` |
| API-FR-042 | One device shall count at most once per report, including simultaneous requests. | D·V | Must | 0007 AC2; unique index | `ModerationTests.Flag_is_accepted…` (sequential only) |
| API-FR-043 | A report shall be hidden automatically once flags from `AutoHideFlagCount` (3) different networks arrive after its last review. | D·V | Must | 0007 AC3, changed by 0015 AC2 | `ModerationTests.Three_flags_hide_the_report_and_unhiding_resets_the_count` |
| API-FR-044 | The auto-hide count shall reflect distinct **people or devices**, not distinct values supplied by one client. | D·V | Must | 0015 AC2; counts networks, not device ids (SEC-002 fixed) | `AuditRemediationTests.One_network_cannot_hide_a_report` |
| API-FR-045 | The flagging device id shall be stored only in hashed form. | D·V | Must | 0015 AC1 (SEC-001 fixed) | `AuditRemediationTests.Flags_store_only_hashes` |
| API-FR-046 | The operator shall be told when a report is auto-hidden. | D·V | Must | 0016 AC15; webhook, `ModerationAlerts.cs` | `BacklogRemediationTests.Hiding_a_report_sends_one_alert…`, `A_broken_webhook…` |

### 4.5 Owner actions (F6)

| ID | Requirement | Class | Pri | Evidence | Tests |
| --- | --- | --- | --- | --- | --- |
| API-FR-050 | `GET /my-reports` shall require `X-Device-Id` and return that device's reports (open, reunited and hidden), newest first, 100 at a time, with contact details and `listed`. | D·V | Must | 0013 AC4, changed by 0015 AC9 | `ReuniteTests.Owner_sees_own_reports_only`, `Owner_can_mark_reunited…` |
| API-FR-051 | `PATCH /found-pets/{id}` shall accept only `{ "status": "Reunited" }` and set it on the caller's own report. | D·V | Must | 0013 AC5 | `ReuniteTests.Only_reunited_is_an_allowed_status`, `Owner_can_mark_reunited…` |
| API-FR-052 | `DELETE /found-pets/{id}` shall delete the caller's own report and its photo. | D·V | Must | 0013 AC5 | `ReuniteTests.Owner_can_delete_report_and_photo` |
| API-FR-053 | Owner endpoints shall return `404` (not `403`) for missing, other devices' and ownerless reports. | D·V | Must | 0013 AC5, AC7 | `ReuniteTests.Other_devices_and_ownerless_reports_get_404` |
| API-FR-054 | A poster shall be able to delete their own report even when it is hidden. | D·V | Must | 0015 AC9 (BUG-002 fixed) | `AuditRemediationTests.Poster_sees_and_can_delete_a_hidden_report` |
| API-FR-055 | Owner-action rate limit: 30 per hour per IP. | D·V | Must | 0013 AC8 | `AuditRemediationTests.Flags_and_owner_actions_are_limited` |
| API-FR-056 | Delete shall be consistent: either the row and the photo are both removed, or neither (retry-safe). | D·V | Should | 0015 AC14; `ReportRemoval.cs` | `AuditRemediationTests.Failed_photo_delete_keeps_the_report_so_it_can_be_retried` |

### 4.6 Admin (F5)

| ID | Requirement | Class | Pri | Evidence | Tests |
| --- | --- | --- | --- | --- | --- |
| API-FR-060 | Admin endpoints shall require `X-Admin-Key` equal to `ADMIN_API_KEY`, compared in constant time; mismatch → `401`. | D·V | Must | 0007 AC5 | `ModerationTests.Admin_needs_the_right_key` |
| API-FR-061 | With no `ADMIN_API_KEY` configured, admin endpoints shall answer `404`. | D·V | Must | 0007 AC5 | `ModerationTests.Admin_is_disabled_without_a_key_configured` |
| API-FR-062 | `GET /admin/found-pets?flagged=true` shall list flagged reports with their flags. | D·V | Must | 0007 AC4 | `ModerationTests.Admin_lists_flagged_reports_with_their_flags` |
| API-FR-063 | `PATCH /admin/found-pets/{id}` with `hidden` shall hide or unhide and restart the auto-hide count. | D·V | Must | 0007 AC4, notes | `ModerationTests.Three_flags_hide…`, `Admin_hides_and_deletes…` |
| API-FR-064 | `DELETE /admin/found-pets/{id}` shall delete the report, its flags and its photo. | D·V | Must | 0007 AC4 | `ModerationTests.Admin_hides_and_deletes_reports_and_their_photos` |
| API-FR-065 | The admin list shall let the operator see reports beyond the newest 500 (paging) and filter to unreviewed flags. | I | Could | `AdminEndpoints.cs:37` | — |
| API-FR-066 | Admin endpoints shall be rate limited or otherwise protected against key guessing. | D·V | Could | 0015 AC8; 30 per minute per IP (SEC-010 fixed) | `AuditRemediationTests.Admin_key_guesses_are_limited` |

### 4.7 Platform (F7, F8, F11)

| ID | Requirement | Class | Pri | Evidence | Tests |
| --- | --- | --- | --- | --- | --- |
| API-FR-070 | `GET /health` shall return `200 {"status":"healthy"}` without rate limiting. | D·V | Must | 0004 AC6 | `FoundPetTests.Health_is_ok`, `RateLimitTests.Reads_are_limited_but_health_is_not` |
| API-FR-071 | Unhandled errors shall return a problem-details `500` without internal details, and be logged with a correlation id. | D·V | Should | 0015 AC17 (OPS-003 fixed) | `AuditRemediationTests.Failed_insert_removes_the_photo_and_returns_a_clean_problem` |
| API-FR-080 | `POST /found-pets` shall allow 5 per 10 minutes and 20 per day per client IP. | D·V | Must | 0006 AC1 | `RateLimitTests.Reports_over_the_limit_get_429_with_retry_after`, `Daily_report_limit_applies_too` |
| API-FR-081 | Reads (`GET /found-pets*`, `GET /my-reports`) shall allow 120 per minute per IP. | D·V | Must | 0006 AC2 | `RateLimitTests.Reads_are_limited_but_health_is_not` |
| API-FR-082 | Flags shall allow 10 per hour per IP. | D·V | Must | 0007 AC7 | `AuditRemediationTests.Flags_and_owner_actions_are_limited` |
| API-FR-083 | A `429` shall carry `Retry-After` and a problem-details body, and be logged with IP, method and path. | D·V | Must | 0006 AC1, AC7 | `RateLimitTests.Reports_over_the_limit…` |
| API-FR-084 | The client IP shall be the real client behind Render's proxy. | D (unverified) | Must | 0006 AC3, 0015 AC6; `CF-Connecting-IP` on Render. Needs the live check in OPS-009. One IPv6 /64 is one client (SEC-011 fixed) | `AuditRemediationTests.Client_ip_can_come_from_the_header_cloudflare_sets` |
| API-FR-085 | All limits shall be configurable without code changes. | D·V | Must | 0006 AC4; `PawMapOptions.cs` | indirectly by tests overriding settings |
| API-FR-086 | Limits shall not block legitimate users who share a carrier IP (CGNAT). | O | — | Not specified. Q-06 | — |

## 5. Business rules

| ID | Rule | Class | Evidence |
| --- | --- | --- | --- |
| API-BR-001 | A report is public only while it is not hidden and not reunited and within its listing window (map); by id, only while not hidden. | D·V | `FoundPetEndpoints.cs:25-28,160-162` |
| API-BR-002 | Found reports are listed for 30 days, lost for 60 days (configurable). | D·V | 0009, 0012 |
| API-BR-003 | Reunited is final: there is no way back to Open for the poster or the operator. | V | Only `Reunited` accepted; admin PATCH has no status. Confirmation text says "can't be undone" |
| API-BR-004 | Contact details are public until reunited or off the map, one report at a time. | D·V | 0014, 0016 |
| API-BR-009 | A blocked device can't post. Its existing reports stay until removed. | D·V | 0017 |
| API-BR-010 | Hiding a poster only affects the device that did it. | D·V | 0017 |
| API-BR-005 | Flags from three different networks since the last review hide a report; an operator review restarts the count. | D·V | 0007 |
| API-BR-006 | A poster is the device whose id hash matches; reports without a hash have no poster. | D·V | 0013 AC7 |
| API-BR-007 | Hidden reports are visible only to the operator and to their poster, who can delete them. | D·V | 0015 |
| API-BR-008 | Reports are deleted 90 days after they leave the map. | D·V | 0015; `RetentionService.cs` |

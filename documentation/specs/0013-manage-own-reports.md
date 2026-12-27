# 0013: Manage your own reports (reunited, delete)

- **Status:** Implemented
- **Later changes:** since [0015](0015-audit-remediation.md), posters also see and can delete their hidden reports, which replaces that part of criterion 4. [0016](0016-backlog-remediation.md) adds paging and `listed` to `/my-reports`.
- **Author / date:** Claude, 2026-12-11
- **Approved by / date:** Susan, 2026-12-14 ("can you continue" after the batch approval request), with the defaults in this spec
- **Milestone:** 2 (reunite)

## Problem

Once a pet is home, its report stays on the map, which wastes finders' time. The person who posted a report can't mark it as reunited or take it down; only the admin can. There are no accounts, but the app already has a random per-install device id (spec 0007).

## User stories

- As the person who posted a report, I want to mark it as reunited, so that people stop looking.
- As the person who posted a report, I want to delete it, for example if I posted it by mistake.

## Acceptance criteria

1. When a report is created, the app sends its device id, and the API stores a SHA-256 hash of it with the report (never the raw id, and never returned publicly).
2. A **My reports** list (reachable from the report screen) shows the reports this install created, newest first, with their status.
3. From My reports, or from the details sheet of one of your own reports on the map, you can **Mark as reunited** or **Delete** (with a confirmation).
4. `GET /my-reports` with header `X-Device-Id` returns that device's reports, including reunited ones but not admin-hidden ones.
5. `PATCH /found-pets/{id}` with `X-Device-Id` and `{ "status": "Reunited" }` marks a report reunited. `DELETE /found-pets/{id}` with `X-Device-Id` deletes it and its photo. Both return 404 if the report doesn't exist or wasn't created by that device.
6. Reunited reports no longer appear in `GET /found-pets` or on the map.
7. Reports created before this change (no owner) can still only be managed by the admin.
8. Owner actions are rate limited per IP like flags (spec 0006).
9. API tests cover ownership, the 404 cases, and hiding reunited reports.

## Design

### API

- New column `FoundPets.OwnerDeviceHash` (nullable, indexed). `Status` takes `Open` or `Reunited` (existing `Found` values migrate to `Open`; the lost/found kind is in `Kind` from spec 0012).

### App

- A "My reports" button on the report screen opens a simple list screen.
- The map's details sheet shows owner actions when the report id is in this install's list.

## Out of scope

- Accounts or moving reports to a new phone. Reinstalling the app loses access to your reports (the admin can still remove them).
- Editing a report's text or photo.

## Open questions

None.

## Implementation notes

Implemented 2026-12-14.

- Data: `OwnerDeviceHash` (SHA-256 hex of the `X-Device-Id` header), indexed. `Status` is now `Open` or `Reunited`; the migration turns old `Found` values into `Open`.
- `GET /my-reports`, `PATCH /found-pets/{id}` (`{ "status": "Reunited" }` only) and `DELETE /found-pets/{id}`, all keyed on `X-Device-Id`; 404 for other devices and ownerless reports. `GET /found-pets/{id}` still returns a reunited report (with its status) so a link to it doesn't break; the list hides it.
- Rate limit `RateLimits:OwnerActionsPerHour` (30) for PATCH/DELETE; `/my-reports` counts as a read.
- App: `MyReportsScreen.tsx` (opened from "My reports" on the report screen) and owner actions in the map's details sheet, both with a confirmation.
- Tests: `ReuniteTests` (own reports only, reunited hides from the list, 404 cases, delete removes the photo).

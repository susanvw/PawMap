# 0007: Remove and flag reports

- **Status:** Implemented
- **Later changes:** [0015](0015-audit-remediation.md) counts different networks instead of devices, and stores only hashes. Telling the operator is OPS-012 in the [backlog](../backlog.md). [0016](0016-backlog-remediation.md) sends a message when a report is hidden (OPS-012, done), and [0017](0017-block-posters-and-terms.md) adds blocking.
- **Author / date:** Claude, 2026-12-08
- **Approved by / date:** Susan, 2026-12-08 ("lets start with the new items"), with the defaults in this spec
- **Milestone:** Launch readiness

## Problem

There's no way to take down a report: not a spam post, an offensive photo, a photo of a person, or a pet that has gone home. App stores expect apps with user-generated content to let users report objectionable content and to act on it.

## User stories

- As anyone viewing a report, I want to flag it as inappropriate so that it gets reviewed.
- As the operator, I want to see flagged reports and hide or delete them.

## Acceptance criteria

1. The report details sheet on the map has a **Report a problem** action with reasons: *Spam or fake*, *Inappropriate photo*, *Wrong location*, *Other*.
2. Flagging calls `POST /found-pets/{id}/flags` with the reason; the app then thanks the user. One device flagging the same report again has no extra effect.
3. A report with **3 or more flags** is hidden from `GET /found-pets` automatically until reviewed.
4. Admin endpoints, protected by an `ADMIN_API_KEY` secret sent in a header, let the operator:
   - list flagged reports with their flags (`GET /admin/found-pets?flagged=true`);
   - hide or unhide a report (`PATCH /admin/found-pets/{id}` with `hidden`);
   - delete a report, which also deletes its photo from Cloudinary (`DELETE /admin/found-pets/{id}`).
5. Requests to admin endpoints without the right key get `401`. If `ADMIN_API_KEY` isn't set, admin endpoints are disabled.
6. Hidden and deleted reports never appear in `GET /found-pets`, and `GET /found-pets/{id}` returns `404` for them.
7. Flag creation is rate limited per IP (see spec 0006).

## Design

### API

- New table `ReportFlags`: `Id`, `FoundPetId`, `Reason`, `DeviceId` (random id the app generates and stores), `CreatedAt`.
- New column `FoundPets.Hidden` (bool, default false).
- Cloudinary photo deletion needs the public id; store it alongside `PhotoUrl` for new uploads.

### App

- "Report a problem" in the details sheet, with a reason picker.
- A random device id created on first launch and kept in secure storage.

### Admin

For now the operator uses the admin endpoints with `curl` (documented in the README). An admin screen is out of scope.

## Out of scope

- An admin web dashboard.
- Letting the person who posted a report edit or delete it (needs identity; covered with the "reunited" status in Milestone 2).
- Automatic image moderation.

## Open questions

Decided on approval, 2026-12-08: 3 flags auto-hide a report, and nobody is notified of new flags for now (check `GET /admin/found-pets?flagged=true`).

Original questions:

- Is 3 flags the right threshold to auto-hide?
- Who should get notified of new flags, and how (email, nothing for now)?

> Spec 0015 changed automatic hiding: the 3 flags must come from 3 different networks, and only hashes of device ids are stored.

## Implementation notes

Implemented 2026-12-08.

- Data: `ReportFlags` table (unique per report and device), and `FoundPets.Hidden`, `ReviewedAt` and `PhotoPublicId` (migration `AddModerationAndListIndexes`).
- `POST /found-pets/{id}/flags` with JSON `{ "reason": "Spam|Inappropriate|WrongLocation|Other", "deviceId": "..." }` returns 204; repeats from the same device are ignored. 3 flags since the last admin review hide the report (`Moderation:AutoHideFlagCount`).
- `api/AdminEndpoints.cs`: `GET /admin/found-pets[?flagged=true]`, `PATCH /admin/found-pets/{id}` with `{ "hidden": true|false }` (also sets `ReviewedAt`, which restarts the flag count), `DELETE /admin/found-pets/{id}` (deletes the Cloudinary photo too; older reports' photo ids are derived from the URL). Header `X-Admin-Key` must match `ADMIN_API_KEY`; with no key set the endpoints return 404. `render.yaml` generates a key.
- Public responses now use `FoundPetResponse`, so internal fields aren't exposed.
- App: **Report a problem** in the details sheet with the four reasons; the device id lives in `expo-secure-store` (`app/deviceId.ts`).
- Tests: `api.Tests/ModerationTests.cs`.

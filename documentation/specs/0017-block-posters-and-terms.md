# 0017: Block posters, and terms of use

- **Status:** Implemented (not deployed)
- **Author / date:** Claude, 2026-12-26
- **Approved by / date:** Susan, 2026-12-25 (chose operator and user blocking, with a terms page, for SEC-012)
- **Milestone:** Launch readiness

## Problem

Someone who keeps posting abuse can only be handled one report at a time, and a user who doesn't want to see a poster has no way to hide them. Both stores expect more of apps with public user content. Checked on 2026-12-26 through search results for the two policy pages; read the live text again before submitting:

- [Apple guideline 1.2](https://developer.apple.com/app-store/review/guidelines/): a way to filter objectionable material, a way to report it with timely responses, and the ability to block abusive users.
- [Google Play user generated content](https://support.google.com/googleplay/android-developer/answer/9876937): terms that users accept before posting, moderation, and in-app reporting and blocking.

## User stories

- As someone using the map, I want to stop seeing reports from a poster I don't trust.
- As the operator, I want to stop a device from posting again.

## Acceptance criteria

1. The details sheet of someone else's report has **Hide this poster's reports**, with a confirmation. All their current and future reports disappear from this phone's map and list. Nobody else is affected, and the poster isn't told.
2. My reports has **Show hidden posters again**, which undoes every hide made from this phone.
3. The app is never told which reports come from the same poster: the server does the filtering, and no poster id is public.
4. The operator can block the poster of a report. That device then gets `403` when it posts, before its photo is stored. Existing reports stay until they are hidden or deleted.
5. The operator can see which reports come from the same poster, list blocks and remove a block. Deleting a report doesn't remove the block.
6. The app tells a blocked poster that they can't post, and how to contact PawMap.
7. The form says that submitting means agreeing to the terms, with a link. The terms page is in `public/pawmap/terms/` in the `website` repository.
8. The privacy policy describes both kinds of block.

## Design

### API

- `POST /found-pets/{id}/hide-poster` with `X-Device-Id`: `204`, also when repeated. `404` when the report is not visible or has no known poster, `400` for your own report or without a device id.
- `DELETE /hidden-posters` with `X-Device-Id`: `204`.
- `GET /found-pets` leaves out hidden posters when `X-Device-Id` is sent.
- Both new calls count towards the hourly limit for owner actions.
- `POST /admin/found-pets/{id}/block-poster`: `204`, or `404` when the report has no known poster.
- `GET /admin/blocked-posters` and `DELETE /admin/blocked-posters/{id}`.
- `GET /admin/found-pets` returns `poster` (the stored hash) and `posterBlocked`, and accepts `?poster=`.

### Data

- `BlockedPosters`: `Id`, `DeviceHash` (unique), `CreatedAt`.
- `HiddenPosters`: `ViewerHash` and `PosterHash` (together the key), `CreatedAt`.

## Out of scope

- A blocked person can come back with a new install, or by posting without a device id from outside the app. There are no accounts, so this can't be prevented completely.
- Automatic filtering of photos or text. Apple's guideline mentions filtering, so review may ask for it.

## Implementation notes

Implemented 2026-12-26, not deployed. The terms page still has to be uploaded, and Susan should read it before that.

- Migration `BlockAndHidePosters`. `POST /found-pets` checks the block after validation and before storing the photo.
- Tests: `BlockingTests.cs`, `MapScreen.test.tsx`, `MyReportsScreen.test.tsx`, `ReportScreen.test.tsx`.

# 0015: Audit remediation

- **Status:** Implemented (not deployed)
- **Author / date:** Claude, 2026-12-24
- **Approved by / date:** Susan, 2026-12-24 ("complete all findings you found in the audit"), with decisions 1 to 4 below
- **Milestone:** Launch readiness

## Problem

The [2026-12-16 audit](../audit-2026-12-16.md) found security, privacy, data and usability problems that should be fixed before a public release. Some of PawMap's published privacy statements were not true of the code.

## Decisions

1. **Retention:** reports are deleted 90 days after they leave the map (found: 120 days after posting, lost: 150).
2. **Automatic hiding:** needs flags from 3 different networks, not only 3 device ids.
3. **Public contact email:** susan@svwdesign.com.
4. **Packages:** Expo SDK 57 patch updates, non-breaking security fixes, and Jest for app tests.

## Acceptance criteria

### API

1. Flags store only a SHA-256 hash of the device id. Ids already stored are hashed by the migration. (SEC-001)
2. A flag stores a keyed hash of the sender's network (IPv4 address or IPv6 /64), never the address. A report is hidden once flags from `AutoHideFlagCount` (3) different networks have arrived since its last review, and a warning is logged. (SEC-002)
3. Contact details are returned only while a report is open and inside its map window (30 or 60 days), except to its poster. (SEC-003)
4. Reports, flags and photos are deleted 90 days after leaving the map (`Retention:DaysAfterListing`), at startup and daily. A failed delete is tried again on the next run. (SEC-003)
5. Deleting a photo also clears CDN copies. (SEC-004)
6. Behind Render, the client address comes from `CF-Connecting-IP`. (SEC-005)
7. Photos are checked by content, and stored with the extension of their real format. Uploads are turned upright on Cloudinary, which drops their metadata. (SEC-007, SEC-009)
8. `/admin` allows 30 requests a minute per IP. (SEC-010)
9. A poster sees their own hidden reports in `/my-reports` with `hidden: true`, and can delete them. (BUG-002)
10. `since` accepts any UTC offset. (BUG-003)
11. A phone number over 30 characters gets a `400`. (BUG-004)
12. `POST /found-pets` accepts an `Idempotency-Key` header (max 64 characters). The same key from the same device returns the saved report instead of creating another, including when both arrive at once. (BUG-005)
13. `minLng` greater than `maxLng` means a box across the 180° meridian. This replaces the inverted-longitude `400` in spec 0009, criterion 6. (BUG-006)
14. A failed create leaves no photo behind. Deleting a report removes both the row and the photo, or keeps the row so the delete can be retried. (DATA-001)
15. The database only accepts known kinds, species, statuses and flag reasons. (DATA-002)
16. Production doesn't start without `CLOUDINARY_URL` and `NETWORK_HASH_KEY`, or with invalid limits. (OPS-002)
17. Unhandled errors return problem details with a trace id and no internal details. (OPS-003)

### App

18. A found report uses a position at most a minute old: it is read again when the form comes back into view, and on Submit. If that fails, nothing is sent. A lost-pet pin is never moved. (BUG-001)
19. Two quick taps on Submit send one report, and **Try again** reuses the same key. (BUG-005)
20. The device id comes from the phone's secure random generator. Existing ids are kept. (SEC-006)
21. Lost and found pins differ by symbol as well as colour. (UX-001)
22. Error messages match the action that failed. (UX-002)
23. Touch targets are at least 48 high, including hit slop. (UX-003)
24. Map messages sit below the filter chips, whatever the text size. (UX-004)
25. A report marked reunited or deleted in My reports leaves the map at once, and loading own reports is tried again when the map is reopened. (UX-005)
26. iOS reads status changes aloud, and the map doesn't animate when Reduce Motion is on. (MOB-A11Y-005, 006)

### Delivery

27. Render deploys, and `release.yml` releases, only after CI passes. (OPS-001, OPS-004)
28. CI and the EAS workflow run the app tests. (TEST-001)

## API and data changes

- New column `ReportFlags.NetworkHash`. `ReportFlags.DeviceId` keeps its name but holds a hash.
- New column `FoundPets.SubmissionKey`, unique together with `OwnerDeviceHash`.
- Check constraints on `Kind`, `Species`, `Status` and `Reason`.
- New settings: `NETWORK_HASH_KEY` (required in production; Render generates it), `ForwardedHeaders__ClientIpHeader`, `RateLimits__AdminPerMinute` (30), `Retention__Enabled` (true), `Retention__DaysAfterListing` (90).

## Out of scope

- Blurring exact locations, crash reporting, alerting by email, and different limits for people who share a mobile network's address. These are still open product decisions (see the audit).

## Implementation notes

- Migration `20261224140553_AuditRemediation`. Tests: `api.Tests/AuditRemediationTests.cs` and `app/__tests__/`.
- Flags sent before this change have no network and don't count toward automatic hiding.
- **To check after the first deploy:** that a `429` log line shows a real client address (criterion 6), and that an uploaded photo has no GPS metadata (criterion 7). Neither can be tested without the live services.
- **To check on a phone:** the new pins, touch targets at large text sizes, and VoiceOver and TalkBack.

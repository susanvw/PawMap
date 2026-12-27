# 0016: Backlog remediation

- **Status:** Implemented (not deployed)
- **Author / date:** Claude, 2026-12-26
- **Approved by / date:** Susan, 2026-12-25 ("implement all the audit findings and outstanding spec files and bugs and tasks"), with the decisions listed under [Decisions](#decisions)
- **Milestone:** Launch readiness

## Problem

The [backlog](../backlog.md) of 2026-12-25 lists confirmed defects that don't need a feature of their own. This spec says what each fix must do. Blocking posters is [0017](0017-block-posters-and-terms.md) and the list view is [0018](0018-report-list.md).

## Acceptance criteria

### Reporting (app)

1. A found report asks the phone for a high-accuracy position and gives up after 20 seconds with **Try again**. (BUG-007)
2. When the position is only accurate to more than 50 m, the form says so and shows a map where the finder can correct the pin. When there is no position at all, the finder can place the pin on the map instead. A pin placed by hand is never replaced by GPS. (BUG-007)
3. A lost report has no pin until the owner taps the map or chooses **Use my current location**. Submit stays unavailable until then. The pin uses the lost symbol. (UX-008)
4. A failing camera, photo library, Settings page or web link shows a message that says what else to try. (BUG-008)
5. Every text field has a permanent visible label. Phone and email are checked in the app with the API's rules, and errors show next to the field before anything is uploaded. (UX-009)
6. The confirmation screen scrolls, its title is a heading, and it has a **My reports** button. (UX-011)
7. Input borders have a contrast of at least 3:1. (UX-012)
8. The app doesn't ask for the microphone. (SEC-013)

### Map (app)

9. A failed load shows a message that fits the cause (offline, busy, rate limited, server problem). **My location** is not shown on top of the error screen. (UX-007)
10. **My location** offers Settings when permission is refused, says so when no position is found, and doesn't use a position older than a minute. (UX-007)
11. A request's timeout covers the whole reply, and moving the map cancels the older request. (BUG-010)
12. Thumbnails and detail photos ask Cloudinary for a suitable size, and fall back to the stored photo if that fails. (PERF-001)
13. The map list has no contact details, only `hasContact`. The app fetches them when a report is opened. (SEC-008)

### API

14. Photos are stored as JPEG in Cloudinary, whatever format was sent. (BUG-009)
15. When flags hide a report, the API posts one message with the report id to `Moderation__AlertWebhookUrl`, if set. A slow or failing webhook never affects the person flagging, and the address is never logged. (OPS-012)
16. Kind, species and flag reason only accept their names, not numbers or combinations. A comment's length is checked after trimming. (BUG-011)
17. Rate limits count one IPv6 /64 as one client, like flag hiding does. (SEC-011)
18. `GET /my-reports` returns `listed`, so the app doesn't repeat the server's 30 and 60 days. It returns 100 reports at a time, with `X-Truncated: true` and `?before=<id>` for the next page, and My reports has **Show more**. (ARCH-003, UX-013)
19. A failed start ends the process with exit code 1. Short database connection failures are retried, and a retry never creates a duplicate report or deletes the photo of a saved one. (OPS-013)
20. `/health` only says the process is up, so a sleeping database doesn't make Render restart the service. `/health/ready` also checks the database and answers `503` when it can't be reached; use it for uptime monitoring. (OPS-013)

### Delivery

21. There is one release path: the GitHub workflow **Release**, started by hand, which runs every API and app check before building. A push never builds the app. (OPS-014)
22. CI lints the app, including the React hook rules. Actions are pinned by commit, and Dependabot proposes updates. CI also runs on pull requests, and starts the API's Docker image against a database. (TEST-003, OPS-016, OPS-017)

## Decisions

Made by Susan on 2026-12-25:

- Alerts go to a webhook (OPS-012, closes Q-05).
- Contact details are only returned for a single report (SEC-008, changes [0014](0014-contact-poster.md)).
- App releases are started by hand, after all checks (OPS-014, changes [0011](0011-store-release.md)).
- `eslint` and `eslint-config-expo` may be added as development packages (TEST-003).

Defaults chosen while writing this spec: the 20 seconds and 50 metres in criteria 1 and 2, and placing the pin by hand when there is no position.

## Out of scope

- Everything that needs Susan's accounts or a phone: OPS-005, OPS-006, OPS-009, OPS-010, OPS-011, OPS-015, TEST-002 and DOC-002.
- Someone can still read contact details one report at a time, at most 120 a minute per network.

## Implementation notes

Implemented 2026-12-26, not deployed.

- API: `ModerationAlerts.cs` (queue, 3 tries, HTTP client logging removed because it would log the secret address), `ClientNetwork.cs`, `EnumNames.cs`, `PhotoFormat.cs`, `FoundPetValidation.cs`. The endpoints file now only has endpoints.
- The start-up hang came from .NET aborting on an unhandled exception while being the container's first process. `Program.cs` now catches it and returns 1. Checked with the Docker image: it exits within a second.
- App: `location.ts`, `PinPicker.tsx`, `Field.tsx`, `PetPhoto.tsx`, `ReportDetails.tsx`, `links.ts`, `contact.ts`, `ownerActions.ts`.
- `publish-main.yml` was removed. `release.yml` needs the `EXPO_TOKEN` secret and has not run yet.
- The lint rule `react-hooks/set-state-in-effect` is off, because screens set a loading state when they open.
- Tests: `BacklogRemediationTests.cs` and `app/__tests__/`.
- Not checked: a real Cloudinary account (JPEG conversion, resized photos), a real webhook, and any phone.

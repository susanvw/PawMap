# PawMap security and privacy specification

- **Status:** Proposed baseline, 2026-12-16. Classification legend in [00-overview](00-overview.md#classification-legend).
- **References:** OWASP API Security Top 10 (2023), OWASP MASVS v2. Applied proportionately: PawMap has no accounts, no payments and public-by-design content.

> **Updated 2026-12-25:** requirement rows were checked against the code after [spec 0015](../0015-audit-remediation.md). Line numbers in rows that didn't change may be out of date. Open work is in the [backlog](../../backlog.md); finding history is in the [register](../../audit-2026-12-16.md).
>
> **Updated 2026-12-26** for [0016](../0016-backlog-remediation.md), [0017](../0017-block-posters-and-terms.md) and [0018](../0018-report-list.md). Tests named `screens.test.tsx` are now in `ReportScreen.test.tsx` and `MapScreen.test.tsx`.

## 1. Identity and trust model

| Principal | Credential | Strength | Where checked |
| --- | --- | --- | --- |
| Viewer | None | — | — |
| Poster | Device id (secure random) in `X-Device-Id`; server compares SHA-256 hash | Bearer secret. Anyone who learns the raw id can act as that poster | `FoundPetEndpoints.FindOwnAsync` |
| Flagging device | Same device id, in the JSON body; hashed when stored | **Self-asserted**, so hiding counts networks instead | `FlagAsync` |
| Operator | `ADMIN_API_KEY` in `X-Admin-Key`; Render-generated value | Strong if the generated key is used | `AdminEndpoints` filter, constant-time compare |

Trust boundaries: phone ↔ API (internet, HTTPS terminated by Render); API ↔ Neon (TLS via `sslmode=require` in the connection string, per README); API ↔ Cloudinary (HTTPS, `Api.Secure = true`); public ↔ Cloudinary photo URLs (anyone with the URL).

## 2. Threat model (summary)

| # | Threat | Asset | Current control | Residual risk | Finding |
| --- | --- | --- | --- | --- | --- |
| T1 | Flood of fake reports | Map quality, Cloudinary/Neon quotas | Per-IP rate limits, 11 MB cap | Many addresses still get around it; CGNAT may block real users | SEC-005, Q-06 |
| T2 | Malicious hiding of genuine reports via flags | Availability of lost-pet reports (core function) | Flags from 3 different networks; 10 flags/hour/IP | Three people, or one person with three connections, can hide a report; the operator gets a message and can undo it | OPS-012 fixed |
| T3 | Taking over someone's owner actions | Reports | Device id hashed on reports and flags | Low | SEC-001 fixed |
| T4 | Harvesting public contact details | Phone numbers, emails | 120 reads/min/IP; omitted once reunited or off the map | One report per request, so at most 120 a minute per network | SEC-008 reduced |
| T5 | Revealing a finder's home | Poster location | User sees "Using your current location" | Exact coordinates, no blurring. A lost-pet pin is always chosen by the owner | Q-08 |
| T6 | Photo metadata leak | Location in EXIF | Cloudinary re-encodes on upload | Not checked live | SEC-009, OPS-009 |
| T7 | Deleted content still served | Photos | Cloudinary `Destroy` with invalidation | Not checked live | SEC-004, OPS-009 |
| T8 | Malicious upload | Server, viewers | Content checked, extension from content, size limit; Cloudinary parses images | Only the file header is checked | SEC-007 fixed |
| T9 | Admin key guessing | All data | Long random key, constant-time compare, 30 requests/min/IP | Low | SEC-010 fixed |
| T10 | Rate-limit bypass with forged `X-Forwarded-For` | T1 controls | `CF-Connecting-IP` on Render | Not checked live | SEC-005, OPS-009 |
| T11 | Secrets in the repo or bundle | Keys | `.gitignore`, EAS env vars, Render `sync: false` | None found (only the dev docker-compose password `pawmap`, local only) | — |
| T12 | Bad deploy reaches production | Availability, data | Render waits for CI | Migrations run at startup | OPS-001 and OPS-013 fixed |

OWASP API Top 10 mapping: API1 (BOLA) owner routes scoped by hash, verified by tests ✔; API2 (authentication) bearer device id, see T3; API3 (property-level) public DTO excludes internal fields ✔; API4 (resource consumption) rate limits and caps ✔ with T1 caveats; API5 (function-level auth) admin filter ✔; API6 (business flows) T2; API7 (SSRF) none; API8 (misconfiguration) exception handler and startup checks ✔, `AllowedHosts: *`; API9 (inventory) no OpenAPI, `getReport` unused; API10 (unsafe consumption) Cloudinary responses checked for errors ✔.

## 3. Security requirements

| ID | Requirement | Class | Pri | Evidence / gap | Tests |
| --- | --- | --- | --- | --- | --- |
| SEC-REQ-001 | Owner actions shall succeed only for the device that created the report; all other cases return `404`. | D·V | Must | 0013 AC5 | `ReuniteTests.Other_devices_and_ownerless_reports_get_404` |
| SEC-REQ-002 | The server shall never store or return a raw device id. | D·V | Must | 0015 AC1 (SEC-001 fixed) | `AuditRemediationTests.Flags_store_only_hashes` |
| SEC-REQ-003 | The device id shall come from a cryptographically secure random generator and be kept in Keychain/Keystore-backed storage. | D·V | Should | 0015 AC20 (SEC-006 fixed) | `services.test.ts` |
| SEC-REQ-004 | Flag-driven auto-hide shall not be triggerable by a single client acting alone. | D·V | Must | 0015 AC2 (SEC-002 fixed) | `AuditRemediationTests.One_network_cannot_hide_a_report` |
| SEC-REQ-005 | Admin endpoints shall require the admin key and be disabled when none is configured. | D·V | Must | 0007 AC5 | `ModerationTests.Admin_needs_the_right_key`, `Admin_is_disabled…` |
| SEC-REQ-006 | Public responses shall not expose internal moderation or ownership fields. | D·V | Must | `FoundPetResponse` | partial |
| SEC-REQ-007 | All untrusted input shall be validated server-side with limits matching storage. | D·V | Must | BUG-003, BUG-004 and BUG-011 fixed | `AuditRemediationTests` |
| SEC-REQ-008 | Uploaded photos shall be verified to be images by content, not only by declared type. | D·V | Should | 0015 AC7 (SEC-007 fixed) | `AuditRemediationTests.Photo_type_is_checked_by_content` |
| SEC-REQ-009 | Rate limits shall key on the real client IP behind Render. | D (unverified) | Must | 0006 AC3 | header-based test only |
| SEC-REQ-010 | Production shall fail to start when required secrets (`DATABASE_URL`, `CLOUDINARY_URL`, `NETWORK_HASH_KEY`) are missing. | D·V | Should | 0015 AC16 (OPS-002 fixed). The process exits with code 1 (OPS-013 fixed) | `AuditRemediationTests.Production_needs_its_settings` |
| SEC-REQ-011 | Errors shall not leak stack traces or internal details. | D·V | Must | 0015 AC17; problem details with a trace id | `AuditRemediationTests.Failed_insert_removes_the_photo_and_returns_a_clean_problem` |
| SEC-REQ-012 | All traffic shall use HTTPS. | D·V (config) | Must | `EXPO_PUBLIC_API_URL` https; Cloudinary secure URLs; no cleartext exceptions in `app.json`. Local dev uses http by design | — |
| SEC-REQ-013 | No secrets shall be committed or bundled. | D·V | Must | Repository scan (audit): Google Maps key via EAS env, admin key generated, Neon/Cloudinary `sync: false` | — |
| SEC-REQ-014 | Releases shall be built only from code that passed CI. | D·V | Should | `release.yml` is the only path and waits for CI (OPS-014 fixed, not run yet) | — |

## 4. Privacy requirements and published statements

The privacy policy, data-deletion page and store data-safety answers are public commitments. Each statement is traced to the code.

| ID | Published statement (source) | Code reality | Class | Finding |
| --- | --- | --- | --- | --- |
| PRIV-001 | "We store only a scrambled (hashed) form of it" (privacy policy line 23); "random install id, stored hashed" (store listing line 42) | Hashed on reports and flags ✔ | D·V | SEC-001 fixed |
| PRIV-002 | "The report, its photo, location and contact details are deleted from our servers straight away" (deletion page line 25) | ✔ for all own reports. CDN copies are cleared, not checked live | D·V (CDN unverified) | BUG-002 fixed, OPS-009 |
| PRIV-003 | "Found-pet reports show on the map for 30 days and lost-pet reports for 60 days" (privacy line 33; store listing line 32 says "Reports stay up for 30 days…") | ✔ Deleted 90 days after that, as the policy says | D·V | SEC-003 fixed |
| PRIV-004 | "Contact details stop being shown once you mark a report as reunited" | ✔ (`FoundPetResponse.From`) | D·V | — |
| PRIV-005 | "PawMap uses your location only while you use the app… does not track you in the background" | ✔ foreground permission only, no background modes | D·V | — |
| PRIV-006 | "We don't use advertising, analytics or tracking SDKs" | ✔ none in `package.json` | D·V | — |
| PRIV-007 | "Short-lived server logs with IP addresses, used only to limit abuse" | Rate-limit warnings log IP; default ASP.NET logging also runs. Retention is Render's | D·V (retention not controlled) | — |
| PRIV-008 | Contact email for requests | susan@svwdesign.com is filled in, but the pages are not published | D (not met) | OPS-005 |
| PRIV-009 | Users can ask what data is held (POPIA) | Operator can query by report via admin list; no tooling | V | — |
| PRIV-010 | Found-report location is the finder's "current position" | ✔ at most a minute old. The user checks it when it is less accurate than 50 m | D·V | BUG-001 fixed |

Additional privacy requirements proposed:

| ID | Requirement | Class | Pri |
| --- | --- | --- | --- |
| PRIV-REQ-001 | A retention period shall be defined for reports, photos and contact details, and enforced automatically. | D·V (0015 AC4) | Must (before public release) |
| PRIV-REQ-002 | Uploaded photos shall carry no location metadata. | D (0015 AC7, unverified live) | Should |
| PRIV-REQ-003 | The privacy policy and store answers shall be re-checked whenever a spec changes data handling (add to the spec template). | I | Should |

# PawMap security and privacy specification

- **Status:** Proposed baseline, 2026-12-16. Classification legend in [00-overview](00-overview.md#classification-legend).
- **References:** OWASP API Security Top 10 (2023), OWASP MASVS v2. Applied proportionately: PawMap has no accounts, no payments and public-by-design content.

## 1. Identity and trust model

| Principal | Credential | Strength | Where checked |
| --- | --- | --- | --- |
| Viewer | None | — | — |
| Poster | Device id (32 hex characters, ~128 bits, from `Math.random`) in `X-Device-Id`; server compares SHA-256 hash | Bearer secret. Anyone who learns the raw id can act as that poster | `FoundPetEndpoints.FindOwnAsync` |
| Flagging device | Same device id, sent raw in the JSON body | **Self-asserted**: the server cannot tell whether two ids come from the same person | `FlagAsync` |
| Operator | `ADMIN_API_KEY` in `X-Admin-Key`; Render-generated value | Strong if the generated key is used | `AdminEndpoints` filter, constant-time compare |

Trust boundaries: phone ↔ API (internet, HTTPS terminated by Render); API ↔ Neon (TLS via `sslmode=require` in the connection string, per README); API ↔ Cloudinary (HTTPS, `Api.Secure = true`); public ↔ Cloudinary photo URLs (anyone with the URL).

## 2. Threat model (summary)

| # | Threat | Asset | Current control | Residual risk | Finding |
| --- | --- | --- | --- | --- | --- |
| T1 | Flood of fake reports | Map quality, Cloudinary/Neon quotas | Per-IP rate limits, 11 MB cap | IP rotation bypasses; CGNAT may block real users | SEC-005 |
| T2 | Malicious hiding of genuine reports via flags | Availability of lost-pet reports (core function) | Unique (report, device id); 10 flags/hour/IP | Device ids are free to invent: 3 requests hide any report; no operator alert | SEC-002 |
| T3 | Taking over someone's owner actions | Reports | Device id hashed on reports | Raw ids stored in `ReportFlags`, so anyone with DB read access gets working credentials | SEC-001 |
| T4 | Harvesting public contact details | Phone numbers, emails | 120 reads/min/IP; omitted after reunited | 200 reports per request; old reports by sequential id | SEC-003, SEC-008 |
| T5 | Revealing a finder's home | Poster location | User sees "Using your current location" | Stale position may be the home address; exact coordinates, no fuzzing | BUG-001, Q-08 |
| T6 | Photo metadata leak | Location in EXIF | Re-encoding at quality 0.5 (likely strips, unverified) | Unverified | SEC-009 |
| T7 | Deleted content still served | Photos | Cloudinary `Destroy` | CDN cache not invalidated (unverified) | SEC-004 |
| T8 | Malicious upload | Server, viewers | Declared content type allow-list, extension from allow-list, size limit; Cloudinary parses images | Content not sniffed server-side | SEC-007 |
| T9 | Admin key guessing | All data | Long random key, constant-time compare | No rate limit on `/admin` | SEC-010 |
| T10 | Rate-limit bypass with forged `X-Forwarded-For` | T1 controls | `ForwardLimit = 1`, all proxies trusted | Depends on Render appending the real IP; unverified | SEC-005 |
| T11 | Secrets in the repo or bundle | Keys | `.gitignore`, EAS env vars, Render `sync: false` | None found (only the dev docker-compose password `pawmap`, local only) | — |
| T12 | Bad deploy reaches production | Availability, data | CI on push | Render auto-deploys regardless of CI; migrations run at startup | OPS-001 |

OWASP API Top 10 mapping: API1 (BOLA) owner routes scoped by hash, verified by tests ✔; API2 (authentication) bearer device id, see T3; API3 (property-level) public DTO excludes internal fields ✔; API4 (resource consumption) rate limits and caps ✔ with T1 caveats; API5 (function-level auth) admin filter ✔; API6 (business flows) T2; API7 (SSRF) none; API8 (misconfiguration) no exception handler, `AllowedHosts: *`, no production config validation (OPS-002/003); API9 (inventory) no OpenAPI, `getReport` unused; API10 (unsafe consumption) Cloudinary responses checked for errors ✔.

## 3. Security requirements

| ID | Requirement | Class | Pri | Evidence / gap | Tests |
| --- | --- | --- | --- | --- | --- |
| SEC-REQ-001 | Owner actions shall succeed only for the device that created the report; all other cases return `404`. | D·V | Must | 0013 AC5 | `ReuniteTests.Other_devices_and_ownerless_reports_get_404` |
| SEC-REQ-002 | The server shall never store or return a raw device id. | I | Must | Contradicted by `ReportFlags.DeviceId` (SEC-001) | missing |
| SEC-REQ-003 | The device id shall come from a cryptographically secure random generator and be kept in Keychain/Keystore-backed storage. | I (storage D·V) | Should | `deviceId.ts` uses `Math.random` (SEC-006); storage is `expo-secure-store` ✔ | none |
| SEC-REQ-004 | Flag-driven auto-hide shall not be triggerable by a single client acting alone. | I | Must | SEC-002, Q-03 | missing |
| SEC-REQ-005 | Admin endpoints shall require the admin key and be disabled when none is configured. | D·V | Must | 0007 AC5 | `ModerationTests.Admin_needs_the_right_key`, `Admin_is_disabled…` |
| SEC-REQ-006 | Public responses shall not expose internal moderation or ownership fields. | D·V | Must | `FoundPetResponse` | partial |
| SEC-REQ-007 | All untrusted input shall be validated server-side with limits matching storage. | D·V (partial) | Must | BUG-004 phone length; BUG-003 `since` offset | partial |
| SEC-REQ-008 | Uploaded photos shall be verified to be images by content, not only by declared type. | I | Should | SEC-007 | missing |
| SEC-REQ-009 | Rate limits shall key on the real client IP behind Render. | D (unverified) | Must | 0006 AC3 | header-based test only |
| SEC-REQ-010 | Production shall fail to start when required secrets (`DATABASE_URL`, `CLOUDINARY_URL`) are missing. | I | Should | Missing Cloudinary silently uses local disk (OPS-002) | missing |
| SEC-REQ-011 | Errors shall not leak stack traces or internal details. | V | Must | Production has no developer exception page; 500 bodies are empty ✔ | none |
| SEC-REQ-012 | All traffic shall use HTTPS. | D·V (config) | Must | `EXPO_PUBLIC_API_URL` https; Cloudinary secure URLs; no cleartext exceptions in `app.json`. Local dev uses http by design | — |
| SEC-REQ-013 | No secrets shall be committed or bundled. | D·V | Must | Repository scan (audit): Google Maps key via EAS env, admin key generated, Neon/Cloudinary `sync: false` | — |
| SEC-REQ-014 | Releases shall be built only from code that passed CI. | I | Should | `release.yml` not gated (OPS-004) | — |

## 4. Privacy requirements and published statements

The privacy policy, data-deletion page and store data-safety answers are public commitments. Each statement is traced to the code.

| ID | Published statement (source) | Code reality | Class | Finding |
| --- | --- | --- | --- | --- |
| PRIV-001 | "We store only a scrambled (hashed) form of it" (privacy policy line 23); "random install id, stored hashed" (store listing line 42) | Reports: hashed ✔. Flags: **raw** id stored | D (not met) | SEC-001 |
| PRIV-002 | "The report, its photo, location and contact details are deleted from our servers straight away" (deletion page line 25) | True for visible reports. Hidden reports cannot be deleted by the poster; photos may remain cached on the CDN | D (partly met) | BUG-002, SEC-004 |
| PRIV-003 | "Found-pet reports show on the map for 30 days and lost-pet reports for 60 days" (privacy line 33; store listing line 32 says "Reports stay up for 30 days…") | Map ✔. Rows, photos and contact details are kept forever and still returned by `GET /found-pets/{id}` | D (wording ambiguous) | SEC-003, Q-02 |
| PRIV-004 | "Contact details stop being shown once you mark a report as reunited" | ✔ (`FoundPetResponse.From`) | D·V | — |
| PRIV-005 | "PawMap uses your location only while you use the app… does not track you in the background" | ✔ foreground permission only, no background modes | D·V | — |
| PRIV-006 | "We don't use advertising, analytics or tracking SDKs" | ✔ none in `package.json` | D·V | — |
| PRIV-007 | "Short-lived server logs with IP addresses, used only to limit abuse" | Rate-limit warnings log IP; default ASP.NET logging also runs. Retention is Render's | D·V (retention not controlled) | — |
| PRIV-008 | Contact email for requests | `[contact email]` placeholder on all pages and the store listing | D (not met) | OPS-005 |
| PRIV-009 | Users can ask what data is held (POPIA) | Operator can query by report via admin list; no tooling | V | — |
| PRIV-010 | Found-report location is the finder's "current position" | May be a stale earlier position | D (not met) | BUG-001 |

Additional privacy requirements proposed:

| ID | Requirement | Class | Pri |
| --- | --- | --- | --- |
| PRIV-REQ-001 | A retention period shall be defined for reports, photos and contact details, and enforced automatically. | O | Must (before public release) |
| PRIV-REQ-002 | Uploaded photos shall carry no location metadata. | I | Should |
| PRIV-REQ-003 | The privacy policy and store answers shall be re-checked whenever a spec changes data handling (add to the spec template). | I | Should |

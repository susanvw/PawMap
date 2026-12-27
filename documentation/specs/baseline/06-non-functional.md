# PawMap non-functional requirements

- **Status:** Proposed baseline, 2026-12-16. Classification legend in [00-overview](00-overview.md#classification-legend).
- No measurable targets have been approved. Where none exists the entry says **not specified** and points at an open question. No target here has been invented.

> **Updated 2026-12-25:** requirement rows were checked against the code after [spec 0015](../0015-audit-remediation.md). Line numbers in rows that didn't change may be out of date. Open work is in the [backlog](../../backlog.md); finding history is in the [register](../../audit-2026-12-16.md).
>
> **Updated 2026-12-26** for [0016](../0016-backlog-remediation.md), [0017](../0017-block-posters-and-terms.md) and [0018](../0018-report-list.md). Tests named `screens.test.tsx` are now in `ReportScreen.test.tsx` and `MapScreen.test.tsx`.

| ID | Area | Requirement | Class | Evidence | Status |
| --- | --- | --- | --- | --- | --- |
| NFR-001 | Responsiveness | The app shall tolerate a ~1 minute server cold start: 90 s upload timeout, 60 s load timeout, slow message after 5 s. | D·V | 0005 | Implemented |
| NFR-002 | Performance | API latency targets (e.g. p95 for `GET /found-pets`). | O | none | **Not specified** (Q-14) |
| NFR-003 | Capacity | List responses capped at 200 reports; own reports at 100 per page; admin list at 500; upload at 11 MB. | D·V | 0009, code | Implemented |
| NFR-004 | Scalability | Expected report volume and concurrent users. | O | none | **Not specified** (Q-14) |
| NFR-005 | Availability | Uptime target. Free Render tier sleeps by decision (0005). | O | 0005 decision | **Not specified** |
| NFR-006 | Durability | Backup frequency, restore time (RPO/RTO). | O | Neon defaults | **Not specified** (Q-09) |
| NFR-007 | Data usage | The map shall load only the visible area, debounced 500 ms. | D·V | 0009 | Implemented |
| NFR-008 | Accessibility | Screen-reader labels and roles, AA contrast, safe areas (spec 0003); touch targets and large text (MOB-UX-004/005). | D·V / I | 0003 | Implemented; not checked on a phone (TEST-002) |
| NFR-009 | Compatibility | Minimum iOS and Android versions. | O | Expo SDK 57 defaults apply; not documented | **Not specified** (Q-15) |
| NFR-010 | Compatibility | Older app builds shall keep working with the API: new fields optional with defaults, list remains a plain array. | D·V | 0009, 0012 | Implemented |
| NFR-011 | Localisation | English only; no localisation. Dates shown in device locale and time zone. | D·V | 0003 out of scope; `toLocaleString` | Implemented |
| NFR-012 | Time zones | Server stores and compares UTC; accepts client time stamps with any offset. | D·V | 0015 AC10 | Implemented |
| NFR-013 | Maintainability | Every behaviour change starts with a spec; CI on every push. | D·V | specs README, 0011 | Implemented |
| NFR-014 | Testability | API behaviour covered by integration tests against real Postgres; app behaviour covered by [component / e2e tests]. | D·V (API) / O (app) | `api.Tests`, `app/__tests__` | Implemented for the main journeys; phone test open (TEST-002) |
| NFR-015 | Observability | Logs, alerts and crash reporting. | O | none | **Not specified** (Q-13, OPS-015) |
| NFR-016 | Security | See [04-security-and-privacy](04-security-and-privacy.md). | — | — | — |
| NFR-017 | Platform parity | Same features on iOS and Android; maps differ by provider. | D·V | 0010 | Implemented (not device-tested) |
| NFR-018 | Device | Portrait only, light mode only; tablets supported on iOS without a tablet layout. | D·V | `app.json`, 0003 | Implemented |

# PawMap mobile app specification (`app/`)

- **Status:** Proposed baseline, 2026-12-16. Classification legend in [00-overview](00-overview.md#classification-legend).
- **Feature specs consolidated:** 0001, 0002, 0003, 0005, 0006, 0007, 0009, 0010, 0011, 0012, 0013, 0014.

> **Updated 2026-12-25:** requirement rows were checked against the code after [spec 0015](../0015-audit-remediation.md). Line numbers in rows that didn't change may be out of date. Open work is in the [backlog](../../backlog.md); finding history is in the [register](../../audit-2026-12-16.md).
>
> **Updated 2026-12-26** for [0016](../0016-backlog-remediation.md), [0017](../0017-block-posters-and-terms.md) and [0018](../0018-report-list.md). Tests named `screens.test.tsx` are now in `ReportScreen.test.tsx` and `MapScreen.test.tsx`.

## 1. Overview

| Item | Value (verified) |
| --- | --- |
| Platforms | iOS (`supportsTablet: true`) and Android; portrait; light mode only (`app/app.json`) |
| Framework | Expo SDK 57 managed workflow with config plugins, React Native 0.86.3, TypeScript strict |
| Bundle id / package | `com.svwdesign.pawmap` |
| Navigation | Hand-rolled two-tab shell in `App.tsx`; both screens stay mounted and are hidden with `display: none`. Modals for My reports and the report details sheet. No navigation library, no deep links. |
| State | Local `useState` per screen; module-level own-report id set with listeners in `reports.ts`; no global store; nothing persisted except the device id. |
| Networking | `api.ts` `apiFetch` (timeouts, slow callback, `ApiError` kinds); base URL from `EXPO_PUBLIC_API_URL` (`config.ts`) |
| Storage | `expo-secure-store` key `pawmap.deviceId` only |
| Native capabilities | Camera and photo library (`expo-image-picker`), foreground location (`expo-location`), maps (`react-native-maps`: Apple Maps on iOS, Google Maps on Android) |
| Permissions declared | Camera, photo library, location when in use (iOS strings in `app.json`); Android `ACCESS_COARSE_LOCATION`, `ACCESS_FINE_LOCATION`. No microphone (0016) |
| External links | Privacy and support pages on svwdesign.com, `tel:`, `sms:`, `mailto:` |

## 2. Screens

| Screen / component | File | Purpose | Entry | Exit |
| --- | --- | --- | --- | --- |
| Shell and tab bar | `App.tsx` | Two tabs: **Report** (default) and **Map**. Starts the server wake-up call. | App start | — |
| Report form | `ReportScreen.tsx` | Post a found or lost report | Report tab | Submit → Confirmation; My reports link → My reports |
| Confirmation | `ReportScreen.tsx` (`submitted`) | Thank the poster | Successful submit | View on map (switches tab), Report another pet (resets form), My reports |
| Pin picker | `PinPicker.tsx` | Place a lost pet's pin, or correct an uncertain found position | Lost kind selected, or no accurate position | — |
| My reports | `MyReportsScreen.tsx` (page-sheet modal) | List this install's reports, mark reunited, delete | "My reports" link on the Report form | ✕ or system back |
| Map | `MapScreen.tsx` | Browse reports in the visible area with filters | Map tab, "View on map" | Tab change |
| Report list | `ReportList.tsx` | The same reports as a list (0018) | **List** on the Map tab | **Map** |
| Report details | `ReportDetails.tsx` (page-sheet modal) | Photo, details, contact buttons, owner actions or Report a problem | Tap a marker or a list row | ✕, Close, system back |
| Report a problem | `ReportDetails.tsx` `ReportProblem` | Flag with a reason | Details sheet of someone else's report | Sent message or Cancel |

## 3. User journeys

### J1 Report a found pet (F1)

Preconditions: none (no login). Role: viewer becoming poster.

1. App opens on **Report**, kind **I found a pet**. The app asks for location permission and reads the position once; it shows "Getting your location…", then "📍 Using your current location". In parallel it calls `GET /health` to wake the server.
2. User taps **Take Photo** (camera permission is requested; if refused, an alert offers Settings) or **choose a photo from your library**.
3. User picks Dog, Cat or Other; optionally adds a comment and contact details.
4. "Still needed: …" lists anything missing; **Submit** stays disabled until photo, species and location are present. An uncertain or missing position shows a map to place the pin (0016).
5. Submit uploads a multipart form (`POST /found-pets`) with `X-Device-Id`. After 5 s the hint "Connecting to PawMap… this can take up to a minute." appears. Timeout 90 s, no automatic retry.
6. Success: the new id is added to the own-report set; Confirmation shows **View on map** and **Report another pet**.
7. Failure: an alert. Rejected (4xx) shows the API's field messages with OK; rate limited, server error or network error offer **Try again**, which resubmits the unchanged form.

Completion: report exists, appears on the map for viewers in that area.

### J2 Report a lost pet (F2)

As J1, except: user selects **I lost my pet**; the title becomes "Report a Lost Pet"; a pet-name field (max 50) appears; the comment is labelled "Description (optional)"; a 220 pt map lets the user tap or drag a pin to where the pet was last seen. The map opens at the GPS position if one is known, otherwise over South Africa. There is no pin, and Submit is disabled, until the user taps or chooses **Use my current location** (0016). Switching back to **I found a pet** discards the pin and re-reads GPS.

### J3 Browse the map and contact a poster (F3, F4)

1. The Map tab loads reports for the visible area after the map is ready, then centres on the user if location permission was already granted, otherwise on the newest report returned.
2. Panning or zooming reloads after 500 ms of stillness. Filters: **All / Lost / Found** and **All pets / Dogs / Cats / Other**.
3. Markers are orange for lost and blue for found. Tapping opens the details sheet: title (e.g. "Lost dog: Bella"), photo ("Photo unavailable" on failure), comment, "Reported 2 hours ago · local date-time", and **Call / Text / Email** buttons or "No contact details. Check back here or with local shelters."
4. Each time the Map tab becomes active again, the visible area reloads.

### J4 Flag a report (F5)

From the details sheet of a report that is not the user's own: **Report a problem** → reasons *Spam or fake*, *Inappropriate photo*, *Wrong location*, *Other* → "Thanks for letting us know. We'll review this report." Errors show inline and keep the reason list.

### J5 Manage own reports (F6)

From **My reports** (Report screen footer) or from the details sheet of an own report: **Mark reunited** (confirmation: "The report leaves the map and your contact details stop being shown. This can't be undone.") or **Delete** (destructive confirmation: "The report and its photo are removed for good."). My reports shows newest first with "On the map", "No longer on the map", "Hidden for review" or "Reunited 🎉".

### J6 Server is asleep or connection is slow (F7)

Every request has a timeout; after 5 s screens say "Connecting to PawMap… this can take up to a minute." Map loads retry once after a network failure; submissions never retry automatically.

## 4. Functional requirements

### 4.1 Reporting (F1, F2, F3)

| ID | Requirement | Class | Pri | Source / evidence | Tests |
| --- | --- | --- | --- | --- | --- |
| MOB-FR-001 | The Report screen shall open first and offer a choice between **I found a pet** and **I lost my pet**, defaulting to found. | D·V | Must | 0003 AC1, 0012 AC1; `ReportScreen.tsx:31-41`, `App.tsx:18` | none (no app tests) |
| MOB-FR-002 | On opening, the Report screen shall request foreground location permission and capture the current position. | D·V | Must | 0001 AC1; `ReportScreen.tsx:55-81` | none |
| MOB-FR-003 | For a found report, the location submitted shall be the device's position **at the time of reporting**, not an earlier one. | D·V | Must | 0001, 0012 AC4, 0015 AC18; `ReportScreen.tsx` reads the position again when it is over a minute old (BUG-001 fixed). High accuracy with a 20 s limit; above 50 m the user checks the pin (BUG-007 fixed) | `screens.test.tsx` (BUG-001) |
| MOB-FR-004 | If location permission is denied, the screen shall explain why it is needed and offer **Open Settings** and **Try again**; if the position cannot be read, it shall say so and offer **Try again**. | D·V | Must | 0001 AC1; `ReportScreen.tsx:343-377` | none |
| MOB-FR-005 | The user shall be able to take a photo with the camera; if camera permission is refused, an alert shall offer to open Settings or to choose a photo instead. | D·V | Must | 0001 AC2, 0012 AC2; `ReportScreen.tsx:83-100` | none |
| MOB-FR-006 | The user shall be able to choose a photo from the library, for both kinds, without a permission prompt. | D·V | Must | 0012 AC2; `ReportScreen.tsx:103-108` | none |
| MOB-FR-007 | The user shall pick exactly one species: Dog, Cat or Other. | D·V | Must | 0001 AC3; `ReportScreen.tsx:281-299` | none |
| MOB-FR-008 | The user may add a comment (found) or description (lost) of up to 500 characters. | D·V | Must | 0001 AC4, 0012 AC3; `ReportScreen.tsx:313-322` | none |
| MOB-FR-009 | **Submit** shall be disabled until a photo, a species and a location exist, and the form shall list what is still needed. | D·V | Must | 0001 AC5; `ReportScreen.tsx:184-194,418-435` | none |
| MOB-FR-010 | The form shall keep its contents when switching to the Map tab and back. | D·V | Must | 0001 AC6, 0003 AC2; `App.tsx:26-34` | none |
| MOB-FR-011 | Submission shall send `kind`, `species`, optional `petName`, `contactPhone`, `contactEmail`, `comment` (trimmed, omitted when blank), `latitude`, `longitude`, `photo`, and the `X-Device-Id` header. | D·V | Must | 0012, 0013 AC1, 0014; `ReportScreen.tsx:117-145` | none |
| MOB-FR-012 | A report shall be submitted at most once per user action: no automatic retry, and Submit disabled while sending. | D·V | Must | 0005 AC4, AC6, 0015 AC19; a `sending` ref and an `Idempotency-Key` (BUG-005 fixed) | `screens.test.tsx` (BUG-005) |
| MOB-FR-013 | On success, a confirmation shall offer **View on map** and **Report another pet**; "Report another" clears photo, species, comment and pet name, keeps contact details and re-reads the location. | D·V | Must | 0001 AC7, 0014 notes; `ReportScreen.tsx:174-224` | none |
| MOB-FR-014 | On failure, the form shall be kept; a rejected (4xx) report shows the API's field messages with OK; rate-limited, server and network failures offer **Try again**. | D·V | Must | 0001 AC8, 0005 AC4, AC7, 0006 AC5; `ReportScreen.tsx:154-171`, `errors.ts` | none |
| MOB-FR-015 | For a lost report, the user shall be able to enter an optional pet name of up to 50 characters. | D·V | Must | 0012 AC3; `ReportScreen.tsx:301-311` | none |
| MOB-FR-016 | For a lost report, a map shall let the user tap or drag a pin to where the pet was last seen; there is no pin until the owner chooses a place (UX-008 fixed). | D·V | Must | 0012 AC4; `ReportScreen.tsx:324-330,463-502` | none |
| MOB-FR-017 | A late GPS fix shall not move a pin the owner already placed. | V | Should | `ReportScreen.tsx:69-76` | none |
| MOB-FR-018 | Switching from lost to found shall discard the last-seen pin and re-read GPS. | D·V | Must | 0012 notes; `ReportScreen.tsx:110-115` | none |
| MOB-FR-019 | With no GPS position, the last-seen map shall open on a default region. Today that region is South Africa. | V / O | Should | `ReportScreen.tsx:35-36`; market not specified (Q-10) | none |
| MOB-FR-020 | The form shall offer optional phone (phone keyboard, max 30 characters) and email (email keyboard, max 254) fields, with the note "Shown publicly on your report so people can reach you." | D·V | Must | 0014 AC1; `ReportScreen.tsx:382-411` | none |
| MOB-FR-021 | Above Submit, the form shall state that the photo, comment, location and contact details are visible to everyone. | V | Must (proposed) | `ReportScreen.tsx:413-416` | none |
| MOB-FR-022 | The details sheet shall show **Call** and **Text** (phone) and **Email** (email, subject "About the {kind} {species} on PawMap") when the report has contact details, else "No contact details. Check back here or with local shelters." | D·V | Must | 0014 AC3, AC4; `MapScreen.tsx:412-449`. Spec wording "About your lost dog" vs code "About the lost dog"; SMS body not pre-filled | none |
| MOB-FR-023 | Dialling, messaging and mail links shall strip formatting from the phone number and say so if no handler exists. | V | Should | `MapScreen.tsx:422,440` | none |
| MOB-FR-024 | Every field shall have a visible label, and phone and email shall be checked before the upload with the API's rules. | D·V | Must | 0016 AC5; `Field.tsx`, `contact.ts` | `ReportScreen.test.tsx`, `services.test.ts` |
| MOB-FR-025 | The form shall say that submitting means agreeing to the terms, with a link. | D·V | Must | 0017 AC7 | none |
| MOB-FR-026 | Contact details shall be loaded when a report is opened. | D·V | Must | 0016 AC13; `ReportDetails.tsx` | `MapScreen.test.tsx` (SEC-008) |

### 4.2 Map (F4)

| ID | Requirement | Class | Pri | Source / evidence | Tests |
| --- | --- | --- | --- | --- | --- |
| MOB-FR-030 | The map shall use native maps: Apple Maps on iOS, Google Maps on Android with a key supplied at build time. | D·V | Must | 0010 AC1; `MapScreen.tsx:220-241`, `app.config.js` | none |
| MOB-FR-031 | The map shall request reports for the visible area (`minLat`, `minLng`, `maxLat`, `maxLng`, clamped to valid ranges) after the map stops moving for about 500 ms. | D·V | Must | 0009 AC2, 0010 AC2; `MapScreen.tsx:64-84,171-175` | none |
| MOB-FR-032 | A newer request shall cancel the older one (BUG-010 fixed). | V | Must | `MapScreen.tsx:117,131` | none |
| MOB-FR-033 | The map shall centre on the user at a neighbourhood zoom (0.05° span) when location permission is already granted; otherwise on the newest report; otherwise on the world view. | D·V | Must | 0009 AC1; `MapScreen.tsx:136-139,151-169,177-182` | none |
| MOB-FR-034 | A **My location** button shall recentre on the user, requesting permission if needed, offering Settings when refused and saying so when there is no position (0016). | D·V | Must | 0009 AC8; `MapScreen.tsx:293-300` | none |
| MOB-FR-035 | Filter chips **All / Lost / Found** and **All pets / Dogs / Cats / Other** shall reload the visible area when changed. | D·V | Must | 0012 AC8; `MapScreen.tsx:186-194,258-263` | none |
| MOB-FR-036 | Lost markers shall differ from found markers by colour **and icon**. | D·V | Must | 0012 AC7, 0015 AC21; `pin-lost.png`, `pin-found.png` (UX-001 fixed, needs a phone check) | `screens.test.tsx` (UX-001) |
| MOB-FR-037 | Each marker shall have an accessibility label with title and age, e.g. "Lost dog: Bella, reported 2 hours ago". | D·V | Must | 0010 AC4; `MapScreen.tsx:237` | none |
| MOB-FR-038 | Tapping a marker shall open the details sheet with title, photo (fallback "Photo unavailable"), comment, relative and absolute time, contact buttons, owner actions or Report a problem, and Help and Privacy links. | D·V | Must | 0002 AC3, 0012 AC7; `MapScreen.tsx:302-375` | none |
| MOB-FR-039 | Banners shall show loading ("Loading reports…" then the slow message), refresh failure ("Couldn't refresh — showing the last loaded reports."), empty ("No matching pets reported here recently.") and truncation ("Showing the newest N reports. Zoom in to see more."). | D·V | Must | 0002 AC5, 0009 notes; `MapScreen.tsx:265-291` | none |
| MOB-FR-040 | If the first load fails, a full-screen error that names the cause, with **Retry**, shall replace the map overlays. | D·V | Must | 0002 AC5; `MapScreen.tsx:243-256` | none |
| MOB-FR-041 | The visible area shall reload each time the Map tab becomes active after the first load. | D·V | Must | 0002 AC1; `MapScreen.tsx:203-208` | none |
| MOB-FR-042 | Loading the map shall retry once after a network failure or timeout (60 s). | D·V | Must | 0005 AC1, AC3; `api.ts:54-63` | none |
| MOB-FR-043 | A map view that spans the 180° meridian shall show reports on both sides. | D·V | Could | 0015 AC13; `bounds.ts` (BUG-006 fixed) | `services.test.ts` (BUG-006) |
| MOB-FR-044 | After the owner marks reunited or deletes a report from the details sheet, its marker shall disappear immediately. | D·V | Should | 0015 AC25; `onReportRemoved` covers the details sheet and My reports (UX-005 fixed) | `screens.test.tsx` (UX-005) |
| MOB-FR-045 | Reports shall be identified as the user's own using `GET /my-reports`, loaded when the map is ready, and updated after creating or deleting a report. | D·V | Must | 0013 design; `reports.ts:29-76`, `MapScreen.tsx:181` | none |
| MOB-FR-046 | The Map tab shall offer the loaded reports as a list, with **Search a wider area**. | D·V | Must | 0018; `ReportList.tsx` | `MapScreen.test.tsx` (UX-010) |
| MOB-FR-047 | Photos shall be requested in a suitable size, falling back to the stored photo. | D·V | Should | 0016 AC12; `PetPhoto.tsx` | `services.test.ts` (PERF-001) |

### 4.3 Flagging (F5)

| ID | Requirement | Class | Pri | Source / evidence | Tests |
| --- | --- | --- | --- | --- | --- |
| MOB-FR-050 | The details sheet of a report that is not the user's own shall offer **Report a problem** with four reasons. | D·V | Must | 0007 AC1; `MapScreen.tsx:354-356,451-519` | none |
| MOB-FR-051 | Sending a flag shall call `POST /found-pets/{id}/flags` with the reason and device id, then thank the user. | D·V | Must | 0007 AC2; `MapScreen.tsx:461-479` | none |
| MOB-FR-052 | A failed flag shall show an inline error and keep the reasons on screen. | V | Should | `MapScreen.tsx:475-478` | none |
| MOB-FR-053 | The flag state shall reset when a different report is shown. | V | Should | `MapScreen.tsx:456-459` | none |
| MOB-FR-054 | The details sheet of someone else's report shall offer **Hide this poster's reports**, and My reports **Show hidden posters again**. | D·V | Must | 0017 AC1, AC2 | `MapScreen.test.tsx`, `MyReportsScreen.test.tsx` (SEC-012) |
| MOB-FR-055 | A blocked poster shall be told that they can't post, and how to contact PawMap. | D·V | Must | 0017 AC6; `errors.ts` | `ReportScreen.test.tsx` (SEC-012) |

### 4.4 Own reports (F6)

| ID | Requirement | Class | Pri | Source / evidence | Tests |
| --- | --- | --- | --- | --- | --- |
| MOB-FR-060 | On first use, the app shall create a random device id and keep it in the platform secure store; every later call uses the same id. | D·V | Must | 0007 design, 0013; `deviceId.ts` | none |
| MOB-FR-061 | The device id shall be generated with a cryptographically secure random source. | D·V | Should | 0015 AC20; `deviceId.ts` (SEC-006 fixed) | `services.test.ts` (SEC-006) |
| MOB-FR-062 | **My reports** shall list this install's reports, newest first, with photo, title, date and status, and states for loading, error with **Try again**, and empty ("Reports you post from this phone show up here…"). | D·V | Must | 0013 AC2; `MyReportsScreen.tsx:41-134` | none |
| MOB-FR-063 | **Mark reunited** shall be offered only on open reports, and **Delete** on all, each after a confirmation. | D·V | Must | 0013 AC3; `MyReportsScreen.tsx:10-39,114-123` | none |
| MOB-FR-064 | The details sheet of an own report shall show "You posted this report." with **Mark reunited** and **Delete** instead of Report a problem. | D·V | Must | 0013 AC3; `MapScreen.tsx:344-353` | none |
| MOB-FR-065 | A failed owner action shall show an error alert and leave the list unchanged. | V | Must | `MyReportsScreen.tsx:28-32` | none |
| MOB-FR-066 | A report hidden by moderation shall stay visible to its poster with an explanation, and be deletable. | D·V | Must | 0015 AC9; `MyReportsScreen.tsx:122-126` (BUG-002 fixed) | `services.test.ts` (BUG-002) |
| MOB-FR-067 | Access to own reports after reinstalling the app or changing phone is not supported. | D·V | — | 0013 out of scope. On iOS the secure-store item may survive reinstall (DOC-002, needs verification) | none |

### 4.5 Connectivity and errors (F7, F8)

| ID | Requirement | Class | Pri | Source / evidence | Tests |
| --- | --- | --- | --- | --- | --- |
| MOB-FR-070 | All API calls shall go through one helper with a timeout: 90 s for report upload, 60 s for everything else. | D·V | Must | 0005 AC1; `api.ts`, callers | none |
| MOB-FR-071 | When a request is still running after 5 s, the screen shall say "Connecting to PawMap… this can take up to a minute." | D·V | Must | 0005 AC2; `ReportScreen.tsx:437-441`, `MapScreen.tsx:270-272` | none |
| MOB-FR-072 | On start, the app shall call `GET /health` in the background and ignore failures. | D·V | Must | 0005 AC5; `App.tsx:21-24`, `api.ts:66-68` | none |
| MOB-FR-073 | Errors shall be classified as rejected (4xx), rate limited (429), server (5xx) and network (no response or timeout), with a message for each. | D·V | Must | 0005 AC7; `api.ts:45-51`, `errors.ts` | none |
| MOB-FR-074 | A 429 shall show "Please wait a moment" with text suited to the action that was limited. | D·V | Should | 0006 AC5, 0015 AC22 (UX-002 fixed). Also on the map (UX-007 fixed) | `services.test.ts` (UX-002) |
| MOB-FR-075 | Error messages shall describe the action that failed (report, flag, reunite, delete, load). | D·V | Should | 0015 AC22; `errors.ts` (UX-002 fixed). The map uses it too (UX-007 fixed) | `services.test.ts` (UX-002) |
| MOB-FR-076 | Offline queueing of reports is not supported. | D·V | Won't (now) | 0005 out of scope | — |

### 4.6 Legal and help (F10)

| ID | Requirement | Class | Pri | Source / evidence | Tests |
| --- | --- | --- | --- | --- | --- |
| MOB-FR-080 | The Report screen footer and the details sheet shall link to **Help** (`https://svwdesign.com/pawmap/support/`) **Privacy** (`https://svwdesign.com/pawmap/privacy/`) and **Terms** (`https://svwdesign.com/pawmap/terms/`), opened in the browser. | D·V | Must | 0011 AC2; `config.ts:20-21`, `ReportScreen.tsx:443-455`, `MapScreen.tsx:357-364` | none |
| MOB-FR-081 | The linked pages shall be published, with a real contact email, before any public release. | D (not met) | Must | 0011 AC1. The contact email is filled in, but the pages answered `404` on 2026-12-25 (OPS-005 open) | none |

## 5. UX and accessibility requirements

| ID | Requirement | Class | Pri | Source / evidence |
| --- | --- | --- | --- | --- |
| MOB-UX-001 | Content shall respect safe areas on all phone shapes. | D·V | Must | 0003 AC3; `SafeAreaProvider`, insets in every screen |
| MOB-UX-002 | The keyboard shall not cover form fields on iOS, and dragging the form shall dismiss it. | D·V | Must | 0003 AC7; `ReportScreen.tsx:227-235` (Android relies on default `adjustResize`, not verified) |
| MOB-UX-003 | Destructive or irreversible actions (delete, mark reunited) shall require confirmation. | D·V | Must | 0013 AC3 |
| MOB-UX-004 | Touch targets shall be at least 44×44 pt (iOS) / 48×48 dp (Android), including hit slop. | D·V | Should | 0015 AC23; `MIN_TOUCH` in `theme.ts` (UX-003 fixed, needs a phone check) |
| MOB-UX-005 | Layouts shall remain usable at the largest system font sizes. | I | Should | The map banner now sits under the chips (UX-004 fixed, 0015 AC24). The confirmation screen scrolls (UX-011 fixed) |
| MOB-UX-006 | Before submitting, users shall be told what is public. | V | Must | MOB-FR-021 |
| MOB-A11Y-001 | The tab bar shall be a tab list whose tabs expose their selected state. | D·V | Must | 0003 AC4; `App.tsx:36-55` |
| MOB-A11Y-002 | Buttons, links, radio groups and headers shall have accessibility roles and labels. | D·V | Must | 0003 AC5. Gaps: the photo-library link and footer links rely on their text (acceptable); flag reasons use role `button` inside a `radiogroup` |
| MOB-A11Y-003 | Text colours shall meet WCAG AA (4.5:1) on their backgrounds. | D·V | Must | 0003 AC6; `theme.ts` (muted 5.3:1, lost 5.2:1 on white). Not checked on `surface` (#f0f0f0) backgrounds |
| MOB-A11Y-004 | Meaning shall not depend on colour alone. | D·V | Should | 0015 AC21; pins differ by symbol (UX-001 fixed) |
| MOB-A11Y-005 | Status changes (location, slow connection, flag sent, banners) shall be announced politely. | D·V | Should | 0015 AC26; live regions on Android, `announce.ts` on iOS |
| MOB-A11Y-006 | Reduced-motion settings shall be respected for map animations. | D·V | Could | 0015 AC26; `MapScreen.tsx:96-102` |

## 6. Screen state matrix

| Screen | Loading | Empty | Success | Error | Offline / slow | Disabled |
| --- | --- | --- | --- | --- | --- | --- |
| Report form | Location: spinner + "Getting your location…" | n/a | Confirmation screen | Alert per error kind; location denied / failed messages | 5 s slow hint; 90 s timeout | Submit disabled with "Still needed: …" |
| Last-seen map | Native map loading | No pin until tap (no GPS) | Pin shown | Map error not handled (native) | — | — |
| Map | Banner "Loading reports…" | "No matching pets reported here recently." | Markers | First load: full-screen Retry; later: "Couldn't refresh" banner | Slow banner; one retry | — |
| Details | Photo loads natively | "No contact details…" | — | "Photo unavailable" | — | — |
| Report a problem | Spinner, reasons disabled | — | "Thanks for letting us know…" | Inline error | — | Reasons disabled while sending |
| My reports | Spinner | Explanation text | List | Error text + Try again | — | Row actions replaced by spinner while busy |

## 7. Error and edge cases

| Case | Current behaviour (verified) | Required behaviour | Ref |
| --- | --- | --- | --- |
| App left in background, user later reports a found pet elsewhere | Position is read again | Fresh position at report time, or show the pin and its age | BUG-001 fixed |
| Upload times out after the server saved it; user taps Try again | The saved report is returned | No duplicate (idempotency key) or a clear warning | BUG-005 fixed |
| Double tap on Submit | One request | One request | BUG-005 fixed |
| Secure store unavailable | `getDeviceId` throws; shown as "Couldn't connect" | Specific message | UX-002 fixed |
| Report hidden by flags | Stays in My reports with an explanation; can be deleted | As current | BUG-002 fixed |
| Map spans 180° meridian | Both sides | Both sides | BUG-006 fixed |
| `GET /my-reports` fails at map start | Tried again when the map is reopened | Retry or fall back | UX-005 fixed |
| Photo is PNG/HEIC from the library | Sent as `photo.jpg`, `image/jpeg`; the API detects the real type | A format both platforms can show | SEC-007 and BUG-009 fixed: stored as JPEG. Check live |
| More than 100 own reports | 100 at a time with **Show more** | As current | UX-013 fixed |
| Phone with no handler for `tel:`/`sms:` (tablet) | A message says so | Feedback | MOB-FR-023 |

## 8. Acceptance criteria (Given/When/Then)

Existing approved criteria remain in the feature specs. These add the behaviour that is verified but was not written down, plus the corrected or open items.

- **MOB-FR-003**
  - Given the Report tab was opened at point A and the app stayed in memory, when the user moves more than 100 m to point B and submits a found report, then the submitted coordinates are within GPS accuracy of B.
  - Given the app returns to the foreground on the Report tab in found mode, then the position is refreshed and "Getting your location…" is shown until it is.
- **MOB-FR-012**
  - Given a complete form, when Submit is tapped twice within 100 ms, then exactly one `POST /found-pets` request is sent.
- **MOB-FR-017**
  - Given lost mode with no GPS fix yet, when the user taps the map and the GPS fix arrives afterwards, then the pin stays where the user tapped.
- **MOB-FR-036 / MOB-A11Y-004**
  - Given a lost and a found report in view, when viewed in greyscale, then they are distinguishable by marker shape or icon.
- **MOB-FR-043**
  - Given a map region from 170°E to 170°W, when it loads, then reports at 175°E and 175°W are both shown.
- **MOB-FR-074 / 075**
  - Given flagging returns 429, then the message refers to flagging, not to sending reports.
- **MOB-UX-004**
  - Given any tappable control, then its touch area including hit slop is at least 44×44 pt on iOS and 48×48 dp on Android.

# PawMap backlog

The single list of outstanding work, from the technical debt and quality audit of 2026-12-25. The audit covered `HEAD` (`9bf4ff4`) plus the work for [spec 0015](specs/0015-audit-remediation.md), which was committed afterwards as `f143542`. Earlier audits ([2026-11-21](audit-2026-11-21.md), [2026-12-08](audit-2026-12-08.md), [2026-12-16](audit-2026-12-16.md)) stay as history.

**How to use it:** work from the top, one approved task at a time. Close a task here only after checking the code or the live service. Tasks marked "needs a spec" follow the [spec workflow](specs/README.md) first.

**Priority:** P0 = nobody can use the app until it is done, or work can be lost. P1 = before a public release. P2 = soon after. P3 = when convenient.

**Evidence:** *Confirmed* = seen in the code, a test run or the live service. *To check* = likely from the code, but needs a device, a live service or a policy to be sure.

## What was reviewed

| App or component | Stack | Depends on |
| --- | --- | --- |
| Mobile app (`app/`) | Expo SDK 57, React Native 0.86, TypeScript | API, Cloudinary (photos), Apple and Google Maps, website pages |
| API (`api/`) | .NET 10 Minimal API, EF Core 10, Npgsql | Neon Postgres, Cloudinary, Render |
| API tests (`api.Tests/`) | xUnit against real Postgres | API |
| Website pages (`public/pawmap/` in the `website` repository) | Static HTML, uploaded by hand | svwdesign.com. Linked from the app and both stores |
| Delivery (`.github/`, `app/.eas/`, `render.yaml`, `app/eas.json`) | GitHub Actions, EAS, Render Blueprint | GitHub, Expo, Render, the stores |

There is no shared library and no admin interface. The operator uses `curl`.

## Update of 2026-12-26

Everything that could be done in the repository is done, in specs [0016](specs/0016-backlog-remediation.md), [0017](specs/0017-block-posters-and-terms.md) and [0018](specs/0018-report-list.md). The descriptions below are kept as they were when the task was found. **Nothing is deployed, and nothing has been tried on a phone.**

What is left needs Susan's accounts, a phone or a decision:

1. OPS-006: deploy the API from the Render Blueprint.
2. ~~OPS-005~~: done, all four website pages are live (checked 2026-12-27).
3. OPS-009: check the live service. New since spec 0016: check that a HEIC upload comes back as JPEG, that resized photos load, and that a hidden report sends the webhook message.
4. OPS-010: set the Google Maps key.
5. OPS-011: add the `EXPO_TOKEN` secret on GitHub, upload the first bundle to Play by hand, then run the **Release** workflow.
6. TEST-002: run the [phone test checklist](phone-test.md). It also answers DOC-002.
7. OPS-015: answer Q-09, Q-12 and Q-13. Point an uptime monitor at `/health/ready`.
8. OPS-016: switch on Dependabot alerts in the GitHub settings. Look at OPS-007 again at the next Expo release.
9. DOC-003: approve deleting the old branches.

New, from the store rules read for SEC-012: Apple also asks for a way to filter objectionable content. PawMap relies on flags, so review may ask for more.

## Update of 2026-12-27

No approved coding task was left, so this was a check of what is still open.

- **OPS-006, changed:** the live address no longer answers `404` with `no-server`. It accepts the connection and then sends nothing: `/health` gave no reply in any of several tries, each 25 to 55 seconds long, over some minutes. An address with no service still answers `404` at once, so a service probably exists now but doesn't start. Look at its log in Render first. A line starting with `PawMap could not start` names any missing setting.
- **OPS-011:** `EXPO_TOKEN` is still not set.
- **OPS-016:** Dependabot alerts are still off, but its update proposals work and opened seven pull requests. See OPS-017. Don't merge them all.
- **OPS-007, looked at again:** Expo SDK 58 is out (58.1.5), but it still asks for `minimatch` 10, which the advisories cover. `npm audit` now also lists 5 high entries, all from one `parse5` advisory. They come through `jest-expo`, which is only used for tests and isn't in the app. SDK 58 still brings in an affected `jsdom`. Upgrading doesn't clear either one today.
- **DOC-003:** `development`, `uat` and `claude/project-thread-s2s522` have no commits that `main` lacks, so deleting them loses no work. It still needs Susan's approval.

## Summary

| Order | ID | Title | Type | Priority or status | Blocked by |
| --- | --- | --- | --- | --- | --- |
| **Phase 1** | | **Get it safe and live** | | | |
| 1 | OPS-008 | Commit and push the finished audit fixes | Security/reliability | **Done** 2026-12-25 | — |
| 2 | OPS-006 | Deploy the API | Security/reliability | P0 | — |
| 3 | OPS-005 | Publish the website pages | Security/reliability | **Done** 2026-12-27; check the links on a phone | — |
| 4 | OPS-009 | Check the live service | Security/reliability | P0 | OPS-006 |
| 5 | OPS-010 | Add the Google Maps key for Android | Bug | P0 | — |
| 6 | OPS-011 | First Play upload, then automatic publishing | Security/reliability | P0 | OPS-006, OPS-010 |
| **Phase 2** | | **Before a public release** | | | |
| 7 | OPS-012 | Tell the operator when a report is hidden | Security/reliability | **Done** 2026-12-26 | — |
| 8 | SEC-012 | Decide how to block abusive posters, and add terms | Security/reliability | **Done** 2026-12-26; terms live 2026-12-27, API not live yet | — |
| 9 | BUG-007 | Found pins can be about 100 m out, and GPS can wait forever | Bug | **Done** 2026-12-26 | — |
| 10 | SEC-013 | The app asks for a microphone permission it never uses | Security/reliability | **Done** 2026-12-26 | — |
| 11 | BUG-008 | Camera, photo and link failures are not handled | Bug | **Done** 2026-12-26 | — |
| 12 | BUG-009 | iPhone photos may not show on some Android phones | Bug (to check) | **Done** 2026-12-26; check live | — |
| 13 | UX-007 | The map hides why it failed | UX improvement | **Done** 2026-12-26 | — |
| 14 | UX-008 | A lost pet can be pinned at the owner's home by accident | UX improvement | **Done** 2026-12-26 | — |
| 15 | TEST-002 | Phone test pass | Security/reliability | Open: [checklist](phone-test.md) ready (2026-12-26) | OPS-011 |
| 16 | OPS-013 | API start-up and database failures | Security/reliability | **Done** 2026-12-26 | — |
| 17 | OPS-014 | One release path that waits for every check | Technical debt | **Done** 2026-12-26; not run yet | — |
| **Phase 3** | | **Accessibility and usability** | | | |
| 18 | UX-009 | Form labels and early validation | UX improvement | **Done** 2026-12-26 | — |
| 19 | UX-010 | A list of reports as well as the map | UX improvement | **Done** 2026-12-26; check on a phone | — |
| 20 | UX-011 | Confirmation screen | UX improvement | **Done** 2026-12-26 | — |
| 21 | BUG-010 | Request timeout stops before the reply is read | Bug | **Done** 2026-12-26 | — |
| 22 | PERF-001 | Full-size photos are loaded as thumbnails | Technical debt | **Done** 2026-12-26; sizes not measured | — |
| 23 | UX-012 | Faint input borders | UX improvement | **Done** 2026-12-26 | — |
| **Phase 4** | | **Reliability and debt** | | | |
| 24 | OPS-015 | Backups, monitoring, staging and crash reports | Security/reliability | P2 | Q-09, Q-12, Q-13 |
| 25 | SEC-008 | Bulk harvesting of contact details | Security/reliability | **Reduced** 2026-12-26 to one report at a time | — |
| 26 | TEST-003 | Automated tests for untested screens | Technical debt | **Done** 2026-12-26 | — |
| 27 | OPS-016 | Dependency updates | Technical debt | **Partly done** 2026-12-26; alerts are off | — |
| 28 | SEC-011 | IPv6 addresses can get around the rate limits | Security/reliability | **Done** 2026-12-26 | — |
| 29 | ARCH-003 | Split the endpoints file and share the limits | Technical debt | **Done** 2026-12-26 | — |
| 30 | BUG-011 | API accepts numbers as names | Bug | **Done** 2026-12-26 | — |
| 31 | UX-013 | My reports stops at 100 | UX improvement | **Done** 2026-12-26 | — |
| 32 | DOC-002 | Device id after an iPhone reinstall | Security/reliability (to check) | Open: policy now covers both cases (2026-12-26) | OPS-011 |
| 33 | DOC-003 | Out-of-date project files | Technical debt | **Partly done** 2026-12-26; branches remain | — |
| 34 | OPS-017 | Dependabot pull requests are not tested, and two would break the API | Security/reliability | P1 | Approval |

## Phase 1: get it safe and live

### OPS-008 Commit and push the finished audit fixes
- **Status: done 2026-12-25.** Pushed to `main` as `f143542` after a secret scan. CI passed for the API and the app. The push also started an Expo build, so the repository is connected in Expo. The text below describes the situation before.
- **Area:** whole repository.
- **Evidence (confirmed):** `HEAD` equals `origin/main` (`9bf4ff4`). More than 60 files are changed or new and not committed, including the migration `20261224140553_AuditRemediation`, all of spec 0015 and its tests.
- **Impact:** the work exists on one laptop. Deploying from GitHub now would ship the version that stores raw device ids, keeps contact details forever and lets one person hide any report.
- **Why this priority:** it is the only copy, and every other live step builds from GitHub.
- **Blockers:** Susan's approval. If the repository is already connected in Expo, the push starts iOS and Android builds.
- **Done when:** the diff has been reviewed for secrets, API and app tests pass, everything is on `main`, and the CI run is green.

### OPS-006 Deploy the API
- **Area:** `render.yaml`, Neon, Cloudinary.
- **Evidence (confirmed 2026-12-25):** `https://pawmap-svw-api.onrender.com/health` answers `404`, and an earlier check returned `x-render-routing: no-server`. `app/eas.json` puts this address in every build.
- **Impact:** the app on TestFlight can't load or send any report.
- **Blockers:** Susan's Render, Neon and Cloudinary accounts.
- **Done when:** the Blueprint is deployed, `/health` answers `200`, and a test report can be posted, listed and deleted.

### OPS-005 Publish the website pages
- **Status: done 2026-12-27.** The privacy, support, account deletion and terms pages answer `200` over HTTPS, match `public/pawmap/` in the `website` repository, and link only to each other and the contact email. Still to check: opening them from the app (TEST-002). They describe the new API, so they are fully accurate only after OPS-006.
- **Area:** `public/pawmap/{privacy,support,account-deletion,terms}/` in the `website` repository.
- **Evidence (confirmed 2026-12-25):** `/pawmap/privacy/`, `/pawmap/support/` and `/pawmap/account-deletion/` on svwdesign.com all answer `404`. The app links to them (`app/config.ts:20-21`), and so do the store answers (`store-listing.md`).
- **Impact:** Help and Privacy are dead links, people can't read how their data is used, and store review needs these pages.
- **Blockers:** access to the svwdesign.com hosting. The pages describe spec 0015 behaviour, which is true only once OPS-006 is done from the new code.
- **Done when:** all three pages answer `200` over HTTPS and open from the app, and the links between them work.

### OPS-009 Check the live service
- **Area:** API on Render, Cloudinary.
- **Evidence (to check):** three fixes can't be tested locally: the real client address behind Render (SEC-005, `RateLimiting.cs:19-22`), photo location data being removed (SEC-009, `PhotoStorage.cs:66-68`) and deleted photos leaving the CDN (SEC-004, `PhotoStorage.cs:85`).
- **Impact:** if the address is wrong, everyone shares one limit and real users are blocked. If photo data survives, a finder's home position could be public.
- **Blockers:** OPS-006.
- **Done when:** a `429` log line shows the tester's own address, a photo with GPS data comes back without it (JPEG and HEIC), a deleted photo stops loading, and the results are in spec 0015.

### OPS-010 Add the Google Maps key for Android
- **Area:** EAS environment, `app/app.config.js`.
- **Evidence (confirmed 2026-12-25):** the EAS production environment has no variables, so `GOOGLE_MAPS_ANDROID_API_KEY` is missing.
- **Impact:** the map is blank or fails on Android, which is half of the app.
- **Blockers:** Susan's Google Cloud account. The key must be limited to the package name and the signing certificates (EAS upload key and Play app-signing key).
- **Done when:** the restricted key is set in EAS, and a new Android build shows the map.

### OPS-011 First Play upload, then automatic publishing
- **Area:** Google Play, Expo, `app/.eas/workflows/publish-main.yml`.
- **Evidence (confirmed):** two Android submissions failed because Google Play couldn't find the app. The repository is connected in Expo: the push of `f143542` on 2026-12-25 started the first automatic run. The app checks passed and the Android build started. **The iOS build was refused:** the free Expo plan has used its iOS builds for December, and resets on 2027-01-01.
- **Impact:** no Android testers, and no automatic publishing.
- **Blockers:** the iOS build limit until 2027-01-01, or a paid plan. OPS-006 and OPS-010, so that the first build works. Susan's Play Console and Expo accounts.
- **Done when:** one bundle is uploaded by hand, and one push to `main` reaches TestFlight and Play internal testing. Play receives it as a draft (`eas.json`), so it must be released by hand there.

## Phase 2: before a public release

### OPS-012 Tell the operator when a report is hidden
- **Area:** API moderation.
- **Evidence (confirmed):** hiding only writes a log warning (`FoundPetEndpoints.cs:308-315`). There is no email, alert or admin screen.
- **Impact:** three people on different networks can hide a real lost-pet report and nobody notices. The app and the store listing promise a review.
- **Blockers:** decide the channel (Q-05).
- **Done when:** the operator gets a message with the report id soon after an automatic hide, a failed message never breaks flagging, and a test covers both.

### SEC-012 Decide how to block abusive posters, and add terms
- **Area:** app, API, website.
- **Evidence:** *confirmed* that there are no terms of use, and that neither users nor the operator can block a poster. The operator can only delete reports one at a time (`AdminEndpoints.cs`). *To check:* both stores have rules on user-generated content that commonly expect terms, reporting and blocking. Read the current text before deciding.
- **Impact:** repeat abuse can't be stopped, and store review may reject the app.
- **Blockers:** product decision, then a spec.
- **Done when:** the current store rules are checked and recorded, and the approved approach (for example, blocking a device hash) is specified, built and tested.

### BUG-007 Found pins can be about 100 m out, and GPS can wait forever
- **Area:** `app/ReportScreen.tsx:85`.
- **Evidence (confirmed in code):** `getCurrentPositionAsync()` is called without options. The library's default is `Balanced`, which is about 100 m on iOS. The reported accuracy is ignored, including when an iPhone user allows only an approximate location. There is no time limit, so a missing GPS fix leaves "Getting your location…" or the submit spinner running.
- **Impact:** the pin is the main information in a found report. An owner may search the wrong street, and a finder indoors may never be able to submit.
- **Done when:** the form asks for high accuracy, gives up after a set time with **Try again**, and warns or lets the user adjust the pin when the accuracy is poor. Tests cover poor accuracy and the timeout. Update spec 0012 criterion 4 first.

### SEC-013 The app asks for a microphone permission it never uses
- **Area:** `app/app.json` (`expo-image-picker` plugin).
- **Evidence (confirmed):** the generated Android manifest contains `RECORD_AUDIO`, and the iOS settings contain a microphone message. `app.json` doesn't set `microphonePermission: false`. The app never records video or sound.
- **Impact:** both stores show or question a permission that the privacy policy doesn't mention.
- **Done when:** neither generated config contains it, and taking a photo still works on both platforms.

### BUG-008 Camera, photo and link failures are not handled
- **Area:** `ReportScreen.tsx:119-144`, `MapScreen.tsx:342,345`, Help and Privacy links in the `ReportScreen.tsx` footer.
- **Evidence (confirmed in code):** the picker calls and these `Linking.openURL` calls have no error handling. For example, opening the camera on a device without one rejects.
- **Impact:** the button seems to do nothing.
- **Done when:** each failure shows a short message with another option, with tests for a failing camera, library and link.

### BUG-009 iPhone photos may not show on some Android phones
- **Area:** `ReportScreen.tsx:140`, `PhotoStorage.cs:62-69`, `config.ts:13`.
- **Evidence:** *confirmed* that the iOS picker can return the original HEIC file without recompressing it (`ImageUtils.swift`, HEIC case), that the API accepts it, and that the app shows the stored URL as it is. *To check:* which format the picker returns with its automatic setting, which format Cloudinary stores, and which Android versions fail to show it.
- **Impact:** "Photo unavailable" on a lost pet, for exactly the people who could recognise it. Unreduced files also upload slowly.
- **Done when:** a HEIC photo from an iPhone library shows on a supported Android phone, and photos are always stored or delivered in a format both platforms can show.

### UX-007 The map hides why it failed
- **Area:** `MapScreen.tsx:128-129, 139-157, 248-261, 279`.
- **Evidence (confirmed in code):** every first-load failure says "Check your connection", also for a busy server or a rate limit. **My location** does nothing visible when permission is refused or no position is found, and it can use a last-known position of any age. The button also stays on top of the error screen.
- **Impact:** people check their Wi-Fi when the server is at fault, or think the button is broken.
- **Done when:** the messages match the cause (`errors.ts` already does this), a refused permission offers Settings, old positions are not used, and tests cover each case.

### UX-008 A lost pet can be pinned at the owner's home by accident
- **Area:** `ReportScreen.tsx:90, 238, 391-396`.
- **Evidence (confirmed in code):** for a lost pet the pin starts at the phone's position, and that already satisfies Submit. Nothing shows that the owner hasn't chosen a place. The picker still uses a plain pin instead of the new lost symbol.
- **Impact:** the report shows the wrong place, and the owner's home may become public without them noticing.
- **Done when:** the owner has to place or confirm the pin before submitting, and tests cover it. Update spec 0012 first.

### TEST-002 Phone test pass
- **Area:** app on iOS and Android.
- **Evidence (confirmed):** nothing from specs 0010 to 0015 has been tested on a phone. That includes the new pins, touch targets, large text, VoiceOver and TalkBack, and iPads, which the app supports (`supportsTablet`) without a tablet layout.
- **Impact:** layout and accessibility problems would be found by users.
- **Blockers:** OPS-011 for real builds.
- **Done when:** a written checklist of the main journeys has been run on one iPhone, one Android phone and one iPad, including a screen reader and the largest text size, and new problems are added here.

### OPS-013 API start-up and database failures
- **Area:** `Program.cs:12-13, 39-46, 53`.
- **Evidence:** *confirmed* that a missing setting is reported clearly, but the container kept running instead of exiting when this was tested on 2026-12-24. *Confirmed* that there is no retry for short database drops and that `/health` never checks the database. *To check:* why the process hangs, and how Neon behaves when it wakes.
- **Impact:** a failed deploy can hang, and a waking database can turn into an error for the user.
- **Done when:** a failed start ends the process with a non-zero code, short connection failures are retried without duplicating reports (the delete transaction in `ReportRemoval.cs` needs care), and `/health` behaviour is decided and written down.

### OPS-014 One release path that waits for every check
- **Area:** `.github/workflows/release.yml`, `app/.eas/workflows/publish-main.yml`.
- **Evidence (confirmed):** `publish-main.yml` runs only the app's tests, so an app can ship while the API tests fail. `release.yml` does the same job in another way and can't run, because `EXPO_TOKEN` isn't set.
- **Impact:** an app can reach testers before the API it needs, and there are two sets of instructions to maintain.
- **Also (confirmed 2026-12-25):** every push that changes `app/**` uses one iOS and one Android build, and the free Expo plan limits these each month. The December iOS builds are used up.
- **Blockers:** OPS-011, to prove the automatic path first. Decide whether every app push should build, or only a release on request.
- **Done when:** one path remains, it can't publish when CI fails, and the README and spec 0011 describe only that path.

## Phase 3: accessibility and usability

### UX-009 Form labels and early validation
- **Area:** `ReportScreen.tsx:369-390, 455-480`.
- **Evidence (confirmed in code):** name, description, phone and email use the placeholder as their only visible label, so it disappears while typing. Phone and email are checked only by the server, after the photo upload.
- **Impact:** hard for people with memory or attention difficulties, and a typo costs a whole upload on mobile data.
- **Done when:** each field has a permanent label, and phone and email show an error next to the field before sending, using the same rules as the API.

### UX-010 A list of reports as well as the map
- **Area:** `app/MapScreen.tsx:223-246`.
- **Evidence:** *confirmed* that the map is the only way to see reports, and that pins at the same place can't be separated. *To check:* how well VoiceOver and TalkBack reach pins.
- **Impact:** people who can't use a map may not be able to use the main feature. Several pets at one shelter look like one.
- **Blockers:** needs a spec. A list was already on the 2026-12-08 list.
- **Done when:** the approved spec is built, and every visible report can be opened without touching the map.

### UX-011 Confirmation screen
- **Area:** `ReportScreen.tsx:262-291`.
- **Evidence (confirmed in code):** the screen can't scroll, so buttons can be cut off at large text sizes. Its title isn't marked as a heading. It tells owners to use My reports without a button for it.
- **Impact:** owners don't find the one place where they can mark their pet as home.
- **Done when:** it scrolls, the title is a heading, and **My reports** opens from it.

### BUG-010 Request timeout stops before the reply is read
- **Area:** `app/api.ts:29-51`, `MapScreen.tsx:113-119`.
- **Evidence (confirmed in code):** the timer is cleared when the headers arrive, so a stalled reply never times out. Moving the map ignores older requests but doesn't cancel them.
- **Impact:** "Loading reports…" can stay on a weak signal, and unnecessary requests use up the 120-a-minute limit.
- **Done when:** the timeout covers the whole reply, older map requests are cancelled, and tests cover both.

### PERF-001 Full-size photos are loaded as thumbnails
- **Area:** `MyReportsScreen.tsx:116`, `MapScreen.tsx:316`, `config.ts:13`.
- **Evidence (confirmed in code):** both screens load the original image, up to 10 MB, and no size is requested from Cloudinary.
- **Impact:** slow lists, mobile data costs and faster use of the free Cloudinary allowance.
- **Blockers:** OPS-006 to measure. Combine with BUG-009.
- **Done when:** thumbnails and details request a suitable size, and the before and after download sizes are recorded.

### UX-012 Faint input borders
- **Area:** `app/theme.ts:6`.
- **Evidence (confirmed by calculation):** the border `#ddd` on white has a contrast of 1.36:1. WCAG AA asks for 3:1 where the border is what shows a control. Text colours pass.
- **Impact:** people with low vision may not see where to type.
- **Done when:** input borders reach 3:1 in the existing style.

## Phase 4: reliability and debt

### OPS-015 Backups, monitoring, staging and crash reports
- **Evidence (confirmed):** none of these exist. Preview builds use production data (`app/eas.json`).
- **Impact:** problems are found only when a user writes in, and tests mix with real reports.
- **Blockers:** Q-09, Q-12 and Q-13 in the [findings register](audit-2026-12-16.md#open-questions). Crash reporting changes the privacy policy.
- **Done when:** each question has an answer in the specs, an uptime alert exists, and one database restore has been tried.

### SEC-008 Bulk harvesting of contact details
- **Evidence (confirmed):** `GET /found-pets` returns phone numbers and email addresses for up to 200 reports per request, 120 times a minute (`FoundPetEndpoints.cs:237-245`).
- **Impact:** spam or scams aimed at worried owners.
- **Blockers:** decision, because spec 0014 made contact details public. One option is to return them only when a single report is opened.
- **Done when:** the decision is in spec 0014 and tested. Installed app versions must keep working.

### TEST-003 Automated tests for untested screens
- **Evidence (confirmed):** `app/__tests__/` has no tests for My reports actions, flagging, contact buttons, the map filters or the denied-location path. There is no lint script, although the code contains a lint exception (`MapScreen.tsx:200`).
- **Done when:** each of those has a test for success and failure, and hook rules are checked in CI. New packages need approval.

### OPS-016 Dependency updates
- **Evidence (confirmed):** Dependabot security updates are off, GitHub Actions are pinned by tag, `release.yml` uses `eas-version: latest`, and some test packages float. OPS-007 (3 moderate npm advisories in Expo's build tooling) is still accepted, because the only fix is a breaking downgrade. NuGet has no known vulnerable packages.
- **Done when:** update alerts are on, versions are pinned, and OPS-007 is checked again at the next Expo release.

### SEC-011 IPv6 addresses can get around the rate limits
- **Area:** `RateLimiting.cs:64, 91`.
- **Evidence (confirmed locally):** with a limit of 1, a second request from the same IPv6 address got `429`, but two other addresses in the same /64 got `200`. `NetworkHasher.cs:25` already groups by /64. The Render address has no IPv6 record today, so this can't be used against PawMap now. A custom domain could change that.
- **Done when:** both use the same grouping, with a test.

### ARCH-003 Split the endpoints file and share the limits
- **Evidence (confirmed):** `FoundPetEndpoints.cs` has 511 lines with endpoints, validation, file detection and request types. The 30 and 60 days are repeated in `MyReportsScreen.tsx:42`, although the server can be configured differently. `reportTitle` and `confirmOwnerAction` sit in unrelated files. `MapScreen.tsx` and `ReportScreen.tsx` are over 740 lines each.
- **Impact:** changes take longer, and changing the server's days would make My reports wrong.
- **Done when:** validation and upload checks have their own files, the API returns whether a report is listed, and behaviour and tests are unchanged.

### BUG-011 API accepts numbers as names
- **Evidence (confirmed in code):** `Enum.TryParse` accepts `kind=0` or `species=1` (`FoundPetEndpoints.cs:345, 350, 444, 473, 253`). Comment length is checked before trimming (`:488`), unlike the pet name.
- **Impact:** small. The database still stores a valid name.
- **Done when:** numbers get a `400`, and the comment is trimmed before its length is checked, with tests.

### UX-013 My reports stops at 100
- **Evidence (confirmed):** `.Take(100)` with no message (`FoundPetEndpoints.cs:74`).
- **Impact:** a shelter could lose the ability to manage its older reports.
- **Blockers:** Q-11.
- **Done when:** more can be loaded, or the limit is accepted and shown.

### DOC-002 Device id after an iPhone reinstall
- **Evidence (to check):** the iPhone keychain may keep the id after the app is removed. The privacy policy says it is created "on install". Android restores also need a check, because backup is on (`allowBackup`).
- **Done when:** both are tested on a phone, and the policy matches.

### DOC-003 Out-of-date project files
- **Evidence (confirmed):** `.github/pull_request_template.md` describes `development` and `uat` branches and Swagger, neither of which is used. The README still introduces the app as Milestone 1 (found pets only). The branches `development`, `uat` and `claude/project-thread-s2s522` still exist.
- **Done when:** both files match the current workflow and product, and Susan has approved deleting the branches.

### OPS-017 Dependabot pull requests are not tested, and two would break the API
- **Area:** `.github/workflows/ci.yml`, `.github/dependabot.yml`, pull requests 7 to 13.
- **Evidence (confirmed 2026-12-27):** `ci.yml` runs only on a push to `main`, so none of the seven pull requests has a check. Tried locally, in a copy:

| Pull request | Result | Advice |
| --- | --- | --- |
| 7: `aspnet` image 11.0 | The image builds, but the API **doesn't start** (exit 150: it needs .NET 10) | Close |
| 8: `sdk` image 11.0 | Builds, and gets as far as the settings check | Close, and move to .NET 11 as one planned change |
| 13: NuGet group | **Doesn't compile** (CS1705): EF Core Design 10.0.16 doesn't match the 10.0.15 that the tests resolve. With Design left at 10.0.10, all 87 API tests pass | Take only the two test packages |
| 9 to 12: GitHub Actions | Not run. The release notes mainly move them to Node 24. 10, 11 and 12 can be tested by CI. 9 is used only by the Release workflow | Merge after a CI run |

- **Impact:** CI doesn't build the Docker image, so merging 7 would pass every check and then fail to start on Render.
- **Blockers:** Susan's approval, because it changes CI and dependencies.
- **Done when:** CI also runs on pull requests and starts the Docker image, Dependabot skips major .NET image versions, EF Core packages stay on matching versions, and the seven pull requests are merged or closed.

## Status of earlier issues

| Status | Issues |
| --- | --- |
| Resolved in code, checked again, not live | SEC-001 to 003, SEC-006, SEC-007, SEC-010, BUG-001 to 006, DATA-001, DATA-002, ARCH-002, UX-001, UX-002, UX-004, UX-005, OPS-001 to 004 |
| Resolved in code, needs a live or phone check | SEC-004, SEC-005, SEC-009 (OPS-009), UX-003 (TEST-002) |
| Still valid | OPS-005, OPS-006, OPS-007 (accepted) |
| Partly resolved | TEST-001 (the rest is TEST-002), SEC-008 |
| Unclear | DOC-002 |
| Can't be recovered | ARCH-001, DOC-001, UX-006. Their text was never written down |
| Replaced by a task here | From 2026-12-08: item 1 → OPS-006, item 3 → TEST-002, item 17 → OPS-015, item 18 → DOC-003 and OPS-016 |

## Feature ideas (need a spec first)

From the 2026-12-08 audit: matching lost and found pets, alerts for new reports nearby, a date filter, masked contact, and blurred locations (Q-08). The list view is now UX-010.

## Limits of this audit

- Nothing was run on a phone or simulator. UI findings come from reading the code.
- The Neon, Cloudinary and Play Console accounts were not inspected.
- The API (66) and app (19) test suites and the type check passed on 2026-12-25. No code was changed during the audit.

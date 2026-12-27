# 0011: Store release and CI

- **Status:** Implemented
- **Later changes:** on 2026-12-25 the website pages were not published (OPS-005) and no Android build had reached Play (OPS-011). The pages have been live since 2026-12-27. See the [backlog](../backlog.md). [0016](0016-backlog-remediation.md) keeps one release path, started by hand (criterion 6), and [0017](0017-block-posters-and-terms.md) adds a terms page.
- **Author / date:** Claude, 2026-12-11
- **Approved by / date:** Susan, 2026-12-14 ("can you continue" after the batch approval request), with the defaults in this spec
- **Milestone:** Launch readiness

## Problem

Susan wants PawMap on Google Play (internal testing first) and on TestFlight, built with EAS. Both stores need a privacy policy URL, data-safety answers and listing text, and iOS needs usage strings and an export-compliance answer. Builds should not depend on anyone's laptop, and because all work is committed straight to `main`, there is no automated check that the API and the app still build.

## User stories

- As Susan, I want every push to `main` that changes the app to reach TestFlight and Play internal testing, so that I don't have to run anything myself (changed 2026-12-23; tagging a commit still works).
- As a store reviewer or user, I want to read what PawMap does with my photo and location before I install it.
- As Susan, I want every push to `main` checked automatically, so that a broken commit is caught early.

## Acceptance criteria

1. A privacy policy page, a support page and a data deletion page are published on Susan's website at `https://svwdesign.com/pawmap/privacy/`, `/support/` and `/account-deletion/` (changed 2026-12-14 at Susan's request, following the pattern of her other apps; the HTML is kept in `public/pawmap/` in the `website` repository). The privacy policy says what is collected (photo, pet details, the location you choose, an anonymous device id, optional contact details from spec 0014), that reports are public, how long they stay up, how to ask for removal, and the contact email.
2. The app links to the privacy policy and the support page from both screens (small "Privacy" and "Help" links), opening them in the browser.
3. `app.json` has an iOS photo library usage string (for spec 0012), `ITSAppUsesNonExemptEncryption: false`, and `buildNumber`/`versionCode` handled by EAS remote versioning (`autoIncrement`).
4. `eas.json` has a `production` submit profile: Android to the **internal** testing track as a draft release, iOS to TestFlight using the App Store Connect app id.
5. A GitHub Actions workflow `ci.yml` runs on every push to `main`: builds the API and runs `api.Tests` against a Postgres service container, and runs `npm ci` and `tsc --noEmit` for the app.
6. A GitHub Actions workflow `release.yml` runs when a tag matching `release-*` is pushed: it runs `eas build --platform all --profile production --non-interactive --auto-submit` using the `EXPO_TOKEN` repository secret. It can also be started by hand from the Actions tab.
   Added 2026-12-23 at Susan's request, matching Spellbound: an EAS workflow, `app/.eas/workflows/publish-main.yml`, runs on every push to `main` that changes `app/**`. It type-checks the app, then builds both platforms with the `production` profile and submits them as in criterion 4. A failed type check stops both builds, and one platform failing does not stop the other. A push that doesn't touch `app/` starts no build.
7. `documentation/store-listing.md` has the listing text (name, short and full description, keywords, category), the data-safety / App Privacy answers, and the review notes for both stores.
8. The README explains the release steps, including which secrets and accounts are needed.

## Design

### Website

- `privacy/` and `support/` (since 2026-12-27 only in `public/pawmap/` in the `website` repository), uploaded by Susan to svwdesign.com. The support page covers how to use the app, how to remove a report, and contact details.

### App

- "Privacy" and "Help" links in the footer of the report screen and the map's details sheet, using `Linking.openURL` with `PRIVACY_URL` and `SUPPORT_URL` from `config.ts`.

### Build and release

- Release builds are triggered by pushing a tag, so they can be started from this cloud environment (which cannot reach expo.dev) and from GitHub.
- iOS credentials (distribution certificate, provisioning profile) are managed by EAS. If they don't exist yet, the first iOS build needs either a one-off interactive `eas build -p ios` run or an App Store Connect **team** API key in the repository secrets (`EXPO_ASC_API_KEY_P8`, `EXPO_ASC_KEY_ID`, `EXPO_ASC_ISSUER_ID`, `EXPO_APPLE_TEAM_ID`).
- Android: EAS generates the upload keystore. Submission uses a Google Play service account key uploaded to EAS credentials.

## Out of scope

- Public production release on either store (internal testing and TestFlight only).
- Store screenshots (they need a running build; they can be taken from the TestFlight / internal build).
- Crash reporting (Sentry) and OTA updates.

## Open questions

- Which contact email should the privacy policy and store listings show? Default: a placeholder that Susan fills in before the first public release.
- Is "PawMap" free to use as the store name on both stores? Default: try it, fall back to "PawMap: Lost & Found Pets".

## Implementation notes

Implemented 2026-12-14.

- The privacy, support and data deletion pages are static HTML in `public/pawmap/<page>/index.html` in the `website` repository, for svwdesign.com/pawmap/privacy/, /support/ and /account-deletion/. PawMap has no accounts, so the deletion page explains deleting reports in My reports or by email (for the Play data-safety deletion URL). They contain a `[contact email]` placeholder for Susan to fill in when uploading. (A first version served the policy from the API at `/privacy`; Susan asked for her website instead.)
- App: "Help" and "Privacy" links at the bottom of the report screen and in the map's details sheet.
- `app.json`: photo library usage string, `ITSAppUsesNonExemptEncryption: false`. Versions were already remote with `autoIncrement`.
- `eas.json`: `submit.production.android` goes to the `internal` track as a `draft`; `submit.production.ios.ascAppId` is the App Store Connect app id (added 2026-12-23).
- `.github/workflows/ci.yml` (API tests against a Postgres service, `tsc --noEmit`) and `.github/workflows/release.yml` (tag `release-*` or manual run; Android and iOS build as separate jobs so one can fail without stopping the other; optional ASC API key secrets).
- 2026-12-23: added `publish-main.yml` and `submit.production.ios.ascAppId`. The workflow has not run yet: the repository must be connected in the Expo project's GitHub settings (base directory `app`). Android submission failed on 2026-12-15 and 2026-12-22 because Google Play could not find the app; the first bundle must be uploaded by hand in Play Console.
- Store text and privacy answers: `documentation/store-listing.md`. README has the release steps.

# 0010: Native maps

- **Status:** Implemented (needs the Google Maps key before an Android build)
- **Later changes:** markers now differ by kind, in colour ([0012](0012-lost-pet-reports.md)) and symbol ([0015](0015-audit-remediation.md)), which replaces criterion 4. The Android key is still missing (OPS-010 in the [backlog](../backlog.md)).
- **Author / date:** Claude, 2026-12-08
- **Approved by / date:** Susan, 2026-12-08 (chose native maps over Stadia and MapTiler)
- **Milestone:** Launch readiness
- **Supersedes:** the tile-provider part of [0008](0008-production-map-tiles.md)

## Problem

The map is Leaflet in a WebView and needs a paid tile provider for production, since the free tiers of Stadia and MapTiler don't allow commercial use. PawMap only runs on phones, so it can use the platforms' own maps instead: Apple Maps on iOS, and Google Maps on Android, where Google's usage page says all mobile usage of the Maps SDK is unlimited. Native maps also scroll and zoom more smoothly than a web map.

## User stories

- As a user, I want a smooth, familiar map that keeps working after release, without PawMap paying per map view.

## Acceptance criteria

1. The Map tab uses `react-native-maps`: Apple Maps on iOS (no key) and Google Maps on Android (API key restricted to the app's package and signing certificate, set at build time and never committed).
2. Everything in spec 0009 still holds: loading by visible area (on `onRegionChangeComplete`, debounced 500 ms), centring on the user or the newest report, the My location button, and the loading, slow, empty and truncated banners.
3. Tapping a marker opens the existing details sheet, including Report a problem.
4. Markers use PawMap's primary colour, and each one has an accessibility label (species and how long ago it was reported).
5. Leaflet, the WebView map page and `EXPO_PUBLIC_MAP_TILE_*` are removed, along with `react-native-webview` if nothing else uses it.
6. The app builds with EAS for the development, preview and production profiles. The map only appears in development builds, not in Expo Go on Android.

## Design

### App

- Replace `MapScreen.tsx`'s WebView with `MapView` and one `Marker` per report.
- Add `react-native-maps` with its Expo config plugin, and add the Google Maps Android key to `app.json` through `app.config` and an EAS secret.
- Delete `mapHtml.ts`, `vendor/leaflet.ts`, `scripts/vendor-leaflet.js` and the `leaflet` dev dependency.

### API

No changes.

## Out of scope

Marker clustering, custom map styles, and Google Maps on iOS.

## Open questions

- Susan needs a Google Cloud project with the Maps SDK for Android turned on. Google requires a billing account even when usage is free.

## Implementation notes

Implemented 2026-12-08.

- `app/MapScreen.tsx` uses `react-native-maps` 1.27.2 (the version pinned by Expo SDK 57): `MapView` with one `Marker` per report in the primary colour, `showsUserLocation`, and region changes turned into the API bounding box. Spec 0009 behaviour, the banners and Report a problem are unchanged.
- `app/app.config.js` adds the `react-native-maps` config plugin with `androidGoogleMapsApiKey` from the `GOOGLE_MAPS_ANDROID_API_KEY` build variable. Checked with `expo prebuild`, which writes the key into the Android manifest.
- Removed: `react-native-webview`, `leaflet`, `app/mapHtml.ts`, `app/vendor/`, `app/scripts/vendor-leaflet.js`, and the `EXPO_PUBLIC_MAP_TILE_*` settings.
- Type-checks cleanly. Not run on a device yet.
- **Susan's step:** create a Google Cloud project, enable the Maps SDK for Android, create a key restricted to `com.svwdesign.pawmap` and the EAS signing certificate's SHA-1, and save it with `eas env:create --name GOOGLE_MAPS_ANDROID_API_KEY --environment preview --environment production --visibility sensitive`.


# 0010: Native maps

- **Status:** Draft
- **Author / date:** Claude, 2026-12-08
- **Approved by / date:**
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

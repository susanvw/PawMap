# 0008: Production map tiles

- **Status:** Draft
- **Author / date:** Claude, 2026-12-08
- **Approved by / date:**
- **Milestone:** Launch readiness

## Problem

The map loads tiles straight from `tile.openstreetmap.org` and Leaflet from the unpkg CDN. The OpenStreetMap Foundation's tile usage policy doesn't allow production apps to use its servers, so a released app could be blocked. Loading Leaflet from a CDN also means the map breaks if unpkg is slow or down.

## User stories

- As a user, I want the map to load reliably and keep working after the app is released.

## Acceptance criteria

1. Map tiles come from a commercial or self-hosted provider whose terms allow production mobile apps, using a key from an `EXPO_PUBLIC_MAP_TILE_URL` (or key) setting per EAS profile. The key is restricted to the PawMap app where the provider supports it.
2. The map shows the attribution the provider and OpenStreetMap require.
3. Leaflet's JS and CSS are bundled with the app, so the map works without unpkg.
4. If tiles fail to load, the markers still show and the existing error and retry states still work.
5. Local development works without a paid key (a provider's free tier, or OSM with a clear "development only" comment).
6. Expected monthly tile usage at launch stays within the provider's free tier (estimate written in the implementation notes).

## Design

### App

- `MapScreen.tsx` reads the tile URL template and attribution from config.
- Leaflet inlined into the WebView HTML from a bundled asset.

## Out of scope

- Switching to native maps (`react-native-maps` with Apple/Google Maps). That's a larger change; it may be worth its own spec if the WebView map feels slow.
- Offline maps.

## Open questions

- Which provider? Candidates with free tiers include MapTiler, Stadia Maps and Mapbox. Choice depends on free-tier limits, pricing after that, and map style. Claude will check current terms and prices before this is approved.

## Implementation notes

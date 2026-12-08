# 0002: Found pets map

- **Status:** Implemented; criteria 1, 2 and 4 are superseded by [0009](0009-reports-in-map-area.md), and the tiles by [0008](0008-production-map-tiles.md)
- **Author / date:** Written after the fact, 2026-12-08, from the Milestone 1 code
- **Approved by / date:** Susan (Milestone 1)
- **Milestone:** 1

## Problem

Owners and finders need to see where pets have been found.

## User stories

- As an owner, I want to see found pets on a map so that I can check whether mine has been found nearby.

## Acceptance criteria

1. The Map tab shows a marker for every found pet, and reloads the list each time the tab is opened.
2. The map centres on the newest report at zoom 13, or on the whole world when there are no reports.
3. Tapping a marker opens a details sheet with the photo, species, comment and how long ago it was reported. If the photo fails to load, it says "Photo unavailable".
4. With no reports, the map shows "No pets reported yet."
5. If the first load fails, the screen says the map couldn't load and offers Retry. If a refresh fails after an earlier success, the last loaded reports stay on screen with a banner.

## Design

### App

`app/MapScreen.tsx` renders Leaflet in a WebView with OpenStreetMap tiles. Marker taps are posted back to React Native, which shows the details sheet.

### API

- `GET /found-pets`: all reports, newest first.
- `GET /found-pets/{id}`: one report, or 404.

## Out of scope

Filtering, paging or area queries, centring on the user, lost-pet reports, reunited status.

## Implementation notes

Known gaps from the [2026-12-08 audit](../audit-2026-12-08.md): OSM tiles and Leaflet from unpkg are not suitable for production, and `GET /found-pets` returns every report.

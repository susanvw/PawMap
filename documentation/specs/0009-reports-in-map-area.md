# 0009: Load reports for the visible map area

- **Status:** Implemented
- **Later changes:** [0016](0016-backlog-remediation.md) leaves contact details out of the list.
- **Author / date:** Claude, 2026-12-08
- **Approved by / date:** Susan, 2026-12-08 ("lets start with the new items"), with the defaults in this spec
- **Milestone:** Launch readiness

## Problem

`GET /found-pets` returns every report ever made, and the map always centres on the newest report. Once there are many reports, the map gets slow and uses lots of data, and users see pets far from them first.

## User stories

- As an owner looking for my pet, I want the map to open where I am and show recent found pets nearby.

## Acceptance criteria

1. The map opens centred on the user's location at zoom 13 if location permission is granted, otherwise on the newest report, otherwise on the whole world.
2. The app requests reports for the visible map area: `GET /found-pets?minLat=&minLng=&maxLat=&maxLng=`. Panning or zooming reloads after the map stops moving (debounced, about 500 ms).
3. The API returns at most 200 reports per request, newest first, and says whether more were left out (e.g. `truncated: true` in the response, or a header).
4. By default only reports from the last **30 days** are returned. `since=` can override this.
5. Requests without a bounding box still work (backwards compatible) but are capped the same way.
6. Invalid boxes (lat outside -90..90, min greater than max) get a 400 validation problem.
7. A database index on `(Latitude, Longitude)` and `CreatedAt` keeps the query fast.
8. A **My location** button recentres the map on the user.

## Design

### API

- Query parameters on `GET /found-pets` as above. Plain latitude/longitude range filtering is enough for now; PostGIS can come with "pets near me" search later.
- New migration for the indexes.

### App

- `MapScreen.tsx` posts the map bounds from the WebView to React Native on `moveend` and fetches for those bounds.

## Out of scope

- Marker clustering (worth adding if the 200 cap is hit often).
- Filters by species or date in the UI (Milestone 2).
- Hiding reunited reports (Milestone 2).

## Open questions

Decided on approval, 2026-12-08: 30 days is the default window, and the response stays a plain array plus an `X-Truncated` header.

Original questions:

- Is 30 days the right default window?
- Should the response shape change to an object (`{ items, truncated }`), which would need an app update, or keep returning a plain array plus a header?

> Spec 0015 changed criterion 6: `minLng` greater than `maxLng` is now a box across the 180° meridian, not an error.

## Implementation notes

Implemented 2026-12-08.

- `GET /found-pets?minLat=&minLng=&maxLat=&maxLng=&since=`: all four box values or none (400 otherwise, also for out-of-range or inverted boxes); default window 30 days (`FoundPetsList:DefaultDays`); max 200 results newest first (`FoundPetsList:MaxResults`); `X-Truncated: true|false` header. The response is still a plain array, so older app builds keep working.
- Indexes on `(Latitude, Longitude)` and `CreatedAt`.
- App (`app/MapScreen.tsx`, `app/mapHtml.ts`): the map page is built once; it posts its bounds on every move, and the app reloads for those bounds after 500 ms. It centres on the user (if location permission was already given), otherwise on the newest report. A **My location** button asks for permission if needed. Banners for loading, slow, empty area and truncated results.
- Tests: `api.Tests/FoundPetTests.cs`.

# 0018: Report list

- **Status:** Implemented (not deployed)
- **Author / date:** Claude, 2026-12-26
- **Approved by / date:** Susan, 2026-12-25 (asked for all outstanding work, including UX-010)
- **Milestone:** Accessibility

## Problem

The map is the only way to see reports. People who can't use a map can't use the main feature, and pets reported at the same place, such as a shelter, look like one pin.

## Acceptance criteria

1. The Map tab has a **List** button that shows the reports loaded for the current map area as a list, newest first, and a **Map** button to go back.
2. Each row shows the photo, title and age, and opens the same details as the pin.
3. The filters, the status messages and **My location** work in the list too.
4. The list has **Search a wider area**, so nobody needs the map to look further away.
5. An empty list says so, and still offers the wider search.
6. Rows are buttons with a full label for screen readers.

## Design

The list lies over the map, which stays loaded underneath, and shows the reports the map already has. No API change.

## Out of scope

Sorting by distance, searching by text, a date filter, and pin clustering.

## Implementation notes

Implemented 2026-12-26 in `ReportList.tsx` and `MapScreen.tsx`. Not tried with a real screen reader or on a phone (TEST-002).

- Tests: `MapScreen.test.tsx` ("list").

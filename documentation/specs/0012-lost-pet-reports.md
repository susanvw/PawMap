# 0012: Lost-pet reports

- **Status:** Implemented
- **Later changes:** [0015](0015-audit-remediation.md) added pin symbols and fresh positions. Open: BUG-007 and UX-008 in the [backlog](../backlog.md). Both are fixed by [0016](0016-backlog-remediation.md), which replaces "defaults to the current position" in criterion 4: a lost pet has no pin until the owner chooses a place.
- **Author / date:** Claude, 2026-12-11
- **Approved by / date:** Susan, 2026-12-14 ("can you continue" after the batch approval request), with the defaults in this spec
- **Milestone:** 2 (reunite)

## Problem

PawMap only lets finders post found pets. Owners who have lost a pet can't post it, so a finder can't tell that the dog they found is the one missing two streets away. Owners usually already have photos of their pet, but the app only takes a photo with the camera.

## User stories

- As an owner, I want to post my lost pet with a photo from my gallery, its name and where it was last seen, so that finders nearby can recognise it.
- As a finder, I want to see lost pets near me on the map, so that I can match the pet I found.
- As anyone, I want to show only lost or only found pets, and only dogs or cats, so that the map is easier to scan.

## Acceptance criteria

1. The report screen starts with a choice: **I found a pet** or **I lost my pet**. The form keeps the existing fields (photo, species, comment, location).
2. For both kinds, the photo can come from the camera or the photo library.
3. A lost report also has an optional **pet name** (up to 50 characters), and the comment is labelled "Description (colour, collar, chip…)".
4. Location: a found report uses the current GPS position, as now. A lost report defaults to the current position but the owner can move the pin on a small map to where the pet was last seen.
5. `POST /found-pets` accepts `kind` = `Found` (default, so older builds keep working) or `Lost`, and `petName`. Invalid values get a 400.
6. `GET /found-pets` returns `kind` and `petName` on every report, and accepts an optional `kind=Lost|Found` and `species=Dog|Cat|Other` filter.
7. On the map, lost pets use a different pin colour and icon from found pets, and the details sheet says "Lost" or "Found", with the pet name when there is one.
8. A filter bar on the map lets the user pick **All / Lost / Found** and **All species / Dog / Cat / Other**; changing it reloads the visible area.
9. Existing reports become `Found` in the migration.
10. API tests cover the new validation and filters.

## Design

### API

- Keep the `/found-pets` path to avoid breaking anything; it now holds both kinds. (Renaming to `/reports` can be done later with an alias.)
- New columns on `FoundPets`: `Kind` (string enum, default `Found`) and `PetName` (nullable, max 50). Index on `Kind`.

### App

- `expo-image-picker` `launchImageLibraryAsync` next to the camera button ("Take photo" / "Choose photo").
- Pin picker: a small `react-native-maps` view with a draggable marker, shown only for lost reports.

## Out of scope

- Automatic matching between lost and found reports, and push alerts for nearby reports.
- Multiple photos per report.

## Open questions

- Should lost reports stay on the map longer than the 30-day default from spec 0009? Default: 60 days for lost, 30 days for found.

## Implementation notes

Implemented 2026-12-14. Open question decided with the defaults on approval: lost reports stay listed for 60 days (`FoundPetsList:LostDefaultDays`).

- Data: `Kind` (default `Found` for existing rows) and `PetName` columns, index on `Kind` (migration `AddLostReportsOwnersAndContact`).
- `POST /found-pets` takes `kind` and `petName`; `GET /found-pets` takes `kind` and `species`.
- App: "I found a pet / I lost my pet" choice at the top of the report screen; "choose a photo from your library"; pet name and a "last seen" map with a draggable pin for lost reports; switching back to found re-reads GPS.
- Map: lost pins in orange (`colors.lost`), found in blue; titles like "Lost dog: Bella"; filter chips for All / Lost / Found and species.
- Tests: `ReuniteTests` (kind and pet name, validation, filters, lost reports listed longer).

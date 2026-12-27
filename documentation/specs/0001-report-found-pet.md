# 0001: Report a found pet

- **Status:** Implemented
- **Later changes:** [0013](0013-manage-own-reports.md) replaced the `Found` status with `Open` and `Reunited`. [0015](0015-audit-remediation.md) checks photos by content instead of content type, and limits the age of the position. [0016](0016-backlog-remediation.md) asks for an accurate position and lets the finder correct or place the pin.
- **Author / date:** Written after the fact, 2026-12-08, from the Milestone 1 code
- **Approved by / date:** Susan (Milestone 1)
- **Milestone:** 1

## Problem

Someone who finds a loose pet needs a quick way to record what they found and where, so the owner can find it.

## User stories

- As a finder, I want to photograph a pet I found and record where I found it, so that its owner can see it on the map.

## Acceptance criteria

1. The Report tab asks for location permission on open and captures the current GPS position. If permission is denied, it explains why it's needed and offers a retry and a link to Settings.
2. The finder takes a photo with the camera (camera permission is requested; if denied, the app offers to open Settings).
3. The finder picks a species: Dog, Cat or Other.
4. The finder can add an optional comment.
5. Submit is disabled until there is a photo, a species and a location, and the form says what's missing.
6. The form keeps its contents when the user switches to the Map tab and back.
7. On success, the app shows a confirmation with options to view the map or report another pet.
8. If the API rejects the report (4xx), the app says the report was rejected; if the server can't be reached, it says to check the connection.
9. The API rejects invalid reports with a 400 validation problem (see validation below).

## Design

### API

`POST /found-pets`, multipart form:

| Field | Rules |
| --- | --- |
| `species` | Required. `Dog`, `Cat` or `Other` (case-insensitive). |
| `latitude` | Required. -90 to 90. |
| `longitude` | Required. -180 to 180. |
| `photo` | Required. JPEG, PNG, WebP or HEIC by content type; not empty; max 10 MB. The stored file extension comes from the content type, never the client file name. |
| `comment` | Optional. Max 500 characters; trimmed; blank becomes null. |

Returns `201 Created` with the saved report and a `Location` of `/found-pets/{id}`. `Status` is always `Found`.

Photos go to Cloudinary when `CLOUDINARY_URL` is set, otherwise to `api/wwwroot/photos` (development only).

### Data

Table `FoundPets`: `Id`, `Species` (stored as text), `PhotoUrl`, `Comment`, `Latitude`, `Longitude`, `Status`, `CreatedAt`.

## Out of scope

Auth, rate limiting, editing or deleting reports, gallery photos, lost-pet reports. See the [2026-12-08 audit](../audit-2026-12-08.md).

## Implementation notes

`app/ReportScreen.tsx`, `api/Program.cs` (`FoundPetValidation`), `api/PhotoStorage.cs`. Validation and Cloudinary storage landed in PR #6.

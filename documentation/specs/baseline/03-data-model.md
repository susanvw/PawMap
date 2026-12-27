# PawMap data model and persistence

- **Status:** Proposed baseline, 2026-12-16. Classification legend in [00-overview](00-overview.md#classification-legend).
- **Evidence:** `api/AppDbContext.cs`, `api/FoundPet.cs`, `api/ReportFlag.cs`, `api/Migrations/*`, `api/Database.cs`, `api/PhotoStorage.cs`.

> **Updated 2026-12-25:** requirement rows were checked against the code after [spec 0015](../0015-audit-remediation.md). Line numbers in rows that didn't change may be out of date. Open work is in the [backlog](../../backlog.md); finding history is in the [register](../../audit-2026-12-16.md).
>
> **Updated 2026-12-26** for [0016](../0016-backlog-remediation.md), [0017](../0017-block-posters-and-terms.md) and [0018](../0018-report-list.md). Tests named `screens.test.tsx` are now in `ReportScreen.test.tsx` and `MapScreen.test.tsx`.

## 1. Provider and conventions

| Item | Value (verified) |
| --- | --- |
| Database | PostgreSQL (Neon in production; `postgres:17` locally and in CI) |
| Provider | `Npgsql.EntityFrameworkCore.PostgreSQL 10.0.4` (relational: transactions, unique indexes, FKs, migrations supported) |
| Context lifetime | Scoped (`AddDbContext`), one per request |
| Migrations | EF Core code-first, applied automatically at startup with `Database.Migrate()` (`Program.cs:30-33`) |
| Time | `DateTimeOffset` mapped to `timestamp with time zone`; written as `DateTimeOffset.UtcNow` |
| Enums | Stored as text (`HasConversion<string>()`) with database check constraints (0015) |
| Concurrency tokens | None |
| Soft delete | No. `Hidden` is moderation, not deletion |
| Multi-tenancy | None. Ownership is per report (`OwnerDeviceHash`) |

## 2. Entities

### DATA-001 `FoundPets` (entity `FoundPet`): a lost or found report

| Column | Type | Null | Default | Rules / notes | Since |
| --- | --- | --- | --- | --- | --- |
| `Id` | integer identity | no | generated | Primary key, sequential, used in public URLs | 0001 |
| `Kind` | text | no | `'Found'` | `Found` or `Lost`; indexed | 0012 |
| `Species` | text | no | — | `Dog`, `Cat`, `Other` | 0001 |
| `PetName` | varchar(50) | yes | — | Trimmed | 0012 |
| `PhotoUrl` | text | no | — | Cloudinary HTTPS URL, or `/photos/<guid>.<ext>` locally | 0001 |
| `PhotoPublicId` | text | yes | — | Cloudinary public id; null for local photos and pre-0007 rows | 0007 |
| `Comment` | text | yes | — | ≤ 500 enforced by the API only | 0001 |
| `Latitude`, `Longitude` | double precision | no | — | Exact position as submitted; composite index | 0001 |
| `Status` | text | no | — | `Open` or `Reunited` (migration turned `Found` into `Open`) | 0001, 0013 |
| `CreatedAt` | timestamptz | no | — | UTC; indexed | 0001 |
| `OwnerDeviceHash` | varchar(64) | yes | — | SHA-256 hex of the poster's device id; indexed; null for older rows | 0013 |
| `SubmissionKey` | varchar(64) | yes | — | `Idempotency-Key`; unique with `OwnerDeviceHash` | 0015 |
| `ContactPhone` | varchar(30) | yes | — | ≤ 30, checked by the API | 0014 |
| `ContactEmail` | varchar(254) | yes | — | | 0014 |
| `Hidden` | boolean | no | `false` | Moderation | 0007 |
| `ReviewedAt` | timestamptz | yes | — | Last operator review; only later flags count | 0007 |

Indexes: `IX_FoundPets_Kind`, `IX_FoundPets_OwnerDeviceHash`, `IX_FoundPets_Latitude_Longitude`, `IX_FoundPets_CreatedAt`.

### DATA-002 `ReportFlags` (entity `ReportFlag`)

| Column | Type | Null | Rules / notes |
| --- | --- | --- | --- |
| `Id` | integer identity | no | |
| `FoundPetId` | integer | no | FK → `FoundPets.Id`, **cascade delete** |
| `Reason` | text | no | `Spam`, `Inappropriate`, `WrongLocation`, `Other` |
| `DeviceId` | varchar(100) | no | SHA-256 hash of the device id; the name is historical (0015) |
| `NetworkHash` | varchar(64) | yes | Keyed hash of the sender's IPv4 address or IPv6 /64; null for older flags (0015) |
| `CreatedAt` | timestamptz | no | UTC |

Index: unique `(FoundPetId, DeviceId)`.

### DATA-005 `BlockedPosters`, DATA-006 `HiddenPosters` (0017)

`BlockedPosters`: `Id`, `DeviceHash` varchar(64) unique, `CreatedAt`. Kept until the operator removes the block.

`HiddenPosters`: `ViewerHash` and `PosterHash` varchar(64), together the primary key, and `CreatedAt`. Kept until the viewer shows hidden posters again.

### DATA-003 Photos (Cloudinary, outside the database)

Folder `pawmap/found-pets`, public id `pawmap/found-pets/<guid>`, stored as JPEG (0016) and delivered over HTTPS from a public URL. Deleted with `Destroy` and CDN invalidation. Locally: `api/wwwroot/photos/<guid>.<ext>`, served by `UseStaticFiles`.

### DATA-004 Device id (on the phone)

`expo-secure-store` key `pawmap.deviceId`, 32 hex characters. Never stored server-side except as a hash in `OwnerDeviceHash`, `ReportFlags.DeviceId`, `BlockedPosters` and `HiddenPosters`.

## 3. Lifecycle

```mermaid
stateDiagram-v2
  [*] --> Open: POST /found-pets
  Open --> Reunited: owner PATCH
  Open --> Hidden: flags from 3 networks since review / admin hide
  Reunited --> Hidden: flags from 3 networks since review / admin hide
  Hidden --> Open: admin unhide (if Status=Open)
  Hidden --> Reunited: admin unhide (if Status=Reunited)
  Open --> [*]: owner or admin DELETE
  Reunited --> [*]: owner or admin DELETE
  Hidden --> [*]: owner or admin DELETE
  Open --> [*]: 90 days after leaving the map
```

`Hidden` and `Status` are independent columns; the diagram shows visibility. "Expired" (outside the 30/60-day window) is not a state: the list query skips the row, contact details are no longer returned, and it is deleted 90 days later.

## 4. Data requirements

| ID | Requirement | Class | Pri | Evidence / gap |
| --- | --- | --- | --- | --- |
| DATA-REQ-001 | Every column length limit shall be at least as permissive as the API validation for that field, or the API shall validate the stored length. | D·V | Must | 0015 AC11 (BUG-004 fixed) |
| DATA-REQ-002 | Text-backed enums (`Kind`, `Species`, `Status`, `Reason`) shall be constrained at the database level. | D·V | Could | 0015 AC15; check constraints |
| DATA-REQ-003 | One flag per device per report shall be enforced by a unique index. | D·V | Must | `IX_ReportFlags_FoundPetId_DeviceId` |
| DATA-REQ-004 | Deleting a report shall delete its flags. | D·V | Must | Cascade FK |
| DATA-REQ-005 | Deleting a report shall delete its photo, so that it is no longer retrievable from the photo URL. | D·V (storage), unverified (CDN) | Must | `PhotoStorage.DeleteAsync` with CDN invalidation; live check in OPS-009 |
| DATA-REQ-006 | Device ids shall be stored only as hashes. | D·V | Must | 0015 AC1 (SEC-001 fixed) |
| DATA-REQ-007 | All timestamps shall be stored in UTC. | D·V | Must | Writes use `UtcNow`; `since` is converted to UTC |
| DATA-REQ-008 | Reports, photos, flags and contact details shall be deleted 90 days after the report leaves the map. | D·V | Must | 0015; `RetentionService.cs` |
| DATA-REQ-009 | Photo storage and database rows shall not drift apart (no orphaned photos, no rows pointing at deleted photos). | D·V | Should | 0015 AC14 (DATA-001 fixed) |
| DATA-REQ-010 | Backups and restore shall meet [RPO/RTO]. | O | — | Neon defaults only (0004 out of scope). Q-09 |
| DATA-REQ-011 | Schema migrations shall be backwards compatible with the API version still running during a deploy. | I | Should | Startup migrations + Render auto-deploy (OPS-001) |
| DATA-REQ-012 | Locations shall be stored as submitted, without fuzzing. | V / O | — | 2026-12-08 audit item 7 suggested fuzzing; never decided. Q-08 |

## 5. Query patterns and indexes

| Query | Filter / order | Index support |
| --- | --- | --- |
| Public list | `Hidden = false`, `Status <> 'Reunited'`, `CreatedAt ≥ …` (per kind), optional `Kind`, `Species`, lat/lng range; `ORDER BY CreatedAt DESC LIMIT 201` | `CreatedAt` (backward scan with filters) or `(Latitude, Longitude)` (range on latitude only). Fine at current volume; PostGIS or a partial index on open, visible rows is the next step if needed |
| Own reports | `OwnerDeviceHash = …`, optional `Id < …`, `ORDER BY Id DESC LIMIT 101` | `OwnerDeviceHash` |
| Flag count | `FoundPetId = … AND CreatedAt > …` | Unique index prefix `FoundPetId` |
| Admin list | Optional `EXISTS` flags, `ORDER BY CreatedAt DESC LIMIT 500`, `Include(Flags)` | `CreatedAt` |

Read-only queries use `AsNoTracking` and pass a `CancellationToken` (ARCH-002 fixed).

## 6. Migrations

| Migration | Change | Data impact |
| --- | --- | --- |
| `20261121171609_CreateFoundPets` | `FoundPets` table | — |
| `20261208104440_AddModerationAndListIndexes` | `Hidden`, `PhotoPublicId`, `ReviewedAt`; `ReportFlags`; indexes | Additive |
| `20261214061245_AddLostReportsOwnersAndContact` | `Kind` (default `Found`), `PetName`, `OwnerDeviceHash`, `ContactPhone`, `ContactEmail`; `UPDATE Status 'Found' → 'Open'`; indexes | The status update changes the meaning of existing rows; an API build older than 0013 would show `Open` where it expected `Found` (acceptable: pre-release) |
| `20261224140553_AuditRemediation` | `NetworkHash`, `SubmissionKey`, check constraints | Hashes the raw device ids already stored in flags; can't be reversed |
| `20261226202640_BlockAndHidePosters` | `BlockedPosters` and `HiddenPosters` tables | Additive |

## 7. Sensitive data classification

| Data | Classification | Where | Protection today |
| --- | --- | --- | --- |
| Contact phone, email | Personal data, public by user choice | `FoundPets` | Public until reunited or off the map; deleted 90 days after that |
| Exact location | Personal data when it is the poster's position (found reports) | `FoundPets` | Public until the report is deleted |
| Photo (may include people or EXIF metadata) | Potentially personal | Cloudinary | Public URL; metadata dropped on upload, live check in OPS-009 |
| Device id | Pseudonymous identifier and bearer credential for owner actions | Phone secure store; hashed on reports and flags | Hashing |
| IP addresses | Personal data | Render logs (rate-limit warnings) | Retention set by Render, not by PawMap |
| Admin key | Secret | Render env var | Generated by Render |

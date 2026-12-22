# PawMap data model and persistence

- **Status:** Proposed baseline, 2026-12-16. Classification legend in [00-overview](00-overview.md#classification-legend).
- **Evidence:** `api/AppDbContext.cs`, `api/FoundPet.cs`, `api/ReportFlag.cs`, `api/Migrations/*`, `api/Database.cs`, `api/PhotoStorage.cs`.

## 1. Provider and conventions

| Item | Value (verified) |
| --- | --- |
| Database | PostgreSQL (Neon in production; `postgres:17` locally and in CI) |
| Provider | `Npgsql.EntityFrameworkCore.PostgreSQL 10.0.4` (relational: transactions, unique indexes, FKs, migrations supported) |
| Context lifetime | Scoped (`AddDbContext`), one per request |
| Migrations | EF Core code-first, applied automatically at startup with `Database.Migrate()` (`Program.cs:30-33`) |
| Time | `DateTimeOffset` mapped to `timestamp with time zone`; written as `DateTimeOffset.UtcNow` |
| Enums | Stored as text (`HasConversion<string>()`) without database check constraints |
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
| `ContactPhone` | varchar(30) | yes | — | API allows up to 20 digits plus separators, which can exceed 30 (BUG-004) | 0014 |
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
| `DeviceId` | varchar(100) | no | **Raw** device id as sent by the client (SEC-001) |
| `CreatedAt` | timestamptz | no | UTC |

Index: unique `(FoundPetId, DeviceId)`.

### DATA-003 Photos (Cloudinary, outside the database)

Folder `pawmap/found-pets`, public id `pawmap/found-pets/<guid>`, delivered over HTTPS from a public URL. Deleted with `Destroy` (no CDN invalidation flag, SEC-004). Locally: `api/wwwroot/photos/<guid>.<ext>`, served by `UseStaticFiles`.

### DATA-004 Device id (on the phone)

`expo-secure-store` key `pawmap.deviceId`, 32 hex characters. Never stored server-side except as `OwnerDeviceHash` and (raw) in `ReportFlags.DeviceId`.

## 3. Lifecycle

```mermaid
stateDiagram-v2
  [*] --> Open: POST /found-pets
  Open --> Reunited: owner PATCH
  Open --> Hidden: 3 flags since review / admin hide
  Reunited --> Hidden: 3 flags / admin hide
  Hidden --> Open: admin unhide (if Status=Open)
  Hidden --> Reunited: admin unhide (if Status=Reunited)
  Open --> [*]: owner or admin DELETE
  Reunited --> [*]: owner or admin DELETE
  Hidden --> [*]: admin DELETE only
```

`Hidden` and `Status` are independent columns; the diagram shows visibility. "Expired" (outside the 30/60-day window) is not a state: the row is unchanged, only the list query skips it.

## 4. Data requirements

| ID | Requirement | Class | Pri | Evidence / gap |
| --- | --- | --- | --- | --- |
| DATA-REQ-001 | Every column length limit shall be at least as permissive as the API validation for that field, or the API shall validate the stored length. | I | Must | `ContactPhone` varchar(30) vs validation (BUG-004) |
| DATA-REQ-002 | Text-backed enums (`Kind`, `Species`, `Status`, `Reason`) shall be constrained at the database level. | I | Could | No check constraints (DATA-002 finding) |
| DATA-REQ-003 | One flag per device per report shall be enforced by a unique index. | D·V | Must | `IX_ReportFlags_FoundPetId_DeviceId` |
| DATA-REQ-004 | Deleting a report shall delete its flags. | D·V | Must | Cascade FK |
| DATA-REQ-005 | Deleting a report shall delete its photo, so that it is no longer retrievable from the photo URL. | D·V (storage), unverified (CDN) | Must | `PhotoStorage.DeleteAsync`; SEC-004 |
| DATA-REQ-006 | Device ids shall be stored only as hashes. | I | Must | SEC-001 |
| DATA-REQ-007 | All timestamps shall be stored in UTC. | D·V | Must | Writes use `UtcNow`; reads with a non-UTC `since` fail (BUG-003) |
| DATA-REQ-008 | Reports, photos and contact details shall be retained for [period] and then [deleted / anonymised]. | O | Must | No retention rule exists; data is kept forever. Q-02 |
| DATA-REQ-009 | Photo storage and database rows shall not drift apart (no orphaned photos, no rows pointing at deleted photos). | I | Should | DATA-001 finding |
| DATA-REQ-010 | Backups and restore shall meet [RPO/RTO]. | O | — | Neon defaults only (0004 out of scope). Q-09 |
| DATA-REQ-011 | Schema migrations shall be backwards compatible with the API version still running during a deploy. | I | Should | Startup migrations + Render auto-deploy (OPS-001) |
| DATA-REQ-012 | Locations shall be stored as submitted, without fuzzing. | V / O | — | 2026-12-08 audit item 7 suggested fuzzing; never decided. Q-08 |

## 5. Query patterns and indexes

| Query | Filter / order | Index support |
| --- | --- | --- |
| Public list | `Hidden = false`, `Status <> 'Reunited'`, `CreatedAt ≥ …` (per kind), optional `Kind`, `Species`, lat/lng range; `ORDER BY CreatedAt DESC LIMIT 201` | `CreatedAt` (backward scan with filters) or `(Latitude, Longitude)` (range on latitude only). Fine at current volume; PostGIS or a partial index on open, visible rows is the next step if needed |
| Own reports | `OwnerDeviceHash = …`, `Hidden = false`, `ORDER BY CreatedAt DESC LIMIT 100` | `OwnerDeviceHash` |
| Flag count | `FoundPetId = … AND CreatedAt > …` | Unique index prefix `FoundPetId` |
| Admin list | Optional `EXISTS` flags, `ORDER BY CreatedAt DESC LIMIT 500`, `Include(Flags)` | `CreatedAt` |

All reads are tracked (no `AsNoTracking`) and no `CancellationToken` is passed (ARCH-002).

## 6. Migrations

| Migration | Change | Data impact |
| --- | --- | --- |
| `20261121171609_CreateFoundPets` | `FoundPets` table | — |
| `20261208104440_AddModerationAndListIndexes` | `Hidden`, `PhotoPublicId`, `ReviewedAt`; `ReportFlags`; indexes | Additive |
| `20261214061245_AddLostReportsOwnersAndContact` | `Kind` (default `Found`), `PetName`, `OwnerDeviceHash`, `ContactPhone`, `ContactEmail`; `UPDATE Status 'Found' → 'Open'`; indexes | The status update changes the meaning of existing rows; an API build older than 0013 would show `Open` where it expected `Found` (acceptable: pre-release) |

## 7. Sensitive data classification

| Data | Classification | Where | Protection today |
| --- | --- | --- | --- |
| Contact phone, email | Personal data, public by user choice | `FoundPets` | Public until reunited; retained indefinitely |
| Exact location | Personal data when it is the poster's position (found reports) | `FoundPets` | Public while listed; by id forever |
| Photo (may include people or EXIF metadata) | Potentially personal | Cloudinary | Public URL; EXIF handling unverified (SEC-009) |
| Device id | Pseudonymous identifier and bearer credential for owner actions | Phone secure store; hashed on reports; **raw in flags** | SEC-001 |
| IP addresses | Personal data | Render logs (rate-limit warnings) | Retention set by Render, not by PawMap |
| Admin key | Secret | Render env var | Generated by Render |

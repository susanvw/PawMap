# 0014: Contact the person who posted

- **Status:** Implemented
- **Later changes:** since [0015](0015-audit-remediation.md), contact details are also not returned once a report leaves the map (criterion 6). Bulk reading is SEC-008 in the [backlog](../backlog.md). That is done in [0016](0016-backlog-remediation.md), which changes criterion 5: only `GET /found-pets/{id}` and the poster's own `/my-reports` return contact details.
- **Author / date:** Claude, 2026-12-11
- **Approved by / date:** Susan, 2026-12-14 ("can you continue" after the batch approval request), with the defaults in this spec
- **Milestone:** 2 (reunite)

## Problem

A finder who sees a lost report, or an owner who sees their pet in a found report, has no way to reach the person who posted it. Without that, PawMap can't reunite anyone.

## User stories

- As an owner, I want to call or message the finder of my pet.
- As a finder, I want owners to be able to reach me, without being forced to share my number.

## Acceptance criteria

1. The report form has an optional **Contact** section: a phone number and/or an email address, with the note "Shown publicly on your report so people can reach you."
2. The API validates them: email must look like an email (max 254 characters), phone may contain digits, spaces, `+`, `-`, `(` and `)` (7 to 20 digits). Invalid values get a 400.
3. The details sheet shows **Call**, **Text** and/or **Email** buttons when the report has contact details. They open the phone's dialler, messages or mail app with the report pre-filled where possible ("About your lost dog on PawMap").
4. Without contact details, the details sheet says "No contact details. Check back here or with local shelters." 
5. `GET /found-pets` returns `contactPhone` and `contactEmail` only when set.
6. Contact details are removed when a report is deleted, and are not returned once a report is reunited.
7. The privacy policy (spec 0011) mentions that contact details are public.

## Design

### API

- New nullable columns `ContactPhone` and `ContactEmail` on `FoundPets`.

### App

- Two optional text inputs with the right keyboard types; buttons use `Linking.openURL` with `tel:`, `sms:` and `mailto:`.

## Out of scope

- In-app messaging or a masked email relay (would need accounts and an email service). Worth revisiting if people misuse public contact details.

## Open questions

None.

## Implementation notes

Implemented 2026-12-14.

- Data: `ContactPhone` (max 30) and `ContactEmail` (max 254).
- Responses omit `contactPhone`/`contactEmail` when not set, and once a report is reunited (except in `/my-reports`, where the poster sees their own).
- App: optional phone and email fields on the report form, kept between reports; Call, Text and Email buttons in the details sheet, with the email subject pre-filled.
- Privacy policy covers public contact details.
- Tests: `ReuniteTests` (validation, shown only when set, hidden after reunited).

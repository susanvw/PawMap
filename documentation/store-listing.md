# PawMap store listing and privacy answers

Prepared for spec 0011 (2026-12-14). Paste these into Google Play Console and App Store Connect. Updated for specs 0016 to 0018 (2026-12-26).

## Basics

| Field | Value |
| --- | --- |
| App name | PawMap (fallback: PawMap: Lost & Found Pets) |
| Subtitle (iOS, 30 chars) | Reunite lost and found pets |
| Short description (Play, 80 chars) | Post lost or found pets on a map and help them get home. |
| Marketing URL (optional) | https://svwdesign.com/pawmap/support/ |
| Category | Lifestyle (both stores) |
| Price | Free, no in-app purchases, no ads |
| Privacy policy URL | https://svwdesign.com/pawmap/privacy/ |
| Support URL | https://svwdesign.com/pawmap/support/ |
| Delete data URL (Play data safety) | https://svwdesign.com/pawmap/account-deletion/ |
| Terms of use URL | https://svwdesign.com/pawmap/terms/ |
| Support / contact email | susan@svwdesign.com |
| Keywords (iOS, 100 chars) | lost pet,found dog,missing cat,pet finder,lost dog,animal rescue,reunite,stray,pets,map |
| Age rating | Everyone / 4+ (user-generated content: users can report content; no unrestricted web access) |

## Full description

Found a dog wandering the street? Lost your cat? PawMap puts lost and found pets on a map so they can find their way home.

- **Found a pet?** Snap a photo and PawMap pins it where you are, so the owner can see it.
- **Lost your pet?** Post a photo from your gallery, their name and where they were last seen.
- **See pets near you.** Lost pets show in orange and found pets in blue. Filter by lost or found, dogs or cats.
- **Get in touch.** Add a phone number or email to your report if you want people to reach you, and call, text or email others straight from theirs.
- **Mark them home.** When a pet is reunited, mark the report and it leaves the map.

No account needed. Reports stay on the map for 30 days (found) or 60 days (lost). Anyone can flag a report that looks wrong or hide a poster, and flagged reports are reviewed.

## Google Play data safety

| Data type | Collected | Shared | Purpose | Optional |
| --- | --- | --- | --- | --- |
| Approximate and precise location | Yes | No (shown publicly as part of the report the user posts) | App functionality | Required for reports |
| Photos | Yes | No | App functionality | Required for reports |
| Phone number, email address | Yes | No | App functionality (shown on the report) | Optional |
| Other user-generated content (pet name, description) | Yes | No | App functionality | Optional |
| Device or other IDs (random install id, and the network address of people who flag a report, the posters someone hides, and phones blocked for abuse, all stored hashed) | Yes | No | App functionality, fraud prevention | Required |

- Data is encrypted in transit: **Yes** (HTTPS).
- Users can request deletion: **Yes** (delete in My reports, or contact us). Data deletion URL: https://svwdesign.com/pawmap/account-deletion/
- No ads, no analytics, not sold.
- Account creation: none, so the account deletion requirement does not apply.

## Apple App Privacy

Data linked to the user: none (there are no accounts). Data not linked to the user, used for **App Functionality**:

- Location: precise location
- User content: photos, other user content (pet name, description)
- Contact info: phone number, email address (optional)
- Identifiers: device id (random install id)

Tracking: **No**.

## Review notes (both stores)

PawMap needs no login. To test: open **Report**, choose *I found a pet* or *I lost my pet*, take or choose any photo, pick a species and submit. The report appears on the **Map** tab. Tap a pin to see details, contact buttons and **Report a problem**. **My reports** (bottom of the Report screen) lets you mark your report reunited or delete it.

User-generated content: every report has *Report a problem*; reports from three different networks hide it automatically until the operator reviews it, and the operator gets a message, can hide or delete any report, and can block the poster. *Hide this poster's reports* removes everything from that poster from the user's own map. The form links to the terms of use above Submit.

The server may take up to a minute to wake after a quiet period; the app shows a "Connecting…" message while it does.

## Still needed

- Screenshots: phone 6.7" and 6.5" (iOS), phone (Play), taken from the first TestFlight / internal build.
- Feature graphic for Play (1024 × 500).

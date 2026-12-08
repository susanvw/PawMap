# 0005: Handle a slow or sleeping server

- **Status:** Implemented
- **Author / date:** Claude, 2026-12-08
- **Approved by / date:** Susan, 2026-12-08 ("lets start with the new items"), with the defaults in this spec
- **Milestone:** Launch readiness

## Problem

On Render's free tier the API goes to sleep after about 15 minutes without traffic, and the first request after that takes up to about a minute while it wakes. The app's requests have no timeout handling or retry, so a finder standing next to a lost dog can be told "We couldn't reach the server" when the server is only waking up. Phones on weak mobile signal have the same problem.

## User stories

- As a finder, I want my report to go through even if the server is slow, so that I don't give up and leave.
- As anyone opening the map, I want to know the app is still working when it's slow, rather than seeing an error.

## Acceptance criteria

1. Every API request from the app goes through one shared helper with a timeout (90 seconds for uploading a report, 60 seconds for loading the map).
2. If a request hasn't answered after 5 seconds, the screen shows "Connecting to PawMap… this can take up to a minute" in place of (or under) the normal spinner.
3. Loading the map retries automatically once after a network failure or timeout before showing the error state.
4. Submitting a report is **not** retried automatically (to avoid duplicates). On failure the form keeps the photo, species, comment and location, and the error offers **Try again**.
5. When the app starts, it sends a `GET /health` request in the background so the server starts waking while the finder takes the photo. A failure of this request is ignored.
6. The submit button stays disabled while a submission is in progress, so it can't be sent twice.
7. Error messages tell apart "rejected" (4xx, explain what to fix if the API says), "server error" (5xx) and "couldn't connect" (network or timeout).

## Design

### App

- New `app/api.ts` with `apiFetch(path, options, timeoutMs)` using `AbortController`.
- `ReportScreen.tsx` and `MapScreen.tsx` call `apiFetch` instead of `fetch`.
- A "slow connection" message in both screens' loading states.
- `App.tsx` fires the wake-up health check on mount.

### API

No changes.

## Out of scope

- Offline queueing of reports to send later (worth its own spec).
- Paying for an always-on Render instance, which removes the wake-up delay but not the weak-signal case. That's a hosting decision, not app behaviour.

## Open questions

Decided on approval, 2026-12-08: staying on the free Render tier for now (this spec covers the delay), and a 400 does show the API's field messages to the user.

Original questions:

- Should we pay for an always-on Render instance at launch instead of (or as well as) this? This spec is still worth doing for weak signal.
- Should a 400 response show the API's field messages (e.g. "Photo must be 10 MB or smaller") to the user?

## Implementation notes

Implemented 2026-12-08.

- `app/api.ts`: `apiFetch` (timeout via `AbortController`, `onSlow` after 5 s, `ApiError` with kind `rejected` / `rateLimited` / `server` / `network`), `apiFetchWithRetry` (one retry on network errors, used by the map), and `wakeServer()`.
- `app/errors.ts`: user-facing messages for each kind; a 400 shows the API's field messages.
- `app/ReportScreen.tsx`: uploads through `apiFetch` with a 90 s timeout and no retry; slow message under the button; the error alert offers **Try again** (not for rejected reports) and the form keeps its contents.
- `app/MapScreen.tsx`: loads with a 60 s timeout and one retry; slow message in the loading banner.
- `app/App.tsx`: calls `wakeServer()` on start.
- Not tested on a device yet; checked with `tsc`.

# 0003: App shell, navigation and accessibility

- **Status:** Implemented
- **Later changes:** [0018](0018-report-list.md) adds a list to the Map tab.
- **Author / date:** Written after the fact, 2026-12-08, from the existing code
- **Approved by / date:** Susan (Milestone 1)
- **Milestone:** 1

## Problem

The app needs a simple frame that holds the two Milestone 1 features, works on all phone shapes, and is usable with a screen reader.

## User stories

- As a finder, I want to move between reporting and the map without losing what I've typed.
- As a screen reader user, I want every control labelled so that I can report a pet without seeing the screen.

## Acceptance criteria

1. The app has a bottom tab bar with two tabs, **Report** (opens first) and **Map**.
2. Both screens stay mounted, so switching tabs keeps the report form's photo, species and comment.
3. Content respects safe areas (notch, home indicator) on iOS and Android.
4. The tab bar is exposed as a tab list; each tab reports its selected state.
5. Buttons, the species choice (a radio group) and headers have accessibility roles and labels.
6. Text colours meet WCAG AA contrast on white (muted text is `#6b6b6b`, 5.3:1).
7. The keyboard doesn't cover the comment field on iOS, and dragging the form dismisses it.

## Design

### App

- `app/App.tsx`: `SafeAreaProvider`, the tab bar, and both screens kept mounted (hidden with `display: none`).
- `app/theme.ts`: shared colours.
- App name PawMap, portrait only, light mode. iOS bundle id and Android package `com.svwdesign.pawmap`.
- Permissions: camera ("PawMap uses your camera to photograph found pets.") and location when in use ("PawMap uses your location to record where a pet was found.").

## Out of scope

Dark mode, tablets-specific layouts, localisation, onboarding.

## Implementation notes

Accessibility and the persistent form landed in commit a7fcf91 ("Improve app UX: persistent form, safe areas, states, accessibility").

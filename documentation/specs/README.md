# Specs

PawMap uses spec-driven development: **every feature or behaviour change starts as a written spec, and code is written only against an approved spec.**

## The workflow

1. **Draft.** Copy [`_template.md`](_template.md) to `NNNN-short-name.md` (next free number) and fill it in: the problem, user stories, acceptance criteria, API and data changes, and what's out of scope. Set `Status: Draft` and add it to the index below.
2. **Review.** Susan reads the spec and either asks for changes or approves it. On approval, set `Status: Approved`.
3. **Build.** Implement against the acceptance criteria, and nothing beyond them. Every acceptance criterion should map to a test where one is practical. If the build shows the spec is wrong, update the spec first, then the code.
4. **Done.** When every acceptance criterion is met, set `Status: Implemented`, fill in the "Implementation notes" section (the commit, anything that differs from the plan), and update the index.

Small fixes (typos, a bug where the existing spec already says what should happen, dependency bumps) don't need a new spec. If a fix changes behaviour that a spec describes, update that spec in the same commit.

All of this happens on `main`, like the rest of the work: commit the spec, then commit the code that implements it.

## Rules for coding agents

- Don't write feature code without an `Approved` spec. If there isn't one, draft it and ask Susan to approve it.
- Reference the spec number in commit messages, e.g. `Add lost-pet reports (spec 0003)`.
- Keep the spec and the code in sync. The spec is the source of truth for what the app should do.

## Index

| # | Spec | Status |
| --- | --- | --- |
| 0001 | [Report a found pet](0001-report-found-pet.md) | Implemented (Milestone 1) |
| 0002 | [Found pets map](0002-found-pets-map.md) | Implemented (Milestone 1) |
| 0003 | [App shell, navigation and accessibility](0003-app-shell.md) | Implemented (Milestone 1) |
| 0004 | [API platform, configuration and deployment](0004-api-platform-and-deployment.md) | Implemented in code, not yet deployed |
| 0005 | [Handle a slow or sleeping server](0005-slow-or-sleeping-server.md) | Implemented |
| 0006 | [Rate limit report uploads](0006-rate-limit-reports.md) | Implemented (check client IP after deploy) |
| 0007 | [Remove and flag reports](0007-remove-and-flag-reports.md) | Implemented |
| 0008 | [Production map tiles](0008-production-map-tiles.md) | Superseded by 0010 |
| 0009 | [Load reports for the visible map area](0009-reports-in-map-area.md) | Implemented |
| 0010 | [Native maps](0010-native-maps.md) | Implemented (Google Maps key needed for Android) |
| 0011 | [Store release and CI](0011-store-release.md) | Implemented (pages not published, Android not on Play) |
| 0012 | [Lost-pet reports](0012-lost-pet-reports.md) | Implemented |
| 0013 | [Manage your own reports](0013-manage-own-reports.md) | Implemented |
| 0014 | [Contact the person who posted](0014-contact-poster.md) | Implemented |
| 0015 | [Audit remediation](0015-audit-remediation.md) | Implemented (check live after deploy) |
| 0016 | [Backlog remediation](0016-backlog-remediation.md) | Implemented (not deployed) |
| 0017 | [Block posters, and terms of use](0017-block-posters-and-terms.md) | Implemented (not deployed, terms not published) |
| 0018 | [Report list](0018-report-list.md) | Implemented (check on a phone) |

The [backlog](../backlog.md) lists all outstanding work in order, including features that still need specs. The [findings register](../audit-2026-12-16.md) has the history and the open questions.

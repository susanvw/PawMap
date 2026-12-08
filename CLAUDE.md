# PawMap

## Spec-driven development

This project uses spec-driven development. Before writing feature code, read [`documentation/specs/README.md`](documentation/specs/README.md) and follow its workflow:

- No feature or behaviour change without an `Approved` spec in `documentation/specs/`. If none exists, draft one from `_template.md`, add it to the index, and ask Susan to approve it before building.
- Build only what the spec's acceptance criteria say. If the spec turns out to be wrong, update it first.
- When done, mark the spec `Implemented`, fill in its implementation notes, and reference the spec number in the commit message.

## Repo rules

- Commit straight to `main`. No feature branches or pull requests.
- Docs, reports and audits go in `documentation/` and are listed in `documentation/README.md`.
- App-specific agent instructions are in `app/CLAUDE.md`.

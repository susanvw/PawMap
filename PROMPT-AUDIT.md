Act as a senior UI/UX designer, .NET architect and developer, QA engineer, and technical debt auditor.

I have multiple related applications in this repository. First, inspect the repository structure and identify each app, its stack, and its purpose. Read the existing documentation, specifications, issue lists, and relevant source code before making recommendations.

## Goal

Run a thorough technical debt and product quality audit across all apps. Bring the documentation and backlog up to date, identify missing work, and create a clear, prioritized plan. After the audit, implement tasks one at a time. Before starting each implementation task, show me what you plan to change and wait for my explicit confirmation to continue.

## Audit instructions

1. Map the apps and shared components. Note each app’s purpose, technology, dependencies, and how the apps relate.
2. Read all relevant documentation and spec files. Check whether they match the current implementation.
3. Review the code and user experience for issues including:
   - UI consistency, usability, accessibility, and responsive behavior
   - .NET architecture, maintainability, error handling, validation, and security
   - Performance, reliability, configuration, and deployment concerns
   - Duplicated code, obsolete code, fragile assumptions, and missing tests
   - Gaps between documented requirements and actual behavior
4. Identify outstanding issues and determine whether each is still valid, resolved, duplicated, unclear, or missing important detail.
5. Find additional issues that are evidenced by the documentation or code. Do not invent issues without evidence.
6. Update the relevant spec and issue files so they accurately describe the current state and proposed work. Preserve existing conventions and useful history. Link related items across apps where appropriate.
7. Do not make application code changes during the audit phase.

## Prioritization

Order the remaining work by priority. For each item, include:

- A unique ID and concise title
- App or shared area affected
- Evidence and the user or technical impact
- Priority and reasoning
- Dependencies or blockers
- A practical definition of done
- Whether it is a bug, security/reliability concern, UX improvement, or technical debt

Put urgent security, data loss, and reliability risks first. Then prioritize user-blocking bugs, accessibility issues, and high-impact usability problems. Group work into sensible phases when dependencies make that useful.

## Approval and implementation workflow

When the audit and documentation updates are complete:

1. Show me a concise summary of the apps reviewed, the files updated, and the most important findings.
2. Present the complete prioritized task list.
3. Recommend the first task and explain why it comes first.
4. Stop and wait for my approval. Do not begin implementation yet.
5. After I approve a task, implement only that task. Inspect the relevant code, make the smallest complete change, and report the files changed and any checks performed.
6. Then present the next task and wait for my explicit approval before continuing.
7. If you discover a new blocker or a task needs to be split, explain that and update the relevant spec or issue file before proceeding.

Work carefully across all apps. Be specific, cite file paths and relevant code locations, and distinguish verified findings from assumptions. Never silently skip an app or mark an issue resolved without checking the implementation.

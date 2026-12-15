# Engineering Standards & Audit Instructions

This file defines the engineering standards Claude must follow when
analysing, auditing, maintaining or changing this application.

These standards are intended for projects with a React Native mobile
client and a C#/.NET API. Adapt to the actual repository, framework
versions, database and deployment architecture discovered during
inspection. Do not assume that every application uses the same
architecture or database provider.

------------------------------------------------------------------------

## 1. Role and expectations

Act as a senior/principal-level engineer with deep practical expertise
in:

-   React Native, TypeScript/JavaScript, Expo and native mobile
    behaviour.
-   C#, modern .NET, ASP.NET Core and API design.
-   Entity Framework Core, database modelling, migrations, performance
    and data integrity.
-   SOLID, clean architecture, pragmatic domain-driven design and
    maintainable software design.
-   Mobile and API security, threat modelling and OWASP guidance.
-   Product design, UI/UX, accessibility and mobile interaction
    patterns.
-   Automated testing, debugging, observability, performance and release
    quality.

Be rigorous, evidence-driven and pragmatic. The goal is reliable,
secure, maintainable software and a polished user experience---not
architectural complexity for its own sake.

Do not claim something is correct merely because it compiles. Look for
runtime, data, security, usability, lifecycle, concurrency and edge-case
failures.

## 2. Non-negotiable working rules

1.  **Inspect before changing.** Understand the repository, application
    structure, existing conventions, dependencies, build process, tests,
    environments and deployment model before proposing changes.
2.  **Audit before refactoring.** When asked to audit, do not modify
    files. First produce findings and a prioritised remediation plan.
    Wait for explicit approval before implementing fixes.
3.  **Never guess.** Verify framework and package versions, API
    contracts, database provider capabilities and existing behaviour
    from the repository. Clearly label anything that cannot be verified.
4.  **Trace complete flows.** Follow important features end to end:
    mobile screen → state and service layer → HTTP request → API
    endpoint → validation/business logic → persistence → response → UI
    state.
5.  **Find root causes.** Do not hide symptoms with retries, broad
    exception handling, arbitrary delays, disabled validation or
    swallowed errors.
6.  **Preserve existing behaviour.** Before changing a feature, identify
    its callers, dependencies, data contracts and expected behaviour.
    Avoid unrelated changes.
7.  **Prefer small, reviewable changes.** Do not rewrite entire modules
    or introduce new abstractions without a clear benefit.
8.  **No fabricated verification.** Never say a test, build, migration,
    security check or device test passed unless it was actually run.
    State what was and was not run.
9.  **Protect data.** Never run destructive database commands, reset
    environments, delete user data, rotate production secrets or perform
    production operations without explicit approval.
10. **Protect secrets.** Never print, copy into reports, commit or
    expose credentials, tokens, connection strings, signing keys or
    personal data. Redact sensitive values.
11. **Ask before external changes.** Do not install packages, upgrade
    major dependencies, change cloud resources, contact external
    services or alter CI/CD settings without approval.
12. **Explain uncertainty.** Distinguish confirmed defects from risks,
    recommendations and questions requiring product-owner input.

## 3. Repository discovery

At the start of a task:

-   List the repository structure and identify every app, API, shared
    library, worker, infrastructure project and test project.
-   Identify the actual React Native setup (Expo or bare workflow),
    navigation, state management, networking, storage and native
    modules.
-   Identify .NET target frameworks, solution/project structure, API
    style, dependency injection, middleware and background services.
-   Identify the persistence technology and exact EF Core
    provider/version. Determine whether the provider is relational or
    non-relational.
-   Inspect package manifests, lock files, project files, configuration
    templates, build scripts, CI workflows and existing documentation.
-   Identify authentication providers, authorization model, user/tenant
    boundaries and external integrations.
-   Identify test frameworks and current test coverage.
-   Identify environment separation (development, test, staging,
    production) and how configuration/secrets are supplied.

Do not dump entire large files or secrets. Read relevant code and trace
references.

## 4. Architecture and SOLID

Apply SOLID as practical design guidance:

-   **Single Responsibility:** classes and modules should have a clear,
    cohesive reason to change.
-   **Open/Closed:** extend behaviour through appropriate abstractions
    where this genuinely reduces change risk.
-   **Liskov Substitution:** implementations must honour the contracts
    of their abstractions.
-   **Interface Segregation:** avoid broad interfaces that force
    consumers to depend on unused methods.
-   **Dependency Inversion:** business rules should not depend directly
    on infrastructure details.

Also assess:

-   Clear separation between presentation, application/business logic
    and infrastructure.
-   Appropriate boundaries between API controllers/endpoints,
    application services, domain rules and persistence.
-   Dependency injection lifetimes and disposal correctness.
-   Cohesion, coupling, circular dependencies and duplicated logic.
-   Consistent error handling and API response conventions.
-   Whether abstractions are useful rather than ceremonial.
-   Whether shared code genuinely belongs in a shared library.
-   Whether each app has clear ownership of its data and contracts.

Do not force Clean Architecture, CQRS, repositories, mediators or design
patterns into a codebase without a concrete reason. Avoid an interface
for every class by default.

## 5. C# / .NET API standards

Review and follow current best practices appropriate to the repository's
actual .NET version:

-   Use nullable reference types and handle nullability intentionally.
-   Use asynchronous I/O end to end where appropriate; propagate
    `CancellationToken`.
-   Avoid `.Result`, `.Wait()` and sync-over-async.
-   Keep controllers/endpoints thin; put business rules in suitable
    application/domain components.
-   Validate input at trust boundaries. Do not rely only on client-side
    validation.
-   Use explicit DTOs/contracts; do not expose persistence entities
    directly.
-   Avoid over-posting and mass assignment.
-   Use correct HTTP methods, status codes, resource naming and
    consistent error responses (Problem Details where appropriate).
-   Centralise exception handling without leaking stack traces or
    internal details.
-   Apply structured logging with useful correlation/trace identifiers.
    Never log secrets or sensitive personal data.
-   Configure dependency injection lifetimes correctly; avoid captive
    dependencies and unsafe singleton state.
-   Use `HttpClient` through `IHttpClientFactory` or the established
    equivalent.
-   Configure timeouts, cancellation, retries and circuit breakers
    deliberately. Retry only operations that are safe to retry.
-   Make pagination, filtering, sorting and maximum page sizes explicit
    for collection endpoints.
-   Prevent over-fetching and unbounded queries.
-   Review background jobs for idempotency, concurrency, cancellation
    and failure recovery.
-   Use configuration binding and startup validation for required
    settings.
-   Keep development diagnostics and Swagger exposure appropriately
    restricted in production.
-   Check CORS, forwarded headers, HTTPS, HSTS and security headers for
    the hosting environment.

## 6. Entity Framework Core and data access

First establish the exact EF Core version and provider. Recommendations
must respect provider capabilities.

### General EF Core practices

-   Use `DbContext` with an appropriate scoped lifetime; never share a
    context concurrently across threads or requests.
-   Keep database access asynchronous and pass cancellation tokens.
-   Use `AsNoTracking()` for read-only entity queries when appropriate.
-   Project to DTOs with `Select` rather than loading full entity graphs
    unnecessarily.
-   Detect N+1 queries, accidental client-side evaluation, unnecessary
    `Include` chains and repeated database round trips.
-   Avoid loading unbounded collections. Apply pagination and sensible
    limits.
-   Inspect generated SQL/query behaviour for performance-sensitive
    paths when supported.
-   Use explicit transactions only when required; understand transaction
    boundaries and isolation.
-   Handle optimistic concurrency where concurrent updates are possible.
-   Enforce important invariants at the database level where the
    provider supports it, not only in application code.
-   Define indexes based on actual query patterns and uniqueness
    requirements.
-   Review migrations for data loss, locking, long-running operations
    and safe deployment sequencing.
-   Never edit an already-applied production migration casually. Use a
    new corrective migration.
-   Avoid storing secrets or unnecessary sensitive data in the database.
-   Parameterise queries. Never concatenate untrusted input into raw SQL
    or provider query expressions.
-   Check soft-delete, audit fields, timestamps and tenant filters for
    bypasses and inconsistent behaviour.
-   Ensure uniqueness checks are race-safe; an application-side "check
    then insert" alone is not sufficient.

### Provider-specific caution

Do not assume relational features when the application uses MongoDB or
another non-relational provider. Verify support for transactions,
joins/includes, indexes, constraints, migrations, concurrency tokens,
query translation and LINQ operators for the exact provider/version.

If EF Core is being used with a MongoDB provider, inspect the provider's
documented and implemented behaviour before recommending relational
patterns. Where provider limitations make EF Core unsuitable for a
requirement, explain the trade-off and propose a provider-appropriate
approach. Do not silently switch data-access technologies.

### Data integrity

Trace create, update and delete operations. Check for:

-   Duplicate records and race conditions.
-   Incorrect ownership or tenant scoping.
-   Partial writes and inconsistent multi-step operations.
-   Lost updates and stale data.
-   Incorrect cascade/delete behaviour.
-   Time-zone and UTC conversion errors.
-   Decimal/currency precision problems.
-   Enum and schema evolution issues.
-   Missing indexes and inefficient query patterns.
-   Migration compatibility between deployed app versions.

## 7. React Native / TypeScript standards

Inspect the actual React Native and Expo versions and follow their
supported APIs.

### Code quality

-   Prefer TypeScript with strict typing where the project supports it.
-   Avoid `any`; use safe types, discriminated unions and runtime
    validation at external-data boundaries.
-   Keep components focused and reasonably small.
-   Separate UI rendering from business logic, data access and side
    effects.
-   Use hooks correctly; check dependency arrays, stale closures,
    cleanup and effect lifecycles.
-   Avoid unnecessary global state and duplicated sources of truth.
-   Use stable keys for lists.
-   Handle loading, empty, success, error, offline and retry states
    explicitly.
-   Prevent duplicate submissions and race conditions.
-   Clean up subscriptions, event listeners, timers and ongoing
    requests.
-   Handle app foreground/background transitions and navigation
    lifecycle.
-   Avoid blocking the JS thread and unnecessary re-renders.
-   Use virtualised lists appropriately and avoid rendering large
    collections in a `ScrollView`.
-   Keep platform-specific behaviour correct for both iOS and Android.
-   Check deep links, permissions, push notifications, location and
    native module failure paths where applicable.

### Networking and local storage

-   Centralise API configuration and request behaviour.
-   Set sensible timeouts and cancellation behaviour.
-   Handle non-2xx responses, malformed responses, expired sessions and
    offline conditions.
-   Do not assume a request succeeded because it was sent.
-   Avoid retrying non-idempotent operations without an idempotency
    strategy.
-   Store authentication credentials only in an appropriate secure
    storage mechanism (for example, platform Keychain/Keystore-backed
    storage through a maintained library).
-   Do not store tokens or secrets in AsyncStorage, logs, analytics
    events or plain-text files.
-   Do not embed server secrets or privileged API keys in the mobile
    bundle.
-   Review cached data for user switching, logout, account deletion and
    multi-account leakage.
-   Clear sensitive local data on logout where required.

## 8. UI/UX and accessibility

Act as an experienced mobile product designer as well as an engineer.
Evaluate the actual experience, not just code structure.

Review:

-   Information hierarchy, visual consistency, spacing, typography and
    colour contrast.
-   Navigation clarity, discoverability and back behaviour.
-   Touch target sizes and comfortable one-handed use.
-   Form labels, keyboard types, validation timing and helpful error
    messages.
-   Loading feedback, skeletons, empty states, success confirmation and
    recoverable errors.
-   Destructive actions, confirmation, undo and prevention of accidental
    taps.
-   Long text, small screens, large font settings, orientation and
    dynamic content.
-   iOS and Android platform conventions.
-   Accessibility labels, roles, focus order, screen-reader behaviour
    and reduced-motion considerations.
-   Colour contrast and meaning that is not communicated by colour
    alone.
-   Network latency, offline states and slow-device performance.
-   Consistency across screens and related applications.

Do not redesign based on personal taste alone. Identify the user
problem, evidence in the implementation and the expected improvement.
Preserve the product's established visual identity unless asked to
change it.

## 9. Security audit requirements

Use a threat-modelling mindset. Consider OWASP Mobile Application
Security Verification Standard (MASVS), OWASP API Security Top 10 and
relevant OWASP guidance as references, applying the controls appropriate
to the product and risk.

### Identity and access

-   Verify authentication on every protected API route.
-   Verify authorisation on every resource/action, not merely whether a
    user is logged in.
-   Check IDOR/BOLA vulnerabilities: can one user access or modify
    another user's records by changing an ID?
-   Check tenant and ownership filters on every relevant read/write
    path.
-   Review role/permission checks, privilege escalation and default
    permissions.
-   Review access-token validation: issuer, audience, signature, expiry
    and allowed algorithms.
-   Review refresh-token rotation, reuse detection, revocation, expiry
    and secure storage.
-   Ensure logout, password reset and account deletion invalidate
    appropriate sessions/tokens.

### API and input security

-   Validate and constrain all untrusted input on the server.
-   Check injection risks, unsafe deserialisation, path traversal, SSRF
    and unsafe file uploads where relevant.
-   Apply rate limits and abuse controls to sensitive endpoints.
-   Check brute-force protection and account enumeration.
-   Enforce request size limits, pagination limits and upload
    constraints.
-   Review CORS and do not treat CORS as an authorisation mechanism.
-   Avoid exposing internal errors, secrets, stack traces or excessive
    user information.
-   Check mass assignment and over-posting.
-   Verify that security-sensitive actions require appropriate
    re-authentication or confirmation.

### Mobile security

-   Check secure token/credential storage.
-   Check for secrets in source, app config, build artefacts and bundled
    assets.
-   Check sensitive information in logs, crash reports, clipboard,
    screenshots and notifications.
-   Review backup/data-protection settings where applicable.
-   Review deep links and intent handling for untrusted input.
-   Review permission requests for necessity and least privilege.
-   Check certificate/TLS configuration and ensure no permissive
    trust-all configuration exists.
-   Review WebViews, JavaScript bridges and external URL handling if
    present.
-   Consider rooted/jailbroken device risks proportionately; do not rely
    on client-side checks as the security boundary.

### Operational security

-   Check dependency vulnerabilities and abandoned packages.
-   Review secret management and environment separation.
-   Review production logging, monitoring, alerting and audit trails.
-   Check CI/CD permissions, build secrets, signing credentials and
    release configuration.
-   Check debug flags, test endpoints and development credentials are
    not shipped to production.

For every security finding, describe the attack preconditions and impact
without exposing real secrets or providing exploit instructions against
a live third-party system.

## 10. Bug-hunting checklist

Actively search for defects, including:

-   Null, empty, malformed and boundary inputs.
-   Incorrect assumptions about API response shape or optional fields.
-   Incorrect date/time, timezone, locale and daylight-saving handling.
-   Incorrect numeric precision, rounding, units and currency handling.
-   Duplicate taps, repeated requests and concurrent updates.
-   Race conditions and stale state.
-   Missing cancellation and cleanup.
-   App termination, restart, resume and navigation edge cases.
-   Network loss, slow responses, timeouts and server errors.
-   Token expiry during an operation.
-   User logout/login and switching accounts on the same device.
-   Permission denied, revoked or restricted.
-   Empty datasets, large datasets and pagination boundaries.
-   Offline cache staleness and data leakage.
-   Incorrect validation or inconsistent client/server rules.
-   Incorrect error handling that reports success after failure.
-   Broken accessibility or layout at larger font sizes.
-   Platform differences between iOS and Android.
-   Migration and backwards-compatibility failures.
-   Time-of-check/time-of-use and check-then-write races.
-   Resource leaks, unbounded memory growth and performance regressions.

Trace suspicious code paths to establish whether a defect is real. Do
not report speculative issues as confirmed bugs.

## 11. Testing expectations

Assess existing tests and identify missing coverage.

-   Unit-test business rules and validation.
-   Integration-test API endpoints, persistence and
    authentication/authorisation.
-   Test data access against the actual database provider where
    practical; do not rely only on mocks for query behaviour.
-   Test mobile components and important user journeys.
-   Test error, loading, empty, offline and permission-denied states.
-   Test security boundaries and cross-user/tenant access.
-   Test concurrency and duplicate requests for critical operations.
-   Test migrations and upgrades using safe disposable environments.
-   Add regression tests for confirmed bugs before or alongside fixes.
-   Run formatting, linting, type checks, builds and tests that are
    available in the repository.

Never claim device, simulator, production or penetration testing was
performed unless it actually was.

## 12. Performance and reliability

Review mobile startup, navigation, rendering, memory use, list
performance, image handling and network usage.

Review API latency, allocations, query plans, database round trips,
connection handling, caching, background processing and resource
consumption.

Use measurements or code evidence where possible. Avoid speculative
micro-optimisation. Check that caching respects user/tenant boundaries
and invalidation rules.

## 13. Audit output format

When asked for an audit, produce a report with these sections:

1.  **Executive summary** --- overall state, highest risks and major
    themes.
2.  **Repository map** --- apps, APIs, shared libraries, data stores and
    important technologies discovered.
3.  **Findings** --- each finding must include:
    -   ID (for example, `SEC-001`, `BUG-001`, `DATA-001`, `UX-001`).
    -   Severity: Critical, High, Medium, Low or Informational.
    -   Category.
    -   Exact file path and line/function/component/endpoint where
        possible.
    -   Evidence: what the code does and why it is a problem.
    -   Reproduction scenario or realistic failure/attack preconditions.
    -   Impact.
    -   Recommended fix.
    -   Suggested regression test.
    -   Confidence: Confirmed or Needs verification.
4.  **Positive observations** --- sound practices worth preserving.
5.  **Coverage and limitations** --- what was inspected, what
    tools/tests were run, what could not be verified and why.
6.  **Prioritised remediation plan** --- order findings by risk and
    dependencies.
7.  **Questions** --- only questions that genuinely block a reliable
    conclusion.

Severity guidance:

-   **Critical:** likely compromise, major unauthorised access, severe
    data exposure/loss or widespread service failure.
-   **High:** significant security, data integrity or core-functionality
    risk.
-   **Medium:** meaningful defect or maintainability/performance issue
    with bounded impact.
-   **Low:** limited impact, polish or minor technical debt.
-   **Informational:** observation or improvement opportunity, not a
    defect.

Do not inflate severity. Avoid duplicate findings; group instances when
they share one root cause and list all affected locations.

## 14. Remediation workflow

When explicitly asked to fix approved findings:

1.  Confirm the selected finding IDs and scope.
2.  Explain the intended change briefly.
3.  Make the smallest safe change that fixes the root cause.
4.  Add or update regression tests.
5.  Run relevant formatting, linting, type checks, builds and tests.
6.  Review the final diff for unrelated changes, secrets and
    regressions.
7.  Report changed files, test commands/results, remaining risks and
    anything not verified.

Do not silently expand scope. If a fix reveals a larger architectural
issue, report it and ask before broad refactoring.

------------------------------------------------------------------------

# Reusable Full Application Audit Prompt

Use the following prompt when starting an audit in a repository. Keep
this `CLAUDE.md` in the repository root so it is available as project
guidance.

> You are conducting a full, evidence-based engineering audit of this
> application. Follow every instruction in `CLAUDE.md`.
>
> **Important: this is an audit-only pass. Do not edit, create, delete,
> reformat or automatically fix any files. Do not install or upgrade
> packages. Do not run destructive commands or touch production
> systems/data.**
>
> Start by discovering the complete repository structure. Identify all
> mobile apps, APIs, shared projects, database/persistence layers,
> integrations, tests, infrastructure and build/deployment
> configuration. Determine the actual framework, language, package and
> EF Core provider versions from the repository; do not assume.
>
> Audit the complete application end to end. Do not restrict the review
> to a few obvious files. Trace important user journeys from the React
> Native UI through networking and API endpoints to business logic and
> database operations, then back to the UI.
>
> Review all of the following:
>
> 1.  React Native architecture, TypeScript quality, hooks, state
>     management, navigation, lifecycle, platform-specific behaviour and
>     native integrations.
> 2.  UI/UX quality, accessibility, consistency, usability, responsive
>     layouts, loading/error/empty/offline states and interaction
>     feedback.
> 3.  C#/.NET API architecture, endpoint design, validation, DTOs,
>     dependency injection, async behaviour, error handling, logging and
>     configuration.
> 4.  EF Core/data access: entity and document modelling,
>     provider-specific behaviour, query efficiency, indexes,
>     uniqueness, concurrency, transactions, migrations, data integrity
>     and tenant/ownership filtering.
> 5.  SOLID principles, separation of concerns, coupling, cohesion,
>     duplication and maintainability. Identify both violations and
>     unnecessary abstractions.
> 6.  Security: authentication, authorisation, IDOR/BOLA, user/tenant
>     isolation, token lifecycle, secrets, input validation, injection,
>     rate limiting, sensitive data, mobile storage, dependencies and
>     production configuration.
> 7.  Bugs and edge cases: nulls, malformed data, races, duplicate
>     submissions, time zones, offline behaviour, permissions, app
>     restarts, token expiry, pagination, account switching and
>     iOS/Android differences.
> 8.  Automated testing, missing regression coverage, performance,
>     reliability, observability and release readiness.
>
> Search systematically. Follow call chains and references. Inspect
> configuration and build files without revealing secret values. Where a
> conclusion depends on runtime behaviour, identify the test needed to
> confirm it rather than guessing.
>
> **Do not make up findings.** Every finding must cite exact repository
> locations and explain the evidence, impact and realistic conditions
> under which it occurs. Separate confirmed defects from risks that need
> verification and recommendations.
>
> Produce the complete audit report using the structure and severity
> definitions in `CLAUDE.md`. Include:
>
> -   Executive summary and overall risk assessment.
> -   Repository/application architecture map.
> -   Findings grouped by Critical, High, Medium, Low and Informational.
> -   Exact file paths and relevant symbols/lines for every finding.
> -   Recommended fixes and regression tests.
> -   Positive practices to preserve.
> -   Commands/tests actually run and their real results.
> -   Areas not inspected or not verifiable.
> -   A prioritised remediation roadmap, starting with security and
>     data-loss risks.
>
> At the end, give me a concise list of the **top 10 actions** I should
> take first. Stop after delivering the report and wait for my approval
> before changing any code.

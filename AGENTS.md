# AGENTS.md

Shared AI development instructions for `bcgov/House-Policy-STRDSS` (Short-Term Rental Data Sharing System). Applies across Cursor, GitHub Copilot, and Claude Code.

> Detailed multi-step operational workflows belong in Skills (e.g., `.agents/skills/database-changes/SKILL.md`), not in this file.

---

## Project Overview & Architecture

STRDSS is a BC Government web application and data-sharing platform for short-term rental compliance.

- **Frontend (`frontend/`)**: Angular 22 SPA served by Nginx with runtime environment placeholder substitution (`docker-entrypoint.sh`) and strict nonce-based CSP.
- **Backend (`server/`)**: .NET 11 layered architecture:
  - `StrDss.Api`: ASP.NET Core REST API (OpenAPI + Scalar, Keycloak SSO and BC Gov APS `GW-JWT` auth).
  - `StrDss.Hangfire`: Background and recurring job host backed by PostgreSQL.
  - `StrDss.Service`: Business logic, validation (`IFieldValidatorService`), email templates (CHES), CSV/upload processing, Refit/SOAP clients.
  - `StrDss.Data` & `StrDss.Entities`: Database-first EF Core 11 + Npgsql 11 + NetTopologySuite, plus parameterized raw SQL for complex grouped listing queries.
  - `StrDss.Model` & `StrDss.Common`: DTOs with Facet source-generated projections, shared constants, and utilities.
  - `server.AppHost` & `server.ServiceDefaults`: .NET Aspire local orchestrator, OpenTelemetry (Prometheus `/metrics` + OTLP), health checks, and HTTP resilience.
- **Database (`database/`, `postgres/`)**: PostgreSQL 18 + PostGIS 3.6 managed exclusively via SQL scripts and DbSchema (`.dbs`)—never EF Core Migrations.

---

## Repository Structure & Primary Technologies

| Path | Purpose & Primary Stack |
|---|---|
| `server/` | .NET 11 (`server/global.json`), Central Package Management (`server/Directory.Packages.props`), EF Core 11, Npgsql 11, Facet, ServiceScan, Refit, Hangfire, Serilog, OpenTelemetry, xUnit v3, Moq, AutoFixture, Testcontainers. |
| `frontend/` | Angular 22, TypeScript 6 (`strict`, `strictTemplates`), zoneless change detection (no `zone.js`), PrimeNG 21 (MIT), `@primeuix/themes` 2, PrimeIcons 7, `keycloak-angular` 22, RxJS 7, Vitest 5 + jsdom, Node 26.14.0. |
| `database/` | Sprint-named SQL DDL, seeding, migration, and utility scripts (including `utility/geometry-refresh/`). Read `.agents/skills/database-changes/SKILL.md` before editing SQL scripts. |
| `test/MOHSTRTest/` | Playwright + TypeScript multi-environment E2E suite (`@smoke`, `@regression`). |
| `gateway/` | BC Gov APS Kong gateway configuration (manually published via `gwa` CLI). |
| `monitoring/terraform/` | Sysdig dashboards tracking OpenTelemetry/Prometheus metrics. |
| `.github/workflows/` | CI/CD (`pr-checks.yml`, `deploy-dev.yml`, `deploy-test.yml`, `deploy-uat.yml`, `deploy-prod.yml`, `create-tag.yml`, `sonarqube-scan.yml`, `zap-*.yml`). |

---

## Engineering Principles & Established Conventions

- **Source of truth**: Code on `main` is authoritative over stale external docs. Flag documentation drift rather than following outdated versions.
- **License holds (hard constraint)**: Do not add or upgrade to paid-license majors:
  - PrimeNG `>=22` (stay on `21.1.10` MIT with npm `overrides`), `@primeuix/themes >=3` (stay on `2.0.3`), PrimeIcons `>=8` (stay on `7.0.0`).
  - AutoMapper (removed; use **Facet**), MediatR (do not add), Hangfire Pro (free LGPL 3.0 only), FluentAssertions `>=8`.
- **Backend conventions**:
  - Manage NuGet versions only in `server/Directory.Packages.props`.
  - Follow `BaseApiController` → `I*Service`/`*Service` (`ServiceBase`) → `I*Repository`/`internal *Repository` (`RepositoryBase<T>`) so `ServiceScan.SourceGenerator` and repository OTel metric decoration wire up automatically.
  - Every controller action must carry `[ApiAuthorize(...)]` (enforced by `ControllerActionsShouldBeAuthorized`).
  - Use `[Facet(...)]` projections for DTOs, exclude heavy columns (`AreaGeometry`, `SourceAttributesJson`) from list projections, and return `422` RFC 7807 `ValidationProblemDetails` via `ValidationUtils.GetValidationErrorResult`.
  - Decorate Hangfire jobs with `[Queue("default")]`, `[SkipSameJob]`, and `[AutomaticRetry(Attempts = 0)]`.
  - Use `ILogger<StrDssLogger>` with structured message templates (avoid `$"..."` string interpolation) for new or modified backend logging. Do not leak stack traces in API responses (`ExceptionMiddleware` returns `urn:strdss:error:{guid}` + `traceId`).
  - Database-first only: do not add EF Core Migrations.
- **Frontend conventions**:
  - Standalone components with `ChangeDetectionStrategy.OnPush` and zoneless change detection; trigger change detection explicitly when mutating state asynchronously.
  - Use built-in control flow (`@if`, `@for`, `@switch`); do not use `*ngIf`, `*ngFor`, or `*ngSwitch`.
  - Use lazy `loadComponent` routes with standard guards (`approvedUserGuard`, `activeUserGuard`, `areTermsAceptedGuard`, `hasPermissionsGuard`).
  - Respect strict CSP: avoid inline `style="..."` or inline scripts in templates; preserve `nginx-security-headers.inc` and `docker-entrypoint.sh` runtime env placeholders.
- **Database conventions**:
  - Follow `.agents/skills/database-changes/SKILL.md` for sprint naming, companion files, idempotent seeding, and `database/README.md` updates. Never modify shipped sprint scripts.

---

## Git & Pull Request Standards

> These are repository standards. Step-by-step execution workflows belong in Skills.

### Git Branches

- **Base branch**: Trunk-based development targeting `main`. Confirmed exceptions:
  - **Hotfixes**: Branch from the latest production release tag, tag the patch release via `create-tag.yml`, and merge the hotfix branch back into `main` (`README.md`).
  - **Stacked PRs**: A sub-branch may target a parent feature branch before merging to `main`.
- **Naming & prefixes**: Use `feature/`, `bug/`, `chore/`, or `task/` prefixes (or `hotfix` / `hotfix-<topic>` for production hotfixes). Use `bug/` rather than `fix/`.
- **Jira references & slug casing**: Include the uppercase Jira key (`DSS-<number>`) when tied to a ticket, with lowercase kebab-case (`-`) for any trailing description (e.g., `bug/DSS-1354`, `feature/DSS-1384-update-email-references`). When no Jira ticket exists, use a lowercase kebab-case slug (e.g., `bug/fix-manage-jurisdictions-csp`, `chore/remove-legacy-ui-tests`).
- **Protection & lifecycle (`main`)**: Branch protection requires pull requests with at least **1 approving review** and disables force pushes and branch deletion. Merge PRs via merge commits; merged head branches are automatically deleted on GitHub (`delete_branch_on_merge: true`).

### Git Commits

- **Message format & subject**: Use a concise single-line subject describing what changed (prefer a capitalized imperative verb without a trailing period). Conventional Commits (`feat:`, `chore:`) are not required.
- **Ticket references**: When tied to a Jira ticket, prefix the subject with uppercase `DSS-<number> <Subject>` (space-separated, no extra `-` or parenthetical suffix). When no Jira ticket exists, use any concise descriptive subject; never fabricate a ticket key.
- **Splitting changes**: Keep commits focused on a single logical change; separate unrelated refactors, formatting/config cleanups, or distinct migration steps into separate commits or PRs.

### Pull Requests

- **Title**: Prefix with the Jira key when applicable (`DSS-1234 Short description`). Use a concise descriptive title without a key for non-ticketed work.
- **Description**: Complete `.github/pull_request_template.md` (`Summary`, `Jira`, `Type of change`, `Areas affected`, `Database changes`, `Test plan`, `Screenshots / recordings`, `Deployment notes`, `Checklist`). Mark inapplicable sections `N/A` instead of leaving HTML template comments.
- **Testing information**: Document exact verification performed in `## Test plan` (local builds, automated test commands/results, new or updated tests, and manual checks). Explicitly state any checks that could not be run locally and why—never claim unexecuted checks passed.
- **Reviewers & CODEOWNERS**: Self-review the diff before requesting review. `.github/CODEOWNERS` auto-requests `@saikrishnametpalli-nttdata`, `@pbolduc`, and `@ChrisHoban` on all paths (`*`); at least 1 approving review is required to merge into `main`.
- **API, database, config & deployment changes**:
  - **API**: Call out affected endpoints/DTOs in `## Summary` and `## Test plan`; if `gateway/` changes, note manual Kong publication via `gwa` CLI in `## Deployment notes` (`gateway/README.md`).
  - **Database**: Complete the `## Database changes` checklist (DDL/seeding scripts, DEV pre-application status if required, `database/README.md`) and document `strdss<env>` migration steps in `## Deployment notes`.
  - **Config & deployment**: Document required Vault/environment variable updates, pod restarts, or release/hotfix sequencing in `## Deployment notes`.

### Pull Request Reviews

- **Quality & focus**: Review against the confirmed project standards in this file across:
  - **Security**: `[ApiAuthorize]` coverage, no secrets/env-specific config/production data, CSP/HSTS/header integrity, parameterized SQL, and no PII/JWT/stack-trace leaks.
  - **Correctness**: API DTO/route/error contracts, dual-scheme auth, idempotent SQL and companion files, zoneless/`OnPush` change detection, and honest `## Test plan` verification.
  - **Performance**: Heavy-column exclusions (`AreaGeometry`, `SourceAttributesJson`), query/join regressions, and unnecessary client/server work.
  - **Maintainability**: Minimal focused diffs, paid-license holds, structured `ILogger<StrDssLogger>` templates, and preserved OTel metrics.
- **Severity classification**: Classify each finding by severity:
  - **Blocker**: Must be resolved before merge (security vulnerability, data loss/corruption, broken build/tests, auth/authorization bypass, license-hold violation, or breaking API/DB contract).
  - **Major**: High-impact bug, performance regression, missing required companion file/test, or non-compliance with a core project standard; should be fixed before merge unless explicitly deferred with follow-up tracking.
  - **Minor**: Localized maintainability, readability, edge-case, or documentation improvement; fix if low risk or track as follow-up.
  - **Nit**: Non-blocking style or phrasing suggestion; optional for the author.
- **Evidence required**: Every finding must cite concrete, verifiable evidence:
  - Exact file path and line(s) (or PR section/check).
  - What is wrong and why it matters (specific violated standard, failure scenario, or measurable impact).
  - Supporting proof (code path, config, or build/test output) and a clear recommended fix or direction.

---

## Minimal-Change & Backward-Compatibility Expectations

- Keep diffs focused on the requested task; avoid unrelated refactors, formatting churn, or new dependencies.
- Preserve existing API routes, DTO contracts (`ApiDtoContractShould`), dual-scheme auth (`Keycloak` + `aps`/`GW-JWT`), `401`/`403`/`422` error semantics, and `frontend/docker-entrypoint.sh` runtime placeholders.
- Keep database scripts backward-compatible and re-runnable (`information_schema` guards, `MERGE` / guarded `INSERT`), and never break `organization_id` foreign-key relationships when updating codes.
- Preserve OpenTelemetry metric names referenced by `monitoring/terraform/`.

---

## Safety: Git, Deployments & External Systems

- **Git**: Do not run destructive Git commands (`reset --hard`, `push --force`, `clean -fd`) or push/merge/tag without explicit user approval.
- **Deployments & releases**: Pushing to `main` triggers `deploy-dev.yml` (Docker build, Artifactory push, ArgoCD GitOps `develop` update). Pushing `v*.*.*` tags or publishing releases triggers `deploy-test.yml` / `deploy-prod.yml`. Never trigger release workflows, GitOps updates, or `gwa` gateway publishes without explicit confirmation.
- **Database execution**: Always run migrations as `strdss<env>`, never `postgres` (except initial DB creation).
- **External systems**: Treat Jira, Confluence, GitHub, and OpenShift/Sysdig write operations as side-effecting—confirm before mutating tickets, pages, PRs, or deployments unless explicitly requested.

---

## Protecting Credentials, Secrets & Sensitive Information

- Never commit secrets, tokens, keys, passwords, or environment-specific config (`launchSettings.json`, `test/MOHSTRTest/Config/secrets.*.env`, `strdssdev.sql*`, `.env` files).
- **Production data is strictly prohibited** in local development, fixtures, and integration tests—even if scrubbed (`server/StrDss.Data.IntegrationTest/README.md`).
- Never log secrets, JWTs, or PII. Do not weaken CSP, HSTS, or `AddServerHeader = false` settings.

---

## Verifying Generated Code & Documentation

Run the narrowest checks that cover your changes before finishing:

- **Backend**: `dotnet test ./server/server.sln --filter "Category!=Integration"` (verifies build, unit tests, `[ApiAuthorize]` guard test, and `ApiDtoContractShould`). Run `StrDss.Data.IntegrationTest` locally when changing SQL/EF queries if Docker and scrubbed init scripts are available.
- **Frontend**: From `frontend/`, run `npm run build -- --configuration production` (catches strict-template and budget errors) and `npm test -- --no-watch`.
- **Database**: Verify syntax, idempotency, transaction boundaries, and companion files per `.agents/skills/database-changes/SKILL.md`; run `database/utility/geometry-refresh/tests/test_crs_validation.sh` when changing geometry-refresh scripts.
- **Documentation**: Cross-check version numbers, file paths, and commands against actual repository files (`server/global.json`, `frontend/package.json`, `.github/workflows/`).

---

## Using GitNexus MCP

Use GitNexus MCP (`user-gitnexus`) **selectively** for architectural exploration, cross-layer execution paths (`processes`, `cypher`), and concrete symbol context/impact analysis (`context`, `impact`, `detect_changes`).

- **Validate against actual code**: Always verify GitNexus findings with file reads, `Grep`, or the compiler. Known coverage gaps in this repo:
  - `impact` on C# DI interfaces (e.g., `IRentalListingRepository`) can miss constructor-injected service consumers.
  - `route_map` does not map ASP.NET Core ↔ Angular HTTP routes here.
  - SQL views/functions and raw SQL queries are not tracked in the code graph.
- **Verify index freshness**: Before relying on GitNexus for analysis-sensitive tasks, check that the indexed commit matches `HEAD` (and note if FTS/embeddings are degraded for `query()`).
- **Do not require GitNexus for basic Git operations** (status, diff, log, branch, PR checks) or simple text/file lookups.

## When GitNexus or Other MCP Integrations Are Unavailable

- **GitNexus unavailable or stale**: Fall back to `Grep`, `Glob`, direct file reads, and build/test output (`dotnet build`/`dotnet test`, `ng build`). Never block on GitNexus.
- **Jira / Confluence / GitHub MCP unavailable**: Proceed with repository evidence, note which external details could not be verified (e.g., Jira sprint name, Confluence license-hold updates, or PR status), and ask the user to supply or confirm them rather than guessing.

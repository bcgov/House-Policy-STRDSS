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
- **Git & PR conventions**:
  - Trunk-based development on `main`. Use `feature/`, `bug/`, `chore/`, or `task/` branch prefixes with the Jira key when applicable (e.g., `bug/DSS-1234`).
  - Prefix PR titles with the Jira key (`DSS-1234 Short description`) and complete `.github/pull_request_template.md`.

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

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
| `.github/workflows/` | CI/CD (`deploy-dev.yml`, `deploy-test.yml`, `deploy-uat.yml`, `deploy-prod.yml`, `deploy-maintenance.yml`, `create-tag.yml`, `sonarqube-scan.yml`, `zap-scan.yml`, `zap-api-scan.yml`). |

---

## Engineering Principles & Established Conventions

- **Source of truth**: Code on `main` is authoritative over stale external docs. Flag documentation drift rather than following outdated versions.
- **License holds (hard constraint)**: Do not add or upgrade to paid-license majors:
  - PrimeNG `>=22` (stay on `21.1.10` MIT with npm `overrides`), `@primeuix/themes >=3` (stay on `2.0.3`), PrimeIcons `>=8` (stay on `7.0.0`).
  - AutoMapper (removed; use **Facet**), MediatR (do not add), Hangfire Pro (free LGPL 3.0 only), FluentAssertions `>=8`.

---

## Backend Standards

### C# / .NET Conventions

- Target `.NET 11` (`net11.0`, pinned in `server/global.json`) with `<Nullable>enable</Nullable>` and `<ImplicitUsings>enable</ImplicitUsings>`.
- Manage all NuGet versions centrally in `server/Directory.Packages.props`; do not put `Version="..."` attributes in individual `.csproj` files.
- Follow root `.editorconfig` (omit unnecessary `this.` qualification for fields, properties, methods, and events).
- Keep repository implementations `internal` and expose internals to test assemblies via `<InternalsVisibleTo>` (`StrDss.Test`, `StrDss.Data.IntegrationTest`).

### Dependency Injection & Service Organization

- Follow the layered flow: `BaseApiController` → `I*Service`/`*Service` (`ServiceBase`) → `I*Repository`/`internal *Repository` (`RepositoryBase<T>`).
- Scoped `*Service` and `*Repository` registrations are generated at compile time by `ServiceScan.SourceGenerator` (`AddStrDssServices()`, `AddStrDssRepositories()`)—match the naming convention rather than adding manual DI registrations.
- Repositories are decorated with OpenTelemetry metrics via `DecorateRepositoriesWithMetrics()`; preserve metric names referenced by `monitoring/terraform/`.
- Register cross-cutting services explicitly: `IFieldValidatorService` (`AddStrDssFieldValidator()`) and `ConnectionStringProvider` as **Singleton**; `ICurrentUser` and `IUnitOfWork` (`AddStrDssUnitOfWork()`) as **Scoped**.
- Background jobs live in `HangfireJobs` and must carry `[Queue("default")]`, `[SkipSameJob]`, and `[AutomaticRetry(Attempts = 0)]`. Register recurring schedules in `RecurringJobExtensions` so `Hangfire:RecurringJobs:ManualOnly` and per-job cron overrides are respected.

### Async/Await & Cancellation Practices

- Use `async`/`await` for I/O-bound controller, service, and repository operations.
- Accept and propagate `CancellationToken` from ASP.NET Core controller actions through services, repositories (`ToListAsync`, `CountAsync`, `PageAsync`), and `IUnitOfWork.SaveChangesAsync(cancellationToken)` / `BeginTransactionAsync(cancellationToken)`.
- Pass `CancellationToken.None` only for intentionally non-cancellable work (e.g., Hangfire jobs, post-action persistence that must complete even if the HTTP client disconnects, or external BCeID lookups).
- Prefer async persistence for new code; legacy synchronous `_unitOfWork.SaveChanges()` / `BeginTransaction()` paths remain in older services (see Transaction & Concurrency below).

### Exception Handling & Structured Logging

- Let unhandled exceptions propagate to `ExceptionMiddleware`:
  - `DbUpdateConcurrencyException` returns `422` RFC 7807 `ValidationProblemDetails` (`application/problem+json`) with `instance: urn:strdss:error:{guid}` and `traceId`.
  - Unhandled `Exception` logs with a correlation GUID and returns `500` `ValidationProblemDetails` without leaking stack traces or internal details.
- Serilog (`Console` + rolling `File` sinks configured in `appsettings.json`) backs `ILogger<StrDssLogger>`.
- Use structured message templates (e.g., `_logger.LogInformation("Processed {Count} rows", count)`) and avoid `$"..."` string interpolation in new or modified backend log calls.

### API Contracts & Validation

- Controllers inherit `BaseApiController`, declare `[ApiVersion("1.0")]` (default version assumed via `HeaderApiVersionReader("version")`), and mark APS-exposed endpoints with `[ApiExplorerSettings(GroupName = Common.ApiTags.Aps)]`.
- Use `[Facet(...)]` source-generated projections for DTOs, exclude heavy columns (`AreaGeometry`, `SourceAttributesJson`) from list/dropdown projections, and keep `ApiDtoContractShould` updated when deliberately changing public DTO shapes.
- Validate domain entities and CSV uploads with singleton `IFieldValidatorService` (and controller-level argument checks) and return `422` RFC 7807 `ValidationProblemDetails` (`application/problem+json`) via `ValidationUtils.GetValidationErrorResult`.
- Sanitize untrusted user-supplied strings/HTML with `CommonUtils.SanitizeObject<T>` (`HtmlSanitizer`) where free-text inputs are stored or rendered.

### Transaction & Concurrency Conventions

- Coordinate database writes and multi-step transactions through `IUnitOfWork` (`SaveChangesAsync`, `BeginTransactionAsync`, wrapping multi-step mutations in `await using var transaction = ...`).
- `DssDbContextPartial` overrides `SaveChanges()` to stamp UTC `UpdDtm` and `_currentUser.UserGuid` (`UpdUserGuid`) and to enforce optimistic concurrency via `CheckConcurrency` (comparing original vs. DTO `UpdDtm` and throwing `DbUpdateConcurrencyException` on mismatch). Note that `SaveChangesAsync` does not invoke this override—when updating entities that rely on `CheckConcurrency` or `UpdUserGuid` stamping, account for that explicitly (DB triggers still stamp `upd_dtm` on every insert/update).
- Database-first only: never add EF Core Migrations.

---

## Frontend Standards

### Angular & TypeScript Standards

- Angular 22 + TypeScript 6 with strict compiler and template checks (`strict`, `strictTemplates`, `strictInjectionParameters`, `strictInputAccessModifiers`, `noImplicitOverride`, `noPropertyAccessFromIndexSignature`, `noImplicitReturns`, `noFallthroughCasesInSwitch`).
- Zoneless change detection (no `zone.js`); component selector prefix `app`, SCSS stylesheets, and 2-space indentation with single quotes (`frontend/.editorconfig`).
- Stay within `angular.json` production build budgets (`initial` max `1500kb`, `anyComponentStyle` max `50kb`).
- Use Angular built-in control flow (`@if`, `@for`, `@switch`); do not use `*ngIf`, `*ngFor`, or `*ngSwitch`.

### Component Organization & State Management

- Build standalone components (`standalone: true`) with `ChangeDetectionStrategy.OnPush`. Trigger change detection explicitly (`ChangeDetectorRef.detectChanges()` or `markForCheck()`) when mutating component state asynchronously.
- Place shared UI components, layout, guards, interceptors, models, pipes, and services under `src/app/common/`; place feature views under `src/app/features/components/` and load them lazily via `loadComponent` in `app.routes.ts`.
- Use lightweight `providedIn: 'root'` Angular services for shared state (the project does not use NgRx or a Signals store):
  - Plain service properties for UI/session state (`FilterPersistenceService`, `SelectedListingsStateService`, `VisitedListingsSessionService`).
  - `shareReplay({ bufferSize: 1, refCount: true })` caching for `UserDataService.getCurrentUser()` (cleared via `invalidateCurrentUser()`).
  - RxJS `Subject`s for cross-cutting UI events (`ErrorHandlingService`, `GlobalLoaderService`).

### API Integration & Error Handling

- Call backend endpoints through `HttpClient` using `environment.API_HOST` (runtime-substituted by `docker-entrypoint.sh`).
- Preserve the functional interceptor chain in `app.config.ts`: `provideHttpClient(withXhr(), withInterceptors([includeBearerTokenInterceptor, authInterceptor, errorInterceptor]))`:
  - `includeBearerTokenInterceptor` attaches Keycloak bearer tokens only to `environment.API_HOST` URLs (`apiBearerTokenCondition`, `shouldUpdateToken: () => false`; background token refresh runs every 60 seconds in `app.config.ts`).
  - `authInterceptor` handles `401` responses (reloading when the session/token is expired, otherwise navigating to `/401`, returning `EMPTY`).
  - `errorInterceptor` routes `422` `ValidationProblemDetails` to `ErrorHandlingService.showErrorFromBackend` (returning `EMPTY`), displays `500` backend errors while rethrowing, and ends `GlobalLoaderService` on unhandled errors.

### Cleanup of Subscriptions & Resources

- Standard `HttpClient` observables are finite and complete automatically; manual unsubscription is not required for one-shot HTTP calls.
- Clean up long-lived subscriptions (e.g., `ErrorHandlingService` / `GlobalLoaderService` `Subject`s, router events, or timers) if subscribed inside routed/destroyable components (root shell `AppComponent` and `LayoutComponent` live for the application lifetime).

---

## Database Standards

### PostgreSQL & Schema Conventions

- PostgreSQL 18 + PostGIS 3.6 managed exclusively via SQL scripts in `database/` and DbSchema (`database/model/*.dbs`)—never EF Core Migrations.
- Prefix all database objects with `dss_` and use `snake_case`: `dss_<table>_pk`, `dss_<table>_uk`, `dss_<table>_i<n>`, `dss_<table>_fk_<target>`, `dss_<table>_br_iu_tr`.
- Use `bigint NOT NULL GENERATED ALWAYS AS IDENTITY` for surrogate primary keys, `timestamptz` for timestamps, and `upd_dtm`/`upd_user_guid` audit columns backed by `BEFORE INSERT OR UPDATE` triggers invoking `dss_update_audit_columns()`.
- Leave object names unqualified in scripts so they resolve through `SET search_path TO dss, public;`.

### Query & Transaction Practices

- Use EF Core `AsNoTracking()` for read-only queries and project only required columns with `[Facet]` expressions.
- For complex grouped listing queries and bulk operations, use parameterized raw SQL (`NpgsqlParameter`, `FromSqlRaw`, `ExecuteSqlRawAsync`, or interpolated `ExecuteSqlAsync`) and stored procedures (`CALL dss_process_biz_lic_table_*`). Never concatenate untrusted input into SQL strings.
- Respect per-host command timeouts configured via `ConnectionStringProvider` (`StrDss.Api`: `180`s; `StrDss.Hangfire`: `2400`s).
- Wrap master migration scripts in a single transaction (`\set AUTOCOMMIT off`, `START TRANSACTION;`, `ROLLBACK;` on `:ERROR`, otherwise `COMMIT;`).

### Migrations & Schema Changes

- Follow `.agents/skills/database-changes/SKILL.md` for sprint naming (`Sprint_<Month>_<Year>`), required companion files (incremental DDL, full `Physical_DB_DDL`, views/routines/functions, `migrations/STR_DSS_Migration_*.sql`, `migrations/STR_DSS_Master.bat`, `database/README.md`, `server/README.md`, `model/*.dbs`), idempotent `information_schema` guards, and `MERGE` / guarded `INSERT ... WHERE NOT EXISTS` seeding.
- Never modify shipped sprint scripts; add a new sprint script instead.
- Never break `organization_id` foreign-key relationships when updating `organization_cd` (update existing rows in place via seeding scripts).

### Indexes, Performance & Data Integrity

- Maintain supporting indexes (`dss_<table>_i<n>`) for foreign keys, filter predicates, and sort columns, along with explicit `PRIMARY KEY`, `UNIQUE`, and `FOREIGN KEY` constraints.
- Exclude heavy columns (`area_geometry`, `source_attributes_json`) from list and dropdown projections.
- Keep precomputed search structures (`dss_rental_listing_summary`, maintained by triggers and rebuilt by `dss_refresh_rental_listing_summary` / `RefreshLatestRentalListingReportAsync` after listing uploads) in sync with schema or action-label changes.
- Use PostGIS spatial functions (`dss_containing_organization_id`, `ST_Intersects`) and NetTopologySuite for spatial containment queries.

---

## Testing Standards

### Frameworks

- **Backend unit tests (`server/StrDss.Test/`)**: xUnit v3 (`xunit.v3`), Moq, AutoFixture (`AutoFixture.AutoMoq`, `AutoFixture.Xunit3`).
- **Backend data integration tests (`server/StrDss.Data.IntegrationTest/`)**: xUnit v3 + `Testcontainers.PostgreSql` (`postgis/postgis:18-3.6`) mounting local scrubbed `database-init/*.sql` scripts with per-test cloned databases (`DatabaseTestBase`).
- **Frontend unit tests (`frontend/`)**: Vitest 5 + jsdom (`vitest.config.ts`), Angular `TestBed`, `provideHttpClientTesting()`, `vi.fn()`.
- **E2E tests (`test/MOHSTRTest/`)**: Playwright + TypeScript targeting `dev`/`test`/`uat` (`TEST_ENV`) with `@smoke` and `@regression` tags.

### Naming & Organization

- Backend test classes use the `*Should` suffix (e.g., `UserServiceShould`, `OrganizationRepositoryShould`), with test methods named `<MethodOrBehavior>_<Scenario>_<ExpectedOutcome>` (or descriptive contract assertions).
- Data integration test classes must derive from `DatabaseTestBase`, carry `[Collection(PostgresCollection.Name)]` and `[Trait("Category", "Integration")]`, and query the initialized baseline rather than inserting ad-hoc replacement data for read tests.
- Frontend specs are co-located with source files as `*.spec.ts` (some legacy scaffolded specs use `describe.skip`; do not introduce new skipped tests).

### Mocking & Fixtures

- Backend unit tests use `[Theory, AutoDomainData]` with `[Frozen] Mock<I*>` dependencies, `[Sut]` for the system under test, and custom builders under `StrDss.Test/AutoDomainDataBuilder/`.
- Backend integration tests construct real `DssDbContext` instances via `CreateDbContext()` (never mock the database) and use EF interceptors (`ExecuteReaderAsyncCountingInterceptor`, `CommandTextCapturingInterceptor`) to assert query counts and projected columns.
- Frontend unit tests configure `provideHttpClient(withInterceptors([...]))` + `provideHttpClientTesting()` (calling `httpMock.verify()` in `afterEach`) and mock services/Keycloak/Router with `vi.fn()`.

### Coverage & Regression Expectations

- `ControllerActionsShouldBeAuthorized` enforces `[ApiAuthorize]` on every public API controller action (except `NetworkCheckerController`).
- `ApiDtoContractShould` pins public API and export DTO property shapes—update it deliberately when changing DTO contracts.
- `RepositoryCoverageShould` enforces that every concrete `*Repository` in `StrDss.Data.Repositories` has a corresponding `{RepositoryName}Should` integration test class in `StrDss.Data.IntegrationTest`.
- Add or update unit/integration tests for new business rules, validation logic, SQL/EF queries, interceptors, and bug fixes.

---

## Security Standards

### Authentication & Authorization

- **Backend**: Dual-scheme JWT Bearer authentication in `StrDss.Api`: default `Keycloak` (`RS256`, `ValidateIssuerSigningKey`, `ValidateAudience`, `KcJwtBearerEvents`) and `aps` (`RS256`, `ApsJwtBearerEvents` which also validates the `GW-JWT` header against cached RSA public keys). `RequireHttpsMetadata` is enforced outside `Development`.
- Default authorization policy requires an authenticated user across both schemes; every controller action must carry `[ApiAuthorize(...)]` (returning `403` when unauthenticated and `401` when required permissions are missing).
- **Frontend**: Keycloak initializes with `onLoad: 'login-required'`, `pkceMethod: 'S256'`, and `checkLoginIframe: false`. Attach bearer tokens only to `environment.API_HOST` requests, and protect routes with `approvedUserGuard`, `activeUserGuard`, `areTermsAceptedGuard`, and `hasPermissionsGuard`.

### Input Validation

- Validate request payloads and CSV uploads through `IFieldValidatorService` and controller-level checks, returning `422` `ValidationProblemDetails`.
- Sanitize untrusted free-text/HTML inputs via `CommonUtils.SanitizeObject<T>` (`HtmlSanitizer`) where applicable.
- Parameterize all raw SQL queries (`NpgsqlParameter`, `ExecuteSqlAsync`)—never interpolate unvalidated user input into raw SQL strings.

### Safe Handling of Secrets & Configuration

- Never commit secrets, tokens, keys, passwords, or environment-specific config (`launchSettings.json`, `test/MOHSTRTest/Config/secrets.*.env`, `strdssdev.sql*`, `docker.env`, `.env` files).
- Read database connection settings (`DB_HOST`, `DB_NAME`, `DB_USER`, `DB_PASS`, optional `DB_PORT`) from configuration/environment via `ConnectionStringProvider`; preserve frontend runtime placeholders in `frontend/docker-entrypoint.sh` (`__SSO_HOST__`, `__ENV_NAME__`, etc.).
- **Production data is strictly prohibited** in local development, fixtures, and integration tests—even if scrubbed (`server/StrDss.Data.IntegrationTest/README.md`).

### Protection of Sensitive Information & HTTP Hardening

- Never log secrets, JWTs, or PII. Keep EF `EnableDetailedErrors()` and `EnableSensitiveDataLogging()` restricted to `Development`.
- Do not leak stack traces or internal errors in API responses (`ExceptionMiddleware` returns `urn:strdss:error:{guid}` + `traceId`).
- Do not weaken Kestrel `AddServerHeader = false`, API `UseSecurityHeaders()` (CSP with Scalar nonce in Development, HSTS, `nosniff`, `SAMEORIGIN`, `no-cache`/`no-store`, `Permissions-Policy`, `Referrer-Policy`), or frontend `nginx-security-headers.inc` nonce-based CSP (avoid inline `style="..."` or inline scripts in Angular templates).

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

## Documentation Standards

This project splits documentation between **GitHub** (code-adjacent technical and operational docs) and **Confluence** (`DSS` space at `https://hous-hpb.atlassian.net/wiki/spaces/DSS`, project and stakeholder docs).

### Ownership: GitHub vs. Confluence

- **GitHub (repository)**:
  - Developer setup, build/test instructions, environment variables, and component-level runbooks (`README.md` at repo root and in `server/`, `frontend/`, `database/`, `database/utility/geometry-refresh/`, `server/StrDss.Data.IntegrationTest/`, `gateway/`, `postgres/`, `test/MOHSTRTest/`, `backup-container/`).
  - Database schema models (`database/model/*.dbs`), sprint DDL/migration summaries (`database/README.md`), and SQL/utility scripts.
  - CI/CD, release tag, and hotfix procedures (root `README.md`), PR templates (`.github/pull_request_template.md`), AI instructions (`AGENTS.md`, `.agents/skills/`), and OpenAPI/Scalar API contracts.
- **Confluence (`DSS` space)**:
  - **Technical documentation**: High-level system architecture (`STR DSS System Architecture`), published data model diagrams/reports (`STR DSS Data model`), processing/integration design specs (upload processing, geocoder transformation, listing status, export formats), observability references (`STR DSS OpenTelemetry metrics`, `STR DSS Sysdig dashboards and alerts`), performance analyses, security audits, and tech debt/license-hold tracking (`Tech Debt Analysis`).
  - **Release Management**: Release scopes (`R<n> Release Scope (...)`), release/cutover plans (e.g., `R17 Database Migration`), and stakeholder-facing release or rollback communications (`R<n> Release Notes (...)`, `R13 Roll-Back (...)`).
  - **Project & governance**: Environment URLs, `Terms and Abbreviations`, UAT tracking/defects, communication templates, decisions/risks, and meeting notes.

### Naming & Formatting Conventions

- **GitHub**: Use `README.md` for directory-level documentation and descriptive filenames for standalone guides. Use fenced code blocks with language identifiers, Markdown tables for configuration/command matrices, and relative links for intra-repo references.
- **Confluence**: Prefix technical reference pages with `STR DSS` where established (e.g., `STR DSS System Architecture`, `STR DSS OpenTelemetry metrics`, `STR DSS Jurisdiction Geometry Refresh - Docker Process`), and release pages with `R<n>` and date/month in parentheses (e.g., `R16 Release Scope (August 2026)`, `R16 Release Notes (August 25, 2026)`). Include `Last Updated: <DD Month YYYY>` or a `Status: Draft for team review` banner on living/cutover pages when applicable.

### Technical Writing Style & Terminology

- Write in clear, concise, active-voice prose; use imperative steps for procedures and runbooks.
- Ground technical docs in exact repository paths, configuration keys, commands, and operational safeguards (e.g., dry-run defaults vs. `--apply`, `strdss<env>` vs. `postgres`).
- Match tone to audience: direct and technical for GitHub/developer docs; plain-language, outcome-focused prose for Confluence stakeholder release notes.
- Use consistent BC Gov / STRDSS terminology: **STR** (Short-Term Rental), **STRDSS** / **STR DSS** (Short-Term Rental Data Sharing System; **STR Data Portal** in external stakeholder communications), **CEU** (Compliance and Enforcement Unit), **LG** (Local Government), **Host** (Short-Term Rental Host), **STRA** (Security Threat and Risk Assessment), **APS** (API Program Services), **CHES** (Common Hosted Email Service), **IDIR**, and **BCeID**. Do not use deprecated NATO release names (`Bravo`, `Charlie`, etc.).

### Architecture Diagrams

- Maintain high-level system architecture diagrams as PNG attachments on Confluence (`STR DSS System Architecture`) paired with an up-to-date component and technology-stack breakdown.
- Maintain physical/logical database models in DbSchema (`database/model/*.dbs`) in GitHub and publish exported diagrams/reports to Confluence (`STR DSS Data model`).
- Whenever runtime versions, major components, integrations, or schemas change, update both the diagram/model and surrounding text so they do not drift from `main`.

### Cross-Platform Linking & Avoiding Duplication

- **Confluence → GitHub**: Link directly to authoritative `main` paths (`.../blob/main/...`), PRs, or tags for implementation details.
- **Confluence → Jira**: Link ticket keys (`DSS-<number>`) to `https://hous-hpb.atlassian.net/browse/DSS-<number>` in release scopes, tech debt, and design pages.
- **GitHub → Confluence & Jira**: Link relevant Confluence pages by full URL from repo `README.md` files (e.g., `database/README.md`, `database/utility/geometry-refresh/README.md`), and reference `DSS-<number>` in PR titles, `.github/pull_request_template.md`, commit subjects, and SQL comments.
- **Single source of truth**: Keep step-by-step commands, CLI flags, and config-key tables in GitHub `README.md` files. In Confluence, summarize purpose, operational context, and key constraints, then link to GitHub for execution steps (as modeled by `STR DSS Jurisdiction Geometry Refresh - Docker Process` → `database/utility/geometry-refresh/README.md`). Do not duplicate full READMEs across platforms.

### Alignment, Review & Approval

- Update affected repository `README.md` files in the same PR as the code, config, or schema change.
- Update corresponding Confluence pages (`Tech Debt Analysis`, `STR DSS System Architecture`, `STR DSS Data model`, etc.) as part of major upgrades, architecture changes, or release close-out. Code on `main` remains authoritative; flag or fix stale docs when found.
- **GitHub docs** follow standard PR review (`.github/CODEOWNERS` auto-requests `@saikrishnametpalli-nttdata`, `@pbolduc`, `@ChrisHoban`; at least 1 approving review to merge to `main`).
- **Confluence docs** do not have an enforced workflow approval gate; mark cutover/migration plans as `Status: Draft for team review` for dev/BA/PO review before go/no-go, and coordinate stakeholder release notes with Product/Communications.

---

## Release Standards

### Version Numbers & Git Tags

- **Git tags**: Three-part `v<major>.<minor>.<patch>` tags (e.g., `v1.20.10`, `v1.21.2`), created manually via `.github/workflows/create-tag.yml` (`workflow_dispatch`, input `<major>.<minor>.<patch>` without the `v` prefix; the workflow creates annotated tag `v<version>` with message `Release v<version>`).
- **Container image tags**: Artifactory images (`artifacts.developer.gov.bc.ca/sb04-strdss/strdss-{backend,hangfire,frontend}`) use `:dev` on `main` pushes and `:<major>.<minor>.<patch>` (no `v` prefix) on tag builds.
- **Versioning semantics (not strict SemVer)**: The project has stayed on `1.<minor>.<patch>` across major platform upgrades (e.g., .NET 11 and Angular 22 in `v1.21.0`), uses `<patch>` increments for iterative Test/UAT/Prod builds (`v1.20.0`–`v1.20.10`) and hotfixes (`v1.16.4`–`v1.16.6`), and tracks stakeholder releases in Confluence as sequential `R<n>` milestones (`R16`, `R17`, `R18`). Do not assume strict SemVer major-bump rules or an automated mapping between `R<n>` and `v1.<minor>.<patch>`.

### Release Notes

- **GitHub Releases**: Title as `Release <major>.<minor>.<patch>` (e.g., `Release 1.20.10`) on tag `v<major>.<minor>.<patch>` using GitHub's auto-generated `## What's Changed` PR list and `**Full Changelog**` compare link.
- **Confluence Release Notes**: Publish plain-language stakeholder release notes under `Release Management` titled `R<n> Release Notes (<Month DD, YYYY>)` covering user-facing highlights, operational impacts, and support contact (`STRdata@gov.bc.ca`).

### Pre-Release Validation & Approvals

- **Automated CI (`deploy-dev.yml` on `main` push)**: Runs backend unit/contract tests (`dotnet test ./server/server.sln --filter "Category!=Integration"`), frontend production build (`npm run build -- --configuration production`) and Vitest coverage (`npm test -- --no-watch --coverage`), Docker builds, and Trivy `HIGH`/`CRITICAL` SARIF scans. `sonarqube-scan.yml` runs SonarCloud analysis on `main`.
- **DAST & E2E**: `deploy-test.yml` runs a ZAP full scan against `https://test.strdata.gov.bc.ca/` after Test deployment; `zap-scan.yml` and `zap-api-scan.yml` support manual `workflow_dispatch` scans against Dev/Test/UAT. Run Playwright E2E (`test/MOHSTRTest/`) and BA-led UAT role/workflow validation before production release.
- **Important workflow gap**: `deploy-test.yml`, `deploy-uat.yml`, and `deploy-prod.yml` do **not** re-run unit tests, and GitHub deployment environments (`dev`, `test`, `uat`, `prod`) have **no** GitHub Actions protection rules or required reviewers configured. Release approvals rely on `main` PR review, repository permissions for tagging/release publication, and out-of-band BA/PO UAT sign-off and go/no-go approval.

### Deployment Workflows & Hotfixes

All application deployments update Helm values and repackage charts in the external ArgoCD GitOps repo (`bcgov-c/tenant-gitops-b0471a`):

| Environment | Workflow | Trigger | Behavior |
|---|---|---|---|
| **Dev** | `deploy-dev.yml` | Push to `main` (with `paths-ignore`) or `workflow_dispatch` | Runs backend/frontend tests, builds/pushes `:dev` images + Trivy SARIF, updates `deploy/dev_values.yaml` on GitOps `develop`. |
| **Test** | `deploy-test.yml` | Push of `v*.*.*` tag (via `create-tag.yml`) | Builds/pushes `:<version>` images, updates `deploy/test_values.yaml` on GitOps `test`, runs ZAP scan. |
| **UAT** | `deploy-uat.yml` | Manual `workflow_dispatch` on selected tag | Promotes existing `:<version>` images by updating `deploy/uat_values.yaml` on GitOps `uat`. |
| **Prod** | `deploy-prod.yml` | GitHub Release `published` | Updates `deploy/prod_values.yaml` on GitOps `prod` and opens a `prod` → `main` sync PR in the GitOps repo. |
| **Maintenance** | `deploy-maintenance.yml` | Push to `main` (`maintenance/**`) or `workflow_dispatch` | Builds/pushes `maintenance:latest` image + Trivy SARIF. |

- **Manual/out-of-band release steps**: Database migrations (`database/migrations/STR_DSS_Migration_*.sql` run as `strdss<env>`), Kong APS gateway updates (`gwa pg` per `gateway/README.md`), and Vault/ConfigMap changes are not automated by GitHub Actions and must be coordinated with the deployment.
- **Hotfix workflow**: Branch from the last deployed production tag, implement the fix, create a patch tag (`v<major>.<minor>.<patch+1>`) from the hotfix branch via `create-tag.yml`, promote through Test/UAT/Prod, and merge the hotfix branch back into `main`.

### Rollback Documentation

- **Application rollback**: No automated rollback workflow exists in `.github/workflows/`. Document the last known-good `<major>.<minor>.<patch>` tag before release; rollback requires updating the target environment's GitOps `deploy/<env>_values.yaml` image tag back to the previous known-good version (or re-deploying it) and coordinating maintenance mode / Hangfire job pause if needed.
- **Database & cutover rollback**: SQL migrations are forward-only with no automated down-migrations. For schema/data migrations or infrastructure cutovers, document a rehearsed rollback plan, backup/restore verification, and write-freeze/data-handling steps in Confluence before go/no-go (e.g., `R17 Database Migration`).
- **Stakeholder rollback communication**: When a production rollback is executed, record and communicate the scope, reason, and user impact on Confluence under `Release Management` (e.g., `R13 Roll-Back (Mar 3, 2026)`).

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

## Verifying Generated Code & Documentation

Run the narrowest checks that cover your changes before finishing:

- **Backend**: `dotnet test ./server/server.sln --filter "Category!=Integration"` (verifies build, unit tests, `[ApiAuthorize]` guard test, and `ApiDtoContractShould`). Run `StrDss.Data.IntegrationTest` locally when changing SQL/EF queries if Docker and scrubbed init scripts are available.
- **Frontend**: From `frontend/`, run `npm run build -- --configuration production` (catches strict-template and budget errors) and `npm test -- --no-watch`.
- **Database**: Verify syntax, idempotency, transaction boundaries, and companion files per `.agents/skills/database-changes/SKILL.md`; run `database/utility/geometry-refresh/tests/test_crs_validation.sh` when changing geometry-refresh scripts.
- **Documentation**: Cross-check version numbers, file paths, and commands against actual repository files (`server/global.json`, `frontend/package.json`, `.github/workflows/`).

---

## Using GitNexus MCP

Use GitNexus MCP (`user-gitnexus` in Cursor; `gitnexus` in Claude Code / GitHub Copilot) **selectively** for architectural exploration, cross-layer execution paths (`processes`, `cypher`), and concrete symbol context/impact analysis (`context`, `impact`, `detect_changes`). See `.agents/README.md` for cross-tool skill sync and optional MCP setup.

- **Validate against actual code**: Always verify GitNexus findings with file reads, `Grep`, or the compiler. Known coverage gaps in this repo:
  - `impact` on C# DI interfaces (e.g., `IRentalListingRepository`) can miss constructor-injected service consumers.
  - `route_map` does not map ASP.NET Core ↔ Angular HTTP routes here.
  - SQL views/functions and raw SQL queries are not tracked in the code graph.
- **Verify index freshness**: Before relying on GitNexus for analysis-sensitive tasks, check that the indexed commit matches `HEAD` (and note if FTS/embeddings are degraded for `query()`).
- **Do not require GitNexus for basic Git operations** (status, diff, log, branch, PR checks) or simple text/file lookups.

## When GitNexus or Other MCP Integrations Are Unavailable

- **GitNexus unavailable or stale**: Fall back to `Grep`, `Glob`, direct file reads, and build/test output (`dotnet build`/`dotnet test`, `ng build`). Never block on GitNexus.
- **Jira / Confluence / GitHub MCP unavailable**: Proceed with repository evidence, note which external details could not be verified (e.g., Jira sprint name, Confluence license-hold updates, or PR status), and ask the user to supply or confirm them rather than guessing.

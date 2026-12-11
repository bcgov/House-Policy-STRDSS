---
name: review-pr
description: Review pull requests and branch diffs against House-Policy-STRDSS architecture, security, database, frontend, and testing standards from AGENTS.md, layering project-specific verification on top of GitNexus impact analysis when available. Use when reviewing a PR, auditing branch changes before merge, checking for regressions, or evaluating test coverage in this repository.
---

# Review Pull Request

Perform an evidence-backed, read-only code review of a pull request or branch diff for `bcgov/House-Policy-STRDSS` using `AGENTS.md`, repository conventions, and test patterns.

This skill layers **project-specific review standards** on top of generic GitNexus graph analysis (`gitnexus-pr-review`, `gitnexus-impact-analysis`). Use GitNexus MCP (`user-gitnexus`) when available to accelerate blast-radius and call-path discovery, then verify every finding against actual source code.

## Trigger Conditions

Use this skill when the user:
- Asks to review a pull request (by PR number, URL, or current branch PR).
- Asks to review local branch changes or a diff against `main` (or another base branch) before opening or merging a PR.
- Asks for a regression, security, API-contract, database, or test-coverage review of changes in this repository.

## Inputs

Accept one or more of:
- **PR identifier**: GitHub PR number or URL (inspected read-only via `gh pr view` / `gh pr diff`).
- **Branch or commit range**: Source and base refs (defaults to `<base>...HEAD` with base `main`, or uncommitted changes if explicitly requested).
- **Optional focus**: Specific review concerns (e.g., security, SQL performance, Angular state, API backward compatibility).

## Guardrails

- **Read-only review**: Never post GitHub review comments, approve, request changes, reject, merge, push, or modify PR metadata automatically.
- **No false positives or drive-by refactors**: Report only concrete, code-verified issues or grounded risks within the scope and blast radius of the change. Skip unrelated style churn or speculative refactoring.
- **Honest verification**: Only report test or build results that were actually observed or explicitly stated in the PR. Note that `.github/workflows/` has no `pull_request`-triggered CI (`deploy-dev.yml` and `sonarqube-scan.yml` run on push to `main`).
- **GitNexus fallback**: If `user-gitnexus` is unavailable or its indexed commit does not match `HEAD`, state that briefly and complete the full review using `git diff`, `Grep`, `Glob`, and direct file reads.

## Workflow

Execute steps 1–9 in order.

### 1. Identify the PR or Branch Changes
Determine the review target using read-only commands:
```bash
# For a GitHub PR
gh pr view "<pr-number>" --json number,title,baseRefName,headRefName,body,files,commits

# For a local branch diff
git status --short --branch
git log --oneline "<base-ref>..HEAD"
git diff --stat "<base-ref>...HEAD"
```
Confirm the base/head refs, PR scope, Jira reference (`DSS-<number>`), and whether any prohibited or sensitive files are present (`.env*`, `docker.env`, `launchSettings.json`, `test/MOHSTRTest/Config/secrets.*.env`, `strdssdev.sql*`, production data).

### 2. Inspect the Complete Diff
Read the full diff (`gh pr diff "<pr-number>"` or `git diff "<base-ref>...HEAD"`). Categorize touched areas:
- Backend (`server/`): controllers, services, repositories, entities, DTOs, Hangfire jobs, middleware, DI/config.
- Frontend (`frontend/`): components, services, guards, interceptors, routes, templates, styles, `docker-entrypoint.sh`, nginx config.
- Database (`database/`, `postgres/`): DDL, seeding, views/functions/routines, migrations, `database/model/*.dbs`, READMEs.
- Gateway / CI / Monitoring (`gateway/`, `.github/workflows/`, `monitoring/terraform/`).

### 3. Understand the Relevant Surrounding Implementation
Read complete files or surrounding methods for modified code—not just diff hunks. Check:
- Base classes and conventions (`BaseApiController`, `ServiceBase`, `RepositoryBase<T>`, `DssDbContextPartial`, `ExceptionMiddleware`).
- Existing callers, DTO projections (`[Facet(...)]`), validators (`IFieldValidatorService`), and SQL triggers/views/procedures that interact with modified tables or columns.

### 4. Use GitNexus MCP When Available
When `user-gitnexus` is available and its index matches `HEAD`, use its tools (`detect_changes`, `impact`, `context`) to map modified symbols to upstream callers, downstream callees, and affected execution flows.

Account for known repository coverage gaps—**do not assume a clean GitNexus result means zero impact**:
- `impact` on C# DI interfaces (e.g., `IRentalListingRepository`, `I*Service`) can miss constructor-injected consumers.
- `route_map` does not map ASP.NET Core controllers to Angular `HttpClient` calls.
- PostgreSQL views, functions, triggers, stored procedures, and raw SQL (`FromSqlRaw`, `ExecuteSqlAsync`, `NpgsqlParameter`) are not tracked in the code graph.

If GitNexus is unavailable or stale, skip it and trace dependencies via `Grep` and file reads.

### 5. Examine Affected Callers, Services, Repositories, and API Endpoints
Using both GitNexus leads and targeted `Grep`/reads, trace across layers:
- Controller action → service → repository → EF Core / raw SQL / stored procedure.
- Angular component/service → HTTP endpoint URL → ASP.NET Core route + DTO contract.
- Hangfire job (`HangfireJobs`, `RecurringJobExtensions`) → service/repository timeouts and retry behavior.
- OpenTelemetry repository metric decorators (`DecorateRepositoriesWithMetrics()`) vs. `monitoring/terraform/` metric names.

### 6. Identify Potential Regressions Beyond Modified Files
Check unchanged files coupled to the diff:
- Sibling callers of modified shared services, repositories, validators, or helpers.
- `ApiDtoContractShould` (DTO shape changes), `ControllerActionsShouldBeAuthorized` (`[ApiAuthorize]`), and `RepositoryCoverageShould` (new concrete `*Repository` classes).
- Precomputed search tables/views (`dss_rental_listing_summary` triggers and refresh routines) when listing/action/schema logic changes.
- Companion database artifacts required by `.agents/skills/database-changes/SKILL.md` when SQL changes occur.
- `frontend/docker-entrypoint.sh` placeholders and `nginx-security-headers.inc` CSP rules when frontend config or templates change.

### 7. Validate Findings Against Actual Source Code
Before reporting any issue, confirm it directly in source files:
- Verify exact file paths, line numbers, types, nullability, SQL columns, and runtime control flow.
- Confirm whether a suspected issue is already guarded elsewhere (middleware, DB trigger, `IFieldValidatorService`, route guard, or interceptor).
- Classify each surviving finding as either **Confirmed Issue** (verified defect, contract break, or standard violation in code) or **Potential Risk** (depends on runtime data, environment config, or unverified external state).

### 8. Evaluate Existing Tests and Missing Regression Coverage
Inspect related tests and the PR's `## Test plan`:
- **Backend unit/contract (`server/StrDss.Test/`)**: xUnit v3, `*Should` classes, `[Theory, AutoDomainData]`, `[Frozen] Mock<I*>`, `[Sut]`. Check for tests covering new branches, edge cases, validation errors (`422`), and authorization.
- **Backend data integration (`server/StrDss.Data.IntegrationTest/`)**: `DatabaseTestBase`, `[Collection(PostgresCollection.Name)]`, `[Trait("Category", "Integration")]`, `RepositoryCoverageShould`, and query-count/projection interceptors (`ExecuteReaderAsyncCountingInterceptor`, `CommandTextCapturingInterceptor`) for modified EF/SQL queries.
- **Frontend (`frontend/**/*.spec.ts`)**: Vitest 5 + jsdom, `provideHttpClientTesting()` + `httpMock.verify()`, `vi.fn()`. Flag newly introduced `describe.skip` or missing tests for changed state/interceptor/guard logic.
- **Database/utility scripts**: Check `database/utility/geometry-refresh/tests/test_crs_validation.sh` if geometry-refresh scripts changed.

### 9. Report Actionable Findings
Present findings using the structured format in `## Outputs`, ordered by severity (`Critical` → `High` → `Medium` → `Low`), clearly separating **Confirmed Issues** from **Potential Risks**.

## Review Areas

Evaluate every applicable area against `AGENTS.md`:

| Area | STRDSS-Specific Checks |
|---|---|
| **Functional correctness & edge cases** | Nullability (`<Nullable>enable</Nullable>`), boundary conditions, empty/duplicate inputs, timezone/UTC handling, spatial/PostGIS edge cases, and sibling callers of shared logic. |
| **Security vulnerabilities** | `[ApiAuthorize(...)]` on every public API action (except `NetworkCheckerController`); dual-scheme auth (`Keycloak` + `aps`/`GW-JWT`); `IFieldValidatorService` + `422` `ValidationProblemDetails`; `CommonUtils.SanitizeObject<T>` for untrusted HTML/free text; parameterized SQL (`NpgsqlParameter`, `ExecuteSqlAsync` — never string concatenation); no secrets, PII, JWTs, or stack traces in logs/responses; `EnableDetailedErrors()`/`EnableSensitiveDataLogging()` restricted to `Development`; security headers, HSTS, and nonce-based CSP intact (no inline `style="..."` or inline scripts in Angular templates). |
| **Exception handling & logging** | Let unhandled exceptions propagate to `ExceptionMiddleware` (`DbUpdateConcurrencyException` → `422`, `Exception` → `500` with `urn:strdss:error:{guid}` + `traceId`); do not swallow exceptions or leak internal details; use structured `ILogger<StrDssLogger>` templates (no `$"..."` interpolation in new/modified log calls). |
| **Concurrency & async behavior** | `CancellationToken` propagation through controllers, services, repositories, and `IUnitOfWork` (`CancellationToken.None` only for intentionally non-cancellable work); `DssDbContextPartial.SaveChanges()` vs. `SaveChangesAsync()` caveat (`CheckConcurrency` and `UpdUserGuid` stamping run only in `SaveChanges()`, though DB triggers still stamp `upd_dtm`); Hangfire jobs carry `[Queue("default")]`, `[SkipSameJob]`, `[AutomaticRetry(Attempts = 0)]`, and register in `RecurringJobExtensions`. |
| **Database transactions & query performance** | `AsNoTracking()` for read-only EF queries; `[Facet]` projections exclude `AreaGeometry` and `SourceAttributesJson` from list/dropdown queries; multi-step mutations wrapped in `IUnitOfWork` transactions; respect per-host timeouts (`StrDss.Api`: 180s, `StrDss.Hangfire`: 2400s); `dss_rental_listing_summary` kept in sync; database-first only (no EF Migrations); SQL scripts follow `.agents/skills/database-changes/SKILL.md` (idempotent `information_schema` guards, `MERGE`/guarded `INSERT`, single transaction, no edits to shipped sprint scripts, preserve `organization_id` FKs, companion files updated). |
| **API contracts & backward compatibility** | `[ApiVersion("1.0")]`, `ApiTags.Aps` exposure, existing route and `401`/`403`/`422` semantics preserved, `[Facet]` DTO shapes aligned with `ApiDtoContractShould`, Angular callers updated, and `gateway/` Kong changes flagged for manual `gwa pg` publication. |
| **Frontend state & resource management** | Standalone components with `ChangeDetectionStrategy.OnPush`; zoneless change detection (explicit `ChangeDetectorRef.detectChanges()` or `markForCheck()` on async state updates); `@if`/`@for`/`@switch` (no `*ngIf`/`*ngFor`/`*ngSwitch`); strict TS/template compliance; `UserDataService.invalidateCurrentUser()` when user state changes; unsubscribe/clean up long-lived subscriptions (`ErrorHandlingService`/`GlobalLoaderService` subjects, router events, timers) in destroyable components; preserve interceptor order (`includeBearerTokenInterceptor`, `authInterceptor`, `errorInterceptor`), route guards, `docker-entrypoint.sh` placeholders, and `angular.json` build budgets (`initial` <= 1500kb, `anyComponentStyle` <= 50kb). |
| **Test coverage & maintainability** | Focused minimal diffs; unit/integration/Vitest regression tests added or updated; no new skipped frontend tests; no production data in fixtures/tests; `RepositoryCoverageShould` and `ApiDtoContractShould` satisfied. |
| **Project-specific coding standards** | Central Package Management (`server/Directory.Packages.props`, no `Version="..."` in `.csproj`); `internal` repositories with `ServiceScan` naming (`*Service`/`*Repository`); `.editorconfig` conventions (no unnecessary `this.`); **license holds** enforced (PrimeNG `21.1.10`, `@primeuix/themes` `2.0.3`, PrimeIcons `7.0.0`, no AutoMapper, MediatR, Hangfire Pro, or FluentAssertions `>=8`); preserved OTel metric names (`monitoring/terraform/`). |

## Outputs

Use this structure for the review report. Severity levels map to `AGENTS.md` as: `Critical` (Blocker), `High` (Major), `Medium` (Minor), `Low` (Nit).

```markdown
## PR Review: <PR title or branch summary>

- **Scope**: `<head>` → `<base>` (<N> files changed)
- **Analysis method**: GitNexus (`HEAD` verified) + source verification | Source & Git diff fallback (reason)
- **Overall assessment**: Ready to merge | Needs fixes before merge | Needs discussion

### Confirmed Issues

#### 1. [Critical | High | Medium | Low] <Short issue title>
- **Location**: `<path>:<line-or-range>`
- **Description**: <What is wrong and which standard or contract is violated.>
- **Impact / Failure scenario**: <Concrete runtime failure, security exploit, data corruption, or regression.>
- **Recommended fix**: <Specific, minimal fix direction.>
- **Evidence**: <Exact code path, symbol reference, query, or test/config proof.>

### Potential Risks

#### 1. [Critical | High | Medium | Low] <Short risk title>
- **Location**: `<path>:<line-or-range>`
- **Description**: <Unverified dependency, data assumption, or environmental condition.>
- **Impact / Failure scenario**: <What fails if the assumption does not hold.>
- **Recommended fix**: <Verification step or defensive guard.>
- **Evidence**: <Supporting code/config/caller references.>

### Cross-Layer Impact & Regression Coverage
- **Affected callers / endpoints / flows**: <Validated callers outside the diff, or None.>
- **Missing or insufficient tests**: <Specific untested paths, contract tests, or integration tests.>
- **PR & deployment checks**: <Template/test-plan honesty, DB migration steps, `gateway/` `gwa pg`, or Vault/ConfigMap notes.>
```

If there are no confirmed issues or no potential risks, state `None` under that heading rather than inventing low-value comments.

## Examples

### Example 1: Confirmed Critical + High Findings (Backend API & EF Concurrency)
- **Target**: `bug/DSS-1410-update-listing-status` → `main`
- **Confirmed Issues**:
  1. **`[Critical]` Missing `[ApiAuthorize]` on new endpoint**
     - **Location**: `server/StrDss.Api/Controllers/RentalListingsController.cs:148`
     - **Description**: `BulkUpdateStatusAsync` is a public controller action without `[ApiAuthorize(...)]`, violating `AGENTS.md` and failing `ControllerActionsShouldBeAuthorized`.
     - **Impact / Failure scenario**: Any authenticated user regardless of role/permissions can invoke bulk status updates, and backend unit tests fail on `ControllerActionsShouldBeAuthorized`.
     - **Recommended fix**: Add `[ApiAuthorize(Permissions.ListingWrite)]` (matching sibling write actions) and cover unauthorized callers in tests.
     - **Evidence**: Action declaration at lines 146–152 lacks `[ApiAuthorize]`; `ControllerActionsShouldBeAuthorized` enforces `[ApiAuthorize]` on all public actions outside `NetworkCheckerController`.
  2. **`[High]` Optimistic concurrency bypassed by `SaveChangesAsync`**
     - **Location**: `server/StrDss.Service/RentalListingService.cs:214`
     - **Description**: Updates an entity using `_unitOfWork.SaveChangesAsync(ct)` without explicit concurrency validation or `UpdUserGuid` stamping.
     - **Impact / Failure scenario**: `DssDbContextPartial` only runs `CheckConcurrency` and stamps `UpdUserGuid` in synchronous `SaveChanges()`, so stale concurrent updates silently overwrite newer rows with missing audit user GUIDs.
     - **Recommended fix**: Validate `UpdDtm` concurrency and stamp `UpdUserGuid` explicitly before `SaveChangesAsync`, or use the existing concurrency-checked persistence path.
     - **Evidence**: `DssDbContextPartial.SaveChanges()` contains `CheckConcurrency` and `UpdUserGuid` assignment; `SaveChangesAsync` is not overridden.

### Example 2: Confirmed High + Potential Medium Findings (Frontend & SQL Fallback without GitNexus)
- **Target**: PR #512 (`feature/DSS-1422-jurisdiction-filter` → `main`), GitNexus index stale → source & Git diff fallback used.
- **Confirmed Issues**:
  1. **`[High]` Heavy geometry column projected in dropdown query**
     - **Location**: `server/StrDss.Model/OrganizationModels/DropdownDto.cs:18`
     - **Description**: `[Facet(typeof(DssOrganization))]` no longer excludes `AreaGeometry`.
     - **Impact / Failure scenario**: Every jurisdiction dropdown load serializes PostGIS polygon geometries, degrading API latency and payload size, and breaking `ApiDtoContractShould`.
     - **Recommended fix**: Add `nameof(DssOrganization.AreaGeometry)` to the `[Facet]` `exclude:` list and verify `ApiDtoContractShould`.
     - **Evidence**: Diff removed `nameof(DssOrganization.AreaGeometry)` from `DropdownDto.cs:18`; `OrganizationRepository.GetDropdownAsync` projects directly to `DropdownDto`.
- **Potential Risks**:
  1. **`[Medium]` Missing explicit change detection in zoneless `OnPush` component**
     - **Location**: `frontend/src/app/features/components/listings/jurisdiction-filter.component.ts:64`
     - **Description**: Mutates `this.selectedJurisdictions` inside an RxJS `subscribe` callback without calling `this.cdr.markForCheck()` or `detectChanges()`.
     - **Impact / Failure scenario**: Under Angular 22 zoneless `OnPush`, the filter badge may not re-render after the async response completes unless triggered by another UI event.
     - **Recommended fix**: Call `this.cdr.markForCheck()` (or bind via `async` pipe) after updating component state, and add a Vitest spec asserting rendered state after async emission.
     - **Evidence**: Component declares `changeDetection: ChangeDetectionStrategy.OnPush`; app boots zoneless without `zone.js`.

## Validation Checklist

Verify before delivering the review:
- [ ] Complete PR or `<base>...HEAD` diff and surrounding source context were inspected.
- [ ] GitNexus was used only when available and fresh, with STRDSS coverage gaps checked via `Grep`/reads (or full source/diff fallback was used and noted).
- [ ] Every reported finding was verified against actual source code with exact file paths and line numbers.
- [ ] Confirmed issues are clearly separated from potential risks.
- [ ] Each finding includes severity (`Critical`/`High`/`Medium`/`Low`), location, description, concrete impact/failure scenario, recommended fix, and supporting evidence.
- [ ] Applicable `AGENTS.md` standards (security, concurrency, DB/SQL, API contracts, Angular zoneless/`OnPush`, license holds, test coverage) were evaluated.
- [ ] No false positives, unrelated refactors, or automated GitHub write actions (comment, approve, reject, merge) were performed.

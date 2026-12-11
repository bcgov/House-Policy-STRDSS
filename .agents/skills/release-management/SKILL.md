---
name: release-management
description: Plan and prepare House-Policy-STRDSS releases by analyzing Git tags, commits, PRs, Jira tickets, database/config changes, GitNexus impact, and GitHub Actions workflows to produce release notes, pre-release checklists, and deployment/rollback plans. Use when planning a release, cutting a version tag, preparing a hotfix, drafting GitHub or Confluence release notes, or auditing changes since the previous release.
---

# Release Management

Plan, analyze, and prepare a House-Policy-STRDSS release or hotfix in compliance with `AGENTS.md`, `README.md`, and `.github/workflows/`.

## Trigger Conditions

Use this skill when the user:
- Asks to plan, prepare, or review an upcoming release, patch, or hotfix.
- Asks to draft GitHub Release notes or Confluence stakeholder release notes (`R<n> Release Notes`).
- Asks what changed since the last tag/release, which PRs or `DSS-<number>` Jira tickets are included, or which database/config/workflow steps are required for deployment.
- Asks for a pre-release checklist, deployment sequence, or rollback plan.

## Inputs

Accept zero or more of:
- **Target version or release identifier**: e.g., `1.21.3`, `v1.21.3`, or Confluence milestone `R18` (optional; if omitted, infer next candidate from existing tags and ask/confirm).
- **Release type**: Standard release from `main` (default), or production hotfix branched from the last deployed production tag.
- **Base / previous tag**: Defaults to the most recent `v*.*.*` tag reachable from the target branch (or the last deployed production tag for hotfixes).
- **Target ref**: Defaults to `main` (or the specified hotfix branch).
- **Optional context**: Target environment(s) (`Test`, `UAT`, `Prod`), known UAT/test results, or Confluence release scope link.

## Repository Release Standards & Hard Constraints (`AGENTS.md`)

- **Do not assume semantic versioning**:
  - Git tags use three-part `v<major>.<minor>.<patch>` (e.g., `v1.20.10`, `v1.21.2`), created via `.github/workflows/create-tag.yml` (`workflow_dispatch`, input `<major>.<minor>.<patch>` without `v`, which creates annotated tag `v<version>` with message `Release v<version>`).
  - Container images (`artifacts.developer.gov.bc.ca/sb04-strdss/strdss-{backend,hangfire,frontend}`) use `:dev` on `main` pushes and `:<major>.<minor>.<patch>` (no `v`) on tag builds.
  - The repo has stayed on `1.<minor>.<patch>` across major platform upgrades (e.g., .NET 11 and Angular 22 in `v1.21.0`), uses `<patch>` increments for iterative Test/UAT/Prod builds and hotfixes, and tracks stakeholder releases in Confluence as sequential `R<n>` milestones (`R16`, `R17`, `R18`) with no automated mapping to `v1.<minor>.<patch>`.
- **Do not invent rollback capabilities or test results**:
  - Report only test/scan results actually executed or explicitly provided by the user.
  - There is **no** automated rollback workflow in `.github/workflows/`, and SQL migrations are **forward-only** with no automated down-migrations.
- **No side-effecting actions without explicit approval**:
  - Never create or push Git tags, trigger GitHub Actions workflows, publish GitHub Releases, update ArgoCD GitOps (`bcgov-c/tenant-gitops-b0471a`), run `gwa` Kong publishes, execute database migrations, or mutate Confluence/Jira without explicit user confirmation.

## Workflow

Execute steps 1–12 in order. Stop and present the complete release plan for review at Step 12.

### 1. Identify Target Release or Requested Version
Confirm:
- Release type: standard release from `main` vs. hotfix from a production tag.
- Requested version (`<major>.<minor>.<patch>`) and/or Confluence milestone (`R<n>`).
- Target ref (`main` or hotfix branch) and target environment(s) (`Test`, `UAT`, `Prod`).

### 2. Determine Existing Versioning and Git Tag Conventions
Run read-only Git checks:
```bash
git fetch --tags --dry-run
git tag -l "v*.*.*" --sort=-creatordate | head -n 15
git describe --tags --abbrev=0 <target-ref>
```
Record:
- The previous baseline tag (e.g., `v1.21.2`).
- The proposed next tag following observed repo conventions (e.g., `v1.21.3` for a patch/iterative build or hotfix; `v1.22.0` if starting a new minor cycle—confirm with the user rather than assuming SemVer).

### 3. Analyze Changes Since the Previous Release
Inspect the commit range and file diff from `<previous-tag>..<target-ref>`:
```bash
git log --oneline "<previous-tag>..<target-ref>"
git diff --stat "<previous-tag>..<target-ref>"
```
Group changed files by area:
- Backend (`server/`)
- Frontend (`frontend/`)
- Database (`database/`, `postgres/`)
- Gateway (`gateway/`)
- Monitoring (`monitoring/terraform/`)
- CI/CD & Maintenance (`.github/workflows/`, `maintenance/`)
- Tests & Docs (`test/MOHSTRTest/`, `README.md`, `AGENTS.md`, `.agents/`)

### 4. Identify Included PRs and Jira Tickets
- Extract merge commits / PR numbers from `git log --merges --oneline "<previous-tag>..<target-ref>"` (and `gh pr list --state merged` if `gh` is authenticated).
- Extract uppercase `DSS-<number>` keys from commit subjects and PR titles.
- Format Jira links as `[DSS-<number>](https://hous-hpb.atlassian.net/browse/DSS-<number>)` and PR links with full GitHub URLs when available. Never fabricate ticket keys.

### 5. Generate Release Notes
Draft both formats used by this repository (or the specific format requested):
1. **GitHub Release** (`Release <major>.<minor>.<patch>` on tag `v<major>.<minor>.<patch>`):
   - `## What's Changed` bullet list of included PRs/changes.
   - `**Full Changelog**: https://github.com/bcgov/House-Policy-STRDSS/compare/<previous-tag>...v<version>`
2. **Confluence Stakeholder Release Notes** (`R<n> Release Notes (<Month DD, YYYY>)`, when applicable):
   - Plain-language, outcome-focused highlights for CEU, LG, and Host stakeholders (using BC Gov / STRDSS terminology, no deprecated NATO names).
   - Operational impacts (e.g., maintenance window, migration notes) and support contact (`STRdata@gov.bc.ca`).

### 6. Identify Database Migrations and Configuration Changes
Inspect the diff for out-of-band release dependencies:
- **Database (`database/`)**: New sprint DDL/seeding scripts, `migrations/STR_DSS_Migration_*.sql`, `migrations/STR_DSS_Master.bat`, views/functions/triggers, `database/README.md`, `server/README.md`, `database/model/*.dbs`. Note that migrations must be executed manually as `strdss<env>` (never `postgres`) and wrapped in a single transaction.
- **Gateway (`gateway/`)**: Kong APS config changes requiring manual `gwa pg` publication per `gateway/README.md`.
- **Configuration & Secrets**: `appsettings*.json`, `frontend/docker-entrypoint.sh` runtime placeholders (`__SSO_HOST__`, `__ENV_NAME__`, etc.), Vault/ConfigMap env vars, or pod restart requirements.
- **Observability (`monitoring/terraform/`)**: Changes to OpenTelemetry/Prometheus metric names or Sysdig dashboards.

### 7. Identify Potentially Affected Components with GitNexus MCP
**When GitNexus MCP (`user-gitnexus`) is available**:
1. Check index freshness against `HEAD` (note if stale).
2. Use `detect_changes`, `context`, or `impact` on key modified symbols to identify cross-layer consumers and blast radius.
3. Validate findings against actual source code (`Grep` / `Read`), accounting for known coverage gaps:
   - C# DI interfaces (e.g., `IRentalListingRepository`) can miss constructor-injected consumers.
   - ASP.NET Core ↔ Angular HTTP routes are not mapped by `route_map`.
   - SQL views, functions, triggers, and raw SQL queries are not tracked.

**When GitNexus is unavailable or stale**:
- Fall back directly to `git log`, `git diff`, `Grep`, source file reads, and existing release documentation (`README.md`, `database/README.md`, `AGENTS.md`). Never block on GitNexus.

### 8. Highlight Breaking Changes and Dependency Risks
Explicitly call out:
- **API / DTO contracts**: Public endpoint/route changes, `[Facet]` DTO changes (`ApiDtoContractShould`), `[ApiAuthorize]` permission changes, or dual-scheme auth (`Keycloak` / `aps` `GW-JWT`) impacts.
- **Database & performance**: Schema/FK risks (`organization_id` integrity), heavy-column exposure (`AreaGeometry`, `SourceAttributesJson`), or `dss_rental_listing_summary` refresh needs.
- **Security & CSP**: Kestrel/API security headers, `nginx-security-headers.inc` nonce-based CSP, or secret/config exposure.
- **License holds**: Verify no paid-license majors were introduced (`PrimeNG >=22`, `@primeuix/themes >=3`, `PrimeIcons >=8`, `AutoMapper`, `MediatR`, `Hangfire Pro`, `FluentAssertions >=8`).
- **Package / runtime upgrades**: `.NET`, `Angular`, `Node`, or `PostgreSQL`/`PostGIS` version bumps.

### 9. Identify Relevant GitHub Actions Workflows
Map the release to the exact workflows in `.github/workflows/`:
| Workflow | Trigger | Role in Release |
|---|---|---|
| `deploy-dev.yml` | Push to `main` (respects `paths-ignore`) / `workflow_dispatch` | Runs backend unit/contract tests, frontend prod build + Vitest coverage, Docker builds (`:dev`), Trivy SARIF, updates GitOps `deploy/dev_values.yaml` (`develop`). |
| `sonarqube-scan.yml` | Push to `main` | Runs SonarCloud analysis. |
| `create-tag.yml` | `workflow_dispatch` (input: `<major>.<minor>.<patch>` without `v`) | Creates and pushes annotated tag `v<version>` from selected branch (`main` or hotfix branch). |
| `deploy-test.yml` | Push of `v*.*.*` tag | Builds/pushes `:<version>` images, updates GitOps `deploy/test_values.yaml` (`test`), runs ZAP full scan against Test. |
| `deploy-uat.yml` | `workflow_dispatch` on selected tag | Promotes existing `:<version>` images by updating GitOps `deploy/uat_values.yaml` (`uat`). |
| `deploy-prod.yml` | GitHub Release `published` | Updates GitOps `deploy/prod_values.yaml` (`prod`) and opens a `prod` → `main` sync PR in `bcgov-c/tenant-gitops-b0471a`. |
| `deploy-maintenance.yml` | Push to `main` (`maintenance/**`) / `workflow_dispatch` | Builds/pushes `maintenance:latest` image + Trivy SARIF. |
| `zap-scan.yml` / `zap-api-scan.yml` | `workflow_dispatch` | Optional manual DAST scans against Dev/Test/UAT. |

Always note the **workflow gap**: `deploy-test.yml`, `deploy-uat.yml`, and `deploy-prod.yml` do **not** re-run unit tests, and GitHub deployment environments (`dev`, `test`, `uat`, `prod`) have **no** GitHub Actions protection rules or required reviewers configured.

### 10. Generate a Pre-Release Checklist
Produce an actionable checklist tailored to the actual diff:
- [ ] All intended PRs merged to `main` (or hotfix branch cut from last deployed production tag) with required CODEOWNERS review.
- [ ] `deploy-dev.yml` green on `main` (backend unit/contract tests, frontend prod build + Vitest coverage, Trivy scan) — or local verification recorded for hotfix branches.
- [ ] Database migrations reviewed (`strdss<env>`, idempotency, transaction boundary, backup verified) — or `N/A`.
- [ ] Kong APS gateway (`gwa pg`) / Vault / ConfigMap updates coordinated — or `N/A`.
- [ ] `create-tag.yml` run with `<major>.<minor>.<patch>` (no `v` prefix) → `deploy-test.yml` and ZAP scan verified.
- [ ] Playwright E2E (`test/MOHSTRTest/`) and BA-led UAT validation completed on Test/UAT.
- [ ] Out-of-band BA/PO UAT sign-off and go/no-go approval obtained.
- [ ] Last known-good production tag recorded before Prod deployment.
- [ ] Hotfix only: hotfix branch merged back into `main` after release.

### 11. Include Testing, Approval, Deployment, and Rollback Considerations
- **Testing**: Distinguish between **verified** checks (with exact commands/workflow runs) and **pending/unexecuted** checks (e.g., `StrDss.Data.IntegrationTest`, Playwright E2E, ZAP, BA UAT). Never fabricate results.
- **Approvals**: Rely on `main` PR review (`.github/CODEOWNERS`, minimum 1 approval), repo permissions for tagging/releasing, and out-of-band BA/PO UAT sign-off and go/no-go approval.
- **Deployment sequence**: Ordered steps combining manual/out-of-band steps (DB migration as `strdss<env>`, Vault/ConfigMap, `gwa pg`, maintenance mode if needed) with GitHub Actions (`create-tag.yml` → `deploy-test.yml` → `deploy-uat.yml` → GitHub Release publish → `deploy-prod.yml`).
- **Rollback considerations**:
  - **Application**: No automated rollback workflow exists. Record the last known-good `<major>.<minor>.<patch>` tag; rollback requires updating `deploy/<env>_values.yaml` in `bcgov-c/tenant-gitops-b0471a` back to the previous known-good image tag (or re-deploying it) and coordinating maintenance mode / Hangfire job pause if needed.
  - **Database**: Forward-only SQL migrations with no automated down-migrations. If schema/data migrations are included, require a rehearsed rollback plan, backup/restore verification, and write-freeze/data-handling steps documented in Confluence before go/no-go.
  - **Communication**: Any executed production rollback must be recorded on Confluence under `Release Management`.

### 12. Present the Proposed Release Plan for Review
Present the structured release plan and explicitly ask for user review/approval before taking any side-effecting action (creating tags, triggering workflows, publishing releases, or updating Confluence/Jira).

## Outputs

Return a concise, structured markdown release plan containing:
1. **Release Overview**: Target version/tag, previous baseline tag, release type (standard vs. hotfix), target branch, and Confluence milestone (if applicable).
2. **Included Changes, PRs & Jira Tickets**: Grouped summary with markdown links.
3. **Draft Release Notes**: GitHub Release body (and Confluence stakeholder release notes when requested/applicable).
4. **Database, Gateway & Configuration Impacts**: Exact files/scripts and manual execution requirements (or `N/A`).
5. **Affected Components, Breaking Changes & Risks**: Validated via GitNexus (when available) and source inspection.
6. **Relevant GitHub Actions Workflows & Deployment Sequence**: Ordered steps noting the CI/environment-protection gaps.
7. **Testing, Approval & Rollback Considerations**: Honest verification status and realistic manual rollback steps.
8. **Pre-Release Checklist**: Ready-to-track markdown checklist.

## Examples

### Example 1: Standard Release from `main`
**Prompt**: "Prepare a release plan for `1.21.3` from `main`."
**Execution**:
1. Checks `git tag -l "v*.*.*" --sort=-creatordate` → finds `v1.21.2` as baseline.
2. Runs `git log --oneline v1.21.2..main` and `git diff --stat v1.21.2..main`.
3. Extracts merged PRs and `DSS-<number>` tickets, checks `database/`, `gateway/`, `appsettings*.json`, and `frontend/docker-entrypoint.sh`.
4. Uses GitNexus (or falls back to `Grep`/reads) to assess cross-layer impact and checks license holds/DTO contracts.
5. Outputs the release plan with GitHub Release notes (`Release 1.21.3`), `create-tag.yml` (`1.21.3`) → `deploy-test.yml` → `deploy-uat.yml` → GitHub Release (`deploy-prod.yml`) sequence, pre-release checklist, and manual GitOps rollback using `v1.21.2`.
6. Stops for approval without creating tags or triggering workflows.

### Example 2: Production Hotfix
**Prompt**: "We need a hotfix off `v1.21.2` for `DSS-1402`."
**Execution**:
1. Confirms `v1.21.2` as the last deployed production tag and `v1.21.3` as the candidate patch tag.
2. Analyzes `v1.21.2..<hotfix-branch>`, highlights that `deploy-dev.yml` does not run on hotfix branches (so local backend/frontend verification is required), and outlines `create-tag.yml` on the hotfix branch → Test → UAT → Prod → merge hotfix branch back into `main`.
3. Presents the plan and waits for approval.

## Validation Criteria

Before presenting the release plan, verify:
- [ ] No SemVer assumptions were made; tag and image conventions match `AGENTS.md` and `git tag` history.
- [ ] Every included PR, commit, Jira key, and file path is grounded in actual Git output.
- [ ] Database (`strdss<env>`), Kong (`gwa`), Vault/ConfigMap, and `docker-entrypoint.sh` impacts were checked.
- [ ] GitNexus findings (if used) were validated against source code, or fallback analysis was used cleanly without blocking.
- [ ] No test results or automated rollback capabilities were invented; workflow gaps (`deploy-test`/`uat`/`prod` skipping unit tests, no GitHub environment protection rules) are noted.
- [ ] No tags were created, no workflows were triggered, and no releases were published without explicit user approval.

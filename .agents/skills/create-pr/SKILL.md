---
name: create-pr
description: Analyze branch diffs, assess cross-layer impacts with GitNexus and source verification, and draft or publish a compliant House-Policy-STRDSS pull request using .github/pull_request_template.md, AGENTS.md, and CODEOWNERS. Use when creating, drafting, or preparing a GitHub pull request or PR description.
---

# Create Pull Request

Prepare and (after explicit user approval) publish a GitHub pull request that conforms to `AGENTS.md`, `.github/pull_request_template.md`, `.github/CODEOWNERS`, and `.github/workflows/`.

## Trigger Conditions

Use this skill when the user:
- Asks to create, open, draft, or prepare a pull request (PR).
- Asks to generate a PR title and description for the current branch or a specified source/target branch pair.

## Inputs

Accept zero or more of:
- **Source branch**: Defaults to the current checked-out branch (`git branch --show-current`).
- **Target (base) branch**: Defaults to `main` (or a specified parent feature branch for stacked PRs).
- **Optional Jira ticket key**: Uppercase `DSS-<number>` (e.g., `DSS-1384`). If omitted, infer from the source branch name or commit subjects when present.
- **Optional test results / notes**: Commands already executed, manual verification steps, screenshots, or deployment context provided by the user.
- **Optional mode**: Draft PR (`--draft`) vs. ready-for-review PR (default), or draft-only (generate title/body without pushing or creating on GitHub).

## Repository PR & CI Standards (`AGENTS.md`)

- **PR title**:
  - With Jira ticket: `DSS-<number> <Short description>` (uppercase `DSS-`, single space, concise).
  - Without Jira ticket: concise descriptive title without a key. Never fabricate a Jira key.
- **PR template**: Populate every section of `.github/pull_request_template.md` (`Summary`, `Jira`, `Type of change`, `Areas affected`, `Database changes`, `Test plan`, `Screenshots / recordings`, `Deployment notes`, `Checklist`). Remove all HTML template comments (`<!-- ... -->`) and write `N/A` for inapplicable sections.
- **CODEOWNERS & approvals**: `.github/CODEOWNERS` auto-requests `@saikrishnametpalli-nttdata`, `@pbolduc`, and `@ChrisHoban` on all paths (`*`). Merging to `main` requires at least **1 approving review** via merge commit (`delete_branch_on_merge: true`).
- **GitHub Actions reality**: No workflows in `.github/workflows/` trigger on `pull_request`. `deploy-dev.yml` (backend unit tests, frontend prod build + Vitest coverage, Docker builds, Trivy scans, ArgoCD GitOps `develop` deploy) and `sonarqube-scan.yml` run only on push to `main` (skipping `paths-ignore` such as `database/**`, `gateway/**`, `.github/**`, `postgres/**`). Local verification before opening a PR is therefore essential.
- **Safety**: Never run `git push` or `gh pr create` without explicit user approval. Never claim unexecuted tests passed.

## Workflow

Execute steps 1–12 in order. Do **not** push branches or create the PR until Step 12 approval is granted.

### 1. Identify Source and Target Branches
Run read-only Git checks:
```bash
git status --short --branch
git branch --show-current
git rev-parse --verify "<target-branch>"
```
Confirm:
- Source branch (warn if on `main`, detached HEAD, or if uncommitted/untracked changes exist).
- Target branch (default `main`; verify parent branch for stacked PRs or note hotfix merge-back target).
- Whether the source branch has an upstream remote branch and if local commits are unpushed (`git rev-list --left-right --count origin/<source>...HEAD` when remote exists).
- Whether an open PR already exists for the source branch (`gh pr list --head "<source-branch>" --state open`).

### 2. Analyze the Complete Diff
Inspect the full commit range and file diff against the target branch:
```bash
git log --oneline "<target-branch>..HEAD"
git diff --stat "<target-branch>...HEAD"
git diff "<target-branch>...HEAD"
```
Check for accidental or prohibited files (`.env*`, `docker.env`, `launchSettings.json`, `secrets.*.env`, `strdssdev.sql*`, production data) and flag them immediately if found.

### 3. Determine Purpose and Trace Cross-Layer Impact
Synthesize the primary goal and implementation details from the commits and diff.

**When GitNexus MCP (`user-gitnexus`) is available**:
1. Check index freshness (ensure the indexed commit matches `HEAD` or note staleness).
2. Use `detect_changes`, `context`, or `impact` on modified symbols to identify affected services, callers, and dependencies.
3. **Validate every GitNexus finding against actual source code** using file reads and `Grep`. Account for known repo coverage gaps:
   - `impact` on C# DI interfaces (e.g., `IRentalListingRepository`) can miss constructor-injected service consumers.
   - `route_map` does not map ASP.NET Core ↔ Angular HTTP routes.
   - SQL views, functions, triggers, and raw SQL queries are not tracked in the code graph.

**When GitNexus is unavailable or stale**:
- Fall back directly to `git diff`, `Grep` for callers/references/routes, and direct file reads. Never block on GitNexus.

### 4. Determine Jira References
- Use the user-provided `DSS-<number>` if given.
- Otherwise extract `DSS-<number>` from the source branch name or commit subjects (normalized to uppercase).
- Format Jira references as markdown links (`[DSS-1234](https://hous-hpb.atlassian.net/browse/DSS-1234)`) in `## Jira`.
- If no ticket applies, write `N/A` in `## Jira` and omit the key from the PR title.

### 5. Generate PR Title
Draft a concise title following `AGENTS.md`:
- With Jira key: `DSS-<number> <Short description>`
- Without Jira key: `<Short description>`

### 6. Assess Impacts, Breaking Changes, and Risks
Inspect the diff and validated callers for each impact category:
- **API**: Changed/added endpoints, routes, `[ApiAuthorize]` permissions, dual-scheme auth (`Keycloak` / `aps` `GW-JWT`), `[Facet]` DTO shapes (`ApiDtoContractShould`), `401`/`403`/`422` error contracts, or OpenAPI/APS exposure (`ApiTags.Aps`).
- **Database**: DDL, seeding, views/functions/triggers, `database/README.md`, `server/README.md`, `database/model/*.dbs`, `migrations/STR_DSS_Migration_*.sql`, `migrations/STR_DSS_Master.bat`, idempotency, `strdss<env>` execution, and whether DEV pre-application is needed.
- **Configuration & Gateway**: `appsettings*.json`, `frontend/docker-entrypoint.sh` runtime placeholders, Vault/ConfigMap env vars, `gateway/` Kong config (requires manual `gwa` CLI publication per `gateway/README.md`), or `.github/workflows/`.
- **Deployment & CI**: Note whether merging to `main` triggers `deploy-dev.yml` (or is skipped by `paths-ignore`), pod restarts, Hangfire job changes (`[Queue("default")]`, `[SkipSameJob]`, `[AutomaticRetry(Attempts = 0)]`), or hotfix/release sequencing.
- **Breaking changes & risks**: Backward-incompatible API/DTO changes, schema/FK risks, heavy-column query regressions (`AreaGeometry`, `SourceAttributesJson`), CSP/security-header impacts, paid-license holds, or missing companion files/tests.

### 7. Compile Executed Tests and Verification Results
Record **only** checks that were actually run in the current session or explicitly reported by the user, with exact commands and pass/fail outcomes:
- Backend unit/contract tests: `dotnet test ./server/server.sln --filter "Category!=Integration"`
- Backend integration tests: `StrDss.Data.IntegrationTest` (note if Docker/scrubbed init scripts were unavailable)
- Frontend build & tests: `npm run build -- --configuration production` and `npm test -- --no-watch` (in `frontend/`)
- Database / script checks: e.g., `database/utility/geometry-refresh/tests/test_crs_validation.sh`, idempotency/transaction review
- Manual checks: affected screens, endpoints, roles, or test data

Explicitly list any applicable checks that were **not** executed locally and why. Never check a box or claim a test passed unless verified.

### 8. Identify Required Reviewers
Read `.github/CODEOWNERS` (`* @saikrishnametpalli-nttdata @pbolduc @ChrisHoban`):
- Note that GitHub automatically requests review from CODEOWNERS on all paths and that `main` requires at least 1 approving review.
- Recommend additional domain reviewers only if explicitly supported by repo ownership or user input.

### 9. Populate PR Description from `.github/pull_request_template.md`
Read `.github/pull_request_template.md` and produce a complete markdown body matching its exact sections:
- `## Summary`: Concise overview of what changed, why, key implementation details, validated cross-layer impacts, and any breaking changes/risks.
- `## Jira`: Markdown link(s) to `DSS-<number>`, or `N/A`.
- `## Type of change`: Check (`- [x]`) applicable items.
- `## Areas affected`: Check (`- [x]`) applicable items; fill `Other:` if needed (e.g., `.agents/skills/`, `monitoring/`).
- `## Database changes`: Check applicable items or `- [x] N/A — no database changes`.
- `## Test plan`: Exact executed commands/results, any unexecuted checks with reason, and accurately checked boxes.
- `## Screenshots / recordings`: Include or request for UI changes; otherwise `N/A`.
- `## Deployment notes`: API/DB/gateway/Vault/ConfigMap/CI/hotfix notes, breaking changes, or `N/A`.
- `## Checklist`: Mark items accurately (`- [x]` only if true; leave unchecked or note `N/A` for Jira key on non-ticketed PRs).

Remove all `<!-- ... -->` template comments.

### 10. Validate the Draft PR
Verify against the Validation Checklist below before presenting to the user.

### 11. Present Proposed PR for Review
Display a clear pre-publication package containing:
- **Branches**: `<source-branch>` → `<target-branch>` (plus push status and whether uncommitted changes exist)
- **PR title**: `<title>`
- **Reviewers**: CODEOWNERS (`@saikrishnametpalli-nttdata`, `@pbolduc`, `@ChrisHoban`)
- **Impact & risk summary**: API, database, config, deployment, breaking changes, and GitNexus/source-validated affected callers
- **Full PR body**: Rendered markdown ready for GitHub
- **Proposed commands**:
  ```bash
  git push -u origin "<source-branch>"   # only if unpushed commits exist
  gh pr create --base "<target-branch>" --head "<source-branch>" --title "<title>" --body "<body-or-file>"
  ```

### 12. Request Approval and Publish
Explicitly ask the user to approve the PR title, description, target branch, and (if needed) pushing the branch and creating the PR via `gh pr create`.
- Wait for explicit confirmation. Do **not** push or publish without approval.
- After approval, execute the approved `git push` (if needed) and `gh pr create` commands (prefer `--body-file` with a temporary file or stdin `--body-file -` to avoid shell escaping issues), then return the created PR URL as a markdown link.

## Outputs

- **Pre-approval PR proposal**: Branch summary, PR title, reviewer list, impact/risk analysis, complete `.github/pull_request_template.md` markdown body, and exact `git push` / `gh pr create` commands.
- **Post-approval result**: Push confirmation (if run) and markdown link to the created GitHub pull request.

## Error Handling

| Condition | Action |
|---|---|
| Source branch is `main` or detached HEAD | Stop and warn the user; do not create a PR from `main` or detached HEAD. |
| No commits between target and source | Report that there is no diff to open a PR for and stop. |
| Uncommitted changes present | Warn the user that uncommitted files will not be included in the PR; do not auto-stage or commit. |
| Prohibited/sensitive files in diff | Flag as a blocker and advise removing them before pushing or opening a PR. |
| Open PR already exists for source branch | Report the existing PR link and ask whether to update it (`gh pr edit`) instead of creating a duplicate. |
| GitNexus unavailable or index stale | Note the fallback and rely on `git diff`, `Grep`, and direct source reads. |
| `gh` CLI missing or unauthenticated | Present the complete PR title and markdown body for manual publication and note the `gh auth login` requirement. |

## Examples

### Example 1: Ticketed Backend + Frontend Bug Fix
- **Branches**: `bug/DSS-1354` → `main`
- **PR title**: `DSS-1354 Gate aggregate listing BL error flags on LG business licence upload`
- **Key impacts**:
  - **API**: `RentalListingRepository` grouped listing query updated; no DTO contract or route changes.
  - **Database**: `N/A — no database changes`.
  - **Deployment**: Merging to `main` triggers `deploy-dev.yml`.
- **Reviewers**: `@saikrishnametpalli-nttdata`, `@pbolduc`, `@ChrisHoban` (`.github/CODEOWNERS`)
- **PR body**: Populated `.github/pull_request_template.md` with `[DSS-1354](https://hous-hpb.atlassian.net/browse/DSS-1354)`, exact `dotnet test ./server/server.sln --filter "Category!=Integration"` pass output, and note that `StrDss.Data.IntegrationTest` was not run locally (no Docker daemon).

### Example 2: Non-Ticketed Database & Gateway Change
- **Branches**: `chore/update-aps-gateway-routes` → `main`
- **PR title**: `Update APS gateway routes for jurisdiction endpoints`
- **Key impacts**:
  - **API / Gateway**: `gateway/` route config modified; requires manual Kong publication via `gwa pg` (`gateway/README.md`).
  - **Database**: `N/A — no database changes`.
  - **Deployment**: `gateway/**` is in `deploy-dev.yml` `paths-ignore`; merging to `main` will not trigger a Dev app redeploy.
- **PR body**: `## Jira` set to `N/A`, `## Deployment notes` documents manual `gwa pg` steps, and all template HTML comments removed.

## Validation Checklist

Verify before presenting or publishing:
- [ ] Source and target branches were verified and the complete `<target>...HEAD` diff was analyzed.
- [ ] Any GitNexus findings were validated against actual source code (or normal diff/`Grep`/file-read analysis was used if GitNexus was unavailable).
- [ ] PR title follows `AGENTS.md` (`DSS-<number> <Short description>` when ticketed; no fabricated Jira key).
- [ ] PR body uses `.github/pull_request_template.md` with all sections completed, inapplicable sections marked `N/A`, and all HTML comments removed.
- [ ] `## Test plan` lists only actually executed checks and honestly notes any checks not run locally.
- [ ] API, database, configuration, deployment impacts, breaking changes, and risks are explicitly addressed.
- [ ] Required reviewers from `.github/CODEOWNERS` are identified.
- [ ] No secrets, credentials, or environment-specific config are present in the diff.
- [ ] Full PR proposal was presented and explicit user approval was obtained before any `git push` or `gh pr create`.

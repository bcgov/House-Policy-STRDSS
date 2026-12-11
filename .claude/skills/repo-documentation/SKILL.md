---
name: repo-documentation
description: Create, update, and audit GitHub repository documentation (README files, local setup, build/test commands, configuration, API usage, repository structure, and implementation patterns) following House-Policy-STRDSS ownership and formatting standards in AGENTS.md. Use when writing or updating repository Markdown docs, auditing docs for drift after code changes, or deciding whether documentation belongs in GitHub or Confluence.
---

# Repository Documentation

Create, update, and audit code-adjacent Markdown documentation in `bcgov/House-Policy-STRDSS` following the documentation ownership, formatting, and verification standards in `AGENTS.md`.

## Trigger Conditions

Use this skill when the user:
- Asks to create or update a `README.md` or standalone technical guide in the repository.
- Asks to document local development setup, build/test commands, environment variables, application configuration, API usage, repository structure, or implementation patterns.
- Asks to identify or fix outdated repository documentation after code, config, schema, or workflow changes.
- Asks whether a piece of documentation belongs in GitHub or Confluence (`DSS` space).

## Inputs

Accept one or more of:
- **Documentation request or topic**: Target file(s), component/directory (e.g., `server/`, `frontend/`, `database/`, `gateway/`), or feature area to document or audit.
- **Optional change context**: Recent branch diff, PR, Jira ticket (`DSS-<number>`), or specific code/config files that changed.
- **Optional Confluence reference**: Page title or URL in `https://hous-hpb.atlassian.net/wiki/spaces/DSS` to link rather than duplicate.

## Responsibilities

- Create and update `README.md` files and component-level runbooks.
- Document local development setup and prerequisites.
- Document build, lint, and test commands.
- Document application configuration, environment variables, and runtime placeholders.
- Generate API usage documentation grounded in actual controllers, routes, auth schemes, and DTOs.
- Document repository structure and directory responsibilities.
- Describe implementation patterns (e.g., DI conventions, layering, interceptors, data access).
- Identify outdated repository documentation after code, dependency, or workflow changes.

## Ownership & Formatting Standards (`AGENTS.md`)

### GitHub vs. Confluence Ownership
- **GitHub (repository) owns**:
  - Developer setup, build/test instructions, environment variables, and component-level runbooks (`README.md` at repo root and in `server/`, `frontend/`, `database/`, `database/utility/geometry-refresh/`, `server/StrDss.Data.IntegrationTest/`, `gateway/`, `postgres/`, `test/MOHSTRTest/`, `backup-container/`).
  - Database schema models (`database/model/*.dbs`), sprint DDL/migration summaries (`database/README.md`), and SQL/utility scripts.
  - CI/CD, release tag, and hotfix procedures (root `README.md`), PR templates (`.github/pull_request_template.md`), AI instructions (`AGENTS.md`, `.agents/skills/`), and OpenAPI/Scalar API contracts.
- **Confluence (`DSS` space: `https://hous-hpb.atlassian.net/wiki/spaces/DSS`) owns**:
  - High-level system architecture (`STR DSS System Architecture`), published data model diagrams/reports (`STR DSS Data model`), processing/integration design specs, observability references (`STR DSS OpenTelemetry metrics`, `STR DSS Sysdig dashboards and alerts`), performance analyses, security audits, and tech debt/license-hold tracking (`Tech Debt Analysis`).
  - Release Management (`R<n> Release Scope`, cutover/migration plans, `R<n> Release Notes`, rollback records) and project governance/UAT docs.

### Formatting, Style & Hard Constraints
- **File naming**: Use `README.md` for directory-level documentation and descriptive filenames for standalone guides.
- **Markdown**: Use fenced code blocks with language identifiers (`bash`, `json`, `csharp`, `sql`, etc.), Markdown tables for configuration/command matrices, relative links for intra-repo references, and full URLs for Confluence and Jira (`https://hous-hpb.atlassian.net/browse/DSS-<number>`).
- **Writing style**: Clear, concise, active-voice prose; imperative steps for procedures and runbooks; grounded in exact repository paths, configuration keys, commands, and operational safeguards (e.g., dry-run defaults vs. `--apply`, `strdss<env>` vs. `postgres`).
- **Terminology**: Use `STR`, `STRDSS` / `STR DSS`, `CEU`, `LG`, `Host`, `STRA`, `APS`, `CHES`, `IDIR`, `BCeID`. Do not use deprecated NATO release names (`Bravo`, `Charlie`, etc.).
- **Strict accuracy**: **Never invent application features, endpoints, CLI flags, or configuration values.** Code on `main` (or the active branch being documented) is authoritative over stale docs.
- **No duplication**: **Do not duplicate large Confluence documents in the repository.** Summarize operational context briefly and link to the Confluence page.
- **No automatic commits**: **Do not run `git commit` or `git push` automatically.** Present proposed changes for user review.

## Workflow

Execute steps 1–9 in order.

### 1. Identify the Documentation Request
Clarify what is being requested:
- New documentation, update to an existing file, or drift audit after code changes.
- Target audience (developers/operators in GitHub) and affected repository paths.

### 2. Determine Whether GitHub Is the Correct Destination
Check ownership against `AGENTS.md`:
- If the content is developer setup, build/test commands, config/env matrices, API usage, repository structure, or component runbooks → **GitHub** is the right destination.
- If the content is stakeholder release notes, high-level architecture narrative/diagrams, design specs, UAT/governance, or release cutover plans → **Confluence (`DSS` space)** owns it. Inform the user, avoid duplicating it in GitHub, and offer to add a brief cross-link in the relevant `README.md` instead.

### 3. Inspect Existing Documentation and Relevant Source Code
Read the target `README.md` (and neighboring docs) alongside the authoritative source files:
- Runtime/package versions: `server/global.json`, `server/Directory.Packages.props`, `frontend/package.json`, `frontend/angular.json`.
- Configuration & env vars: `appsettings*.json`, `ConnectionStringProvider`, `frontend/docker-entrypoint.sh`, `docker-compose*.yml`, `.github/workflows/`.
- API usage: `*Controller.cs`, `[ApiAuthorize]`, `[ApiVersion]`, `ApiTags.Aps`, `[Facet]` DTOs, `ExceptionMiddleware`.
- Database/scripts: `database/README.md`, sprint scripts, `database/utility/`.

### 4. Use GitNexus MCP for Architecture and Execution-Flow Discovery When Useful
When documenting cross-layer flows, repository structure, or implementation patterns and `user-gitnexus` is available:
1. Check index freshness against `HEAD`.
2. Use `context`, `query`, `impact`, or `detect_changes` to trace execution paths and component boundaries.
3. **Always validate GitNexus findings against actual source files** (known gaps: C# DI interfaces, ASP.NET Core ↔ Angular HTTP route mapping, and raw SQL/views/functions).

**If GitNexus is unavailable or stale**: Use `Grep`, `Glob`, and direct file reads immediately. Never block on GitNexus.

### 5. Verify Technical Explanations Against the Implementation
Cross-check every statement before writing:
- Every file path, directory name, and relative link exists.
- Every command matches actual `package.json` scripts, `.sln`/`.csproj` paths, or `.github/workflows/` invocations.
- Every config key, environment variable, default value, and HTTP status/route exists in source code.
- Flag any drift found in existing docs rather than copying outdated claims.

### 6. Generate or Update Markdown Documentation
Draft or edit the Markdown file(s):
- Keep edits focused and minimal; avoid unrelated rewrites.
- Use tables for env vars, config keys, and command matrices; fenced code blocks with language tags for commands and snippets.
- Never include secrets, tokens, passwords, or production data in examples—use clear placeholders (e.g., `<your-value>`, `strdss<env>`).

### 7. Preserve Existing Documentation Conventions
Match the target file's existing heading hierarchy, table layout, link style, and section order unless fixing broken or outdated structure.

### 8. Link to Confluence When That Platform Owns Detailed Technical Documentation
Where deeper architecture, design specs, observability dashboards, or release procedures live in Confluence:
- Keep step-by-step commands, CLI flags, and config-key tables in GitHub.
- Add a concise full-URL Markdown link to the authoritative Confluence page (e.g., `[STR DSS System Architecture](https://hous-hpb.atlassian.net/wiki/spaces/DSS)`), without copying large Confluence sections into the repo.

### 9. Present Proposed Changes for Review
Summarize the changes clearly for the user:
- Files created or modified (with brief rationale).
- Verified source files used as ground truth.
- Any outdated documentation or drift identified (and whether it was fixed or flagged).
- Any Confluence-owned content intentionally linked rather than duplicated.
- Confirm that no Git commit was created.

## Outputs

- **Updated or newly created Markdown file(s)** in the repository (e.g., `README.md`, `server/README.md`, `frontend/README.md`, or a scoped guide).
- **Review summary** listing:
  - Changed files and key updates.
  - Verification results (paths, commands, config keys checked against source).
  - Drift findings or Confluence cross-links added.
  - Confirmation that no commit was made.

## Validation Checks

Run before presenting proposed changes:
- [ ] Destination confirmed as GitHub per `AGENTS.md` ownership rules (no large Confluence documents duplicated).
- [ ] Every documented file path, command, config key, env var, and API route verified against current source code—nothing invented.
- [ ] Version numbers cross-checked against `server/global.json`, `frontend/package.json`, `server/Directory.Packages.props`, and `.github/workflows/`.
- [ ] Relative intra-repo links resolve to real files; Confluence and Jira links use full URLs.
- [ ] Fenced code blocks include language identifiers; configuration/command matrices use Markdown tables.
- [ ] BC Gov / STRDSS terminology is consistent; no deprecated NATO release names.
- [ ] No secrets, credentials, or production data in examples.
- [ ] No `git commit` or `git push` executed automatically.

## Examples

### Example 1: Updating `frontend/README.md` After a Toolchain Upgrade
- **Request**: "Update `frontend/README.md` to reflect the current Angular/Node setup and test commands."
- **Actions**:
  1. Confirm GitHub ownership (`frontend/README.md` owns frontend setup and build/test commands).
  2. Read `frontend/README.md`, `frontend/package.json`, `frontend/angular.json`, and `frontend/docker-entrypoint.sh`.
  3. Update Node/Angular/Vitest versions, `npm run build -- --configuration production`, and `npm test -- --no-watch` commands; preserve existing sections and runtime placeholder table.
  4. Present diff summary and verification checklist without committing.

### Example 2: Auditing Docs for Drift After Adding an API Endpoint
- **Request**: "Check if any repo docs are outdated after adding the new endpoint in `RentalListingsController`."
- **Actions**:
  1. Inspect `git diff` and `RentalListingsController.cs` (route, `[ApiVersion]`, `[ApiAuthorize]`, `[Facet]` DTO, `ApiTags.Aps`).
  2. Optionally use GitNexus `context`/`impact` (or `Grep` fallback) to check related service/gateway references.
  3. Check `server/README.md`, `gateway/README.md`, and root `README.md` for stale endpoint lists or missing Kong `gwa` notes.
  4. Update affected repo docs (or report no drift) and link to Confluence if high-level architecture/design specs also need a follow-up update.

### Example 3: Redirecting Confluence-Owned Documentation
- **Request**: "Add the R18 stakeholder release notes and cutover plan to the repo README."
- **Actions**:
  1. Identify that `R<n> Release Notes` and cutover plans are owned by Confluence (`DSS` space → `Release Management`).
  2. Explain the ownership boundary from `AGENTS.md`, avoid duplicating the document in GitHub, and offer to add a link from the relevant `README.md` once the Confluence page exists.

## Error Handling

| Condition | Action |
|---|---|
| Request belongs in Confluence, not GitHub | Explain `AGENTS.md` ownership split, do not duplicate the document in GitHub, and offer a concise cross-link if appropriate. |
| GitNexus MCP is unavailable or index is stale | Fall back to `Grep`, `Glob`, and direct file reads; note that source inspection was used directly. |
| Config key, feature, or default value cannot be verified in code | Do not invent it. Flag the gap explicitly and ask the user to confirm or point to the authoritative source. |
| Existing doc contradicts current code | Treat code as authoritative, update the doc (or flag the discrepancy in the review summary), and cite the verified source file. |

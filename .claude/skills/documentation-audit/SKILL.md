---
name: documentation-audit
description: Audit and identify documentation gaps, drift, duplication, and conflicts across current implementation, GitHub repository documentation, and Confluence (DSS space) for House-Policy-STRDSS. Use when auditing docs for a feature, module, PR, release, or the full project, or checking whether documentation matches the current codebase.
---

# Documentation Audit

Identify documentation gaps, outdated content, duplication, and conflicts across the current `bcgov/House-Policy-STRDSS` implementation, GitHub repository documentation, and Confluence (`DSS` space: `https://hous-hpb.atlassian.net/wiki/spaces/DSS`), grounded in `AGENTS.md`.

This skill is **read-only and diagnostic**. It produces a structured audit report with prioritized recommendations and hands off execution to:
- `.agents/skills/repo-documentation/SKILL.md` for creating or updating GitHub repository documentation.
- `.agents/skills/confluence-documentation/SKILL.md` for creating or updating Confluence (`DSS` space) pages.

## Trigger Conditions

Use this skill when the user asks to:
- Audit documentation for gaps, drift, duplication, or contradictions against the current codebase.
- Check whether GitHub `README.md` files and/or Confluence (`DSS` space) pages are up to date for a feature, module, PR, release, or the full project.
- Verify documentation coverage before or after a release, platform upgrade, schema change, or architecture change.
- Determine which documentation platform (GitHub vs. Confluence) should own and update specific documentation findings.

## Inputs

Accept one or more of:
- **Audit scope**:
  - `feature` (e.g., rental listing summary refresh, APS `GW-JWT` auth, geometry refresh)
  - `module` (e.g., `server/`, `frontend/`, `database/`, `gateway/`, `test/MOHSTRTest/`)
  - `PR` (branch diff, PR number, or commit range)
  - `release` (tag range such as `v1.20.10..v1.21.2` or release milestone `R<n>`)
  - `full project` (cross-repo and Confluence baseline audit)
- **Optional focus**: Specific files, `README.md` paths, Confluence page titles/URLs, or Jira ticket keys (`DSS-<number>`).
- **Optional depth**: Quick drift check vs. comprehensive cross-platform audit.

## Standards, Boundaries & Hard Constraints (`AGENTS.md`)

- **Code is authoritative**: Treat `main` (or the audited branch/tag) as the source of truth over stale documentation.
- **Ownership boundaries**: Classify each finding's authoritative platform using `AGENTS.md` → **Documentation Standards** (GitHub owns code-adjacent setup, commands, env vars, component `README.md`s, `database/model/*.dbs`, sprint SQL summaries, and CI/hotfix procedures; Confluence `DSS` space owns high-level architecture, published data models, design specs, observability references, release management, and governance).
- **No automatic edits**: **Do not create, update, commit, or publish any GitHub or Confluence documentation automatically.** Only produce the audit report and recommend next steps via `repo-documentation` or `confluence-documentation`.
- **Confluence unavailability rule**: **If Confluence cannot be queried (no integration, unauthenticated, or access denied), mark all Confluence-dependent items as `Not Reviewed`—never declare them outdated or missing.**
- **Provider independence**: Discover Confluence integrations at runtime (e.g., searching dynamic tools for `confluence`) rather than hardcoding a specific MCP server or tool name.
- **No fabrication**: Never invent file paths, symbols, commands, Confluence page titles/IDs/URLs, or Jira tickets.

## Workflow

Execute steps 1–10 in order.

### 1. Identify the Scope of the Audit
Determine the audit boundary (`feature`, `module`, `PR`, `release`, or `full project`), the git reference being audited (`HEAD`, branch diff, or tag range), and which documentation surfaces are in scope (GitHub, Confluence, or both).

### 2. Analyze the Relevant Implementation
Inspect the authoritative source files for the scoped area:
- **Backend (`server/`)**: `global.json`, `Directory.Packages.props`, `*Controller.cs`, `[ApiAuthorize]`, `[ApiVersion]`, `ApiTags.Aps`, `[Facet]` DTOs, `*Service.cs`, `*Repository.cs`, `HangfireJobs`, `appsettings*.json`, `ConnectionStringProvider`.
- **Frontend (`frontend/`)**: `package.json`, `angular.json`, `app.routes.ts`, `app.config.ts`, `docker-entrypoint.sh`, `nginx-security-headers.inc`.
- **Database (`database/`)**: sprint DDL/seeding/migration scripts, `database/model/*.dbs`, `database/utility/`.
- **Infra, Gateway & Testing**: `.github/workflows/`, `gateway/`, `monitoring/terraform/`, `test/MOHSTRTest/`.

### 3. Use GitNexus MCP to Identify Affected Components and Dependencies When Available
When `user-gitnexus` is available:
1. Check index freshness against `HEAD`.
2. Use `detect_changes` (for PR/branch scope), `impact`, `context`, or `query` to map affected components, cross-layer dependencies, and blast radius.
3. **Always validate GitNexus findings against actual source files** (known gaps: C# DI interfaces, ASP.NET Core ↔ Angular HTTP route mapping, and raw SQL/views/functions).

**If GitNexus is unavailable or stale**: Fall back immediately to `Grep`, `Glob`, `git diff`, and direct file reads. Note this in the report.

### 4. Inspect Relevant README and Repository Documentation
Read all repository docs relevant to the scope:
- Root `README.md`, `AGENTS.md`, `.github/pull_request_template.md`.
- Component `README.md` files (`server/`, `frontend/`, `database/`, `database/utility/geometry-refresh/`, `server/StrDss.Data.IntegrationTest/`, `gateway/`, `postgres/`, `test/MOHSTRTest/`, `backup-container/`).
- Any standalone guides or inline docs referenced by those READMEs.

### 5. Retrieve Related Confluence Documentation Through an Authorized Integration When Available
Discover whether an authorized Confluence integration is available at runtime:
1. Inspect available dynamic tools for Confluence search/read capabilities.
2. If available and authorized, search the `DSS` space (`https://hous-hpb.atlassian.net/wiki/spaces/DSS`) for pages related to the audit scope (e.g., `STR DSS System Architecture`, `STR DSS Data model`, design specs, observability references, `Tech Debt Analysis`, `R<n>` release pages).
3. Read relevant pages and note their titles, URLs/IDs, and last-updated dates.

**If Confluence is unavailable or unauthorized**: Do not block and do not guess page contents. Record Confluence as unavailable in the audit report and mark every Confluence-related check as **`Not Reviewed`**.

### 6. Compare Documented Behavior with Verified Implementation
Cross-check documented claims against source code:
- Runtime, framework, and package versions (`global.json`, `Directory.Packages.props`, `package.json`).
- Build, test, and deployment commands and workflow triggers (`.github/workflows/`).
- Environment variables, config keys, defaults, and runtime placeholders (`docker-entrypoint.sh`, `appsettings*.json`).
- API routes, auth schemes (`Keycloak` / `aps` `GW-JWT`), DTOs, and Kong gateway config.
- Database schema, sprint migration steps, and utility scripts.
- Cross-platform links (GitHub ↔ Confluence ↔ Jira) and single-source-of-truth adherence.

### 7. Identify Missing, Outdated, Duplicate, or Conflicting Documentation
Classify each verified issue into one of four finding types:
- **Missing**: Implemented behavior, config, command, or operational step has no documentation where expected.
- **Outdated**: Documentation reflects older versions, removed paths, changed commands, or superseded behavior.
- **Duplicate**: Full procedures or large sections are copied across GitHub and Confluence instead of maintaining a single source of truth with cross-links.
- **Conflicting**: Two documents (or two sections of the same document) contradict each other or contradict `main`.

### 8. Determine the Authoritative Documentation Platform for Each Issue
Map every finding to its authoritative platform per `AGENTS.md`:
- **GitHub** → recommend executing updates via `.agents/skills/repo-documentation/SKILL.md`.
- **Confluence (`DSS` space)** → recommend executing updates via `.agents/skills/confluence-documentation/SKILL.md`.
- **Both (with single-source-of-truth split)** → specify which platform owns the canonical detail and which should hold only a brief summary + cross-link.

### 9. Recommend Targeted Documentation Updates
For each finding, provide a concise, actionable recommendation naming the exact target file or Confluence page, what should be added/updated/removed/linked, and which skill should perform the update if the user approves.

### 10. Produce a Structured Audit Report
Present the report using the format in **Outputs** below, without modifying any files or Confluence pages.

## Priority Rubric

| Priority | Criteria |
|---|---|
| **High** | Actively misleading or risky: wrong operational/migration/deployment command, incorrect auth/security/config instructions, missing critical setup or Kong/DB release step, or contradiction that causes developer/operator failure. |
| **Medium** | Notable drift or gap: outdated runtime/framework versions, missing documentation for a new module/endpoint/env var, broken internal links, or substantial GitHub/Confluence duplication violating single-source-of-truth. |
| **Low** | Minor polish: outdated examples, minor wording/terminology drift (e.g., deprecated NATO release names), or nice-to-have cross-links. |

## Outputs

Produce a single structured audit report with these sections:

```markdown
# Documentation Audit Report: <Scope>

## Audit Metadata
- **Scope**: <feature | module | PR | release | full project> — <target>
- **Git Reference**: <branch / commit / tag range>
- **Sources Inspected**:
  - Code: <paths / diff summary>
  - GitNexus MCP: <Used (fresh at <sha>) | Unavailable / Stale (used Grep/Glob/Read)>
  - GitHub Docs: <list of files inspected>
  - Confluence (`DSS` space): <Reviewed (<page count> pages) | Unavailable — Confluence items marked Not Reviewed>
- **Write Actions Taken**: None (read-only audit)

## Summary
- **High**: <count> | **Medium**: <count> | **Low**: <count> | **Not Reviewed**: <count>
- <2–3 sentence executive overview of overall documentation health>

## Findings

### Finding 1: <Short descriptive title>
- **Type**: <Missing | Outdated | Duplicate | Conflicting>
- **Affected Component**: <repo path / service / module>
- **Documentation Location**: <exact repo file path + section/lines, or Confluence page title + URL>
- **Authoritative Platform**: <GitHub (`repo-documentation`) | Confluence (`confluence-documentation`) | Both (specify split)>
- **Observed Inconsistency or Gap**: <clear statement of what is wrong or missing>
- **Supporting Evidence**: <exact source file paths, lines, config keys, or commands verified>
- **Recommended Update**: <specific, targeted change to make>
- **Priority**: <High | Medium | Low>

## Not Reviewed (Confluence / External Dependencies)
- <List any Confluence pages, diagrams, or external docs that could not be inspected, with reason. State "None" if everything in scope was reviewed.>

## Recommended Next Steps
- **GitHub updates**: Run `repo-documentation` for <list of findings/files>.
- **Confluence updates**: Run `confluence-documentation` for <list of findings/pages>.
```

## Validation Criteria

Verify before presenting the audit report:
- [ ] Audit scope (`feature`, `module`, `PR`, `release`, or `full project`) and git reference are clearly stated.
- [ ] Every finding cites concrete, verified evidence from actual source files—no assumptions or invented paths/URLs.
- [ ] Every finding includes all six required fields: **Affected Component**, **Documentation Location**, **Observed Inconsistency or Gap**, **Supporting Evidence**, **Recommended Update**, and **Priority**.
- [ ] Each finding identifies its authoritative platform per `AGENTS.md` and points to `repo-documentation` or `confluence-documentation` without duplicating their authoring workflows.
- [ ] If Confluence was unavailable or unauthorized, all Confluence-dependent items are marked **`Not Reviewed`** rather than declared outdated or missing.
- [ ] GitNexus availability/freshness is noted, and any GitNexus findings were validated against source files.
- [ ] Zero files were created, edited, committed, or published to GitHub or Confluence.

## Examples

### Example 1: Module Audit (`frontend/`) When Confluence Is Unavailable
- **Request**: "Audit documentation for the `frontend/` module."
- **Actions**:
  1. Scope = `module` (`frontend/`).
  2. Inspect `frontend/package.json`, `frontend/angular.json`, `frontend/docker-entrypoint.sh`, and `frontend/nginx-security-headers.inc`.
  3. Inspect `frontend/README.md` and root `README.md`.
  4. Check for Confluence tools at runtime; none available → mark `STR DSS System Architecture` (frontend stack section) as `Not Reviewed`.
  5. Report any version, script, or placeholder drift in `frontend/README.md` with exact evidence, assign `GitHub (repo-documentation)`, and make no file edits.

### Example 2: PR Audit (New APS Endpoint + Kong Config)
- **Request**: "Run a documentation audit on my current PR branch."
- **Actions**:
  1. Scope = `PR` (`git diff main...HEAD`).
  2. Use GitNexus `detect_changes` (or `Grep` fallback) and read changed controller/DTO/`gateway/` files.
  3. Inspect `server/README.md`, `gateway/README.md`, and Confluence API/integration pages (if available).
  4. Flag missing `gateway/README.md` or Kong `gwa` deployment notes (`High`, GitHub) and any stale Confluence API spec (`Medium`, Confluence, or `Not Reviewed` if Confluence is unavailable).
  5. Output the structured audit report without editing any docs.

### Example 3: Release Audit (`v1.20.10..v1.21.2`)
- **Request**: "Audit all documentation gaps between `v1.20.10` and `v1.21.2`."
- **Actions**:
  1. Scope = `release` (`git log`/`git diff v1.20.10..v1.21.2`).
  2. Identify platform upgrades, new env vars, DB sprint scripts, and workflow changes.
  3. Compare against root `README.md`, `server/README.md`, `frontend/README.md`, `database/README.md`, and Confluence `DSS` pages (`STR DSS System Architecture`, `Tech Debt Analysis`, `R<n>` release docs) if accessible.
  4. Group findings by priority (`High`/`Medium`/`Low`), identify duplicate or conflicting instructions across GitHub and Confluence, and hand off recommended updates to `repo-documentation` and `confluence-documentation`.

## Failure Handling

| Condition | Action |
|---|---|
| Confluence integration is unavailable or unauthorized | Do not block or mark Confluence pages as outdated. Record Confluence as unavailable and list affected pages/topics under **Not Reviewed**. |
| GitNexus MCP is unavailable or index is stale | Fall back to `Grep`, `Glob`, `git diff`, and direct file reads; note this in **Audit Metadata**. |
| Scope is ambiguous (e.g., "audit the docs") | Default to a targeted summary or ask the user to confirm scope (`feature`, `module`, `PR`, `release`, or `full project`). |
| Implementation itself is ambiguous or lacks a clear owner | Cite the exact source files, flag the ambiguity honestly in the finding, and do not fabricate expected behavior. |
| User asks to apply fixes during the audit | Finish the read-only audit report first, then offer to invoke `repo-documentation` and/or `confluence-documentation` once the user confirms which updates to make. |

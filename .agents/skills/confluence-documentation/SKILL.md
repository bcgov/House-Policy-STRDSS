---
name: confluence-documentation
description: Draft, structure, and update technical and project documentation in Confluence (DSS space) for House-Policy-STRDSS, including architecture and technical designs, API/integration docs, database schemas and data flows, technical decisions, runbooks, troubleshooting guides, onboarding docs, and existing page updates. Use when creating or updating Confluence pages, documenting system architecture or design specs, or deciding whether documentation belongs in Confluence or GitHub.
---

# Confluence Documentation

Create, structure, and update technical and project documentation in Confluence (`DSS` space: `https://hous-hpb.atlassian.net/wiki/spaces/DSS`) for `bcgov/House-Policy-STRDSS`, following the documentation ownership, naming, terminology, and safety standards in `AGENTS.md`.

## Trigger Conditions

Use this skill when the user asks to:
- Create or update a Confluence page in the `DSS` space.
- Document high-level architecture designs or low-level technical designs.
- Write API and integration documentation, database schemas and data flows, or technical decisions and implementation notes.
- Create or update deployment/operational runbooks, troubleshooting guides, or technical onboarding documentation.
- Decide whether a piece of documentation belongs in Confluence (`DSS` space) or the GitHub repository.

## Inputs

Accept one or more of:
- **Documentation request or topic**: Subject, audience, and type of documentation (architecture, technical design, API/integration, database/data flow, decision record, runbook, troubleshooting, onboarding, or page update).
- **Optional target page**: Existing Confluence page title, URL, or page ID (if updating), or parent page/section in `DSS` space.
- **Optional code or ticket context**: Relevant repository paths, branch diff, PR, or Jira ticket key (`DSS-<number>`).

## Supported Documentation

- High-level architecture designs (e.g., `STR DSS System Architecture`).
- Low-level technical designs (e.g., upload processing, geocoder transformation, listing status, export formats).
- API and integration documentation (e.g., Keycloak SSO, BC Gov APS / Kong `GW-JWT`, CHES email, Refit/SOAP clients).
- Database schemas and data flows (e.g., `STR DSS Data model`, PostGIS spatial flows, summary refresh pipelines).
- Technical decisions and implementation notes (e.g., `Tech Debt Analysis`, license-hold tracking, design rationale).
- Deployment and operational runbooks (e.g., cutover/migration plans, observability references, rollback plans).
- Troubleshooting guides.
- Technical onboarding documentation.
- Existing Confluence page updates.

## Ownership, Standards & Hard Constraints (`AGENTS.md`)

### Confluence vs. GitHub Ownership
- **Confluence (`DSS` space) owns**:
  - Technical documentation: high-level system architecture, published data model diagrams/reports, processing/integration design specs, observability references (`STR DSS OpenTelemetry metrics`, `STR DSS Sysdig dashboards and alerts`), performance analyses, security audits, and tech debt/license-hold tracking.
  - Release Management: `R<n> Release Scope (...)`, release/cutover plans, `R<n> Release Notes (...)`, and rollback records.
  - Project & governance: environment URLs, `Terms and Abbreviations`, UAT tracking, decisions/risks, and meeting notes.
- **GitHub (repository) owns**:
  - Developer setup, build/test commands, environment variable tables, CLI flags, component-level `README.md` runbooks, `database/model/*.dbs`, sprint SQL scripts, and CI/CD/hotfix procedures.
- **Single source of truth**: Summarize operational context and constraints in Confluence, then link directly to authoritative `main` GitHub paths (`.../blob/main/...`) rather than duplicating full repository READMEs.

### Naming, Terminology & Safety Rules
- **Naming**: Prefix technical reference pages with `STR DSS` where established; prefix release pages with `R<n>` and date/month in parentheses. Include `Last Updated: <DD Month YYYY>` or `Status: Draft for team review` on living/cutover pages when applicable.
- **Terminology**: Use `STR`, `STRDSS` / `STR DSS` (`STR Data Portal` in external stakeholder comms), `CEU`, `LG`, `Host`, `STRA`, `APS`, `CHES`, `IDIR`, `BCeID`. Never use deprecated NATO release names (`Bravo`, `Charlie`, etc.).
- **Strict accuracy**: **Never invent existing Confluence pages, URLs, page IDs, or technical details.** Verify all code, schema, config, and endpoint details against the repository.
- **Approval gate**: **Do not publish, overwrite, or delete Confluence pages without explicit user approval.** Always present proposed changes for review first.
- **Provider independence**: **Do not hardcode a specific Confluence MCP server or tool name.** Discover available Confluence integrations at runtime (for example, by inspecting available dynamic tools with a `confluence` search pattern) and check authentication/availability before calling them.

## Workflow

Execute steps 1–12 in order.

### 1. Identify the Requested Documentation
Clarify the documentation type, scope, target audience (technical team vs. operations vs. stakeholders), and whether the user expects a new page or an update to an existing page.

### 2. Confirm That Confluence Is the Appropriate Destination
Check ownership against `AGENTS.md`:
- If the content is architecture/technical design, integration spec, data flow, technical decision, operational/cutover runbook, troubleshooting guide, onboarding overview, or release/governance documentation → **Confluence** is appropriate.
- If the content is strictly local developer setup, CLI flag matrices, build/test commands, or component `README.md` details → **GitHub** owns it. Explain the boundary, recommend keeping step-by-step commands in GitHub, and offer a concise Confluence summary with a link to the repo file instead.

### 3. Search Related Existing Pages Through an Authorized Confluence Integration (When Available)
Discover whether an authorized Confluence integration is available at runtime:
1. Check available dynamic tools for Confluence search/read capabilities (provider-agnostic).
2. If available and authorized, search the `DSS` space for related pages, parent hierarchy, and existing templates.
3. Read relevant existing pages to capture current structure, page IDs, and URLs.

**If no Confluence integration is available or authorized**: Do not block. Note that Confluence could not be queried and proceed to produce a structured manual-publication draft.

### 4. Inspect the Relevant Repository Code
Verify all technical claims directly against authoritative repository files:
- **Backend (`server/`)**: `*Controller.cs`, `*Service.cs`, `*Repository.cs`, `DssDbContext*`, `HangfireJobs`, `appsettings*.json`, `ConnectionStringProvider`, `server/global.json`, `server/Directory.Packages.props`.
- **Frontend (`frontend/`)**: `app.routes.ts`, `app.config.ts`, `docker-entrypoint.sh`, `nginx-security-headers.inc`, `package.json`.
- **Database (`database/`)**: `database/README.md`, sprint DDL/migration scripts, `database/model/*.dbs`, `database/utility/`.
- **Infrastructure & CI**: `.github/workflows/`, `gateway/`, `monitoring/terraform/`.

### 5. Use GitNexus MCP When Helpful
When documenting cross-layer architecture, dependencies, or execution paths and GitNexus MCP is available:
1. Verify index freshness against `HEAD`.
2. Use `context`, `query`, `impact`, or `trace` to explore component boundaries and call paths.
3. **Always validate GitNexus findings against actual source files** (known gaps: C# DI interfaces, ASP.NET Core ↔ Angular HTTP routes, and raw SQL/views/functions).

**If GitNexus is unavailable or stale**: Fall back to `Grep`, `Glob`, and direct file reads.

### 6. Identify Existing Technical Content to Preserve
When updating an existing page (or superseding part of one):
- List existing sections, diagrams/attachments, operational warnings, decision history, and links that remain valid and must be preserved.
- Flag any stale or contradicted statements found on the existing page instead of silently dropping context.

### 7. Determine Whether a New Page or an Update Is Appropriate
- **Update existing page** when an authoritative page already covers the topic (e.g., `STR DSS System Architecture`, `STR DSS Data model`, `Tech Debt Analysis`, or an existing runbook).
- **Create a new page** when introducing a distinct technical design, integration spec, troubleshooting guide, or onboarding topic that does not fit cleanly into an existing page, and identify its target parent page in the `DSS` hierarchy.

### 8. Follow Existing Page Hierarchy, Terminology, and Templates
Match the `DSS` space's established conventions:
- Page title prefix (`STR DSS ...` or `R<n> ...`).
- Standard metadata banner (`Last Updated: <DD Month YYYY>`, `Status: Draft for team review` where applicable).
- Consistent BC Gov / STRDSS terminology, active-voice prose, and structured tables/diagrams.

### 9. Generate the Proposed Content
Draft clean, well-structured Confluence-ready content:
- Include purpose/scope, audience, verified technical details, operational safeguards, and diagrams/tables where helpful.
- Never include secrets, tokens, passwords, or production data—use clear placeholders (e.g., `<env>`, `strdss<env>`).
- For updates, clearly show what is added, changed, or preserved.

### 10. Include Relevant References to GitHub, Jira, and Related Confluence Pages
- **GitHub**: Link directly to authoritative `main` paths (`https://github.com/bcgov/House-Policy-STRDSS/blob/main/<path>`), PRs, or tags.
- **Jira**: Link ticket keys (`DSS-<number>`) to `https://hous-hpb.atlassian.net/browse/DSS-<number>`.
- **Confluence**: Link only to verified existing Confluence pages discovered via integration or provided by the user.

### 11. Highlight Assumptions and Unverified Information
Explicitly list:
- Any assumptions made (e.g., target parent page when Confluence search was unavailable).
- Any items that could not be verified from code or Confluence (e.g., stakeholder sign-off, external team contacts, environment-specific Vault values, or unverified page URLs).

### 12. Present Proposed Changes Before Publishing
Present the complete proposed draft (or section diff for updates) along with:
- Target action (new page vs. update) and target location/parent page (or `TBD` if unverified).
- Preserved content summary (for updates).
- Source files and references used.
- Assumptions and unverified items.
- Explicit request for user approval before calling any Confluence create/update/delete tool.

Only publish or modify a Confluence page **after** the user explicitly approves.

## Outputs

- **When Confluence integration is available (pre-approval)**:
  - Proposed page title, action (`Create` or `Update`), verified parent/target page, and full formatted draft (or targeted section diff).
  - List of preserved sections (for updates), cross-platform references, and assumptions/unverified items.
  - Confirmation that **no page has been published, overwritten, or deleted** pending approval.
- **When Confluence integration is unavailable**:
  - A complete, copy-paste-ready Markdown/Confluence draft with suggested page title, recommended `DSS` space parent/location (marked as suggested/unverified), metadata banner, references, and an explicit note for manual publication.

## Validation Criteria

Verify before presenting the proposal:
- [ ] Destination confirmed as Confluence per `AGENTS.md` ownership rules (step-by-step repo commands linked to GitHub rather than duplicated).
- [ ] All technical details (architecture, routes, DTOs, tables, jobs, config keys, versions) verified against current repository code.
- [ ] No Confluence page titles, URLs, page IDs, or technical details invented.
- [ ] Existing valid content preserved when proposing page updates.
- [ ] Naming conventions (`STR DSS ...` / `R<n> ...`), metadata (`Last Updated` / `Status`), and BC Gov / STRDSS terminology followed; no deprecated NATO release names.
- [ ] GitHub (`main` blob URLs), Jira (`DSS-<number>`), and verified Confluence cross-references included.
- [ ] Assumptions and unverified information explicitly highlighted.
- [ ] No secrets, tokens, credentials, or production data included.
- [ ] No Confluence write/overwrite/delete operation executed without explicit user approval.

## Examples

### Example 1: Updating `STR DSS System Architecture` After a Platform Upgrade
- **Request**: "Update the Confluence system architecture page to reflect the .NET 11 and Angular 22 upgrade."
- **Actions**:
  1. Confirm Confluence owns `STR DSS System Architecture`.
  2. Discover Confluence integration at runtime, locate the existing `STR DSS System Architecture` page, and read its current sections and attachments.
  3. Inspect `server/global.json`, `server/Directory.Packages.props`, `frontend/package.json`, and `server.AppHost` to verify exact runtime and component versions.
  4. Identify existing diagrams/sections to preserve and flag the PNG architecture diagram attachment as needing refresh.
  5. Present the proposed section updates, GitHub/Jira links, and assumptions for approval before updating Confluence.

### Example 2: Drafting a Low-Level Technical Design When Confluence Integration Is Unavailable
- **Request**: "Write a Confluence technical design doc for the rental listing summary refresh flow."
- **Actions**:
  1. Confirm Confluence owns processing/data-flow technical design specs.
  2. Attempt runtime discovery of Confluence tools; note that no authorized Confluence integration is available.
  3. Inspect `database/` triggers/routines (`dss_refresh_rental_listing_summary`) and `server/` repositories/Hangfire jobs (`RefreshLatestRentalListingReportAsync`), using GitNexus or `Grep` to trace the end-to-end flow.
  4. Produce a structured, manual-publication-ready draft titled `STR DSS Rental Listing Summary Refresh Design`, linking to exact `main` GitHub files, highlighting unverified parent page placement, and making no invented Confluence URLs.

### Example 3: Redirecting GitHub-Owned Developer Setup Docs
- **Request**: "Put the full local backend setup steps and `dotnet test` commands into Confluence."
- **Actions**:
  1. Identify that local setup, build/test commands, and env var tables belong in GitHub (`server/README.md`) per `AGENTS.md`.
  2. Explain the ownership split and offer to create a concise Confluence onboarding overview that summarizes prerequisites and links directly to `server/README.md` on `main`.

## Failure Handling

| Condition | Action |
|---|---|
| Confluence integration is unavailable or unauthenticated | Do not block or fabricate page IDs/URLs. Note the limitation and produce a structured draft ready for manual publication. |
| Multiple Confluence MCP providers exist at runtime | Inspect available namespaces/tools and use the authorized provider for the `DSS` space; ask the user if ambiguous. |
| Request belongs in GitHub, not Confluence | Explain the `AGENTS.md` ownership split, avoid duplicating repo READMEs in Confluence, and offer a concise Confluence summary with a GitHub link. |
| GitNexus MCP is unavailable or index is stale | Fall back to `Grep`, `Glob`, and direct file reads; note that source inspection was used directly. |
| Existing Confluence page contradicts current repository code | Treat `main` code as authoritative, flag the discrepancy clearly in the proposal, and cite the verified source file(s). |
| Technical detail, parent page, or operational owner cannot be verified | Do not invent it. List it under **Assumptions & Unverified Information** and ask the user to confirm before publishing. |
| User has not explicitly approved publishing/overwriting/deleting | Stop after presenting the proposed draft/diff and wait for explicit approval before invoking any write tool. |

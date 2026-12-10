# Cross-Platform AI Rules, Agent Skills, and MCP Integrations

This repository uses a single source of truth for AI coding instructions and Agent Skills so **Cursor**, **GitHub Copilot**, and **Claude Code** share consistent engineering standards without duplicating guidance.

## Source of Truth

| Artifact | Canonical Location | Purpose |
|---|---|---|
| Shared project rules | `AGENTS.md` | Always-on engineering, architecture, security, database, testing, Git, documentation, and release standards. |
| Scoped Cursor rules | `.cursor/rules/*.mdc` | Path-scoped guardrails for C# (`backend-csharp.mdc`), Angular (`frontend-angular.mdc`), SQL (`database-sql.mdc`), and tests (`testing.mdc`). |
| Canonical Agent Skills | `.agents/skills/<name>/SKILL.md` | Multi-step operational workflows (branching, commits, PRs, reviews, testing, database changes, docs, releases). |
| Claude Code rules bridge | `CLAUDE.md` | Single-line `@AGENTS.md` import so all Claude Code versions (and `CLAUDE.local.md` setups) load `AGENTS.md` without duplication. |
| Claude Code skills mirror | `.claude/skills/<name>/SKILL.md` | Generated copy of `.agents/skills/` maintained by `scripts/sync-agent-skills.mjs`. Do not edit synced files here—edit `.agents/skills/` and re-run the sync script. |

## Tool Discovery Matrix

| Tool | Shared Rules | Project Skills | Notes |
|---|---|---|---|
| **Cursor** | `AGENTS.md` + `.cursor/rules/*.mdc` | `.agents/skills/` (native; also scans `.claude/skills/`) | Natively discovers `.agents/skills/`. |
| **GitHub Copilot** (VS Code, CLI, Cloud Agent, Code Review) | `AGENTS.md` (native; no `.github/copilot-instructions.md` needed) | `.agents/skills/` (native; also scans `.github/skills/` and `.claude/skills/`, deduplicating by `name` with `.agents/skills/` taking precedence over `.claude/skills/`) | No duplicate Copilot instruction file required. |
| **Claude Code** | `CLAUDE.md` (`@AGENTS.md` import) | `.claude/skills/` (does **not** scan `.agents/skills/`) | Requires synced `.claude/skills/` mirror. |

## Synchronizing Canonical Skills to `.claude/skills/`

Always edit skills under `.agents/skills/<name>/`, then run:

```bash
node scripts/sync-agent-skills.mjs
```

Verify sync status without modifying files (suitable for local checks or CI):

```bash
node scripts/sync-agent-skills.mjs --check
```

Preview planned changes without writing:

```bash
node scripts/sync-agent-skills.mjs --dry-run
```

### Safety & Preservation Guarantees

- **Idempotent**: Files with matching SHA-256 hashes are skipped without rewriting.
- **Preserves Claude-specific skills**: Only skills tracked in `.claude/skills/.sync-manifest.json` are managed. Any Claude-specific skill directory or unrelated file in `.claude/` or `.claude/skills/` is never modified or deleted.
- **Conflict protection**: If an unmanaged skill in `.claude/skills/<name>/` has the same name as a canonical skill and differs in content, the script refuses to overwrite it and exits non-zero. Rename the Claude-specific skill to avoid collisions (or pass `--force` explicitly to overwrite).
- **Frontmatter validation**: Validates that every canonical `SKILL.md` has a lowercase kebab-case `name` matching its directory and a non-empty `description` within Claude Code's 1,536-character listing limit.

## Optional MCP & External Integration Requirements

Keep all MCP server configurations, OAuth sessions, and credentials **out of repository files and `SKILL.md` definitions**. Never commit access tokens, API keys, or personal endpoints. Every skill in `.agents/skills/` is designed to fall back gracefully to local `git`, `Grep`, `Glob`, and file reads when optional integrations are unavailable.

### 1. GitNexus MCP (Optional Code-Graph Intelligence)

GitNexus is optional and runs locally over `stdio` against the repository's `.gitnexus/` index (ignored locally via `.git/info/exclude`). Because startup commands differ by OS and install method, configure GitNexus at **user scope** rather than committing OS-specific `.mcp.json` / `.vscode/mcp.json` files:

1. Index the repository from the repo root:
   ```bash
   npx gitnexus analyze
   ```
   *(Optional: install globally via `npm install -g gitnexus` for faster MCP startup and to avoid cold-cache `npx` timeouts.)*
2. Register the MCP server for your installed tools:
   - **Automatic (Cursor & Claude Code)**:
     ```bash
     npx gitnexus setup
     ```
   - **Manual — Cursor** (`~/.cursor/mcp.json`, exposed as `user-gitnexus`):
     ```json
     {
       "mcpServers": {
         "gitnexus": {
           "command": "npx",
           "args": ["-y", "gitnexus@latest", "mcp"]
         }
       }
     }
     ```
   - **Manual — Claude Code** (user scope in `~/.claude.json`):
     ```bash
     # macOS / Linux
     claude mcp add gitnexus -- npx -y gitnexus@latest mcp

     # Windows
     claude mcp add gitnexus -- cmd /c npx -y gitnexus@latest mcp
     ```
   - **Manual — GitHub Copilot / VS Code** (user-level VS Code `mcp.json` via Command Palette → *MCP: Open User Configuration*):
     ```json
     {
       "servers": {
         "gitnexus": {
           "type": "stdio",
           "command": "npx",
           "args": ["-y", "gitnexus@latest", "mcp"]
         }
       }
     }
     ```

### 2. GitHub Integration (`create-pr`, `review-pr`, `release-management`)

- **Required tool**: GitHub CLI (`gh`) installed and authenticated locally (`gh auth login`), or an authenticated GitHub MCP server in your editor.
- **Required permissions / scopes**: Read access to `bcgov/House-Policy-STRDSS` for `review-pr` and `release-management`; `repo` write access to push branches or create PRs (`create-pr`, always gated on explicit user approval).
- **Fallback**: Without `gh` or GitHub MCP, skills still analyze local `git diff` / `git log` and output complete PR titles, bodies, and release notes for manual publication.

### 3. Jira Integration (`create-branch`, `create-pr`, `database-changes`, `release-management`)

- **Target instance**: `https://hous-hpb.atlassian.net` (project key `DSS`).
- **Configuration**: User-scoped Atlassian / Jira MCP server authenticated via OAuth or personal credentials in your local tool configuration (never in repo files). Skills discover Jira tools dynamically rather than hardcoding a single MCP server name.
- **Required permissions**: Read access to `DSS` issues and sprints (e.g., to look up sprint names for `database-changes` or ticket summaries for `release-management`). Write operations require explicit user confirmation.
- **Fallback**: Without Jira MCP, skills rely on branch names, commit messages, and user-supplied `DSS-<number>` keys and sprint names.

### 4. Confluence Integration (`confluence-documentation`, `documentation-audit`, `release-management`)

- **Target space**: `DSS` space at `https://hous-hpb.atlassian.net/wiki/spaces/DSS`.
- **Configuration**: User-scoped Atlassian / Confluence MCP server authenticated via OAuth or personal credentials in your local tool configuration (never in repo files). Skills discover Confluence tools dynamically (`confluence` pattern) rather than hardcoding a single server or tool name.
- **Required permissions**: Read access to `DSS` space pages for `documentation-audit` and `confluence-documentation`; write access only when the user explicitly approves creating or updating a page.
- **Fallback**: Without Confluence MCP, `documentation-audit` audits repository docs and flags Confluence pages as unverified, while `confluence-documentation` outputs ready-to-publish Markdown drafts for manual copy into Confluence.

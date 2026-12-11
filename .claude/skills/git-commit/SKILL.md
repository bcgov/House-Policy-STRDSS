---
name: git-commit
description: Inspect staged Git changes, detect unrelated or sensitive files, generate a compliant House-Policy-STRDSS commit message with optional Jira references, and commit only after explicit user approval. Use when the user asks to commit changes, draft a commit message, or review staged files before committing.
---

# Git Commit

Create a local Git commit that follows the commit message, splitting, and Git safety standards in `AGENTS.md` and the repository's Git history. Use standard `git` commands directly; GitNexus is optional and only needed for complex cross-layer change-impact analysis.

## Trigger Conditions

Use this skill when the user:
- Asks to commit staged changes or create a Git commit.
- Asks to generate, review, or validate a commit message for staged changes.

## Inputs

Accept zero or more of:
- **Staged changes** in the local Git index (primary source of truth).
- **Optional Jira ticket key**: Uppercase `DSS-<number>` (e.g., `DSS-1384`). If not provided, check the current branch name (e.g., `feature/DSS-1384-update-email-references`).
- **Optional context**: Brief user note clarifying intent or confirming whether a ticket applies.

## Commit Message & Safety Rules (`AGENTS.md` + Git History)

- **Format**: Concise single-line subject describing what changed, starting with a capitalized imperative verb and **no trailing period** (e.g., `Add create-branch Agent Skill`, `Fix Test ZAP scan target and maintenance workflow`).
- **No Conventional Commits by default**: Do not add `feat:`, `fix:`, `chore:`, etc. Repository standards and Git history use plain imperative subjects.
- **Jira reference**:
  - When tied to a Jira ticket: `DSS-<number> <Subject>` (uppercase `DSS-`, single space, no `-` separator or parenthetical suffix; e.g., `DSS-1384 Update DSS support email references`).
  - When no Jira ticket exists: omit the key; **never fabricate a ticket key**.
- **Scope & splitting**: Keep each commit focused on a single logical change. Flag unrelated refactors, formatting churn, or distinct migration steps so the user can split them.
- **Never auto-stage**: Do **not** run `git add` or stage additional files automatically. Only commit what is already staged.
- **Sensitive / forbidden files**: Flag any staged secrets, tokens, keys, passwords, production data, or environment-specific files (`launchSettings.json`, `test/MOHSTRTest/Config/secrets.*.env`, `strdssdev.sql*`, `docker.env`, `.env*`).

## Workflow

Execute steps 1–9 in order. Do **not** run `git commit` until Step 9 approval is granted.

### 1. Inspect Git Status
Run read-only status and branch checks:
```bash
git status --short --branch
git branch --show-current
```
Record:
- Current branch name (and whether it contains a `DSS-<number>` key).
- Staged files (`index` column) vs. unstaged/untracked files.
- If **nothing is staged**, stop and inform the user. Do not automatically stage files.

### 2. Examine Staged Changes
Inspect only the staged diff:
```bash
git diff --cached --stat
git diff --cached
```
For large or complex cross-layer diffs (e.g., shared services, DTO contracts, or repository interfaces), you may optionally use GitNexus (`detect_changes` or `impact`) to verify the scope of impact, but do not require GitNexus for ordinary commits.

### 3. Identify the Purpose of the Changes
Summarize the single logical intent of the staged diff (what changed and why) based on actual staged code, not unstaged edits.

### 4. Detect Unrelated or Accidentally Staged Files
Review the staged file list and diff for:
- **Unrelated changes**: Mixed concerns (e.g., feature code + unrelated formatting/config cleanup or separate bug fix) that should be split into separate commits.
- **Accidental or sensitive files**: `.env*`, `docker.env`, `launchSettings.json`, `secrets.*.env`, `strdssdev.sql*`, build artifacts, temporary files, or debug leftovers.
- **Missing companion files** (advisory only): Note if unstaged files appear closely coupled (e.g., updated test or `database/README.md`), without staging them.

If sensitive files are staged, warn the user clearly and recommend unstaging them before committing.

### 5. Determine Jira Reference
- Use the user-supplied `DSS-<number>` if provided.
- Otherwise, if the current branch name contains `DSS-<number>` (e.g., `bug/DSS-1354`), extract it as uppercase `DSS-<number>`.
- If neither provides a ticket key, omit the Jira reference. Never guess or fabricate a ticket key.

### 6. Generate Commit Message
Draft a single-line subject matching `AGENTS.md` and recent Git history:
- With Jira ticket: `DSS-<number> <Capitalized imperative verb> <concise description>`
- Without Jira ticket: `<Capitalized imperative verb> <concise description>`
- Keep it concise (ideally <= 72 characters) and specific to the staged diff.
- Only include a commit body if the user explicitly requests one or the change genuinely requires brief rationale that cannot fit in the subject.

### 7. Validate the Generated Commit Message
Verify the draft against all rules before displaying it:
- [ ] Single-line subject starts with a capitalized imperative verb (after `DSS-<number> ` if present).
- [ ] No trailing period.
- [ ] No Conventional Commits prefix (`feat:`, `fix:`, `chore:`, etc.).
- [ ] Jira key (if present) is uppercase `DSS-<number>`, space-separated (no `-` or `()`), and verified from user input or branch name—never fabricated.
- [ ] Accurately reflects only the staged changes.
- [ ] Concise and focused on a single logical change.

### 8. Display Suggested Message for Review
Present a clear pre-commit summary:
- **Current branch**: `<branch>`
- **Staged files**: list of staged files with brief purpose
- **Warnings / checks**: unrelated files, sensitive files, or unstaged companion files (or `None`)
- **Suggested commit message**:
  ```text
  <commit-message>
  ```
- **Proposed command**:
  ```bash
  git commit -m "<commit-message>"
  ```

### 9. Request Approval and Commit
Explicitly ask the user to approve the commit message and confirm running `git commit`.
- Wait for explicit approval before executing `git commit`.
- If the user edits the message or asks to unstage files first, update accordingly and re-confirm.
- After approval, run `git commit -m "<approved-message>"` and report the resulting commit SHA and `git status --short --branch`.
- Do **not** run `git push` unless explicitly requested.

## Outputs

- **Pre-approval review**: Current branch, staged file summary, any unrelated/sensitive file warnings, validated commit message, and exact `git commit` command.
- **Post-approval result**: Created commit SHA, committed subject line, and updated working tree status.

## Error Handling

| Condition | Action |
|---|---|
| Nothing is staged | Stop and inform the user; do not run `git add` automatically. |
| Sensitive or forbidden file is staged | Warn the user and advise unstaging before committing. |
| Unrelated changes staged together | Flag the mixed concerns and suggest splitting into separate commits. |
| Detached HEAD or not a Git repo | Stop and report the Git state without modifying the repository. |
| `git commit` fails (e.g., hook or lock error) | Report the exact error; do not bypass hooks (`--no-verify`) or force changes. |

## Examples

### Example 1: Ticketed Bug Fix (Branch-Inferred Jira Key)
- **Branch**: `bug/DSS-1354`
- **Staged files**: `server/StrDss.Data/Repositories/RentalListingRepository.cs`, `server/StrDss.Test/RentalListingServiceShould.cs`
- **Warnings**: None
- **Suggested commit message**: `DSS-1354 Gate aggregate listing BL error flags on LG business licence upload`
- **Proposed command**: `git commit -m "DSS-1354 Gate aggregate listing BL error flags on LG business licence upload"`

### Example 2: Non-Ticketed Change
- **Branch**: `chore/update-zap-target`
- **Staged files**: `.github/workflows/deploy-test.yml`, `.github/workflows/deploy-maintenance.yml`
- **Warnings**: None
- **Suggested commit message**: `Fix Test ZAP scan target and maintenance workflow`
- **Proposed command**: `git commit -m "Fix Test ZAP scan target and maintenance workflow"`

### Example 3: Accidentally Staged Sensitive File Detected
- **Branch**: `feature/DSS-1384-update-email-references`
- **Staged files**: `server/StrDss.Service/EmailTemplates/NoticeOfTakedown.cs`, `server/StrDss.Api/Properties/launchSettings.json`
- **Warnings**: `launchSettings.json` is environment-specific config prohibited by `AGENTS.md` and should be unstaged (`git restore --staged server/StrDss.Api/Properties/launchSettings.json`) before committing.
- **Suggested commit message**: `DSS-1384 Update DSS support email references`

## Validation Checklist

Verify before finishing:
- [ ] `git status --short --branch` and `git diff --cached` were inspected.
- [ ] No files were automatically staged.
- [ ] Unrelated, accidental, or sensitive staged files were checked and reported.
- [ ] Commit message follows `AGENTS.md` (capitalized imperative verb, no trailing period, no Conventional Commits prefix, uppercase `DSS-<number> <Subject>` only when applicable).
- [ ] Suggested message and exact command were displayed for review.
- [ ] `git commit` was executed only after explicit user approval.

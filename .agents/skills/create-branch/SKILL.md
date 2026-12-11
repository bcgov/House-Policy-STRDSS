---
name: create-branch
description: Create a Git branch following House-Policy-STRDSS naming and base-branch standards from AGENTS.md. Use when starting work on a Jira ticket, bug, chore, task, hotfix, or stacked PR, or when the user asks to create or name a new Git branch.
---

# Create Branch

Create a local Git branch that complies with the branch naming, base-branch, and Git safety standards in `AGENTS.md`. Use standard `git` commands directly; GitNexus is not required.

## Trigger Conditions

Use this skill when the user:
- Asks to create a new Git branch or start a branch for a Jira ticket (`DSS-<number>`), task, bug, chore, feature, or hotfix.
- Asks for a compliant branch name based on a ticket key or description.

## Inputs

Accept one or more of:
- **Jira ticket key**: Uppercase `DSS-<number>` (e.g., `DSS-1384`).
- **Task identifier or description**: Short summary of the work (e.g., `"update email references"`, `"fix manage jurisdictions csp"`).
- **Optional overrides**: Explicit branch category (`feature`, `bug`, `chore`, `task`, `hotfix`) or explicit base ref (parent feature branch for a stacked PR, or latest production release tag `v<major>.<minor>.<patch>` for a hotfix).

## Branch Naming & Base-Branch Rules (`AGENTS.md`)

- **Allowed prefixes**:
  - `feature/` — new functionality or enhancements
  - `bug/` — bug fixes (use `bug/`, never `fix/`)
  - `chore/` — maintenance, cleanup, tooling, or config work
  - `task/` — discrete technical or operational tasks
  - `hotfix` or `hotfix-<topic>` — production hotfixes (no trailing slash prefix)
- **Jira key & slug casing**:
  - With a Jira ticket: `<prefix>DSS-<number>` or `<prefix>DSS-<number>-<kebab-case-slug>` (e.g., `bug/DSS-1354`, `feature/DSS-1384-update-email-references`).
  - Without a Jira ticket: `<prefix><kebab-case-slug>` (e.g., `bug/fix-manage-jurisdictions-csp`, `chore/remove-legacy-ui-tests`).
  - Never fabricate a Jira ticket key.
  - Normalize slugs to lowercase ASCII letters, digits, and single hyphens (`-`); trim leading/trailing hyphens.
- **Base branch**:
  - Default: `main` (trunk-based development).
  - Hotfix: latest production release tag (`v<major>.<minor>.<patch>`).
  - Stacked PR: specified parent feature branch.

## Workflow

Execute steps 1–9 in order. Do **not** create the branch until Step 8 approval is granted.

### 1. Parse Input
Extract any `DSS-<number>` key (normalize to uppercase `DSS-`), work description, and any user-specified category or base ref. If neither a ticket key nor a description is provided, ask the user before proceeding.

### 2. Determine Branch Category
Select the category from the allowed set (`feature/`, `bug/`, `chore/`, `task/`, or `hotfix` / `hotfix-<topic>`):
- Use the user's explicit category if valid.
- Otherwise infer from the ticket/description (e.g., defect/error → `bug/`, new capability → `feature/`, cleanup/dependency/tooling → `chore/`, production emergency → `hotfix`).
- If ambiguous, state the chosen category clearly in Step 7 so the user can confirm or adjust it.

### 3. Generate Branch Name
Format the branch name according to the rules above:
- Strip special characters from the description, lowercase it, and join words with single hyphens.
- Keep the slug concise and descriptive.
- Validate the name with `git check-ref-format --branch "<branch-name>"`.

### 4. Verify Proposed Base Branch
- Default to `main` unless the work is a hotfix (verify latest `v*.*.*` production tag via `git tag --list "v*.*.*" --sort=-v:refname`) or a stacked PR (verify the parent branch exists).
- Confirm the base ref exists locally or on `origin`:
  ```bash
  git rev-parse --verify "<base-ref>"
  ```
- Note if the local base branch appears behind `origin/<base-ref>` (e.g., `git rev-list --left-right --count <base-ref>...origin/<base-ref>` when remote tracking exists). Do not run destructive Git commands (`reset --hard`, `clean -fd`, `push --force`).

### 5. Inspect Git Status and Existing Branches
Run read-only Git checks:
```bash
git status --short --branch
git branch --all --list "*<key-or-slug>*"
```
Note:
- Current checked-out branch.
- Uncommitted staged/unstaged changes or untracked files that would carry over or block checkout.

### 6. Identify Potential Naming Conflicts
Check for:
- Exact local branch match (`git show-ref --verify --quiet "refs/heads/<branch-name>"`).
- Exact remote branch match (`git show-ref --verify --quiet "refs/remotes/origin/<branch-name>"`).
- Similar branches sharing the same `DSS-<number>` key or slug.

If a conflict exists, propose a disambiguated name or ask whether to check out the existing branch instead.

### 7. Present Proposal
Before running any branch-creation command, present:
- **Proposed branch name**: `<branch-name>`
- **Category**: `<category>`
- **Base ref**: `<base-ref>` (and whether it is up to date / any warnings)
- **Working tree status**: clean or summary of uncommitted changes
- **Conflicts**: none, or list of matching/similar branches
- **Proposed command**:
  ```bash
  git checkout -b "<branch-name>" "<base-ref>"
  ```
  (or `git switch -c "<branch-name>" "<base-ref>"`)

### 8. Request Approval
Explicitly ask the user to approve creating the branch with the proposed name, base ref, and command. Wait for confirmation. Do not push the branch unless explicitly requested.

### 9. Create Branch and Report Outcome
After approval, run the approved command and verify with `git branch --show-current`. Report:
- Created branch name and base ref (commit SHA).
- Current checked-out branch.
- Any follow-up reminders (e.g., uncommitted changes carried over, or pulling latest `main` if behind).

## Outputs

- **Pre-approval summary**: Proposed branch name, category, base ref, Git status, conflict check, and exact Git command.
- **Post-approval result**: Confirmation of branch creation, checked-out branch, base commit SHA, and any warnings.

## Error Handling

| Condition | Action |
|---|---|
| Missing input (no ticket or description) | Ask the user for a Jira key or brief description. |
| Invalid or disallowed prefix (e.g., `fix/`) | Map to `bug/` (or ask to confirm) and note the `AGENTS.md` rule. |
| `git check-ref-format` fails | Sanitize invalid characters and re-validate before proposing. |
| Base ref does not exist | Report the missing ref, list available matching refs/tags, and ask the user which base ref to use. |
| Uncommitted changes present | Warn the user before checkout; do not stash, discard, or `reset --hard` without explicit instruction. |
| Local or remote branch name conflict | Do not overwrite or delete existing branches; propose an alternative name or offer to switch to the existing branch. |
| Detached HEAD or not a Git repo | Stop and report the Git state clearly without modifying the repository. |

## Examples

### Example 1: Feature with Jira Ticket
- **Input**: `DSS-1384 Update email references`
- **Category**: `feature/`
- **Proposed branch**: `feature/DSS-1384-update-email-references`
- **Base ref**: `main`
- **Proposed command**: `git checkout -b "feature/DSS-1384-update-email-references" "main"`

### Example 2: Bug with Jira Ticket Only
- **Input**: `DSS-1354` (bug)
- **Category**: `bug/`
- **Proposed branch**: `bug/DSS-1354`
- **Base ref**: `main`
- **Proposed command**: `git checkout -b "bug/DSS-1354" "main"`

### Example 3: Non-Ticketed Bug Fix
- **Input**: `fix manage jurisdictions csp`
- **Category**: `bug/` (uses `bug/`, not `fix/`)
- **Proposed branch**: `bug/fix-manage-jurisdictions-csp`
- **Base ref**: `main`
- **Proposed command**: `git checkout -b "bug/fix-manage-jurisdictions-csp" "main"`

### Example 4: Production Hotfix
- **Input**: `hotfix` for `v1.21.2` login redirect
- **Category**: `hotfix-<topic>`
- **Proposed branch**: `hotfix-login-redirect`
- **Base ref**: `v1.21.2` (latest production release tag)
- **Proposed command**: `git checkout -b "hotfix-login-redirect" "v1.21.2"`

## Validation Checklist

Verify before finishing:
- [ ] Branch name uses only allowed prefixes (`feature/`, `bug/`, `chore/`, `task/`, `hotfix`, `hotfix-<topic>`) and never `fix/`.
- [ ] Jira key (if present) is uppercase `DSS-<number>` and never fabricated.
- [ ] Slug is lowercase kebab-case and passes `git check-ref-format --branch`.
- [ ] Base ref is verified (`main`, latest production release tag for hotfixes, or parent feature branch for stacked PRs).
- [ ] `git status` and existing local/remote branches were inspected for conflicts.
- [ ] User approval was obtained before executing branch creation.
- [ ] Outcome (branch name, base commit, checked-out state) was reported.

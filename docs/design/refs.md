---
type: design
title: "Branches and refs"
description: "The refs Oxbow keeps, their roles, and which are never rewritten."
status: draft
tags: [oxbow, git, refs, history]
generated:
  by: claude-opus-5.5
  at: 2026-11-03
sources:
  - resource: https://claude.ai/code/session_01Mdbr1xrN7Re6J4hbdfbCou
    title: Design session
    author: human:rtkelly13
---

# Branches and refs

Like gitflow, a fork has a working line, a release line and a record of releases. Unlike gitflow, they are moved
by rebasing and promotion, never joined by merge commits.

| Ref | Role | Moved by | Rewritten |
|---|---|---|---|
| `main` | The latest released stack: what consumers build from | `oxbow release`, after CI passes | Only when a release replaces it |
| `stack` | The working stack, where changes are reordered, folded and re-made | People, agents, `oxbow` commands | Freely |
| `release/<version>` | A candidate CI checks before it becomes `main` | `oxbow stage` | Never: a new candidate gets a new name |
| `refs/oxbow/backup/<timestamp>` | The stack as it was before a rewrite | Every `oxbow` command that rewrites, first | Never; pruned after a set age |
| `refs/oxbow/history/<version>/stack` | The stack as released | `oxbow release` | Never, and never deleted |
| `refs/oxbow/history/<version>/<change>` | Each change as released | `oxbow release` | Never, and never deleted |
| `change/<change>` | Upstream plus one change and what it depends on: proves the change alone, and is what goes upstream | `oxbow branches` | Regenerated; never committed to |

- **`stack` is shared.** It is pushed, so agents and other machines work on it; every rewrite is a force-push,
  which the backups make recoverable.
- **Backups and history live under `refs/oxbow/`**, not `refs/heads/`, so they stay out of branch lists, GitHub's
  UI and `git log --all`. `git for-each-ref refs/oxbow/history` and `oxbow history` show them.
- **Backups stay local by default; history is always pushed.** Backups protect working state; history is part of
  a release. Oxbow configures the refspec that pushes and fetches `refs/oxbow/history/*`.

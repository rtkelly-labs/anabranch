---
name: oxbow-stack
description: Use when keeping a fork with oxbow: checking a stack, folding fixups, putting changes in order, adopting a numbered stack, proving a change, or recovering a stopped rewrite. States what the maintainer expects after each command.
---

# Keeping a stack with Oxbow

A fork is upstream plus a linear stack of changes: one commit `<prefix>(<three_word_slug>): title` each, with its
record `changes/<slug>.md`. Try any command on the fixture first: `dotnet run --project eng/Fixture -- <dir>`,
then work on `fixture/untidy` or a `fixture/broken/*` branch there.

## Exit codes

0 done (notices allowed), 1 the stack has problems, 2 the command could not run and changed nothing, 3 stopped
for a decision. After 3: resolve, `git add`, then `--continue`; or `--abort`, which puts the branch back.

## The commands, and what must be true afterwards

| Command | Afterwards |
|---|---|
| `oxbow check --upstream U --prefix P` | Nothing changed. Problems are listed with their code and how to fix each |
| `oxbow status ...` | Nothing changed. One row for each change |
| `oxbow fold --onto U [--merge <path>=keyed-lines:values=<field>]` | Same files as before. No fixup left, except one that names no change. The old head is under `refs/oxbow/backup/` |
| `oxbow order --upstream U --prefix P` | Same files as before. `check` finds nothing out of order. Refuses while fixups wait |
| `oxbow adopt-records ... --map <tsv>` | Only records and subjects differ from the backup |
| `oxbow verify ... --change <slug> --tests <dir> -- <test command>` | Nothing changed, no worktree left. Proven means the tests pass with the change and fail without its code |
| `oxbow check-pr --title <title> --base <ref>` | Nothing changed |

After any rewrite, compare with the backup yourself before pushing anything:

```bash
git diff --stat refs/oxbow/backup/<time> HEAD        # empty
git range-diff <upstream>..refs/oxbow/backup/<time> <upstream>..HEAD
```

## Never

- Never push a rewritten stack, move `main`, or delete a backup or history ref unless the maintainer asks.
- Never resolve a conflict by taking one side whole without reading it; a continue that ends with different files
  is refused and the branch is put back.
- Never `git rebase --abort` under a stopped rewrite; use `oxbow <rewrite> --abort`.
- A fold onto a newer upstream is refused: a fold keeps the stack's base.

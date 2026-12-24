---
type: design
title: "Folding and merge rules"
description: "oxbow fold: folding fixups into the changes they name on the same base, with files merged entry by entry instead of by lines."
status: draft
tags: [oxbow, history, conflicts, git, configuration]
generated:
  by: claude-opus-5.5
  at: 2026-11-23
sources:
  - resource: https://git-scm.com/docs/gitattributes#_defining_a_custom_merge_driver
    title: "gitattributes: defining a custom merge driver"
  - resource: https://git-scm.com/docs/git-rebase#Documentation/git-rebase.txt---autosquash
    title: "git rebase --autosquash"
---

# Folding and merge rules

> [!NOTE]
> A proposal, built for Lake.Parquet's first fold. It becomes a decision only once the maintainer agrees to it.

A stack collects corrections as `fixup! <prefix>(<slug>): ...` commits: small pull requests that each amend one
change. Before anything is published, or when the maintainer chooses, `oxbow fold` folds each one into the change
it names. The base stays where it is, so a fold rearranges history without changing its result: the stack's
final tree must come out identical, and `oxbow fold` fails if it does not.

```bash
oxbow fold --onto <base> --merge eng/lake/strip-members.json=keyed-lines:values=sha256
oxbow fold --continue    # once a stop's conflicts are resolved and added
oxbow fold --abort       # put the branch back where it was
```

It is git's autosquash rebase (`rebase --interactive --autosquash --empty=drop`, with no editor), with `rerere`
on and a merge driver for each rule. The configuration is passed to git through the environment, and the
attributes file goes under `.git/oxbow/`, so nothing is written to the repository's configuration or tree. A
stop's state is kept in `.git/oxbow/fold`, because a plain `git rebase --continue` would lose the merge rules.

## Why a fold needs merge rules

A fixup is replayed onto the change it names, before the changes that came after it. Git merges each file by
lines, so a fixup that edits a line next to lines a later change added conflicts, although the two edits are
independent. A generated manifest shows this at its worst. Lake.Parquet's `strip-members.json` holds one
entry per line, each with a hash of the code it strips. A fixup that rehashes entries, folded under a later
change that added entries beside them, conflicted on every such fixup.

## `keyed-lines`

A merge rule names a file and a strategy. `keyed-lines:values=<field>,...` reads the file as a JSON array
written one object per line. Each entry is identified by its fields other than the value fields, and the merge
applies each side's update to the entry it names, wherever that entry now sits:

- An entry changed on one side only takes that side's version. Changed the same way on both, it is taken once.
- Changed on both sides, it is merged field by field. Only the changed values are replaced in ours' text, so the
  rest of the line keeps its spelling.
- An entry theirs added goes after its nearest neighbour in theirs that the result still has.
- An entry removed on one side and changed on the other, a field changed differently on each side, and an
  identity named twice are conflicts, listed by entry.

It merges only what it can write back byte for byte: line endings, indent and the final newline are kept. A file
in any other shape is declined. A declined file, or one with conflicts, falls back to git's line merge with
conflict markers, so the result is never worse than without the rule.

## Where rules live

The designed home is `oxbow.toml`, beside the rest of the stack's configuration:

```toml
[[merge]]
path = "eng/lake/strip-members.json"
strategy = "keyed-lines"
values = ["sha256"]
```

Until `oxbow.toml` is read (decision 11's library), rules are given with `--merge`, in the same terms. Whether the same
rules should serve [rebaselining](rebaselining.md) is open: a replay onto newer upstream conflicts in a generated
manifest for the same reason a fold does, but rebaselining re-makes a conflicting change rather than merging it.

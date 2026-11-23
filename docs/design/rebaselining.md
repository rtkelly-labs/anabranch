---
type: design
title: "Rebaselining"
description: "Moving the stack onto newer upstream: checking for upstream solutions, replaying outwards, continuing."
status: draft
tags: [oxbow, rebaseline, conflicts]
generated:
  by: claude-opus-5.5
  at: 2026-11-03
sources:
  - resource: https://claude.ai/code/session_01Mdbr1xrN7Re6J4hbdfbCou
    title: Design session
    author: human:rtkelly13
---

# Rebaselining

A rebaseline moves the stack onto newer upstream code. Whatever started it (a person, a schedule, upstream
moving), it runs the same way, and nothing is released unless every change is accounted for and CI passes.

## Before replaying: has upstream solved it already?

Upstream moves independently. Someone else may hit the same problem and fix it, possibly differently, and that
fix has to be considered rather than buried under the fork's. Before replaying, Oxbow checks every change
against the new upstream code:

- **Its test, without its code.** Every change is proven by a test that fails without it. Oxbow runs that test on
  the new upstream code alone. If it now passes, upstream has fixed the problem, perhaps by another route.
- **Its links.** A record lists the upstream issues and pull requests it relates to, its own and other people's.
  Oxbow reports any that upstream has closed or merged since the last rebaseline.
- **Its lines.** Upstream commits that touched the lines the change touches are listed with it (blast radius).

A change caught by any of these is **under review**, not replayed blindly. A person or agent compares the two
solutions and records one outcome in the change's record:

| Outcome | When | What happens |
|---|---|---|
| **Superseded** | Upstream's solution does the job | The change is dropped; its record says by what, and its history refs stay |
| **Adapted** | Upstream's solution is partial or different, and the fork still needs more | The change is re-made on top of upstream's solution, smaller, and proven again |
| **Kept** | Upstream's change is unrelated, or the fork's solution is still needed as it is | Replayed as normal, with the reason noted |

## Replaying

1. **Backup first**, then work outwards, wave by wave.
2. **Each change is replayed and proven** with `oxbow verify`: it builds, its test passes, and its test fails
   without it.
3. **Stop at the first conflict or failure.** The stack is left at the last good change, and the change is named
   with its record and the upstream commits that touched its lines.
4. **Re-make, do not merge hunks.** `oxbow remake <slug>` gives a person or agent the record, the old diff and the
   new code, and requires `verify` to pass. `git rerere` stays on, so a resolution is reused when the same
   change is replayed again. A generated file can be given a merge rule, as [folding](folding.md#keyed-lines)
   describes, so it is merged entry by entry instead of by lines.
5. **Carry on from where it stopped.** `oxbow rebaseline --continue` checks that the re-made change passes
   `verify`, commits it, and resumes replaying from the next change, as `git rebase --continue` does. The
   rebaseline's progress (target upstream commit, the changes done, the one stopped on, its backup) is kept under
   `.git/oxbow/`, so it survives a closed terminal or a handover from a person to an agent. `--abort` restores the
   backup; `oxbow rebaseline --status` shows where it is.
6. **Regenerated waves run last**, from their recipes. They do not conflict; they fail if a recipe's target has
   gone, which also stops the rebaseline.

A rebaseline never releases with a change skipped, or with a change under review undecided.

## Unattended

Under a scheduled or automatic cadence, CI rebaselines on a branch. A clean, green result is staged for release.
A conflict, a failure or a change under review opens a draft pull request on the fork naming what needs a
decision, and stops there; whoever resolves it checks out the branch and runs `oxbow rebaseline --continue`.

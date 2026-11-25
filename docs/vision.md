---
type: vision
title: "Oxbow: Vision"
description: "Why Oxbow exists, what it is and is not, who it is for, its principles and what success looks like."
status: draft
tags: [oxbow, vision]
generated:
  by: claude-opus-5.5
  at: 2026-11-25
sources:
  - resource: https://claude.ai/code/session_01Mdbr1xrN7Re6J4hbdfbCou
    title: Design session
    author: human:rtkelly13
---

# Oxbow: Vision

> Draft. The specifics are in [the design](index.md#design) and [the decisions](decisions/index.md).

## The problem

You depend on an open-source project, and you need changes it has not made yet: fixes, features, a faster path.
So you fork it. From then on, every upstream release has to be carried forward under your changes, and every
change you hope to send upstream has to stay small and independent enough to send. Done by hand this decays:
changes pile up in the order they were written, merges tangle upstream's history with yours, fixes come to lean
on features, mechanical edits such as formatting and renames conflict at every update, and nobody can say which
version of a change shipped in which release. The fork stops following upstream, or stops being able to give
anything back.

Coding agents make this sharper. They make it cheap to fork almost anything and change it quickly, and just as
cheap to bury an upstream maintainer in large, tangled, unasked-for contributions. Oxbow is for running such a
fork with a structure that keeps its changes small, independent and evidenced, so that the ones upstream wants
can be offered to it on its terms, one at a time, for as long as the fork lives, and the fork shrinks as they
are accepted.

## What Oxbow is

- **Upstream's history, untouched, plus a linear stack.** Nothing is ever merged above upstream, so the fork's
  changes are always exactly the commits between upstream and the stack's head, one commit per change.
- **Changes named by what they do.** A change's identity is its slug, three words like `bss_int16_columns`, used
  in its commit, record, branch and history refs. Numbers are only positions in the current order.
- **Changes in waves.** Every change belongs to a wave, from small fixes outwards to the most aggressive changes.
  A change depends only on its own wave or inner ones, so each small change in an inner wave can genuinely be
  offered upstream on its own.
- **Light on upstream.** Oxbow prepares a change for upstream (its branch on upstream's code, its evidence, the
  description a maintainer needs) and tracks it until upstream releases it or declines it, when the change is
  dropped or kept. It follows each upstream's contribution policy, recorded in `oxbow.toml`, including whether
  AI-assisted contributions are accepted; where they are not, a change is re-made by a person before it is
  offered. A person always decides what to send and sends it.
- **A stack that is reworked, not appended to.** Between releases the stack is working material: changes are
  folded, split, reordered and re-made freely. Their order is derived from the dependencies each change's record
  declares, with cycles refused, not from when it was written.
- **Mechanical changes regenerated, not replayed.** Formatting, renames and other tool output are re-run from a
  pinned recipe on the new code at each rebaseline, in any language, instead of conflicting.
- **Rebaselined when the fork chooses.** Each fork picks how its stack follows upstream: manually, on a schedule,
  or automatically when upstream moves or releases. Whatever the trigger, a rebaselined stack is only released
  once CI passes on it.
- **Safe to rewrite.** Every rewrite leaves a backup branch first, so no state of the stack is ever lost while it
  is being reworked.
- **Immutable once released.** Releasing the stack records the released versions as history refs that are never
  moved or deleted, so anything built on a release can still be rebuilt, and each change's past versions can be
  compared. The refs live apart from everyday branches, so git tools and agents can show or filter them out.
- **Visible.** `oxbow serve` renders the stack and its whole history from the repository, knowing Oxbow's
  records, refs and releases, so a person can see what the fork carries and how each change has moved.
- **Branches with roles, but no merges.** Like gitflow there is a working line, a release line and a record of
  releases; unlike gitflow, they are moved by rebasing and promotion, never joined by merge commits.

## Two modes

Oxbow keeps a base plus a stack of changes in waves. What the base is gives it two modes.

```mermaid
flowchart TB
    subgraph own ["Independent mode"]
        direction BT
        r["your last release<br/>tag v1.4"] --> ms["main<br/>the changes since, in waves"]
        ms --> nr["your next release<br/>tag v1.5"]
        ms -. "a cut of the fixes" .-> pr["a patch for v1.4<br/>or a backport"]
    end
    subgraph fork ["Fork mode"]
        direction BT
        u["upstream's release<br/>never touched"] --> fs["the stack<br/>your changes, in waves"]
        fs --> fr["the fork's release"]
        fs -. "a change at a time,<br/>on upstream's terms" .-> up["offered upstream"]
    end
```

- **Fork mode.** The base is upstream's release, and the stack is what the fork carries. The stack shrinks as
  upstream accepts its changes.
- **Independent mode.** The base is the project's own last release, and the stack is everything merged since. The
  stack is emptied at each release, except for what was held back
  ([design/delivery.md](design/delivery.md)).

## History is a draft until it ships

Oxbow is not afraid of rewriting history. Most workflows treat the default branch as a record that must never
change, so it fills up in the order work happened to finish: a feature, then a fix it needs, then a fixup of the
fix, then a rename that touches everything. Oxbow treats unreleased history as a draft. The default branch is a
suggestion of what may land. Changes are staged onto it, then reorganised by type and risk before a release. Only
a release is history, and it is never rewritten.

```mermaid
flowchart LR
    subgraph landed ["main, as it landed"]
        direction BT
        l1["feat: big reader"] --> l2["fix: null dates"] --> l3["rename x"] --> l4["fixup! fix: null dates"] --> l5["feat: small option"]
    end
    subgraph shaped ["main, reshaped for v1.5"]
        direction BT
        b["v1.4"] --> s1["fix: null dates<br/>inner wave, fixup folded"] --> s2["feat: small option<br/>features"] --> s3["rename x<br/>regenerated last"]
        s3 --> t["tag v1.5<br/>frozen"]
        s3 -.-> h["feat: big reader<br/>held back for v1.6"]
    end
    landed == "fold, order, cut" ==> shaped
    classDef held stroke-dasharray:5 5
    classDef frozen stroke-width:3px
    class h held
    class t,b frozen
```

The waves are the order of type and risk. The safest changes sit innermost, closest to the last release, and the
most aggressive sit outermost. So a release is a cut through the waves: everything up to the line ships, and what
lies beyond it waits. A fix can ship as a patch without the features above it, because nothing inner depends on
anything outer. Every rewrite takes a backup first, so the draft can be reshaped as often as needed and nothing is
lost.

## What Oxbow is not

- **Not a merge workflow.** It never merges upstream in; a fork that wants merges wants different tools.
- **Not a host or a service.** It runs where the repository is, with git as its only store; `oxbow serve` is a
  local view, not a server holding state.
- **Not a patch-file manager.** Changes are commits with records, not `.patch` files outside the history.
- **Not an automatic contributor.** It never opens an issue or pull request upstream itself; it prepares the
  material and a person sends it.

## Who it is for

A small team, or one maintainer, who forks an open-source project they do not control and wants their changes to
end up upstream. Upstream is the intended home for every change; the fork exists because the people who need the
changes cannot wait. Few people maintain it, so the tool enforces the process rather than anyone remembering it,
and coding agents do much of the work, so every rule is checkable by a machine and every change is recorded well
enough to be re-made from its record.

In independent mode, it is also for a project of its own whose maintainer would rather choose what ships than
ship what happened to merge: patch releases cut from the fixes alone, features held back, and backports made by
replaying the same changes onto an older release.

It is built for one base and one stack per repository, of tens to low hundreds of changes.

It is not for:

- **Long-lived product forks** that diverge for good (distributions, vendor kernels). They carry their changes
  indefinitely, and have quilt and Debian's patch queues for it.
- **Stacked pull requests on your own repository** (Graphite, ghstack, gh-stack): temporary review units against
  code you own.
- **Mirrors** that only sync upstream and carry nothing of their own.

## Principles

- **Checked, not remembered.** Every rule is enforced by `oxbow check` and CI. A rule that cannot be checked is
  not a rule.
- **Derived, not curated.** Order, numbers, indexes and regenerated changes are computed from records and
  recipes; nothing is kept in step by hand.
- **The record is the change.** A change can be re-made from its record alone on new upstream code.
- **Nothing is lost.** Backups before rewrites, immutable history after releases.
- **Smallest change, in upstream's style.** Every line touched is a line that can conflict and a line upstream
  has to review.
- **Readable by people and agents alike.** Plain git, Markdown with schema-checked frontmatter, one short TOML
  file.
- **Same result everywhere.** Pinned tools, no shell, native binaries on Windows, macOS and Linux.

## Success

- Lake.Parquet rebaselines and releases with `oxbow` alone ([roadmap.md](roadmap.md)).
- A rebaseline is routine: replayed waves either apply or stop with a change named; regenerated waves never
  conflict.
- Any released version of the fork, and any change in it, can be rebuilt and compared years later.
- Inner-wave changes go upstream without first being untangled, and the stack shrinks as upstream takes them.
- A second fork, in another language, adopts Oxbow without changes to Oxbow's core.

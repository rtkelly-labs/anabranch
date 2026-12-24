---
type: design
title: "Delivery from a release"
description: "Oxbow on a long-lived project of its own: the last release is the base, and the changes since are a stack reshaped before the next one."
status: draft
tags: [oxbow, waves, layering, refs, history, lifecycle, agents, cli, ci]
generated:
  by: claude-opus-5.5
  at: 2026-11-25
sources:
  - resource: https://github.com/rtkelly-labs/oxbow/issues/36
    title: "Oxbow delivers Oxbow"
    author: human:rtkelly13
---

# Delivery from a release

This document proposes how Oxbow's model applies to a long-lived project that is not a fork. Nothing here is
decided.

A fork keeps upstream plus a stack of changes. A project of its own has no upstream, but it has a last known
good point: its last release. Oxbow treats that release as the base. The changes merged since are the stack. They
build up between releases, and are reshaped before the next one. At release, the stack becomes the new base. A new
stack starts, holding only what was held back.

This is Oxbow's independent mode. Its stance is that unreleased history is a draft. The default branch, `main`, is
a suggestion of what may land, not a record of what shipped. Changes are staged onto it as they finish, then
reorganised by type and risk before a release: rewritten, reordered, folded or held back. Only a release is
history, and a release is never rewritten.

## The structure

```mermaid
flowchart BT
    base["Base: tag v1.4<br/>the last release"]
    subgraph stack ["main: the changes since v1.4, rewritten freely"]
        direction BT
        w1["Inner waves<br/>fixes, API fixes"]
        w2["Middle waves<br/>tests, features, performance"]
        w3["Outer waves<br/>removals, tooling"]
        w4["Regenerated waves<br/>identity, formatting"]
        w1 --> w2 --> w3 --> w4
    end
    base --> w1
    w4 --> head["Head of main"]
    head -. "oxbow stage<br/>a cut" .-> cand["release/v1.5<br/>candidate"]
    cand -. "oxbow release" .-> tag["tag v1.5"]
    cand -. "oxbow release" .-> hist["refs/oxbow/history/v1.5/*<br/>never moved"]
    tag -. "the next base" .-> base
```

In a fork, [refs.md](refs.md) makes `main` the released line and `stack` the working one. Independent mode swaps
that. The default branch is where work lands, so it is the working line, and the released line is the tags:

| Ref | Role in independent mode | Rewritten |
|---|---|---|
| tag `v1.4` | The base: the last release, what the stack is replayed on | Never |
| `main` | The changes since the base. Pull requests merge here. Oxbow force-pushes it when it reshapes it | Freely, until a release |
| `release/<version>` | A candidate: the base plus a cut of `main`, made by `oxbow stage`, checked by CI | Never: a new candidate gets a new name |
| tag `v1.5` | The release, made by `oxbow release` from a green candidate | Never |
| `refs/oxbow/history/<version>/*` | The stack and each change as released | Never, and never deleted |
| `refs/oxbow/backup/<time>` | `main` before each rewrite | Never; pruned after a set age |

Rewriting `main` is safe because nothing released is touched. Every rewrite takes a backup first. A release is
a tag and history refs, and neither ever moves. Anyone who needs a stable branch follows the tags, not `main`.

On GitHub, this fits a ruleset that blocks direct pushes to `main` but allows force-pushes: pull requests land
by squash, and Oxbow reshapes.

## A change between releases

A pull request is one change. It targets `main`, carries a record in `changes/<slug>.md`, and is squash-merged.
The record names its wave and what it depends on. A follow-up to a merged change is a `fixup!` commit, merged the
same way, and folded before release.

```mermaid
flowchart LR
    pr["Pull request<br/>one change and its record"] --> check{"oxbow check<br/>oxbow verify"}
    check -- "0: ok" --> merge["Squash-merged<br/>onto main"]
    check -- "1: problems" --> pr
    merge --> more["More changes,<br/>fixups and follow-ups"]
    more --> reshape["Reshape before release"]
```

Between releases the stack may be untidy. Fixups wait to be folded. A change may sit above one it should follow.
`oxbow check` reports these as findings; it refuses only what breaks the rules, such as a dependency on an outer
wave.

## Reshaping before a release

Reshaping turns the merged history into the stack that is released. Each step keeps the final tree, so the
code that was tested is the code that ships.

```mermaid
sequenceDiagram
    actor M as Maintainer or agent
    participant O as oxbow
    participant S as main
    participant CI
    M->>O: oxbow fold
    O->>S: backup, then fold each fixup into its change
    M->>O: oxbow order
    O->>S: backup, then put the changes in derived order, wave by wave
    alt a conflict
        O-->>M: exit 3, the change and the files
        M->>O: resolve, git add, then --continue (or --abort)
    end
    O->>O: the final tree is unchanged, or the stack is put back
    M->>O: oxbow check, oxbow verify --all
    M->>O: oxbow stage
    O->>CI: release/v1.5
    CI-->>M: green
    M->>O: oxbow release
    O->>S: the tag and history refs, then main is replayed on the tag with what was held back
```

Reshaping may also hold a change back. A change in an outer wave can be dropped from the candidate and kept on
`main` for the next release. Strict layering is what allows this: nothing inner depends on it.

## Waves in a project of its own

Waves keep their meaning from [waves.md](waves.md), and gain one use. The inner waves are what is safest to ship
first.

- **A patch release** takes only the inner waves. Its candidate is the base plus the fixes, without the features
  above them.
- **A held-back feature** sits in an outer wave. It waits on `main` while the inner waves ship.
- **Regenerated waves** run last, as on a fork. A formatting pass or a version bump is re-made from its recipe
  at each release, not carried as a diff.

A release line is a fork of a tag. `release/1.4.x` takes tag `v1.4` as its base, and its stack is a cut of the
changes on `main`, described next.

## Cuts: re-shuffling the deck

The stack is a deck of changes, and its order is derived, not fixed. That makes any cut a replay. A cut is a
chosen set of changes replayed onto an earlier point in the chain: the previous release, or an older one still
supported.

- **A patch cut** takes the bug fixes. On `v1.4` it makes `v1.4.1`.
- **A minor cut** takes the fixes and the small additions, and leaves the large features. On `v1.4` it makes
  `v1.5`, while the rest waits for `v1.6` or `v2.0`.
- **A backport** is the same cut on an older line: the fixes from `main`, replayed onto `v1.3` for `v1.3.x`.

```mermaid
flowchart LR
    subgraph deck ["stack: merged since v1.4, in derived order"]
        direction BT
        f1["fix: a<br/>api_fixes"] --> f2["fix: b<br/>api_fixes"]
        f2 --> s1["feat: small c<br/>features, needs a"]
        s1 --> big["feat: big d<br/>features"]
        big --> rm["remove: e<br/>removals"]
    end
    f1 & f2 -. "patch cut" .-> p["v1.4 + a, b<br/>v1.4.1"]
    f1 & f2 & s1 -. "minor cut" .-> m["v1.4 + a, b, c<br/>v1.5"]
    f1 & f2 -. "backport" .-> b["v1.3 + a, b<br/>v1.3.x"]
```

A cut is safe when it is closed: every change it takes has its dependencies in the cut, or in the base. Strict
layering makes the common cuts closed by construction. The inner waves never depend on outer ones, so "every wave
up to `api_fixes`" is always a valid cut. A cut that reaches into an outer wave, such as a single small feature,
takes that change and what its record says it depends on. `oxbow check` refuses a cut that is not closed.

A replay onto an older point can conflict, because the older code differs. That is a stop like any other: exit 3,
resolve, `--continue`. The fix made for the older line is recorded on that line, under the same slug, so the
change is one change with a history on each line it shipped in.

Nothing is cherry-picked by hand, and nothing is merged back. Each line is its base plus a cut of the same deck,
replayed in the same derived order. When the deck changes, the cuts are made again.

## The change graph

The stack is a list, but the changes are a graph. Each record names what its change depends on. Those are the
edges, and the derived order is one walk of the graph. A cut is a set of nodes closed under its edges. So the
graph, not the list, is the picture to draw.

Oxbow would generate the graph from the records, with a proposed `oxbow graph`. It writes Mermaid by default,
plain text under an agent or with `--plain`, and nodes and edges with `--json`. Each wave is a subgraph. Each edge
points from a change to what it depends on. Each node is classed by its wave and by its place in a cut.

```mermaid
flowchart BT
    subgraph api_fixes
        a["fix_null_dates"]
        b["fix_utf8_names"]
    end
    subgraph features
        c["add_small_option"]
        d["add_big_reader"]
    end
    subgraph removals
        e["remove_old_api"]
    end
    c --> a
    d --> a
    d --> b
    e --> d
    class a,b,c cut
    class d,e held
    classDef cut stroke-width:3px
    classDef held stroke-dasharray:5 5
    click a "../../changes/fix_null_dates.md"
```

Here the minor cut takes `fix_null_dates`, `fix_utf8_names` and `add_small_option`. It is closed: the small option
needs only a fix that is in the cut. `add_big_reader` and `remove_old_api` are held back.

### Making it read well

The rtkelly-labs `mermaid-toolkit` renders Mermaid to static SVG at build time through Pele, and themes it with
CSS custom properties. Its approach carries over:

- **Semantic classes, not colours.** The generated Mermaid names what a node is: its wave, `cut`, `held`,
  `remade`, `superseded`. It sets no colours. A renderer maps each class to a token: the waves to
  `--pele-series-1` to `--pele-series-8`, in order from inner to outer. The design system decides the colours, and
  dark mode follows without re-rendering. The `classDef` lines are a plain fallback for GitHub, which renders
  Mermaid itself.
- **The diff classes show change between two stacks.** The toolkit marks nodes `pele-diff-added`,
  `pele-diff-removed` and `pele-diff-modified` by their ids. Slugs are stable ids, so two graphs compare directly:
  the stack before and after a reshape; `history/v1.4` against `history/v1.5`; a rebaseline's review, where a
  superseded change is removed and an adapted one modified.
- **Links to records.** Each node links to its record, by `click`. In `oxbow serve`, or in a published docs site,
  the graph is the way into the changes.
- **A lightbox for large stacks.** Lake.Parquet has 87 changes. Its graph is read in a full-screen lightbox, with
  a wave subgraph or a cut drawn on its own in the page.
- **Text for terminals and agents.** The toolkit renders a flowchart as Unicode box drawing. The same graph,
  as text, is what `oxbow graph --plain` prints and what an agent reads. The `--json` form carries the edges
  exactly.

## What keeps the rewrites safe

Rewriting `main` freely is only safe if every rewrite is checked by a machine, the same way each time. Two things
work together.

- **The root fix.** A problem in a change is fixed in that change: a `fixup!` folded into it, not a patch on top.
  Each change then stays correct on its own, which is what lets a cut take it without what came after it.
- **Deterministic checks.** Each reshape proves it changed nothing it should not have:

| Invariant | Checked by |
|---|---|
| Nothing is lost: the old `main` is kept before every rewrite | A backup ref, written first |
| A reshape keeps the result: the final tree is unchanged | `oxbow order` and `oxbow fold`. `order` puts the branch back if the tree changed |
| The rules hold: records, waves, layering, order | `oxbow check` |
| Each change builds and passes alone, on the base | `oxbow verify`, on `change/<slug>` |
| A cut is closed: everything it takes, its dependencies come too | `oxbow check` on the cut |
| A cut ships what was tested | `oxbow stage` makes the candidate. CI must pass on it before `oxbow release` |
| The stack can be rebuilt: base, records and recipes give the same tree again | Regenerated waves, from pinned recipes |

The first three are written, in open pull requests. The rest are designed, not built.

## The interactivity model

Every command reports in the same way, to a person, an agent or CI ([agents.md](agents.md)).

```mermaid
stateDiagram-v2
    [*] --> Running
    Running --> Ok: exit 0
    Running --> Problems: exit 1, findings
    Running --> CouldNotRun: exit 2
    Running --> Stopped: exit 3, a decision is needed
    Stopped --> Running: --continue
    Stopped --> [*]: --abort, put back
    Ok --> [*]
    Problems --> [*]
    CouldNotRun --> [*]
```

| Who | Output | At a stop |
|---|---|---|
| A person | Rich text in a terminal; `oxbow serve` to read the stack | Resolves the files, then `--continue` |
| An agent | Plain text, or `--json`; `oxbow next` names the next step | Resolves what it can, and asks about the rest |
| CI | `--json`, unattended | Opens a draft pull request naming the change and what is needed |

A stopped command keeps its state under `.git/oxbow/`, so a stop survives a closed terminal. A person can pick up
where an agent or CI stopped.

## Over many releases

```mermaid
%%{init: {"gitGraph": {"mainBranchName": "releases"}}}%%
gitGraph
    commit id: "v1.3" tag: "v1.3"
    commit id: "v1.4" tag: "v1.4"
    branch main
    commit id: "feat: b"
    commit id: "fix: a"
    commit id: "rename x"
    commit id: "fixup! fix: a"
    commit id: "feat: c"
    checkout releases
    branch release/1.5
    commit id: "fix: a, folded"
    commit id: "feat: c, in order"
    commit id: "rename x, regenerated" tag: "v1.5"
    checkout releases
    branch release/1.4.x
    commit id: "fix: a, backported" tag: "v1.4.1"
```

`releases` stands for the tags; it is not a branch. `main` is drawn as it landed, in the order the work finished.
Each release line is a cut of it, reshaped: the fixup folded, the rename regenerated, `feat: b` held back. After
`v1.5`, `main` is replayed on the tag and holds only `feat: b`.


Over the years:

- **Each release starts a new stack.** It holds only what was held back. The stack is one release's work,
  not the project's history.
- **History refs keep every release's stack.** `refs/oxbow/history/v1.5/<change>` holds each change as released,
  so a change can be found by its slug long after.
- **The waves settle.** A project starts with the inner waves and adds outer ones as it needs them. The wave
  configuration lives on the stack, so a change to it is reviewed like any change.
- **Adoption exceptions only shrink.** A project that adopts Oxbow mid-life starts with exceptions for its
  existing tangles. Each release can retire some.
- **Release lines are stacks too.** Each supported line is its tag plus a cut of the deck.

## What differs from a fork

| | A fork | A project of its own |
|---|---|---|
| Base | Upstream's release | The project's last release |
| The base moves | When upstream releases: a rebaseline, with conflicts | When the project releases: `main` is replayed on the new tag, with what was held back |
| The stack | Kept for years, shrinking as upstream accepts changes | Kept for one release; only held-back changes carry over |
| Upstream lifecycle | `fork-only` to `released` | Not used |
| Rebaselining | Replays the stack on newer upstream | `main` replays only what was held back; a release line replays its cut when the deck changes |

## Open questions

- Do people who consume `main` directly need a stable branch as well as the tags, such as `released`?
- Does independent mode need a decision amending the roles in refs.md, or is it a setting in `oxbow.toml`?
- Is a held-back change dropped from the candidate by a command, or by a status in its record?
- How is a cut named: by waves (`--through api_fixes`), by slugs, or by a status in each record?
- Where does a line's own resolution of a change live: in the change's record, or a record per line?
- Does a project need `oxbow.toml` to name its base as a tag pattern, in place of an upstream remote?
- Does `oxbow serve` render the graph itself, or embed SVG built by the toolkit? Pele is JavaScript, and Oxbow is
  native .NET.
- Does Pele honour `classDef` and `class`, or does the toolkit need to add the classes, as it adds the diff classes?

---
type: log
title: "Log"
description: "What changed in the Oxbow documents, by date."
status: stable
tags: [oxbow, log]
generated:
  by: claude-opus-5.5
  at: 2026-11-03
---

# Log

## 2026-12-24

- Decision 25: Oxbow is renamed Anabranch, because `Oxbow` on NuGet now belongs to another project. Replaces
  decision 21. The rename itself follows once pull requests #49, #50 and #51 land.

## 2026-12-14

- `oxbow check-pr` and `oxbow verify`, described in [design/ci.md](design/ci.md): what Lake.Parquet's CI used
  Lake.Stack for.
- `oxbow fold` writes its own todo, so a fixup whose subject carries a pull request's number folds; it writes a
  backup first, puts the branch back when the final tree changes, and takes the shared exit codes
  ([design/folding.md](design/folding.md)).

## 2026-11-23

- `oxbow fold`: folds `fixup!`, `squash!` and `amend!` commits into their changes on the same base, and checks
  the final tree is unchanged. The `keyed-lines` merge rule merges a one-object-per-line JSON file entry by
  entry. Proposed in [design/folding.md](design/folding.md), pending the maintainer's decision.

## 2026-11-03

- Repository created, with the README and a vision skeleton.
- Vision written through a design session: the problem, audience, history model, rebaseline cadence,
  principles and success.
- Decisions 1 to 19: .NET and native AOT; slug identity and derived order; `oxbow serve` with the rtkelly-labs
  design system; waves, strict layering and adoption exceptions; recipes, strategy tiers and packs in any
  language; `oxbow.toml` and Markdown with frontmatter; a source-generated TOML library; milestone 1;
  upstreaming on upstream's terms; rebaselining that looks for upstream's own solutions, with `--continue`;
  agents; release versioning; CI.
- Documents organised as an OKF bundle: design under `design/`, one file per decision under `decisions/`.
- Open-source foundation: licence, contributing guide, AI policy, code of conduct, security policy, issue and
  pull request templates, agent instructions.
- Decision 20: Oxbow 1.0 as the goal, milestone 0 added, the repository private for now. Decision 21:
  packages and namespaces are plain `Oxbow`.
- Document checks: a frontmatter schema per `type`, a controlled list of types and tags, and a link and anchor
  check, in `eng/DocsCheck`. `status` is OKF's `draft`, `stable` or `deprecated`. The code of conduct gains
  its `generated` field.
- Decision 22: central package management, updated by Renovate; Paket and Dependabot not chosen.
- Decision 23: System.CommandLine for arguments, Spectre.Console for output, plain under agents, CI and pipes,
  with `--plain` and `--rich`. Decision 24: the command's behaviour is specified as Reqnroll features.
- CI runs on Windows and Linux; macOS only on a pull request labelled `regression` or a run by hand.
- A release may be a prerelease tag such as `v0.0.1-alpha.1`; an agent pushes a tag only when the maintainer asks.
- 2026-12-14: [Testing](design/testing.md) added: the lanes (behaviour, property, fuzz, fixture, simulation, dogfood,
  mutation, guardrails), the fixture project `eng/Fixture` and its pinned `fixture/*` branches, and the negative
  cases in `tests/negative-cases.json`.
- 2026-12-24: fixture tests added for a merge driver of the repository's own (git config and `.git/info/attributes`):
  `order` merges with it, with or without a merge rule, and a `fold` whose driver changes the final files is refused.

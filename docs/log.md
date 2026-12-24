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

## 2026-11-25

- Independent mode: unreleased history is a draft. The default branch is a suggestion of what may land; changes
  are staged onto it and reorganised by type and risk before a release, and only a release is never rewritten.
  The vision gains the two modes and a diagram of a draft reshaped into a release. Proposed in
  [design/delivery.md](design/delivery.md), pending the maintainer.

## 2026-11-23

- Delivery from a release: a project of its own takes its last release as the base, and reshapes the changes
  merged since before the next. Patch and minor releases, and backports, are cuts of that stack replayed onto an
  earlier release. The changes are drawn as a directed graph of their dependencies,
  generated from the records. Proposed in [design/delivery.md](design/delivery.md), pending the maintainer.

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

---
okf_version: 0.2
type: index
title: "Oxbow documentation"
description: "The Oxbow knowledge bundle: vision, design, decisions, roadmap and how to contribute."
status: stable
tags: [oxbow, index]
generated:
  by: claude-opus-5.5
  at: 2026-11-03
---

# Oxbow documentation

This folder is an [Open Knowledge Format](https://github.com/GoogleCloudPlatform/knowledge-catalog/blob/main/okf/SPEC.md)
(OKF 0.2) bundle: Markdown files with YAML frontmatter, linked into a graph that people and agents read the same
way. Every file has a `type` and says who wrote it (`generated.by`); a decision also says who made it
(`decided.by`). Agent-written content that a person has checked carries `verified`.

## Start here

| | |
|---|---|
| [Vision](vision.md) | Why Oxbow exists, what it is and is not, who it is for |
| [Roadmap](roadmap.md) | Milestone 1: Lake.Parquet runs on Oxbow |
| [Decisions](decisions/index.md) | Every decision, dated, with why |
| [Log](log.md) | What changed in these documents, by date |

## Design

| | |
|---|---|
| [Changes](design/changes.md) | A change's identity (its slug) and the stack's derived order |
| [Waves](design/waves.md) | Layering changes from small fixes outwards; the standard waves |
| [Recipes](design/recipes.md) | Regenerating mechanical changes; strategies and packs in any language |
| [Rebaselining](design/rebaselining.md) | Moving onto newer upstream; upstream's own solutions; `--continue` |
| [Folding](design/folding.md) | `oxbow fold`: fixups folded into their changes; files merged entry by entry |
| [Upstreaming](design/upstreaming.md) | A change's lifecycle upstream, on upstream's terms |
| [Branches and refs](design/refs.md) | The refs Oxbow keeps, and which are immutable |
| [Configuration](design/configuration.md) | `oxbow.toml`, Markdown with frontmatter, versioning |
| [Agents](design/agents.md) | `--json`, `oxbow next`, the generated `AGENTS.md` section, the skill |
| [CI](design/ci.md) | CI-agnostic commands; GitHub Actions as the first-class integration |
| [Testing](design/testing.md) | The test lanes, the fixture project, the negative cases, replaying a failure |

## Contributing

| | |
|---|---|
| [Contributing](CONTRIBUTING.md) | How to propose and make a change |
| [AI policy](AI_POLICY.md) | How AI tools may be used here, and how that is disclosed |
| [Code of conduct](CODE_OF_CONDUCT.md) | Contributor Covenant 2.1 |
| [Security](SECURITY.md) | Reporting a vulnerability privately |

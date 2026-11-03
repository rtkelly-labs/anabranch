---
type: design
title: "Agents"
description: "How coding agents drive Oxbow: --json, oxbow next, a generated AGENTS.md section and a skill."
status: draft
tags: [oxbow, agents, json, cli]
generated:
  by: claude-opus-5.5
  at: 2026-11-03
sources:
  - resource: https://claude.ai/code/session_01Mdbr1xrN7Re6J4hbdfbCou
    title: Design session
    author: human:rtkelly13
---

# Agents

Coding agents do much of a fork's work, so Oxbow is built to be driven by them as well as by people.

- **`--json` on every command.** Output follows a JSON Schema published with Oxbow, like the frontmatter schemas,
  so agents (and people with `jq`) query results instead of scraping text:
  `oxbow status --json | jq '.changes[] | select(.wave == "format_fixes" and .upstream == "candidate") | .slug'`.
  Exit codes say whether a command succeeded, found problems, or stopped for a decision.
- **`oxbow next`** lists what needs doing now, most urgent first, each with the exact command to run: a stopped
  rebaseline (`oxbow rebaseline --continue`), changes under review, adoption exceptions to re-make, candidates to
  prepare, records that fail their schema.
- **A generated section in the fork's `AGENTS.md`.** `oxbow init` writes this fork's rules, waves and commands
  between markers; `oxbow check` fails when it no longer matches `oxbow.toml`, so it cannot drift. The rest of
  `AGENTS.md` stays the fork's own.
- **A skill shipped with Oxbow** teaching the workflow: writing a record, choosing a wave, re-making a change from
  its record, reviewing a change upstream may have superseded. A maintainer pack can extend it.

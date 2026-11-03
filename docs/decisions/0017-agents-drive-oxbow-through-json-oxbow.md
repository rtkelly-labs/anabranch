---
type: decision
title: "Agents drive Oxbow through --json, oxbow next, a generated AGENTS.md section and a skill"
description: "Every command takes `--json`, with published schemas; `oxbow next` lists what needs doing with the command for each; `oxbow init` writes a section of the fork's `AGENTS.md` that `oxbow check` keeps in step; Oxbow ships a skill for its workflow."
status: stable
tags: [oxbow, decision]
decided:
  by: human:rtkelly13
  at: 2026-11-03
generated:
  by: claude-opus-5.5
  at: 2026-11-03
sources:
  - resource: https://claude.ai/code/session_01Mdbr1xrN7Re6J4hbdfbCou
    title: Design session
    author: human:rtkelly13
---

# 17. Agents drive Oxbow through `--json`, `oxbow next`, a generated `AGENTS.md` section and a skill

Every command takes `--json`, with published schemas; `oxbow next` lists what needs doing with the command for
each; `oxbow init` writes a section of the fork's `AGENTS.md` that `oxbow check` keeps in step; Oxbow ships a
skill for its workflow. See [agents.md](../design/agents.md).

Why: hand-written instructions for agents drift (Lake.Parquet's `AGENTS.md` describes a port that does not
exist); structured output and generated, checked instructions do not.

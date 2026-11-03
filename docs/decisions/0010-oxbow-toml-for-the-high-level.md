---
type: decision
title: "oxbow.toml for the high-level configuration, detail under oxbow/"
description: "A fork's high-level configuration (upstream, cadence, prefix, waves, packs) is `oxbow.toml` at the repository root."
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

# 10. `oxbow.toml` for the high-level configuration, detail under `oxbow/`

A fork's high-level configuration (upstream, cadence, prefix, waves, packs) is `oxbow.toml` at the repository
root. Everything else Oxbow reads is Markdown with frontmatter checked against a published schema: records in
`changes/<slug>.md`, waves in `oxbow/waves/`, adoption exceptions in `oxbow/exceptions/`. Local packs and their
data live in `oxbow/packs/`. All of it is committed on the stack. See [configuration.md](../design/configuration.md).

Why: one short file says what the fork is and how it is run. Markdown with schema-checked frontmatter makes the
detail both data and documentation, read the same way by people, agents and Oxbow.

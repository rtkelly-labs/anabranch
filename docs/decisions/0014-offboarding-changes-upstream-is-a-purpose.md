---
type: decision
title: "Offboarding changes upstream is a purpose, on upstream's terms"
description: "Oxbow exists to keep the burden on upstream as low as possible while a fork (often built quickly with coding agents) carries changes, and to keep a viable path for those changes to be accepted upstream over the fork's life."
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

# 14. Offboarding changes upstream is a purpose, on upstream's terms

Oxbow exists to keep the burden on upstream as low as possible while a fork (often built quickly with coding
agents) carries changes, and to keep a viable path for those changes to be accepted upstream over the fork's
life. Waves exist so that small inner changes can genuinely be offered alone. Oxbow prepares a change for upstream
and tracks it to acceptance or refusal; it never sends anything itself. Each upstream's contribution policy is
recorded in `oxbow.toml`, including its stance on AI-assisted contributions, and Oxbow follows it: where such
contributions are refused, a change is re-made by a person before it is offered, rather than having its
attribution removed.

Why: a fork that cannot give changes back carries them forever; one that gives them back carelessly costs the
maintainer it depends on. Following each upstream's policy honestly is what keeps that path open.

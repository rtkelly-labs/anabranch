---
type: decision
title: "Packs come from Oxbow, from maintainers, or from the fork itself"
description: "Between Oxbow's own packs and a fork's local ones sits a maintainer pack: a maintainer's or organisation's opinionated strategies, shared across the forks they run, published and pinned like any tool."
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

# 9. Packs come from Oxbow, from maintainers, or from the fork itself

Between Oxbow's own packs and a fork's local ones sits a maintainer pack: a maintainer's or organisation's
opinionated strategies, shared across the forks they run, published and pinned like any tool. Oxbow treats all
three alike. This refines decision 8.

Why: a maintainer of several forks builds tools that are reusable to them but too specific for Oxbow; copying
them into each fork as local packs would let them drift.

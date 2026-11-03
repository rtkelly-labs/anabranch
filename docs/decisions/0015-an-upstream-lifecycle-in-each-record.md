---
type: decision
title: "An upstream lifecycle in each record"
description: "A change's record carries its upstream status: `fork-only`, `candidate`, `offered`, `accepted`, `released` or `declined`, each move made by an `oxbow upstream` command; a rebaseline drops changes upstream has released."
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

# 15. An upstream lifecycle in each record

A change's record carries its upstream status: `fork-only`, `candidate`, `offered`, `accepted`, `released` or
`declined`, each move made by an `oxbow upstream` command; a rebaseline drops changes upstream has released.
`oxbow upstream prepare` writes the material for a person to send. See [upstreaming.md](../design/upstreaming.md).

Why: a rebaseline has to know which changes upstream now carries, and the fork has to know what it still owes
an answer on. Kept in the records, both are checked and visible in `oxbow serve`.

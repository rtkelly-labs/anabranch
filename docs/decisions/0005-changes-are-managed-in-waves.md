---
type: decision
title: "Changes are managed in waves"
description: "Changes belong to waves, from fixes outwards to the most aggressive changes; a change may depend only on its own wave or an inner one, and the stack is applied wave by wave."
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

# 5. Changes are managed in waves

Changes belong to waves, from fixes outwards to the most aggressive changes; a change may depend only on its own
wave or an inner one, and the stack is applied wave by wave. Outer waves whose changes are a tool's output are
regenerated from a recipe at each rebaseline rather than replayed. See [waves.md](../design/waves.md).

Why: conflict and upstream value both follow how aggressive a change is. Layering by it keeps the fixes that
matter most cheap to carry, and stops formatting or renames from conflicting on every rebaseline.

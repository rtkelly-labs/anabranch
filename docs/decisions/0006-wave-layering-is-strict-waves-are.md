---
type: decision
title: "Wave layering is strict; waves are set up per fork and evolve on the stack"
description: "A dependency on an outer wave is refused by `oxbow check`."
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

# 6. Wave layering is strict; waves are set up per fork and evolve on the stack

A dependency on an outer wave is refused by `oxbow check`. A fork adopting waves records its existing outward
dependencies as named exceptions, which may only be removed. The waves are chosen with `oxbow waves init` and
kept in a configuration file on the stack, changed in the working copy like any other part of it.

Why: an inner wave is only worth having if its changes stand without the outer ones, which is what lets them go
upstream alone. Soft layering would let that erode one dependency at a time.

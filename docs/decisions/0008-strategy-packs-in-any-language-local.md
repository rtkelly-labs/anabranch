---
type: decision
title: "Strategy packs in any language, local or published, run through mise"
description: "A strategy pack may be written in any language with any toolchain."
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

# 8. Strategy packs in any language, local or published, run through mise

A strategy pack may be written in any language with any toolchain. The fork's configuration declares each pack's
command and toolchain versions, and Oxbow runs it through `mise exec`, which installs those versions on every
platform. Packs may live in the fork's repository, versioned with the stack, or be published and pinned.

Why: the strategies a fork needs most are often specific to it and written in whatever its maintainers know
best, not in the fork's language. Declaring the toolchain keeps them reproducible without making them
published products.

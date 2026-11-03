---
type: decision
title: "A source-generated TOML library, maintained with Oxbow"
description: "`oxbow.toml` is read by a TOML library maintained alongside Oxbow, binding TOML to typed classes through a source generator so that it works under native AOT."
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

# 11. A source-generated TOML library, maintained with Oxbow

`oxbow.toml` is read by a TOML library maintained alongside Oxbow, binding TOML to typed classes through a source
generator so that it works under native AOT. It starts as a project in Oxbow's repository and may be published
on its own.

Why: native AOT (decision 1) rules out reflection-based binding, and owning the library costs little next to
the source generators already being built for Parquet and Arrow. JSON with comments was the fallback.

---
type: decision
title: "Release versioning is the fork's choice; the upstream base is always recorded"
description: "`[release] versioning` in `oxbow.toml` is `derived` (the fork's own semver, bumps proposed from the records), `upstream` (upstream's version plus the fork's revision) or `manual`."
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

# 18. Release versioning is the fork's choice; the upstream base is always recorded

`[release] versioning` in `oxbow.toml` is `derived` (the fork's own semver, bumps proposed from the records),
`upstream` (upstream's version plus the fork's revision) or `manual`. Every release records the upstream version
and commit it is based on, and its notes are written from the records. See [configuration.md](../design/configuration.md).

Why: forks publish under different constraints (their own package name, or a drop-in for upstream's), so no one
scheme fits; what every fork needs is to know which upstream a release carries.

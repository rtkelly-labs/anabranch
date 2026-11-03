---
type: decision
title: "Packages and namespaces are plain `Oxbow`"
description: "NuGet packages are `Oxbow`, `Oxbow.Toml` and so on, with matching root namespaces and no organisation prefix. The command is `oxbow`."
status: stable
tags: [oxbow, decision, packaging]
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

# 21. Packages and namespaces are plain `Oxbow`

Every package Oxbow publishes has an ID starting `Oxbow`, with no organisation prefix: `Oxbow` for the
`dotnet tool`, `Oxbow.Core` for the library, `Oxbow.Toml` for the TOML library (decision 11). Root namespaces
match the package IDs. The command, the binaries and the configuration file are `oxbow`.

`Oxbow`, `Oxbow.Core`, `Oxbow.Tool` and `Oxbow.Toml` were all free on NuGet on 3 November 2026. The `Oxbow.*`
ID prefix is to be reserved on NuGet before the first release.

Why: the tool's name is the product, and an organisation or personal name in every ID and namespace adds
nothing a user needs. `RTKellyLabs` was considered and rejected.

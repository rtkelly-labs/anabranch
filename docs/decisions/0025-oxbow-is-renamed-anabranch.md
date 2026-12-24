---
type: decision
title: "Oxbow is renamed Anabranch"
description: "The product, packages, namespaces, command and configuration become Anabranch, because `Oxbow` on NuGet belongs to another project. Replaces decision 21."
status: stable
tags: [oxbow, decision, packaging, identity]
decided:
  by: human:rtkelly13
  at: 2026-12-24
generated:
  by: claude-code
  at: 2026-12-24
sources:
  - resource: https://claude.ai/code/session_01Mdbr21RtJLY6enwEGB6UM2
    title: Naming session
    author: human:rtkelly13
  - resource: https://www.nuget.org/packages/Oxbow
    title: Oxbow on NuGet, a Postgres-backed job queue
---

# 25. Oxbow is renamed Anabranch

The product is called Anabranch. This replaces [decision 21](0021-packages-and-namespaces-are-oxbow.md), and
changes the names, but nothing else, in [decision 10](0010-oxbow-toml-for-the-high-level.md):

| Now | Becomes |
|---|---|
| `Oxbow`, the `dotnet tool` | `Anabranch` |
| `Oxbow.Core`, `Oxbow.Toml` | `Anabranch.Core`, `Anabranch.Toml` |
| The `oxbow` command and binaries | `anabranch` |
| `oxbow.toml` and `oxbow/` | `anabranch.toml` and `anabranch/` |
| `rtkelly-labs/oxbow` | `rtkelly-labs/anabranch` |

Root namespaces still match the package IDs, and there is still no organisation prefix.

The rename is one mechanical commit, made after pull requests #49, #50 and #51 land and before the first release.
Until then the code and the other documents keep saying Oxbow. The `Anabranch.*` ID prefix is to be requested on
NuGet, and a first version published, soon after the rename.

Why: `Oxbow` was free on NuGet on 3 November 2026, but another project, a Postgres-backed job queue, published it
on 22 November. It also has `Oxbow.Cli`, which installs a command called `oxbow`, and `Oxbow.Abstractions`,
`Oxbow.Testing` and `Oxbow.EntityFrameworkCore`. A prefix such as `RTKellyLabs.Oxbow` would free the package ID
but leave the command clashing and the two projects easy to confuse. Nothing has been released, so a rename
costs least now.

An anabranch is a channel that leaves a river and rejoins it downstream, as a fork's changes leave upstream and
return to it. An oxbow lake never rejoins. `Anabranch`, `Anabranch.Cli`, `Anabranch.Core`, `Anabranch.Toml` and
`Anabranch.Tool` were all free on NuGet on 24 December 2026. The name is taken on npm.

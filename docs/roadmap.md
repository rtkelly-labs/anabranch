---
type: roadmap
title: "Roadmap"
description: "Milestone 1, Lake.Parquet runs on Oxbow, and what follows."
status: draft
tags: [oxbow, roadmap]
generated:
  by: claude-opus-5.5
  at: 2026-11-03
sources:
  - resource: https://claude.ai/code/session_01Mdbr1xrN7Re6J4hbdfbCou
    title: Design session
    author: human:rtkelly13
---

# Roadmap

## Milestone 1: Lake.Parquet runs on Oxbow

The first implementation already exists as `eng/lake/Lake.Stack` in rtkelly-labs/parquet-dotnet. The first
milestone extracts it and moves Lake.Parquet, its first fork, onto Oxbow.

1. **Library and command line.** Move `Lake.Stack` and its tests into Oxbow as a library and the `oxbow`
   command. Build the source-generated TOML library for `oxbow.toml`. Make the slug the identity, derive the order
   from dependencies with cycles refused, and publish the frontmatter schemas. Lake.Parquet's records already
   carry slugs (lake(0091)), so moving them off numbers is mechanical.
2. **Waves.** `oxbow waves init`, `edit` and `adopt`, strict layering with adoption exceptions, the built-in
   strategies, and regenerated waves. Lake.Parquet's `RenameNamespace.cs` and `StripMembers.cs` become its local
   pack. Adoption starts with 27 exceptions across 16 changes.
3. **`oxbow serve`.** The read-only web application, on the same library: an ASP.NET JSON API and a React
   interface built with `@rtkelly-labs/design-system`, embedded in the binary (decision 13).

**Done when** Lake.Parquet rebaselines and releases with `oxbow` alone, and `eng/lake/Lake.Stack` is deleted
from the fork.

## Later

- Re-make Lake.Parquet's 16 changes with outward dependencies, until it has no exceptions.
- A maintainer pack for the strategies shared across rtkelly-labs forks.
- A second fork, in another language, to prove the multi-language design.
- A static export of `oxbow serve` for CI to publish; actions in the web application.

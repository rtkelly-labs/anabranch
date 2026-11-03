---
type: roadmap
title: "Roadmap"
description: "The goal, Oxbow 1.0, and the four milestones that reach it: foundation, Lake.Parquet on Oxbow, no exceptions, a second fork."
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

## The goal: Oxbow 1.0

Oxbow is established when two real forks, in two languages, rebaseline and release with `oxbow` alone, anyone
with access can install it from a release, and every design document is stable (decision 20). The repository
stays private until a later decision.

## Milestone 0: foundation

The project stands on its own before any of the tool is moved in.

1. **Solution.** A .NET 10 solution: `Oxbow.Core` (the library), `Oxbow` (the command), `Oxbow.Toml`, and their
   tests (decision 21). Central package management, analyzers, and native AOT publishing on Windows, Linux and
   macOS.
2. **Document checks.** A schema for each document `type`'s frontmatter, a controlled list of `type` and `tags`,
   and a link check, run in CI.
3. **CI.** GitHub Actions: build, test, AOT publish on all three systems, commit subjects, document checks.
4. **Release.** git-cliff release notes; a tag produces the binaries, the `dotnet tool` and a GitHub release. A
   `0.0.1` that does nothing proves the pipeline. Reserve the `Oxbow.*` prefix on NuGet first.
5. **Repository.** Branch protection with linear history, the issue labels the forms use, private
   vulnerability reporting.
6. **Review.** The maintainer reviews each design document and marks it `stable`.

**Done when** `0.0.1` is released from CI, and every check runs on every pull request.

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

## Milestone 2: Lake.Parquet has no exceptions

Re-make Lake.Parquet's 16 changes with outward dependencies until none of its 27 adoption exceptions remain, and
publish the maintainer pack of strategies shared across rtkelly-labs forks.

**Done when** Lake.Parquet's strict layering holds with no exceptions.

## Milestone 3: a second fork, in another language

Move a fork in another language onto Oxbow, proving strategy packs in other toolchains run through `mise`.
Add a static export of `oxbow serve` for CI to publish.

**Done when** the second fork rebaselines and releases with `oxbow` alone.

## 1.0

The GitHub Action published, every design document `stable`, and the goal's conditions met.

## Later

- Actions in the web application.
- CI templates for services other than GitHub.

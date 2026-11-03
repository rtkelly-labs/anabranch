---
type: decision
title: "Central package management, updated by Renovate"
description: "Package versions live in `Directory.Packages.props` and Renovate proposes updates to them and to the pinned actions. Paket and Dependabot were considered and not chosen."
status: stable
tags: [oxbow, decision, packaging, ci]
decided:
  by: human:rtkelly13
  at: 2026-11-03
generated:
  by: claude-opus-5.5
  at: 2026-11-03
sources:
  - resource: https://github.com/rtkelly-labs/oxbow/pull/4
    title: "ci: build, test, AOT publish and document checks on every pull request"
    author: human:rtkelly13
---

# 22. Central package management, updated by Renovate

Every package version is in `Directory.Packages.props` (NuGet central package management), and `dotnet pack`
builds Oxbow's own packages. Renovate (`.github/renovate.json`) proposes updates to those versions and to the
GitHub Actions, which stay pinned to commit SHAs with the version in a comment. It proposes a release only once
it is seven days old, and groups the NuGet updates into one pull request.

Why: central package management is built into the SDK and needs no extra tool. Paket was considered: neither
Renovate nor Dependabot updates its files, and `dotnet pack` already builds the packages. Renovate was chosen
over Dependabot for its control over pinning, grouping and release age.

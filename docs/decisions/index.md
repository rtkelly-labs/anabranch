---
type: index
title: "Decisions"
description: "Every decision about Oxbow, dated, with why; one file each."
status: stable
tags: [oxbow, decision]
generated:
  by: claude-opus-5.5
  at: 2026-11-03
sources:
  - resource: https://claude.ai/code/session_01Mdbr1xrN7Re6J4hbdfbCou
    title: Design session
    author: human:rtkelly13
---

# Decisions

Each decision is one file: what was decided, when, by whom, and why. A later decision that changes one
says which. A new decision takes the next number.

| # | Decision | Date |
|---|---|---|
| 1 | [.NET, shipped as native AOT binaries and a `dotnet tool`](0001-net-shipped-as-native-aot-binaries.md) | 3 November 2026 |
| 2 | [A change is identified by its slug; order is derived from dependencies](0002-a-change-is-identified-by-its.md) | 3 November 2026 |
| 3 | [A web application renders the stack and its history](0003-a-web-application-renders-the-stack.md) | 3 November 2026 |
| 4 | [The web application is `oxbow serve`: local and read-only first](0004-the-web-application-is-oxbow-serve.md) | 3 November 2026 |
| 5 | [Changes are managed in waves](0005-changes-are-managed-in-waves.md) | 3 November 2026 |
| 6 | [Wave layering is strict; waves are set up per fork and evolve on the stack](0006-wave-layering-is-strict-waves-are.md) | 3 November 2026 |
| 7 | [Recipes in three tiers, pinned and run without a shell](0007-recipes-in-three-tiers-pinned-and.md) | 3 November 2026 |
| 8 | [Strategy packs in any language, local or published, run through mise](0008-strategy-packs-in-any-language-local.md) | 3 November 2026 |
| 9 | [Packs come from Oxbow, from maintainers, or from the fork itself](0009-packs-come-from-oxbow-from-maintainers.md) | 3 November 2026 |
| 10 | [`oxbow.toml` for the high-level configuration, detail under `oxbow/`](0010-oxbow-toml-for-the-high-level.md) | 3 November 2026 |
| 11 | [A source-generated TOML library, maintained with Oxbow](0011-a-source-generated-toml-library-maintained.md) | 3 November 2026 |
| 12 | [First milestone: Lake.Parquet runs on Oxbow](0012-first-milestone-lake-parquet-runs-on.md) | 3 November 2026 |
| 13 | [`oxbow serve` is built with the rtkelly-labs design system](0013-oxbow-serve-is-built-with-the.md) | 3 November 2026 |
| 14 | [Offboarding changes upstream is a purpose, on upstream's terms](0014-offboarding-changes-upstream-is-a-purpose.md) | 3 November 2026 |
| 15 | [An upstream lifecycle in each record](0015-an-upstream-lifecycle-in-each-record.md) | 3 November 2026 |
| 16 | [Rebaselining checks for upstream's own solutions, then replays outwards and stops at a conflict](0016-rebaselining-checks-for-upstream-s-own.md) | 3 November 2026 |
| 17 | [Agents drive Oxbow through `--json`, `oxbow next`, a generated `AGENTS.md` section and a skill](0017-agents-drive-oxbow-through-json-oxbow.md) | 3 November 2026 |
| 18 | [Release versioning is the fork's choice; the upstream base is always recorded](0018-release-versioning-is-the-fork-s.md) | 3 November 2026 |
| 19 | [CI-agnostic commands; GitHub Actions published as the first-class integration](0019-ci-agnostic-commands-github-actions-published.md) | 3 November 2026 |
| 20 | [Oxbow 1.0 is the goal, reached through milestones 0 to 3; the repository stays private for now](0020-oxbow-1-0-is-the-goal.md) | 3 November 2026 |
| 21 | [Packages and namespaces are plain `Oxbow`](0021-packages-and-namespaces-are-oxbow.md) | 3 November 2026 |
| 22 | [Central package management, updated by Renovate](0022-central-package-management-updated-by-renovate.md) | 3 November 2026 |
| 23 | [System.CommandLine for arguments; Spectre.Console for output, plain for agents](0023-system-commandline-for-arguments-spectre-console.md) | 3 November 2026 |
| 24 | [Behaviour is specified as Reqnroll features](0024-behaviour-is-specified-as-reqnroll.md) | 3 November 2026 |
| 25 | [Oxbow is renamed Anabranch](0025-oxbow-is-renamed-anabranch.md) (replaces 21) | 24 December 2026 |

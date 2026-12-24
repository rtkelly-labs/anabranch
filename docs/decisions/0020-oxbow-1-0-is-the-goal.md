---
type: decision
title: "Oxbow 1.0 is the goal, reached through milestones 0 to 3; the repository stays private for now"
description: "1.0 is two forks in two languages running on Oxbow alone, installable from a release, with reviewed documents. Milestone 0 lays the foundation first. The repository stays private until a later decision."
status: stable
tags: [oxbow, decision, roadmap]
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

# 20. Oxbow 1.0 is the goal, reached through milestones 0 to 3; the repository stays private for now

Oxbow 1.0 is reached when two real forks, in two languages, rebaseline and release with `oxbow` alone, anyone
with access can install it from a release, and every design document is stable. The way there is four
milestones: 0, the foundation; 1, Lake.Parquet runs on Oxbow (decision 12); 2, Lake.Parquet has no adoption
exceptions; 3, a second fork in another language. See [roadmap.md](https://github.com/rtkelly-labs/oxbow/blob/a83fa862bf2ce1a94efe6e5f6b86c95c948eb29d/docs/roadmap.md).

The repository stays private. Making it public is a later decision.

Why: milestone 1 assumed a solution, CI, a release pipeline and repository settings that did not exist. Naming
the end state says when the project is established, not only when its first fork moves over.

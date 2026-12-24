---
type: guide
title: "Contributing to Oxbow"
description: "How to propose and make a change to Oxbow."
status: stable
tags: [oxbow, contributing]
generated:
  by: claude-opus-5.5
  at: 2026-11-05
---

# Contributing to Oxbow

Thank you for your interest. Oxbow is being designed in the open: the [vision](vision.md) and
[decisions](decisions/index.md) say what it is and why, and the [roadmap](roadmap.md) says what comes next.

Everyone follows the [code of conduct](CODE_OF_CONDUCT.md) and the [AI policy](AI_POLICY.md).

## Decisions come first

A change that needs a decision the documents do not make (a new rule, a new command, a change to the record
format or the process) starts as a decision: an issue, or a pull request adding `docs/decisions/NNNN-<title>.md`
with what is decided and why, and a line in [log.md](log.md). The code follows once it is agreed.

## Making a change

1. Branch from `main`: `feat/<name>`, `fix/<name>`, `docs/<name>` or `chore/<name>`.
2. Keep history linear: rebase on `main`, never merge it in.
3. Write commit subjects and pull request titles as [Conventional Commits](https://www.conventionalcommits.org)
   (`feat(waves): record adoption exceptions`); release notes come from them.
4. Prove it: a test that fails without the change, run as CI runs it (`dotnet test`). A change to what a
   command does is a scenario in `tests/Oxbow.Tests/Features/`. A performance claim needs
   BenchmarkDotNet numbers.
5. Update the documents the change affects, and their frontmatter, in the same pull request.
6. Fill in the pull request template. Pull requests are squash-merged.

## Deeper test runs

Two labels run slower checks on a pull request. Neither is required; both also run by hand.

- **`mutation`** runs [Stryker.NET](https://stryker-mutator.io/docs/stryker-net/introduction/) on `Oxbow.Core`, in
  about two minutes. Use it on a pull request that changes the stack, wave or rebaseline rules. The score and the
  surviving mutants are in the job summary, and the full report is an artifact. A new surviving mutant is a prompt
  to review the tests, not a gate. Stryker runs with its default vstest runner, since its Microsoft Testing
  Platform runner fails on this repository. Under Stryker `EveryTypeIsInTheRootNamespace` fails, because Stryker
  adds its own types; it is skipped and does not count.
- **`properties`** runs the property tests in `Oxbow.Core.Tests` with 10,000 sequences each instead of 100, within
  15 minutes. It also runs weekly. A failure puts CsCheck's seed in the job summary; set `CsCheck_Seed` to that
  seed to reproduce it locally.

Remove a label when you are done with it: while it stays, every push runs the check again.

## Documents

`docs/` is an [OKF bundle](index.md): every Markdown file starts with frontmatter (`type`, `title`,
`description`, `status`, `tags`, `generated`). When you write or substantially change a document, set
`generated.by` to who wrote it (`human:<github-login>`, or `<model>/<version>` for an agent), and add `verified`
with your login and the date when you have checked agent-written content.

Each `type` has a schema, and `type` and `tags` come from a controlled list, all in
[eng/DocsCheck](../eng/DocsCheck/vocabulary.json); add a tag there before you use it.
`dotnet run --project eng/DocsCheck` checks the frontmatter and every relative link and anchor, as CI does.

## Reporting issues

Use the [bug report](../.github/ISSUE_TEMPLATE/bug_report.yml) or
[feature request](../.github/ISSUE_TEMPLATE/feature_request.yml) forms. Report security problems privately, as
[SECURITY.md](SECURITY.md) describes.

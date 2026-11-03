---
type: decision
title: "Behaviour is specified as Reqnroll features"
description: "What the `oxbow` command does is written as Gherkin features run by Reqnroll on MSTest. Internals keep plain MSTest tests."
status: stable
tags: [oxbow, decision, cli]
decided:
  by: human:rtkelly13
  at: 2026-11-03
generated:
  by: claude-opus-5.5
  at: 2026-11-03
sources:
  - resource: https://reqnroll.net
    title: Reqnroll
---

# 24. Behaviour is specified as Reqnroll features

What the `oxbow` command does, as a person or an agent sees it, is written as Gherkin features in
`tests/Oxbow.Tests/Features/` and run by Reqnroll on MSTest. The steps run the command in memory, with the
environment and terminal each scenario sets up. The libraries' internals keep plain MSTest tests.

Why: a feature reads as the specification of a command, and the same steps serve every command. Reqnroll is
SpecFlow's maintained successor and runs on MSTest and Microsoft.Testing.Platform, which the tests already use.
Test projects are not native AOT, so its use of reflection costs nothing.

---
type: decision
title: "The web application is oxbow serve: local and read-only first"
description: "`oxbow serve` runs the web application against the clone it is started in, from the same binary and library as the command line, reading records and refs directly with git as the only store."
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

# 4. The web application is `oxbow serve`: local and read-only first

`oxbow serve` runs the web application against the clone it is started in, from the same binary and library as
the command line, reading records and refs directly with git as the only store. It shows the stack, each change
and its versions, releases and backups. It changes nothing; rewriting stays in the command line, where backups
and checks guard it. A static export for CI to publish, and actions in the application, may follow.

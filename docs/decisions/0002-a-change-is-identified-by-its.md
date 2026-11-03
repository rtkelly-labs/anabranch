---
type: decision
title: "A change is identified by its slug; order is derived from dependencies"
description: "A change's slug (three words) is its only identity: in its commit subject, record, branch, history refs and other changes' `depends_on`."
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

# 2. A change is identified by its slug; order is derived from dependencies

A change's slug (three words) is its only identity: in its commit subject, record, branch, history refs and other
changes' `depends_on`. The stack is sorted by dependency, ties broken by group then slug, and cycles are refused.
Numbers are positions in that order, for display only. See [changes.md](../design/changes.md).

Why: once order comes from dependencies, a creation number says nothing about where a change sits, and
`depends_on: [0005]` cannot be read without looking it up. One name per change, readable by people and agents.

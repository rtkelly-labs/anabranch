---
type: design
title: "Changes: identity and order"
description: "A change is named by its slug; the stack order is derived from dependencies."
status: draft
tags: [oxbow, changes, identity, ordering]
generated:
  by: claude-opus-5.5
  at: 2026-11-03
sources:
  - resource: https://claude.ai/code/session_01Mdbr1xrN7Re6J4hbdfbCou
    title: Design session
    author: human:rtkelly13
---

# Changes: identity and order

## Identity

A change is named by its **slug**: three lower-case words joined by underscores (`bss_int16_columns`), unique in
the fork and never reused. Everything else derives from it:

| Thing | Name |
|---|---|
| Commit subject | `<prefix>(bss_int16_columns): <title>` |
| Record | `changes/bss_int16_columns.md` |
| Change branch | `change/bss_int16_columns` |
| History ref | `refs/oxbow/history/<version>/bss_int16_columns` |
| Dependency | `depends_on: [data_page_v2]` |

Renaming is deliberate: `oxbow rename <old> <new>` rewrites the record, every `depends_on` naming it and the
commit subject, and keeps an alias so history refs under the old name stay findable.

## Order

The stack's order is derived, never curated:

1. Changes are sorted so that every change comes after everything it depends on.
2. Changes that do not depend on each other are ordered by group, then by slug, so the order is deterministic.
3. A dependency cycle is refused, naming the changes in it.

A change's **number** is its position in that order (1, 2, 3, …). It is shown in listings and the web
application for reading, and changes whenever the order does; nothing refers to a change by it.

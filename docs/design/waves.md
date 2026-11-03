---
type: design
title: "Waves"
description: "Changes are layered in waves from small fixes outwards; layering is strict."
status: draft
tags: [oxbow, waves, layering]
generated:
  by: claude-opus-5.5
  at: 2026-11-03
sources:
  - resource: https://claude.ai/code/session_01Mdbr1xrN7Re6J4hbdfbCou
    title: Design session
    author: human:rtkelly13
---

# Waves

A fork's changes are managed in **waves**: rings from the smallest, safest changes outwards to the most
aggressive. Each change belongs to one wave. A fork starts with the inner waves and adds outer ones as it needs
them.

## The rules

- **Waves are layers, strictly.** The stack is applied wave by wave, inner first. A change may depend only on
  changes in its own wave or an inner one; `oxbow check`, and so CI, refuses a dependency on an outer wave.
- **Order inside a wave** is the dependency order of [changes.md](changes.md): dependencies first, then group,
  then slug.
- **Outer means more aggressive**: more lines touched, more conflict at each rebaseline, less likely to go
  upstream. A rebaseline works outwards, so a conflict in an outer wave never blocks the inner ones from being
  checked.
- **A wave is either replayed or regenerated.** A replayed wave's commits are rebased onto the new code. A
  regenerated wave's commits are never rebased: its changes are dropped and their **recipe** is run again on the
  new code, then committed. Formatting, renames and anything else a tool produces are regenerated, because
  replaying them is guaranteed to conflict.

## The standard waves

`oxbow waves init` offers these, inner to outer. They are drawn from the 15 groups of Lake.Parquet's 90 changes
(rtkelly-labs/parquet-dotnet), made general. A fork keeps, drops, renames, splits or adds to them; most forks
end up with 10 to 15.

| # | Wave | What goes in it | Lake.Parquet's groups | Lake | Applied by | Upstream |
|---|---|---|---|---|---|---|
| 1 | `upstream_ready` | A fix already proposed upstream, kept until upstream releases it | For upstream | 1 | Replay | Proposed |
| 2 | `format_fixes` | Output or reading that disagrees with the spec or the reference implementation | Statistics, Encodings, Dates and times, Decimals, Thrift | 26 | Replay | Yes, first |
| 3 | `api_fixes` | A crash, a leak or wrong behaviour at the API's edges | Reader and writer | 6 | Replay | Yes |
| 4 | `type_support` | Types and shapes upstream rejects or mishandles | Schema and types, Nested data | 13 | Replay | Yes |
| 5 | `test_coverage` | Tests for upstream's code, no behaviour change | Coverage | 4 | Replay | Yes |
| 6 | `features` | New capability: APIs, formats, options | Features | 5 | Replay | Often |
| 7 | `performance` | Same behaviour, faster or leaner, with benchmark evidence | Performance | 11 | Replay | Often |
| 8 | `verification` | Harnesses against reference implementations, benchmarks | Verification | 3 | Replay | Sometimes |
| 9 | `platform` | Targets, trimming, native AOT | The `aot_*` changes, Foundation's targets | 10 | Replay | Rarely |
| 10 | `removals` | Deprecations, dropped targets, files and members left out | Left out | 8 | Replay | No |
| 11 | `fork_tooling` | The fork's own CI, scripts and indexes | Foundation | 2 | Replay | No |
| 12 | `fork_identity` | Package name, namespace and branding | Foundation (`lake_parquet_packaging`) | 1 | Regenerate | No |
| 13 | `formatting` | Automatic formatting and other whole-tree tool output | None yet | 0 | Regenerate | No |

A large wave can be split by area (Lake.Parquet's `format_fixes` holds 26 changes across five areas); the split
waves sit next to each other.

## Lake.Parquet against these waves

Lake.Parquet's dependencies were recorded as "comes after", not as waves, and 27 of them point outwards across
16 changes: an inner change built on an outer one. Most are a fix or type change written after a feature or
optimisation touched the same lines (`half_time_types` alone depends on 10 outer changes; `writer_double_dispose`,
`decimal_scale_enforced` and `wall_clock_timestamps` on `page_index_write`). Adopting waves means re-making those
16 on the inner code, which is the point: an inner change that does not lean on outer ones can go upstream alone.

`oxbow waves adopt` assigns a fork's changes to waves and lists each outward dependency as a named **exception**
in the configuration. `oxbow check` accepts the listed exceptions and refuses any new one, so the list only
shrinks as changes are re-made.

## Defining waves interactively

`oxbow waves init` walks through the list: for each standard wave, keep it or not, rename it, describe what goes
in it, and for a regenerated wave choose its recipe. It can add custom waves at any position, and writes the
fork's configuration. `oxbow waves` shows the waves with their changes; `oxbow waves edit` reruns the walk-through
on an existing configuration. Every wave can also be written by hand in the configuration.

The waves are chosen when Oxbow is set up and evolve with the fork. The configuration is a file on the stack,
changed in the working copy like any other part of it: adding, splitting, reordering or renaming a wave is a
commit, checked by `oxbow check` against the changes' waves, and released with the stack.

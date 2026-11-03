# Waves

> Proposed; the standard list and recipe mechanism are still being settled.

A fork's changes are managed in **waves**: rings from the smallest, safest changes outwards to the most
aggressive. Each change belongs to one wave. A fork starts with the inner waves and adds outer ones as it needs
them.

## The rules

- **Waves are layers.** The stack is applied wave by wave, inner first. A change may depend only on changes in its
  own wave or an inner one; a dependency on an outer wave is refused.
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

`oxbow waves init` offers these, inner to outer. A fork keeps, drops, renames or adds to them.

| # | Wave | What goes in it | Applied by | Goes upstream |
|---|---|---|---|---|
| 1 | `fixes` | Correctness fixes: a wrong result, a crash, a spec violation | Replay | Yes, first |
| 2 | `tests` | Tests and coverage for upstream's code, no behaviour change | Replay | Yes |
| 3 | `features` | Additions: new APIs, formats, options | Replay | Often |
| 4 | `performance` | Same behaviour, faster or leaner, with benchmark evidence | Replay | Often |
| 5 | `removals` | Deprecations, dropped targets, members and files left out | Replay | Rarely |
| 6 | `tooling` | The fork's own packaging, CI, build and scripts | Replay | No |
| 7 | `mechanical` | Formatting, renames, generated code: the output of a tool | Regenerate | No |

## Defining waves interactively

`oxbow waves init` walks through the list: for each standard wave, keep it or not, rename it, describe what goes
in it, and for a regenerated wave choose its recipe. It can add custom waves at any position, and writes the
fork's configuration. `oxbow waves` shows the waves with their changes; `oxbow waves edit` reruns the walk-through
on an existing configuration. Every wave can also be written by hand in the configuration.

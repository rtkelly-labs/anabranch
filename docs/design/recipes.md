---
type: design
title: "Recipes and strategies"
description: "How regenerated changes are re-run: three tiers of strategy and packs in any language."
status: draft
tags: [oxbow, recipes, strategies, packs]
generated:
  by: claude-opus-5.5
  at: 2026-11-03
sources:
  - resource: https://claude.ai/code/session_01Mdbr1xrN7Re6J4hbdfbCou
    title: Design session
    author: human:rtkelly13
---

# Recipes and strategies

A regenerated change is not replayed: its **recipe** is run again on the new code. A recipe names a **strategy**
and its parameters, in the change's record. Strategies come in three tiers, from what Oxbow does itself to what
only one language's tools can do. A fork in several languages mixes them freely.

## The tiers

| Tier | What | Languages | Examples | Pinned by |
|---|---|---|---|---|
| Built in | Text and file edits, written in C# inside Oxbow | Any | `replace` (literal or regex, globs), `rename-path`, `delete`, `move` | Oxbow's own version |
| Structural | Edits by syntax tree, one rule format for many languages | Any [ast-grep](https://ast-grep.github.io) supports: C#, Python, TypeScript, Rust, Go, Java and others | Remove a member, rename an identifier, rewrite a call | `mise.toml` |
| Language tools | A language's own formatter, refactoring or analysis tool | One | `dotnet format`, Roslyn member stripping, `ruff format`, `prettier`, `rustfmt`, `gofmt` | The language's manifest (`.config/dotnet-tools.json`, `package.json` and its lockfile, `uv.lock`) or `mise.toml` |

Prefer the innermost tier that can do the job: built-in strategies run anywhere with nothing installed; a
structural rule is portable across languages; a language tool is used when only it gets the job right (a
formatter, or a refactoring that needs semantic analysis).

## Rules for every recipe

- **No shell.** A command is an argument list, so it runs the same under bash, PowerShell and in an agent's
  sandbox.
- **Pinned.** Every tool a recipe runs is pinned to a version by a manifest in the repository. `oxbow check`
  refuses an unpinned tool. [mise](https://mise.jdx.dev) is the fallback that pins tools from any ecosystem (npm,
  pipx, cargo, go, dotnet, GitHub releases) on Windows, macOS and Linux.
- **Scoped.** A recipe declares the globs it may change. Two regenerated changes in one wave may not overlap, so
  a polyglot fork has one formatting change per language (`format_csharp_sources`, `format_python_sources`).
- **Deterministic.** `oxbow verify <slug>` runs the recipe on the change's parent and compares with the commit;
  CI runs it on every change. A recipe that changes files outside its globs, or gives different output on a
  second run, is refused.
- **Self-checking where it can.** A strategy that targets named things (members to strip, identifiers to rename)
  fails when a target is gone, rather than silently doing nothing, as Lake.Parquet's member list does with its
  syntax hashes.

## Strategy packs

A language-specific strategy that is more than one command (Roslyn member stripping, a semantic namespace
rename) is shipped as a **strategy pack**: an executable, pinned like any tool, that answers two commands:

- `describe`: the strategies it offers, each with a JSON schema for its parameters. `oxbow waves init` uses it to
  offer them and ask for their parameters; `oxbow serve` uses it to show them.
- `apply <strategy> --root <dir> --params <file>`: makes the edit, and exits non-zero naming any target it could
  not find.

A plain command needs no pack; a pack adds discovery and parameter checking. Oxbow ships packs for the
languages its first forks use, starting with C#.

### Any language, any toolchain

The protocol is arguments, JSON files and an exit code, so a pack can be written in anything, and its language
need not be the fork's: a .NET fork may use a Python pack, and a Python fork a Roslyn one. The fork's
configuration declares each pack with the command that runs it and the toolchain it needs:

```toml
[packs.lake]
run = ["dotnet", "run", "eng/oxbow/LakePack.cs", "--"]
toolchain = { dotnet = "10.0.100" }

[packs.docstrings]
run = ["uv", "run", "tools/docstrings.py"]
toolchain = { python = "3.13", uv = "0.9" }
```

Oxbow runs every pack and every command recipe through mise (`mise exec`), which installs the declared
toolchain versions on first use on Windows, macOS and Linux. A pack therefore needs nothing installed beyond
Oxbow and mise, and runs with the same toolchain on every machine and in CI.

### Where packs come from

| Source | Who writes it | What goes in it | How a fork gets it |
|---|---|---|---|
| **Oxbow's packs** | Oxbow | Strategies general enough for any fork in a language (a Roslyn C# pack) | Pinned by version |
| **Maintainer packs** | A maintainer or organisation, for the forks they run | Opinionated strategies they find useful across their own forks but that are not abstract enough for Oxbow | Pinned by version, from their own repository or package feed |
| **Local packs** | A fork's maintainers | Strategies only this fork needs | In the fork's repository, versioned with the stack |

A pack and the changes whose recipes use it change in the same commit when it is local. A strategy usually starts
local, as Lake.Parquet's `StripMembers.cs` and `RenameNamespace.cs` would (with `describe` added), moves to a
maintainer pack when a second fork of the same maintainer needs it, and into Oxbow's packs only once it is
general. Oxbow treats all three the same way: a declared command, a declared toolchain, the same protocol.

## Setting up

`oxbow waves init` detects the ecosystems in the repository (`*.csproj`, `pyproject.toml`, `package.json`,
`Cargo.toml`, `go.mod`) and, for a regenerated wave, offers the strategies that fit them, writes the pin, and
adds the recipe to a new change's record.

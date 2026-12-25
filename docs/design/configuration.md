---
type: design
title: "Configuration"
description: "oxbow.toml for the high-level configuration, Markdown with frontmatter for the rest, and versioning."
status: draft
tags: [oxbow, configuration, toml, frontmatter]
generated:
  by: claude-opus-5.5
  at: 2026-11-03
sources:
  - resource: https://claude.ai/code/session_01Mdbr1xrN7Re6J4hbdfbCou
    title: Design session
    author: human:rtkelly13
---

# Configuration

A fork's Oxbow files are committed on the stack, so changing them is a commit that `oxbow check` validates and
that is released with the stack.

Two formats: one TOML file for the high-level configuration, and Markdown files with structured frontmatter for
everything else, so each file is both data Oxbow checks and prose a person or agent reads.

| Path | What | Written by |
|---|---|---|
| `oxbow.toml` | The high-level configuration: upstream, cadence, prefix, the list of waves, packs | `oxbow init`, `oxbow waves init` / `edit`, by hand |
| `changes/<slug>.md` | One record per change | `oxbow new`, people and agents |
| `oxbow/waves/<wave>.md` | A wave: its rules and recipe defaults in frontmatter, what belongs in it and why in the body | `oxbow waves init` / `edit`, by hand |
| `oxbow/exceptions/<slug>.md` | An outward dependency allowed while a change is re-made: frontmatter names it, the body says what re-making it involves | `oxbow waves adopt`; deleted as each is resolved |
| `oxbow/packs/` | Local packs, with their data in whatever form the pack reads | The pack's authors |

`oxbow.toml` stays short enough to read in one screen: what the fork is and how it is run. Anything that grows
with the stack lives under `oxbow/` or `changes/`.

## Frontmatter

Every Markdown file Oxbow reads has a frontmatter schema, published with Oxbow as JSON Schema so editors and
agents can validate as they write. `oxbow check` refuses a file whose frontmatter breaks its schema, including a
key the schema does not know, so a misspelt key fails rather than being ignored. The body is free Markdown with
the headings each kind of file requires (a record's "What and why", "Evaluation", "Upstream", "Compatibility").

```yaml
---
slug: bss_int16_columns
title: BYTE_STREAM_SPLIT for INT16 columns
wave: format_fixes
group: Encodings
status: fork-only
depends_on: [data_page_v2]
upstream: null
---
```

## `oxbow.toml`

```toml
[upstream]
remote = "https://github.com/aloneguid/parquet-dotnet.git"
branch = "master"

[stack]
prefix = "lake"            # commit subjects: lake(bss_int16_columns): ...
cadence = "manual"         # manual | schedule | automatic

[release]
versioning = "derived"     # derived | upstream | manual

[[waves]]
name = "format_fixes"
description = "Output or reading that disagrees with the spec or the reference implementation"

[[waves]]
name = "fork_identity"
apply = "regenerate"
```

Proposed: how particular files merge, declared under `[[merge]]`, as [folding.md](folding.md#where-rules-live) shows.

Packs are declared under `[packs]`, as [recipes.md](recipes.md#strategy-packs) shows.

`oxbow.toml` is read by a TOML library maintained with Oxbow: a source generator binds the file to typed
configuration classes at compile time, so it needs no reflection and works under native AOT (decision 11).

## Versioning

How a fork numbers its releases is the maintainer's choice, set in `[release]`:

- **`derived`**: the fork's own semver, with Oxbow proposing each bump from the records (major for a removal or a
  change recorded as breaking, minor for a new change or a new upstream minor, patch otherwise).
- **`upstream`**: upstream's version with the fork's revision added (`6.1.0-lake.3`, or a fourth number where the
  ecosystem allows it).
- **`manual`**: the maintainer gives the version at `oxbow release`.

Whatever the scheme, every release records the upstream version and commit it is based on, in its history ref,
its release notes and, where the ecosystem has a field for it, its package metadata. Release notes are written
from the records: changes added, dropped (superseded or released upstream), re-made and moved between waves.

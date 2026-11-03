# Configuration

A fork's Oxbow files are committed on the stack, so changing them is a commit that `oxbow check` validates and
that is released with the stack.

| Path | What | Written by |
|---|---|---|
| `oxbow.toml` | The high-level configuration: upstream, cadence, prefix, waves, packs | `oxbow init`, `oxbow waves init` / `edit`, by hand |
| `changes/<slug>.md` | One record per change, YAML frontmatter then the record | `oxbow new`, people and agents |
| `oxbow/` | Detail too bulky or too generated for `oxbow.toml`: adoption exceptions, local packs and their data (member lists, rename maps) | Oxbow commands, local packs |

`oxbow.toml` stays short enough to read in one screen: what the fork is and how it is run. Anything that grows
with the number of changes lives under `oxbow/`.

```toml
[upstream]
remote = "https://github.com/aloneguid/parquet-dotnet.git"
branch = "master"

[stack]
prefix = "lake"            # commit subjects: lake(bss_int16_columns): ...
cadence = "manual"         # manual | schedule | automatic

[[waves]]
name = "format_fixes"
description = "Output or reading that disagrees with the spec or the reference implementation"

[[waves]]
name = "fork_identity"
apply = "regenerate"

[packs.lake]
run = ["dotnet", "run", "oxbow/packs/LakePack.cs", "--"]
toolchain = { dotnet = "10.0.100" }
```

Before building on TOML, check that a maintained parser works under native AOT (decision 1); if none does,
JSON with comments through `System.Text.Json` is the fallback.

# Decisions

Each decision, dated, with why. A later decision that changes one says which.

## 1. .NET, shipped as native AOT binaries and a `dotnet tool` (3 November 2026)

Oxbow is written in C# on .NET 10. It is published as a native AOT executable per platform, so a fork in any
language can use it without a .NET runtime, and as a `dotnet tool` for .NET forks.

Why: the first implementation already exists in C# (`eng/lake/Lake.Stack` in rtkelly-labs/parquet-dotnet, with
tests that drive real git repositories), so this extracts it rather than rewriting it. The type system makes
wrong states fail to compile, which is what Python-written tools of this kind lacked. Git, and jj where it is
used, are driven through their command lines, which keeps Oxbow independent of either's internals. Rust was the
alternative, for native jj integration through jj's library.

## 2. A change is identified by its slug; order is derived from dependencies (3 November 2026)

A change's slug (three words) is its only identity: in its commit subject, record, branch, history refs and other
changes' `depends_on`. The stack is sorted by dependency, ties broken by group then slug, and cycles are refused.
Numbers are positions in that order, for display only. See [changes.md](changes.md).

Why: once order comes from dependencies, a creation number says nothing about where a change sits, and
`depends_on: [0005]` cannot be read without looking it up. One name per change, readable by people and agents.

## 3. A web application renders the stack and its history (3 November 2026)

An ASP.NET application, built on the same library as the command line, shows the stack, each change and its
versions across releases, reading the repository directly.

## 4. The web application is `oxbow serve`: local and read-only first (3 November 2026)

`oxbow serve` runs the web application against the clone it is started in, from the same binary and library as
the command line, reading records and refs directly with git as the only store. It shows the stack, each change
and its versions, releases and backups. It changes nothing; rewriting stays in the command line, where backups
and checks guard it. A static export for CI to publish, and actions in the application, may follow.

## 5. Changes are managed in waves (3 November 2026)

Changes belong to waves, from fixes outwards to the most aggressive changes; a change may depend only on its own
wave or an inner one, and the stack is applied wave by wave. Outer waves whose changes are a tool's output are
regenerated from a recipe at each rebaseline rather than replayed. See [waves.md](waves.md).

Why: conflict and upstream value both follow how aggressive a change is. Layering by it keeps the fixes that
matter most cheap to carry, and stops formatting or renames from conflicting on every rebaseline.

## 6. Wave layering is strict; waves are set up per fork and evolve on the stack (3 November 2026)

A dependency on an outer wave is refused by `oxbow check`. A fork adopting waves records its existing outward
dependencies as named exceptions, which may only be removed. The waves are chosen with `oxbow waves init` and
kept in a configuration file on the stack, changed in the working copy like any other part of it.

Why: an inner wave is only worth having if its changes stand without the outer ones, which is what lets them go
upstream alone. Soft layering would let that erode one dependency at a time.

## 7. Recipes in three tiers, pinned and run without a shell (3 November 2026)

A regenerated change's record names a strategy: built into Oxbow (text and file edits, any language),
structural (ast-grep rules, many languages), or a language's own tool, through a plain command or a strategy
pack that describes its strategies. Every tool is pinned by a manifest, every command is an argument list, and
every recipe is scoped by globs and proven deterministic by `oxbow verify`. See [recipes.md](recipes.md).

Why: forks are in many languages and some edits only one language's tools can make. Tiers keep the common cases
portable and the specific ones possible, and pinning makes a recipe give the same result on every machine.

## 8. Strategy packs in any language, local or published, run through mise (3 November 2026)

A strategy pack may be written in any language with any toolchain. The fork's configuration declares each pack's
command and toolchain versions, and Oxbow runs it through `mise exec`, which installs those versions on every
platform. Packs may live in the fork's repository, versioned with the stack, or be published and pinned.

Why: the strategies a fork needs most are often specific to it and written in whatever its maintainers know
best, not in the fork's language. Declaring the toolchain keeps them reproducible without making them
published products.

## 9. Packs come from Oxbow, from maintainers, or from the fork itself (3 November 2026)

Between Oxbow's own packs and a fork's local ones sits a maintainer pack: a maintainer's or organisation's
opinionated strategies, shared across the forks they run, published and pinned like any tool. Oxbow treats all
three alike. This refines decision 8.

Why: a maintainer of several forks builds tools that are reusable to them but too specific for Oxbow; copying
them into each fork as local packs would let them drift.

## 10. `oxbow.toml` for the high-level configuration, detail under `oxbow/` (3 November 2026)

A fork's high-level configuration (upstream, cadence, prefix, waves, packs) is `oxbow.toml` at the repository
root. Everything else Oxbow reads is Markdown with frontmatter checked against a published schema: records in
`changes/<slug>.md`, waves in `oxbow/waves/`, adoption exceptions in `oxbow/exceptions/`. Local packs and their
data live in `oxbow/packs/`. All of it is committed on the stack. See [configuration.md](configuration.md).

Why: one short file says what the fork is and how it is run. Markdown with schema-checked frontmatter makes the
detail both data and documentation, read the same way by people, agents and Oxbow.

## 11. A source-generated TOML library, maintained with Oxbow (3 November 2026)

`oxbow.toml` is read by a TOML library maintained alongside Oxbow, binding TOML to typed classes through a source
generator so that it works under native AOT. It starts as a project in Oxbow's repository and may be published
on its own.

Why: native AOT (decision 1) rules out reflection-based binding, and owning the library costs little next to
the source generators already being built for Parquet and Arrow. JSON with comments was the fallback.

## 12. First milestone: Lake.Parquet runs on Oxbow (3 November 2026)

Extract `Lake.Stack` into Oxbow, then add waves, then `oxbow serve`, with Lake.Parquet as the first fork; done
when it rebaselines and releases with `oxbow` alone and `eng/lake/Lake.Stack` is deleted. See
[roadmap.md](roadmap.md).

Why: the tool already works and is tested against a real stack of 90 changes; starting again on a toy fork
would throw that away.

## 13. `oxbow serve` is built with the rtkelly-labs design system (3 November 2026)

The web application's interface is a React application built with `@rtkelly-labs/design-system` (React, Tailwind
4, the midnight and sketch themes). ASP.NET serves it and a JSON API over Oxbow's library, using source-generated
JSON so it stays native AOT. The interface is built when Oxbow is built and embedded in the binary, so running
`oxbow serve` needs no Node. The command line's interactive prompts (`oxbow waves init`) take their colours from
the design system's tokens (`tokens/*.tokens.json`), so the terminal and the web application look like one tool.

Why: the design system already holds the components, themes and gates; building on it gives Oxbow a consistent
interface for free and makes Oxbow another consumer that keeps the design system honest.

## 14. Offboarding changes upstream is a purpose, on upstream's terms (3 November 2026)

Oxbow exists to keep the burden on upstream as low as possible while a fork (often built quickly with coding
agents) carries changes, and to keep a viable path for those changes to be accepted upstream over the fork's
life. Waves exist so that small inner changes can genuinely be offered alone. Oxbow prepares a change for upstream
and tracks it to acceptance or refusal; it never sends anything itself. Each upstream's contribution policy is
recorded in `oxbow.toml`, including its stance on AI-assisted contributions, and Oxbow follows it: where such
contributions are refused, a change is re-made by a person before it is offered, rather than having its
attribution removed.

Why: a fork that cannot give changes back carries them forever; one that gives them back carelessly costs the
maintainer it depends on. Following each upstream's policy honestly is what keeps that path open.

## 15. An upstream lifecycle in each record (3 November 2026)

A change's record carries its upstream status: `fork-only`, `candidate`, `offered`, `accepted`, `released` or
`declined`, each move made by an `oxbow upstream` command; a rebaseline drops changes upstream has released.
`oxbow upstream prepare` writes the material for a person to send. See [upstreaming.md](upstreaming.md).

Why: a rebaseline has to know which changes upstream now carries, and the fork has to know what it still owes
an answer on. Kept in the records, both are checked and visible in `oxbow serve`.

## 16. Rebaselining checks for upstream's own solutions, then replays outwards and stops at a conflict (3 November 2026)

Before replaying, each change's test is run on the new upstream code without the change, and its linked upstream
issues and pull requests are checked; a change whose problem upstream may have solved, by any route, goes under
review and is recorded as superseded, adapted or kept. Then waves are replayed outwards, each change proven by
`verify`, stopping at the first conflict with a backup kept; conflicts are re-made from the record, not merged,
and `oxbow rebaseline --continue` resumes from that point (`--abort` restores the backup). Unattended rebaselines open a draft pull request on the fork when they need a decision. See
[rebaselining.md](rebaselining.md).

Why: upstream and other people fix the same problems independently, sometimes better; replaying the fork's
change over theirs would hide that and carry a change upstream no longer needs. The test that proves a change
is also what detects that it is no longer needed.

## 17. Agents drive Oxbow through `--json`, `oxbow next`, a generated `AGENTS.md` section and a skill (3 November 2026)

Every command takes `--json`, with published schemas; `oxbow next` lists what needs doing with the command for
each; `oxbow init` writes a section of the fork's `AGENTS.md` that `oxbow check` keeps in step; Oxbow ships a
skill for its workflow. See [agents.md](agents.md).

Why: hand-written instructions for agents drift (Lake.Parquet's `AGENTS.md` describes a port that does not
exist); structured output and generated, checked instructions do not.

## 18. Release versioning is the fork's choice; the upstream base is always recorded (3 November 2026)

`[release] versioning` in `oxbow.toml` is `derived` (the fork's own semver, bumps proposed from the records),
`upstream` (upstream's version plus the fork's revision) or `manual`. Every release records the upstream version
and commit it is based on, and its notes are written from the records. See [configuration.md](configuration.md).

Why: forks publish under different constraints (their own package name, or a drop-in for upstream's), so no one
scheme fits; what every fork needs is to know which upstream a release carries.

## 19. CI-agnostic commands; GitHub Actions published as the first-class integration (3 November 2026)

Everything CI does is an `oxbow` command, so Oxbow runs on any CI. A reusable GitHub Action and workflows
generated by `oxbow init --ci github` are published with Oxbow; other services get templates later. See
[ci.md](ci.md).

Why: upstreams and forks do not all live on GitHub, but most of the first ones do.

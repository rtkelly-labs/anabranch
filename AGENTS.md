# AGENTS.md

Oxbow is a tool for keeping a fork as upstream plus a stack of recorded changes. It is being designed; the
only code so far is the solution and `oxbow --version`. Start at [docs/index.md](docs/index.md).

## Where things live

- **Everything is in `docs/`**, an Open Knowledge Format (OKF 0.2) bundle. Every Markdown file there starts with
  YAML frontmatter: `type`, `title`, `description`, `status`, `tags`, `generated: { by, at }`. Keep it accurate
  when you write or change a document: `generated.by` is `claude-opus-5.5` (or whichever model and version you
  are), never a person, and never remove it. Do not add `verified`; only a person does that. Each `type` has a
  schema in `eng/DocsCheck/schemas/`, and `type` and `tags` come from `eng/DocsCheck/vocabulary.json`; add a
  tag there before using it.
- **Decisions** are one file each in `docs/decisions/NNNN-<title>.md`, listed in `docs/decisions/index.md`. A
  decision is made by the maintainer (`decided.by`), not by an agent: propose it, and record it only once they
  agree. A later decision that changes one says which.
- **Design** is in `docs/design/`; the vision and roadmap are at the top of `docs/`.
- **`docs/log.md`** gets a dated line for every change in meaning to the documents.
- **Code** is `Oxbow.slnx`: `src/Oxbow` (the `oxbow` command, native AOT and a `dotnet tool`), `src/Oxbow.Core`
  (the library), `src/Oxbow.Toml`, `eng/DocsCheck` (the document checks), and a test project for each under
  `tests/`. Package versions are in `Directory.Packages.props`; build settings in `Directory.Build.props`.
  Warnings are errors. The command's behaviour is Gherkin features in `tests/Oxbow.Tests/Features/`, run by
  Reqnroll (decision 24); its output is plain under an agent, or with `--plain` (decision 23).
- Root keeps `README.md`, `LICENSE`, this file, the solution and its build files, and tool configuration.
  Community files (contributing, AI policy, code of conduct, security) are in `docs/`, where GitHub also finds
  them.
- Scratch files go in `temp/`, and local notes in `TODO.md`; both are gitignored.

## Commands

```bash
dotnet tool restore && dotnet restore Oxbow.slnx
dotnet build Oxbow.slnx
dotnet test --solution Oxbow.slnx
dotnet run --project eng/Fixture -- <new dir>   # the fixture project every test lane starts from
(cd mutation && dotnet stryker -f stryker-core.json)   # mutation testing; weekly in CI
dotnet format Oxbow.slnx --verify-no-changes   # .editorconfig style
dotnet publish src/Oxbow -c Release -r <rid>   # native AOT; needs the platform's C/C++ linker
dotnet run --project eng/DocsCheck             # docs frontmatter, types, tags, links and anchors
pnpm dlx @ls-lint/ls-lint                      # file names; bans shell scripts (.sh, .ps1, .cmd and the rest)
```

CI (`.github/workflows/`) runs all of these on every pull request, on Windows and Linux. macOS runners are scarce,
so macOS runs only on a pull request labelled `regression`, or when CI is run by hand. The required checks are
`build`, which passes only when every CI job that ran passed, and `pr-title`, which holds the title to Conventional
Commits because it becomes the squashed commit's subject. Actions are pinned to commit SHAs with the version in a
comment; Renovate (`.github/renovate.json`) updates them and the NuGet packages, a week after each release.

A release is a tag `vX.Y.Z` matching `<VersionPrefix>` in `Directory.Build.props`, or a prerelease such as
`vX.Y.Z-alpha.1`. Only the maintainer decides to release; an agent pushes a tag only when asked to.
`.github/workflows/release.yml` then builds the native binaries and the `dotnet tool`, and makes a
GitHub release with notes from `cliff.toml` (git-cliff). Preview them with
`uvx --from git-cliff git-cliff --unreleased --tag vX.Y.Z`. Running the workflow by hand builds everything without
releasing.

The test lanes, the fixture project they share and how a failure is replayed are in
[docs/design/testing.md](docs/design/testing.md). A change in behaviour comes with its scenario; a new way to
fail is added to `tests/negative-cases.json` with what proves it. The skills under `skills/` say what to run and
what must hold for each kind of work.

Scripts are C# files run with `dotnet run <script>.cs`; there are no shell scripts. Estate conventions are
checked from a rig checkout (`C:\code\personal\rig`) with `uv run repo-governance audit <path>` and
`uv run repo-governance agents-audit <path>`.

## Rules

- Follow [docs/AI_POLICY.md](docs/AI_POLICY.md): disclose AI assistance with commit trailers, and never remove
  attribution.
- Commit subjects are Conventional Commits (`docs: ...`, `feat(waves): ...`). History is linear; no merge
  commits.
- Write in British English, plainly, in short declarative sentences, matching the existing documents.
- Oxbow never opens issues or pull requests on an upstream project; neither do you.

## 🛑 Repository Conventions & Workflow Policy

1. **Squash Merge Only**: All pull requests must be merged into `main` using **Squash and Merge** exclusively.
2. **Delete Branch on Merge**: Feature branches must be automatically deleted immediately upon merge into `main`.
3. **Linear History**: Maintain a strictly linear history. Rebase feature branches onto `main` before merging.
4. **Direct Push Protection**: Direct pushes to `main` are blocked; PR mechanism required (force push allowed).
5. **Local Temp & Worktree Directory**: All temporary files, databases, and worktrees go in `/temp/` (gitignored).
6. **Gitignored Local TODO File**: A root `TODO.md` file MUST exist for local task tracking and be gitignored.
7. **Auto-Merge Enabled**: PRs may enable auto-merge (squash) so they merge automatically once required checks pass.
8. **Pinned Action SHAs**: All GitHub Actions workflows MUST use 40-character commit SHAs instead of mutable tags.
9. **Script Language Policy**: Automation scripts in `scripts/` MUST use the repository's approved
   language stack (e.g., C# `.cs` for .NET, TypeScript/JavaScript for Node, Python `.py` for Python).
   Alien scripting runtimes (e.g., `.py` in C# repos, `.sh`/`.ps1` everywhere) are prohibited.

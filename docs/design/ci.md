---
type: design
title: "CI"
description: "CI-agnostic commands, with GitHub Actions published as the first-class integration."
status: draft
tags: [oxbow, ci, github-actions]
generated:
  by: claude-opus-5.5
  at: 2026-11-03
sources:
  - resource: https://claude.ai/code/session_01Mdbr1xrN7Re6J4hbdfbCou
    title: Design session
    author: human:rtkelly13
---

# CI

Oxbow does not depend on a CI service. Everything CI does is an `oxbow` command that needs only git, the
toolchains its packs declare (through mise) and a token that can push, so it runs the same on any CI or a laptop.

| Job | Command | When |
|---|---|---|
| Check | `oxbow check` | Every pull request and push to `stack` |
| Prove | `oxbow verify --all` (or the changes a pull request touches) | Every pull request and push to `stack` |
| Rebaseline | `oxbow rebaseline --unattended` | On the fork's cadence: by hand, on a schedule, or when upstream moves |
| Stage | `oxbow stage` | After a clean rebaseline |
| Release | `oxbow release` | When the staged candidate is green |

`oxbow check-pr --title <title> --base <sha>` checks a pull request before it lands: it is squash-merged, so its
title becomes the commit's subject and must name a change or a fixup of one, and a new change brings its record.

`oxbow verify` takes the fork's test command after `--`, until `oxbow.toml` names it, and the test directories
with `--tests`: `oxbow verify --change <slug> --tests <dir> -- <test command>`. Each change is replayed on
upstream with what its `depends_on` names and without the records. The tests must pass there, and must fail
once the change's files outside the tests are put back as they are without it. `--list` prints the code changes
as a JSON array, for a job matrix with one change each.

`--unattended` never asks: it finishes and stages, or stops, leaves its progress on a branch, and reports what
needs a decision with `--json`.

## GitHub Actions

GitHub Actions is the first-class integration, published with Oxbow:

- **A reusable action** that installs Oxbow and mise, and runs a command.
- **`oxbow init --ci github`** writes the fork's workflows for the jobs above, set by `oxbow.toml` (cadence,
  schedule). They are generated and checked like the `AGENTS.md` section, so they follow the configuration.
- **On a stopped unattended rebaseline**, the workflow opens a draft pull request on the fork naming the change and
  what is needed, using `gh`.

Other services (GitLab, Azure DevOps) need only their own templates; the commands do not change.

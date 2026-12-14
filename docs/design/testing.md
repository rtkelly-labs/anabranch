---
type: design
title: "Testing"
description: "The test lanes, the fixture project they share, the negative cases, and how a failure is replayed."
status: draft
tags: [oxbow, testing, ci]
generated:
  by: claude
  at: 2026-12-14
sources:
  - resource: https://claude.ai/code/session_01Mdbr21HbEPsJ4MTvDKeyNm
    title: Test lanes session
    author: human:rtkelly13
---

# Testing

Oxbow rewrites history, so what it must never do matters more than what its code looks like. The tests are
arranged as lanes. Each lane answers one question, has one command, and says how a failure is replayed. All of
them speak about one project, the fixture.

## The fixture project

`eng/Fixture` builds *Tally*: a small upstream and the fork kept on it, as branches under `fixture/` that share no
commit with Oxbow's own history. Every commit is reproducible (fixed authors and dates, no machine configuration),
so building it anywhere gives the commits that `eng/Fixture/fixture.json` pins. The same branches are pushed to
Oxbow's repository and protected; nothing moves them. A changed fixture is pinned and pushed under a new name.

| Branch | What it is |
|---|---|
| `fixture/upstream` | Upstream: four commits. Every stack sits on it |
| `fixture/upstream-next` | Upstream two commits later; a fold onto it is refused |
| `fixture/stack` | The fork as Oxbow keeps it: eight recorded changes in the derived order |
| `fixture/pending` | The stack with three fixes waiting as fixups, one to the manifest |
| `fixture/untidy` | The pending stack with two changes ahead of their place |
| `fixture/numbered` | The stack as a numbered tool kept it, for `adopt-records` |
| `fixture/broken/<code>` | The stack plus one commit or two that break one rule; one branch for each finding |
| `fixture/stops/fold`, `fixture/stops/order` | Stacks a rewrite cannot finish alone |

`fixture.json` also pins what `check`, `fold` and `order` make of each branch: the exit code and the findings.
That table is Oxbow's behaviour on every state a stack can be in, and a change to it is a change in behaviour.

```bash
dotnet run --project eng/Fixture -- <new directory>   # build the branches; says whether they are the pinned ones
```

## The lanes

| Lane | Question | Where | Runs |
|---|---|---|---|
| Behaviour (BDD) | Does each command do what its feature says? | `tests/Oxbow.Tests/Features` | Every pull request |
| Unit and architecture | Does each part work, and stay in its layer? | `tests/Oxbow.Core.Tests` | Every pull request |
| Property | Do the rules hold for every input, not only the examples? | `tests/Oxbow.Core.Tests/Properties` | Every pull request |
| Fuzz | Can any text break what reads records, manifests, rules, maps and messages? | `tests/Oxbow.Core.Tests/Fuzz` | Every pull request with one seed; weekly with a new one |
| Fixture | Is every fixture branch what its pin says, and do the rewrites end at the stack? | `tests/Oxbow.Dogfood.Tests/FixtureTests.cs` | Every pull request |
| Simulation | Do the invariants hold whatever a maintainer does, in whatever order? | `tests/Oxbow.Simulation.Tests` | Every pull request with a few seeds; weekly with many |
| Dogfood | Does it hold on a real fork's history? | `tests/Oxbow.Dogfood.Tests/ForkTests.cs` | When the fork's history can be had |
| Mutation | Would the tests notice if the code were wrong? | `mutation/stryker-core.json` | Weekly, and by hand |
| Guardrails | Are the tests themselves complete? | `tests/Oxbow.Tests/Conventions` | Every pull request |

`dotnet test --solution Oxbow.slnx` runs every lane but mutation. One lane alone:

```bash
dotnet test --project tests/Oxbow.Tests                                   # behaviour and guardrails
dotnet test --project tests/Oxbow.Core.Tests --filter "ClassName~Properties"
dotnet test --project tests/Oxbow.Core.Tests --filter "ClassName~FuzzTests"
dotnet test --project tests/Oxbow.Dogfood.Tests --filter "ClassName~FixtureTests"
dotnet test --project tests/Oxbow.Simulation.Tests
cd mutation && dotnet stryker -f stryker-core.json
```

### Behaviour

One feature for each command, in the maintainer's words, run against a real git repository. A command with no
feature, or a feature with no failing scenario, fails the guardrails.

### Property

CsCheck generates the inputs: records, slugs, dependency graphs, manifests, subjects. The properties are the rules
of the design: the derived order places every change once, after what it depends on, whatever order the records are
read in; a keyed merge takes a one-sided change and conflicts exactly when both sides differ; a subject parses to
what it was built from. CsCheck prints the seed of a failure; run again with `CsCheck_Seed=<seed>`.

### Fuzz

Each target is something that reads text another person or tool wrote. The corpus is the fixture's own records,
manifests and messages; each input is one of them, mutated. A target may refuse an input; it must never throw
anything else. `OXBOW_FUZZ_SEED` and `OXBOW_FUZZ_ITERATIONS` set the run, and a failure names both. With
`OXBOW_FUZZ_CRASHES` set, the input is written there: fix the bug, then move the file to
`tests/Oxbow.Core.Tests/Fuzz/Regressions/<target>/`, where it runs on every test run from then on.

### Simulation

A seed decides one life of the fixture's fork on a real git: new changes, fixups as pull requests leave them,
commits that are not changes, folds and orders, conflicts resolved well and badly, a rebase aborted behind Oxbow's
back, a dirty tree, a hook that refuses. After every step these must hold:

1. A command exits 0, 1, 2 or 3, and never with a stack trace.
2. A command never changes the stack's result: once no rewrite is in progress, the tree is what it was.
3. Exit code 3 means a rewrite is stopped and can be continued or aborted, and nothing else does.
4. A command that moves the branch leaves a backup of where it was; one that fails leaves it where it was.
5. A rewrite keeps every change, with its subject, author and date; upstream is never touched.
6. A read-only command changes nothing at all.
7. After a fold nothing foldable is left; after an order nothing is out of order, and a second order does nothing.
8. A rewrite that is over leaves no state, a clean working tree, and the branch checked out.

The same seed gives the same steps and the same commits. A failure prints its seed, its step and the transcript:
replay it with `OXBOW_SIMULATION_SEED=<seed>`. `OXBOW_SIMULATION_SEEDS`, `OXBOW_SIMULATION_FIRST_SEED` and
`OXBOW_SIMULATION_STEPS` size a run. One test checks that the seeds reach every path (each command, each exit
code, each kind of resolution), so the lane cannot pass by doing nothing.

### Dogfood

The same promises on a real fork: Lake.Parquet, at commits pinned in `tests/Oxbow.Dogfood.Tests/Forks`. Its 87
numbered changes and 37 fixups are folded and adopted, and the result must have the same code. The history is
fetched once; `OXBOW_DOGFOOD_LAKE_PARQUET` names a local clone, `OXBOW_DOGFOOD=required` makes a missing history
a failure, and `OXBOW_DOGFOOD_PROOF=1` also runs the fork's own tests through `oxbow verify`.

### Mutation

Stryker changes the code of the records, the stack's rules, the order, the merge and the adoption, one mutant at
a time, and runs the tests. A mutant that survives is a line no test would miss. The score is reported, not
enforced; read the survivors in the HTML report under `mutation/StrykerOutput` before adding tests.

## Negative cases

`tests/negative-cases.json` lists what must go wrong in a known way: each case, what is expected, and what proves
it (a scenario, a fixture branch, a simulation invariant, a fuzz target or a test). The guardrails fail when a
proof named there does not exist, and when a broken fixture branch is not listed. A new way to fail is added there
first.

## A failure, by lane

| Lane | It means | Replay |
|---|---|---|
| Behaviour | A command no longer does what its feature says | The scenario's name with `--filter` |
| Property | A rule of the design has a counterexample | `CsCheck_Seed` from the message |
| Fuzz | Some text makes a reader throw | The seed and iteration, or the saved input |
| Fixture | Oxbow's behaviour on a known stack changed, or the fixture did | The branch's name; `OXBOW_FIXTURE_PIN=<file>` writes what is seen now |
| Simulation | An invariant broke after some sequence of steps | `OXBOW_SIMULATION_SEED` from the message |
| Dogfood | A real fork's history is handled differently | The fork and the test's name |
| Guardrails | A command, a finding or a negative case has no proof | The message names what is missing |

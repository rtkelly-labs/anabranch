---
name: oxbow-review
description: Use when reviewing a change to Oxbow, your own or another's, before it is offered or merged. A checklist of the behaviour that must be proven and the guardrails that must not have been loosened.
---

# Reviewing a change to Oxbow

Review what the change does and what proves it. The code's shape is the analysers' business.

## Was anything loosened

Any of these in the diff needs a reason in the pull request, and the maintainer's agreement:

- a changed row in `eng/Fixture/fixture.json`, or a changed commit there (fixture branches never move);
- a case removed from `tests/negative-cases.json`, or a proof removed from one;
- an invariant removed or weakened in `tests/Oxbow.Simulation.Tests/ForkLife.cs`, or a path removed from
  `TheSeedsWalkEveryPath`;
- a file removed from `tests/Oxbow.Core.Tests/Fuzz/Regressions`;
- a scenario deleted or its expected exit code changed;
- a new `#pragma warning disable`, `NoWarn`, a new line in `BannedSymbols.txt` exemptions, a skipped or ignored test;
- a lower threshold in `mutation/stryker-core.json`.

## Is the behaviour proven

- Each behaviour the description claims has a scenario; each way to fail has a case in the catalogue.
- The new tests fail without the change. Check one by reverting the code under it.
- A rewrite's test compares trees, subjects, authors and the backup, not only the exit code.
- Error text says what to do next, and goes to the error stream; exit codes come from `ExitCode`.

## Run

```bash
dotnet test --solution Oxbow.slnx -c Release
OXBOW_SIMULATION_SEEDS=200 dotnet test --project tests/Oxbow.Simulation.Tests -c Release
OXBOW_FUZZ_SEED=$RANDOM OXBOW_FUZZ_ITERATIONS=50000 dotnet test --project tests/Oxbow.Core.Tests -c Release --filter "ClassName~FuzzTests"
```

Report findings as: what input or state, what happens, what should. A failing seed is a finding with its replay line.

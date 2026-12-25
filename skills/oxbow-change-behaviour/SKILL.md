---
name: oxbow-change-behaviour
description: Use when adding or changing what an oxbow command does, finds or prints. Says which test lane each kind of change needs before the code is written, and what must pass before it is offered.
---

# Changing Oxbow's behaviour

The maintainer reviews behaviour, not code. A change is ready when its behaviour is written down as tests in the
right lanes and every lane passes. Read `docs/design/testing.md` first.

## Before the code

1. Write the scenario in `tests/Oxbow.Tests/Features/<Command>.feature`, in the maintainer's words. A new command
   needs its own feature, with at least one scenario that fails.
2. A new way to fail goes into `tests/negative-cases.json` with what is expected and what proves it.
3. A new finding gets a `fixture/broken/<code>` branch: see the `oxbow-fixture` skill. A finding with no branch
   fails `EveryFindingHasItsBranch`.
4. A new rule about any input (an order, a merge, a parse) gets a property in `tests/Oxbow.Core.Tests/Properties`.
5. Anything new that reads text someone else wrote gets a target in `tests/Oxbow.Core.Tests/Fuzz/FuzzTests.cs`.
6. Anything a rewrite must never do gets an invariant in `tests/Oxbow.Simulation.Tests/ForkLife.cs`, and a step
   that can break it.

## What must hold, whatever changes

- A command exits 0, 1, 2 or 3 (`ExitCode`), and never with a stack trace.
- A rewrite never changes the stack's files, keeps every change's subject, author and date, leaves a backup of
  where the branch was, and never touches upstream.
- Exit code 3 means stopped, with state to continue or abort from, and nothing else does.
- A read-only command changes nothing.
- Plain output for agents, CI and pipes; `--json` where a command reports on the stack.

## Before it is offered

```bash
dotnet build Oxbow.slnx -c Release          # warnings are errors
dotnet test --solution Oxbow.slnx -c Release
dotnet format Oxbow.slnx --verify-no-changes
dotnet run --project eng/DocsCheck -c Release
```

If `fixture.json` no longer matches, behaviour on a known stack changed. Run the fixture tests with
`OXBOW_FIXTURE_PIN=<file>`, read the difference, and say in the pull request which rows changed and why. Never
re-pin to make a failure go away.

Then prove the new tests can fail: break the code the way the bug would, see the test fail, put it back. For a
change to `Oxbow.Core`, run `cd mutation && dotnet stryker -f stryker-core.json` and read the survivors in the
files you touched.

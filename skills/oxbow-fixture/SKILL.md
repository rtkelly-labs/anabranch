---
name: oxbow-fixture
description: Use when a test needs a stack state the fixture project does not have, or when the fixture tests fail because fixture.json no longer matches. Covers adding a fixture branch, pinning it, and publishing it.
---

# The fixture project

`eng/Fixture/FixtureProject.cs` builds *Tally* and its fork as `fixture/*` branches with fixed commits.
`eng/Fixture/fixture.json` pins each branch's commit and what `check`, `fold` and `order` make of it. Every lane
starts from these branches; do not build another sample project in a test.

## Rules

- A published fixture branch never moves and is never deleted. Tests of older versions of Oxbow rely on it.
- An edit to anything a branch is built from changes its commit, and the commit of every branch built on it.
  Add; do not edit. A new state is a new branch built on `fixture/stack` or `fixture/upstream`.
- If the stack itself must change, that is a new fixture: new branch names (`fixture2/...`), new pins, and the
  maintainer's decision.
- Only the maintainer pushes fixture branches and sets their protection. Prepare; do not push.

## Adding a branch

1. Add it in `BuildBroken`, `BuildStops` or `BuildStacks`, as the stack plus the fewest commits that make the state.
2. Add its entry to `fixture.json` with its `about`; leave the rest empty.
3. `OXBOW_FIXTURE_PIN=<file> dotnet test --project tests/Oxbow.Dogfood.Tests --filter "ClassName~FixtureTests"`
   writes what Oxbow makes of every branch. Check that no existing branch's commit changed, read the new row,
   and copy it into `fixture.json` only if it is what the design says should happen.
4. Cite the branch in `tests/negative-cases.json` if it is a way to fail.
5. `dotnet run --project eng/Fixture -- <new directory>` must end with "The fixture is the pinned one."
6. Tell the maintainer which branches to push from that directory:
   `git push <oxbow> fixture/<name>`. `ThePublishedBranchesAreThePinnedOnes` (with `OXBOW_FIXTURE_REMOTE`) then
   holds the published branches to the pins.

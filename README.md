# Oxbow

Keep a fork as upstream plus a short stack of recorded changes: layered in waves from small fixes outwards, moved
onto newer upstreams deliberately, and retired as upstream takes them.

An oxbow is the loop a river carves away from its main course. It flows beside the river for a while, and is
cut off when the river straightens. A fork managed with Oxbow works the same way: it carries its own changes
beside upstream, and each change leaves once upstream has it. An empty oxbow is the goal.

**Status: being designed.** Nothing is released yet. The first implementation is being extracted from
`eng/lake/Lake.Stack` in [rtkelly-labs/Lake.Parquet](https://github.com/rtkelly-labs/Lake.Parquet), the first stack
to run on Oxbow. Its upstream (aloneguid/parquet-dotnet) has been deleted, so its base is a fixed one: upstream's last
commit, kept as the frozen branch `original-master`.

## What it does

- Keeps upstream's history untouched, with the fork's changes as a linear stack on top: one commit and one
  record per change, never a merge.
- Names each change by a three-word slug and derives the stack's order from the dependencies records declare.
- Layers changes in [waves](docs/design/waves.md), so small fixes never lean on aggressive changes and can be
  offered upstream alone.
- Re-runs mechanical changes (formatting, renames) from pinned recipes instead of replaying them, in any language.
- Rebaselines on the fork's own cadence, checking first whether upstream has solved a problem its own way.
- Backs up before every rewrite and keeps every released version as an immutable history ref.
- Prepares changes for upstream on upstream's terms, and never sends anything itself.
- Works for people and agents alike: `--json` everywhere, `oxbow next`, and `oxbow serve` to see it all.

## Documentation

Everything lives in [`docs/`](docs/index.md), an
[Open Knowledge Format](https://github.com/GoogleCloudPlatform/knowledge-catalog/blob/main/okf/SPEC.md) bundle:

- [Vision](docs/vision.md): why Oxbow exists, what it is and is not.
- [Design](docs/index.md#design): changes, waves, recipes, rebaselining, upstreaming, refs, configuration, agents, CI.
- [Decisions](docs/decisions/index.md): every decision, dated, with why.

## Contributing

See [CONTRIBUTING](docs/CONTRIBUTING.md), the [AI policy](docs/AI_POLICY.md) and the
[code of conduct](docs/CODE_OF_CONDUCT.md). Report security problems privately: [SECURITY](docs/SECURITY.md).

## Licence

[MIT](LICENSE).

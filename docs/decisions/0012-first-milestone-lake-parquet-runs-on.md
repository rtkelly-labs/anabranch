---
type: decision
title: "First milestone: Lake.Parquet runs on Oxbow"
description: "Extract `Lake.Stack` into Oxbow, then add waves, then `oxbow serve`, with Lake.Parquet as the first fork; done when it rebaselines and releases with `oxbow` alone and `eng/lake/Lake.Stack` is deleted."
status: stable
tags: [oxbow, decision]
decided:
  by: human:rtkelly13
  at: 2026-11-03
generated:
  by: claude-opus-5.5
  at: 2026-11-03
sources:
  - resource: https://claude.ai/code/session_01Mdbr1xrN7Re6J4hbdfbCou
    title: Design session
    author: human:rtkelly13
---

# 12. First milestone: Lake.Parquet runs on Oxbow

Extract `Lake.Stack` into Oxbow, then add waves, then `oxbow serve`, with Lake.Parquet as the first fork; done
when it rebaselines and releases with `oxbow` alone and `eng/lake/Lake.Stack` is deleted. See
[roadmap.md](../roadmap.md).

Why: the tool already works and is tested against a real stack of 90 changes; starting again on a toy fork
would throw that away.

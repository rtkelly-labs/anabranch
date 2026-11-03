---
type: decision
title: ".NET, shipped as native AOT binaries and a dotnet tool"
description: "Oxbow is written in C# on .NET 10."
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

# 1. .NET, shipped as native AOT binaries and a `dotnet tool`

Oxbow is written in C# on .NET 10. It is published as a native AOT executable per platform, so a fork in any
language can use it without a .NET runtime, and as a `dotnet tool` for .NET forks.

Why: the first implementation already exists in C# (`eng/lake/Lake.Stack` in rtkelly-labs/parquet-dotnet, with
tests that drive real git repositories), so this extracts it rather than rewriting it. The type system makes
wrong states fail to compile, which is what Python-written tools of this kind lacked. Git, and jj where it is
used, are driven through their command lines, which keeps Oxbow independent of either's internals. Rust was the
alternative, for native jj integration through jj's library.

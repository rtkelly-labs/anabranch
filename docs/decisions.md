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


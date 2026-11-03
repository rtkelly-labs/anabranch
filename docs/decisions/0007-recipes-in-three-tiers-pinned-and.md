---
type: decision
title: "Recipes in three tiers, pinned and run without a shell"
description: "A regenerated change's record names a strategy: built into Oxbow (text and file edits, any language), structural (ast-grep rules, many languages), or a language's own tool, through a plain command or a strategy pack that describes its strategies."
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

# 7. Recipes in three tiers, pinned and run without a shell

A regenerated change's record names a strategy: built into Oxbow (text and file edits, any language),
structural (ast-grep rules, many languages), or a language's own tool, through a plain command or a strategy
pack that describes its strategies. Every tool is pinned by a manifest, every command is an argument list, and
every recipe is scoped by globs and proven deterministic by `oxbow verify`. See [recipes.md](../design/recipes.md).

Why: forks are in many languages and some edits only one language's tools can make. Tiers keep the common cases
portable and the specific ones possible, and pinning makes a recipe give the same result on every machine.

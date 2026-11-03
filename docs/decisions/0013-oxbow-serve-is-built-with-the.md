---
type: decision
title: "oxbow serve is built with the rtkelly-labs design system"
description: "The web application's interface is a React application built with `@rtkelly-labs/design-system` (React, Tailwind 4, the midnight and sketch themes)."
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

# 13. `oxbow serve` is built with the rtkelly-labs design system

The web application's interface is a React application built with `@rtkelly-labs/design-system` (React, Tailwind
4, the midnight and sketch themes). ASP.NET serves it and a JSON API over Oxbow's library, using source-generated
JSON so it stays native AOT. The interface is built when Oxbow is built and embedded in the binary, so running
`oxbow serve` needs no Node. The command line's interactive prompts (`oxbow waves init`) take their colours from
the design system's tokens (`tokens/*.tokens.json`), so the terminal and the web application look like one tool.

Why: the design system already holds the components, themes and gates; building on it gives Oxbow a consistent
interface for free and makes Oxbow another consumer that keeps the design system honest.

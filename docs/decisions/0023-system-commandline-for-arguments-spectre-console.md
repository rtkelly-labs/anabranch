---
type: decision
title: "System.CommandLine for arguments; Spectre.Console for output, plain for agents"
description: "The command parses with System.CommandLine and writes with Spectre.Console. Output is styled at a terminal and plain under an agent, in CI or in a pipe; `--plain` and `--rich` override the choice."
status: stable
tags: [oxbow, decision, cli, agents]
decided:
  by: human:rtkelly13
  at: 2026-11-03
generated:
  by: claude-opus-5.5
  at: 2026-11-03
sources:
  - resource: https://github.com/agentsmd/agents.md/issues/136
    title: "Proposal: standard environment variable for agent runtime detection"
  - resource: https://github.com/vercel/vercel/tree/main/packages/detect-agent
    title: "@vercel/detect-agent"
  - resource: https://no-color.org
    title: NO_COLOR
---

# 23. System.CommandLine for arguments; Spectre.Console for output, plain for agents

`oxbow` parses its arguments with System.CommandLine and writes its output with Spectre.Console: the core
package only, not `Spectre.Console.Cli`.

Output is plain under an agent, in CI, with `NO_COLOR` or `TERM=dumb`, or when the stream is redirected. It is
styled at a terminal. There is no single standard for spotting an agent yet. Oxbow reads the two general
variables, `AI_AGENT` and `AGENT`, and the ones particular tools set: `CLAUDECODE`, `GEMINI_CLI`, `CODEX_SANDBOX`,
`CODEX_THREAD_ID` and `CURSOR_AGENT`. A variable set to `0` or `false` does not count. `--plain` and `--rich`, on
every command, override the choice; `--version` takes either. Plain output is text without colour or layout,
for reading; `--json` is still the form agents parse (decision 17).

Why: both libraries work with native AOT (decision 1); CommandLineParser and `Spectre.Console.Cli` bind through
reflection and do not. Styling helps a person and only costs an agent tokens, so it is on only where a person is
likely to be.

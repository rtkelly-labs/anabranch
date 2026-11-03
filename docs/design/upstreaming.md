---
type: design
title: "Upstreaming"
description: "A change's path upstream, on upstream's terms, and the material Oxbow prepares."
status: draft
tags: [oxbow, upstream, lifecycle, policy]
generated:
  by: claude-opus-5.5
  at: 2026-11-03
sources:
  - resource: https://claude.ai/code/session_01Mdbr1xrN7Re6J4hbdfbCou
    title: Design session
    author: human:rtkelly13
---

# Upstreaming

Oxbow keeps a path open for every suitable change to be accepted upstream, on upstream's terms, and lets the
fork shrink as changes are accepted. It prepares and tracks; a person decides what to send and sends it.

## A change's lifecycle

A change's record carries its upstream `status`; each move is made by an `oxbow` command.

| Status | Meaning | Moved by |
|---|---|---|
| `fork-only` | Not meant for upstream, or not yet | The default |
| `candidate` | Ready to be offered: in an inner wave, independent of outer ones, building and passing alone on upstream's code | `oxbow upstream ready <slug>`, which checks all of that |
| `offered` | A person has sent it; the record holds the link | `oxbow upstream offered <slug> <url>` |
| `accepted` | Merged upstream, not yet in a release the stack is based on | `oxbow upstream accepted <slug> <url>` |
| `released` | In the upstream release the stack is based on | Detected at rebaseline, which drops the change and keeps its history refs |
| `declined` | Upstream said no; the record says why | `oxbow upstream declined <slug> <reason>` |
| `superseded` | Upstream solved the problem its own way, found at a rebaseline ([rebaselining.md](rebaselining.md)) | Recorded when the review decides; the change is dropped |

A declined change stays in the fork, and may move to an outer wave. A record also links the upstream issues and
pull requests that relate to its problem, its own and other people's, so a rebaseline can notice when someone
else's fix lands.

## Preparing material

`oxbow upstream prepare <slug>` writes, for a person to use:

- the change rebuilt on upstream's current code as a branch (`change/<slug>`) and a patch;
- a description drawn from the record: the problem, the behaviour changed, the evidence, compatibility;
- upstream's contribution checklist, from its policy.

## Upstream's policy

`oxbow.toml` records what upstream asks of contributions, and Oxbow follows it:

```toml
[upstream.policy]
ai_assisted = "refused"       # accepted | disclosed | refused
contributing = "CONTRIBUTING.md"
issue_first = true            # upstream wants an issue before a pull request
```

Where AI-assisted contributions are refused, `oxbow upstream ready` requires the record to say the change was
re-made by a person (who, and from which record), rather than offering the agent-written change with its
attribution removed. Where they must be disclosed, `prepare` includes the disclosure.

---
type: policy
title: "Security policy"
description: "How to report a vulnerability in Oxbow privately."
status: stable
tags: [oxbow, security]
generated:
  by: claude-opus-5.5
  at: 2026-11-03
---

# Security policy

## Supported versions

Oxbow has not been released yet. Once it has, the latest release is supported.

## Reporting a vulnerability

Do not open a public issue. Report it privately through GitHub's
[private vulnerability reporting](https://github.com/rtkelly-labs/oxbow/security/advisories/new), or by email to
`ryan@ryankelly.dev`, with steps to reproduce it and any proof of concept. You will get an acknowledgement within
48 hours.

Oxbow rewrites git history, runs pinned tools and packs from a fork's configuration, and pushes with a token.
Reports about any of those are especially welcome: a pack or recipe changing files outside its declared globs, a
command reaching a shell, a token exposed, or history refs moved or deleted.

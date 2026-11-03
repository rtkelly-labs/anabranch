---
type: policy
title: "AI policy"
description: "How AI tools may be used in Oxbow, who is accountable, and how their use is disclosed."
status: stable
tags: [oxbow, ai, policy]
generated:
  by: claude-opus-5.5
  at: 2026-11-03
---

# AI policy

Oxbow is built largely with coding agents, and is built for forks that are. This policy applies to every
contribution to rtkelly-labs/oxbow: code, documents, issues and reviews.

## A person is accountable

Using AI tools is welcome. The person who submits a contribution is accountable for all of it: they have read
it, understood it and tested it, and can explain its design in review. An AI tool is never the author.

Not accepted:

- Issues or pull requests opened by an agent without a person curating and checking them.
- Code or explanations the submitter has not read and tested.
- References that do not exist: invented APIs, dependencies, benchmark numbers or sources.

## Disclosure

- **Commits** made with substantial AI help carry a trailer naming the tool, such as
  `Co-Authored-By: Claude <noreply@anthropic.com>` or `Assisted-by: <tool>`.
- **Pull requests** say in their description which parts were AI-assisted.
- **Documents** record their author in frontmatter (`generated.by`), and carry `verified` once a person has
  checked agent-written content.

Attribution is never removed to hide how a contribution was made.

## Oxbow and other projects

Oxbow follows each upstream's own policy on AI-assisted contributions
([decision 14](decisions/0014-offboarding-changes-upstream-is-a-purpose.md)). Where an upstream refuses them, a
change is re-made by a person before it is offered, and Oxbow never sends anything upstream itself.

## Licensing

Contributions are made under the [MIT License](../LICENSE). Submitters make sure AI-generated content brings in
no code under an incompatible licence and infringes no one's rights.

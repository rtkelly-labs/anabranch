# Oxbow: Vision

> Draft, being written through a grilling session. Each section is filled in once its questions are settled.

## The problem

## What Oxbow is

- **Upstream's history, untouched, plus a linear stack.** Nothing is ever merged above upstream, so the fork's
  changes are always exactly the commits between upstream and the stack's head, one commit per change.
- **Changes named by what they do.** A change's identity is its slug, three words like `bss_int16_columns`, used
  in its commit, record, branch and history refs. Numbers are only positions in the current order.
- **A stack that is reworked, not appended to.** Between releases the stack is working material: changes are
  folded, split, reordered and re-made freely. Their order is derived from the dependencies each change's record
  declares, with cycles refused, not from when it was written.
- **Rebaselined when the fork chooses.** Each fork picks how its stack follows upstream: manually, on a schedule,
  or automatically when upstream moves or releases. Whatever the trigger, a rebaselined stack is only released
  once CI passes on it.
- **Safe to rewrite.** Every rewrite leaves a backup branch first, so no state of the stack is ever lost while it
  is being reworked.
- **Immutable once released.** Releasing the stack records the released versions as history refs that are never
  moved or deleted, so anything built on a release can still be rebuilt, and each change's past versions can be
  compared. The refs live apart from everyday branches, so git tools and agents can show or filter them out.
- **Visible.** A web application renders the stack and its whole history from the repository, knowing Oxbow's
  records, refs and releases, so a person can see what the fork carries and how each change has moved.
- **Branches with roles, but no merges.** Like gitflow there is a working line, a release line and a record of
  releases; unlike gitflow, they are moved by rebasing and promotion, never joined by merge commits.

## What Oxbow is not

## Who it is for

A small team, or one maintainer, who forks an open-source project they do not control and wants their changes to
end up upstream. Upstream is the intended home for every change; the fork exists because the people who need the
changes cannot wait. Few people maintain it, so the tool enforces the process rather than anyone remembering it,
and coding agents do much of the work, so every rule is checkable by a machine and every change is recorded well
enough to be re-made from its record.

It is built for one upstream and one stack per repository, of tens to low hundreds of changes.

It is not for:

- **Long-lived product forks** that diverge for good (distributions, vendor kernels). They carry their changes
  indefinitely, and have quilt and Debian's patch queues for it.
- **Stacked pull requests on your own repository** (Graphite, ghstack, gh-stack): temporary review units against
  code you own.
- **Mirrors** that only sync upstream and carry nothing of their own.

## Principles

## Success

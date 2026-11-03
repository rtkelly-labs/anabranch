---
type: decision
title: "Rebaselining checks for upstream's own solutions, then replays outwards and stops at a conflict"
description: "Before replaying, each change's test is run on the new upstream code without the change, and its linked upstream issues and pull requests are checked; a change whose problem upstream may have solved, by any route, goes under review and is recorded as superseded, adapted or kept."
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

# 16. Rebaselining checks for upstream's own solutions, then replays outwards and stops at a conflict

Before replaying, each change's test is run on the new upstream code without the change, and its linked upstream
issues and pull requests are checked; a change whose problem upstream may have solved, by any route, goes under
review and is recorded as superseded, adapted or kept. Then waves are replayed outwards, each change proven by
`verify`, stopping at the first conflict with a backup kept; conflicts are re-made from the record, not merged,
and `oxbow rebaseline --continue` resumes from that point (`--abort` restores the backup). Unattended rebaselines open a draft pull request on the fork when they need a decision. See
[rebaselining.md](../design/rebaselining.md).

Why: upstream and other people fix the same problems independently, sometimes better; replaying the fork's
change over theirs would hide that and carry a change upstream no longer needs. The test that proves a change
is also what detects that it is no longer needed.

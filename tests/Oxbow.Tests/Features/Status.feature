Feature: Status
  `oxbow status` lists the stack's changes in commit order: each change's place in the derived order, its slug,
  kind, status, group, how many files its commit touches, and its title. Pending fixups are listed under their
  change. It reports and does not judge, so it exits 0 whatever the stack holds.

  Background:
    Given a fork of upstream

  Scenario: One row for each change, with its fixups under it
    Given the change "fix_a_thing"
    And the change "fix_b_thing" that depends on "fix_a_thing"
    And a fixup of "fix_a_thing"
    When I run "oxbow status --plain --repo {repo} --upstream upstream --prefix fork"
    Then the exit code is 0
    And the output contains "#  slug         kind  status     group  files  title"
    And the output contains "1  fix_a_thing  code  fork-only  -      2      fix a thing"
    And the output contains "    pending "
    And the output contains " fixup! fork(fix_a_thing): fix a thing"
    And the output contains "2  fix_b_thing  code  fork-only  -      2      fix b thing"

  Scenario: An empty stack says so
    When I run "oxbow status --plain --repo {repo} --upstream upstream --prefix fork"
    Then the exit code is 0
    And the output contains "No changes on "

  Scenario: Problems are check's business; status still lists the changes
    Given the change "fix_b_thing"
    And the change "fix_a_thing"
    And the commit "tweak a thing"
    When I run "oxbow status --plain --repo {repo} --upstream upstream --prefix fork"
    Then the exit code is 0
    And the output contains "2  fix_b_thing"
    And the output contains "1  fix_a_thing"
    And the output does not contain "tweak a thing"

  Scenario: A table when the output is styled
    Given the change "fix_a_thing"
    When I run "oxbow status --rich --repo {repo} --upstream upstream --prefix fork"
    Then the exit code is 0
    And the output contains "│ fix_a_thing │"

  Scenario: The changes as JSON
    Given the change "fix_a_thing"
    And the change "fix_b_thing" that depends on "fix_a_thing"
    And a fixup of "fix_a_thing"
    When I run "oxbow status --repo {repo} --upstream upstream --prefix fork --json"
    Then the exit code is 0
    And the JSON output has "changes[0].number" equal to "1"
    And the JSON output has "changes[0].slug" equal to "fix_a_thing"
    And the JSON output has "changes[0].title" equal to "fix a thing"
    And the JSON output has "changes[0].kind" equal to "code"
    And the JSON output has "changes[0].status" equal to "fork-only"
    And the JSON output has "changes[0].evidence" equal to "failing-test"
    And the JSON output has "changes[0].group" equal to "null"
    And the JSON output has "changes[0].files[0]" equal to "changes/fix_a_thing.md"
    And the JSON output has "changes[0].fixups[0].subject" equal to "fixup! fork(fix_a_thing): fix a thing"
    And the JSON output has "changes[1].depends_on[0]" equal to "fix_a_thing"

  Scenario: A head that names no commit means status could not run
    When I run "oxbow status --plain --repo {repo} --upstream upstream --prefix fork --head no-such-branch"
    Then the exit code is 2
    And the error output contains "no-such-branch"

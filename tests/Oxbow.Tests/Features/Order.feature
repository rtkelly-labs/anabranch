Feature: Order
  `oxbow order` puts the changes in the order their records derive, on the same base. It refuses while anything
  but the order is wrong, backs the stack up under refs/oxbow/backup/ before it rewrites it, and keeps the final
  tree. A conflict stops it with exit code 3, to be resolved and continued, or aborted.

  Background:
    Given a fork of upstream

  Scenario: Changes out of the derived order are put in it
    Given the change "fix_b_thing"
    And the change "fix_a_thing"
    When I run "oxbow order --plain --repo {repo} --upstream upstream --prefix fork"
    Then the exit code is 0
    And the output contains "Moved: fix_a_thing, fix_b_thing."
    And the output contains "The final tree is unchanged."
    And the log above "upstream: start" is "fork(fix_a_thing): fix a thing | fork(fix_b_thing): fix b thing"
    And a backup of the stack at "fork(fix_a_thing): fix a thing" is kept
    When I run "oxbow check --plain --repo {repo} --upstream upstream --prefix fork"
    Then the exit code is 0

  Scenario: Changes already in the derived order are left as they are
    Given the change "fix_a_thing"
    And the change "fix_b_thing" that depends on "fix_a_thing"
    When I run "oxbow order --plain --repo {repo} --upstream upstream --prefix fork"
    Then the exit code is 0
    And the output contains "already in the derived order"

  Scenario: A fixup waiting to be folded stops an order before it starts
    Given the change "fix_b_thing"
    And the change "fix_a_thing"
    And a fixup of "fix_b_thing"
    When I run "oxbow order --plain --repo {repo} --upstream upstream --prefix fork"
    Then the exit code is 1
    And the output contains "[fixup-pending]"
    And the output contains "Run oxbow fold first"
    And the log above "upstream: start" is "fork(fix_b_thing): fix b thing | fork(fix_a_thing): fix a thing | fixup! fork(fix_b_thing): fix b thing"

  Scenario: Any other problem stops an order before it starts
    Given the change "fix_b_thing"
    And the change "fix_a_thing"
    And the commit "tweak a thing"
    When I run "oxbow order --plain --repo {repo} --upstream upstream --prefix fork"
    Then the exit code is 1
    And the output contains "problem [not-a-change]"
    And the output contains "Nothing was rewritten."

  Scenario: A conflict stops an order, and the order can be aborted
    Given the change "fix_b_thing" that sets "src/shared.txt" to "b"
    And the change "fix_a_thing" that sets "src/shared.txt" to "a"
    When I run "oxbow order --plain --repo {repo} --upstream upstream --prefix fork"
    Then the exit code is 3
    And the output contains "conflict: src/shared.txt"
    When I run "oxbow order --plain --repo {repo} --abort"
    Then the exit code is 0
    And the log above "upstream: start" is "fork(fix_b_thing): fix b thing | fork(fix_a_thing): fix a thing"

  Scenario: A stopped order continues once its conflicts are resolved
    Given the change "fix_b_thing" that sets "src/shared.txt" to "b"
    And the change "fix_a_thing" that sets "src/shared.txt" to "a"
    When I run "oxbow order --plain --repo {repo} --upstream upstream --prefix fork"
    Then the exit code is 3
    When I set "src/shared.txt" to "a" and add it
    And I run "oxbow order --plain --repo {repo} --continue"
    Then the exit code is 3
    And the output contains "conflict: src/shared.txt"
    When I set "src/shared.txt" to "a" and add it
    And I run "oxbow order --plain --repo {repo} --continue"
    Then the exit code is 0
    And the output contains "The final tree is unchanged."
    And the log above "upstream: start" is "fork(fix_a_thing): fix a thing | fork(fix_b_thing): fix b thing"

  Scenario: --continue after the rebase was aborted with git never moves the branch
    Given the change "fix_b_thing" that sets "src/shared.txt" to "b"
    And the change "fix_a_thing" that sets "src/shared.txt" to "a"
    When I run "oxbow order --plain --repo {repo} --upstream upstream --prefix fork"
    Then the exit code is 3
    When I run git "rebase --abort"
    And the commit "later work"
    And I run "oxbow order --plain --repo {repo} --continue"
    Then the exit code is 2
    And the error output contains "no order in progress"
    And the log above "upstream: start" is "fork(fix_b_thing): fix b thing | fork(fix_a_thing): fix a thing | later work"
    When I run "oxbow order --plain --repo {repo} --continue"
    Then the exit code is 2

  Scenario: --continue with no order in progress cannot run
    When I run "oxbow order --plain --repo {repo} --continue"
    Then the exit code is 2
    And the error output contains "no order in progress"

  Scenario: --upstream and --prefix are required to start an order
    When I run "oxbow order --plain --repo {repo}"
    Then the exit code is 1
    And the error output contains "--upstream is required to start an order."
    And the error output contains "--prefix is required to start an order."

  Scenario: The stack options do not combine with --continue
    When I run "oxbow order --plain --repo {repo} --continue --upstream upstream"
    Then the exit code is 1
    And the error output contains "--continue and --abort resume one"

  Scenario: The result as JSON
    Given the change "fix_b_thing"
    And the change "fix_a_thing"
    When I run "oxbow order --repo {repo} --upstream upstream --prefix fork --json"
    Then the exit code is 0
    And the JSON output has "state" equal to "done"
    And the JSON output has "moved[0]" equal to "fix_a_thing"
    And the JSON output has "moved[1]" equal to "fix_b_thing"

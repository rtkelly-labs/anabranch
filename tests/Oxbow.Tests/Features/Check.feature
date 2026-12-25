Feature: Check
  `oxbow check` proves the stack: every commit above upstream is a recorded change, each change's commit adds
  its own record, and the changes come in the derived order. Problems fail it with exit code 1; notices, such as
  a fixup waiting to be folded, do not. Exit code 2 means it could not run.

  Background:
    Given a fork of upstream

  Scenario: A stack of recorded changes in the derived order passes
    Given the change "fix_a_thing"
    And the change "fix_b_thing" that depends on "fix_a_thing"
    When I run "oxbow check --plain --repo {repo} --upstream upstream --prefix fork"
    Then the exit code is 0
    And the output contains "ok: 2 changes on "
    And the output contains " (upstream)"

  Scenario: A fixup waiting to be folded is a notice, and passes
    Given the change "fix_a_thing"
    And a fixup of "fix_a_thing"
    When I run "oxbow check --plain --repo {repo} --upstream upstream --prefix fork"
    Then the exit code is 0
    And the output contains "notice [fixup-pending]"
    And the output contains "run `oxbow fold`"

  Scenario: A commit that is not a change fails
    Given the change "fix_a_thing"
    And the commit "tweak a thing"
    When I run "oxbow check --plain --repo {repo} --upstream upstream --prefix fork"
    Then the exit code is 1
    And the output contains "problem [not-a-change]"
    And the output contains "'tweak a thing' is not a change"
    And the output contains "1 problem"

  Scenario: Changes out of the derived order fail, and say how to fix it
    Given the change "fix_b_thing"
    And the change "fix_a_thing"
    When I run "oxbow check --plain --repo {repo} --upstream upstream --prefix fork"
    Then the exit code is 1
    And the output contains "problem [out-of-order] fork(fix_b_thing) is change 1, but the derived order puts fork(fix_a_thing) there: run `oxbow order`"
    And the output contains "run `oxbow order`"

  Scenario: An addition that edits upstream's files fails
    Given the addition "add_the_docs" that edits "src/upstream.txt"
    When I run "oxbow check --plain --repo {repo} --upstream upstream --prefix fork"
    Then the exit code is 1
    And the output contains "problem [addition-touches-upstream]"

  Scenario: The head can be another branch
    Given the change "fix_a_thing"
    And the commit "tweak a thing"
    When I run "oxbow check --plain --repo {repo} --upstream upstream --prefix fork --head HEAD~1"
    Then the exit code is 0
    And the output contains "ok: 1 changes on "

  Scenario: The result as JSON
    Given the change "fix_a_thing"
    And a fixup of "fix_a_thing"
    And the commit "tweak a thing"
    When I run "oxbow check --repo {repo} --upstream upstream --prefix fork --json"
    Then the exit code is 1
    And the JSON output has "ok" equal to "false"
    And the JSON output has "changes" equal to "1"
    And the JSON output has "findings[0].severity" equal to "problem"
    And the JSON output has "findings[0].code" equal to "not-a-change"
    And the JSON output has "findings[0].slug" equal to "null"
    And the JSON output has "findings[1].severity" equal to "notice"
    And the JSON output has "findings[1].code" equal to "fixup-pending"
    And the JSON output has "findings[1].slug" equal to "fix_a_thing"

  Scenario: An upstream that names no commit means check could not run
    When I run "oxbow check --plain --repo {repo} --upstream no-such-branch --prefix fork"
    Then the exit code is 2
    And the error output contains "no-such-branch"

  Scenario: --upstream and --prefix are required
    When I run "oxbow check --plain --repo {repo}"
    Then the exit code is 1
    And the error output contains "--upstream"
    And the error output contains "--prefix"

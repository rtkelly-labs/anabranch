Feature: Check a pull request
  A pull request into the stack is squash-merged, so its own commits are not the stack's: its title becomes the
  one commit's subject. `oxbow check-pr` checks the title names a change or a fixup of one, and that a new change
  brings its record. Problems fail it with exit code 1; exit code 2 means it could not run.

  Background:
    Given a fork of upstream
    And the change "fix_a_thing"
    And the branch "stack" here

  Scenario: A new change with its record passes, whatever its own commits are called
    Given the commit "work in progress"
    And the record of "fix_b_thing" is added in the commit "more work"
    When I run "oxbow check-pr --plain --repo {repo} --prefix fork --base stack" with the title "fork(fix_b_thing): fix b thing"
    Then the exit code is 0
    And the output contains "ok: 'fork(fix_b_thing): fix b thing'"

  Scenario: A title that names no change fails
    Given the commit "work in progress"
    When I run "oxbow check-pr --plain --repo {repo} --prefix fork --base stack" with the title "Fix the thing"
    Then the exit code is 1
    And the output contains "problem [not-a-change] 'Fix the thing' is not a change"

  Scenario: A new change without its record fails
    Given the commit "work in progress"
    When I run "oxbow check-pr --plain --repo {repo} --prefix fork --base stack" with the title "fork(fix_b_thing): fix b thing"
    Then the exit code is 1
    And the output contains "problem [no-record] fork(fix_b_thing) has no record changes/fix_b_thing.md"

  Scenario: A title that names an existing change, without touching its record, fails
    Given the commit "work in progress"
    When I run "oxbow check-pr --plain --repo {repo} --prefix fork --base stack" with the title "fork(fix_a_thing): fix a thing"
    Then the exit code is 1
    And the output contains "problem [record-not-in-commit]"
    And the output contains "must be added or changed in this pull request"

  Scenario: A record that is not valid fails
    Given the file "changes/fix_b_thing.md" is "no frontmatter" in the commit "a record"
    When I run "oxbow check-pr --plain --repo {repo} --prefix fork --base stack" with the title "fork(fix_b_thing): fix b thing"
    Then the exit code is 1
    And the output contains "problem [record-invalid] changes/fix_b_thing.md"

  Scenario: A fixup of a change in the stack passes
    Given the commit "work in progress"
    When I run "oxbow check-pr --plain --repo {repo} --prefix fork --base stack" with the title "fixup! fork(fix_a_thing): fix a thing"
    Then the exit code is 0

  Scenario: A fixup of a change the stack does not have fails
    Given the commit "work in progress"
    When I run "oxbow check-pr --json --repo {repo} --prefix fork --base stack" with the title "fixup! fork(fix_z_thing): fix z thing"
    Then the exit code is 1
    And the JSON output has "ok" equal to "false"
    And the JSON output has "findings[0].code" equal to "fixup-orphan"

  Scenario: A base that names no commit cannot run
    When I run "oxbow check-pr --plain --repo {repo} --prefix fork --base nowhere" with the title "fork(fix_b_thing): fix b thing"
    Then the exit code is 2
    And the error output contains "'nowhere' does not name a commit"

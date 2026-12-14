Feature: Prove a change on its own
  `oxbow verify` takes one code change at a time: upstream, what its `depends_on` names, and the change, without
  the records. The fork's test command, given after `--`, must pass there, and must fail once the change's code
  (its files outside the tests) is put back as it was without it. So each change is shown to be what makes its
  tests pass. A change that does not is exit code 1; exit code 2 means verify could not run.

  Background:
    Given a fork of upstream

  Scenario: A change whose code makes the tests pass is proven
    Given the change "fix_a_thing" that sets "src/upstream.txt" to "mended"
    When I run "oxbow verify --plain --repo {repo} --upstream upstream --prefix fork --change fix_a_thing --tests tests -- git grep -q mended src/upstream.txt"
    Then the exit code is 0
    And the output contains "proven fork(fix_a_thing): passes, and fails without its code (1 file)"

  Scenario: A change the tests pass without is untested
    Given the change "fix_a_thing"
    When I run "oxbow verify --plain --repo {repo} --upstream upstream --prefix fork --change fix_a_thing --tests tests -- git grep -q upstream src/upstream.txt"
    Then the exit code is 1
    And the output contains "untested fork(fix_a_thing): the tests still pass without its code: src/fix_a_thing.txt"

  Scenario: A change the tests fail on fails
    Given the change "fix_a_thing"
    When I run "oxbow verify --plain --repo {repo} --upstream upstream --prefix fork --change fix_a_thing --tests tests -- git grep -q absent src/upstream.txt"
    Then the exit code is 1
    And the output contains "fails fork(fix_a_thing): the tests fail on the change alone"

  Scenario: A change to tests only has to pass
    Given the change "fix_a_thing" that sets "tests/thing.txt" to "tested"
    When I run "oxbow verify --plain --repo {repo} --upstream upstream --prefix fork --change fix_a_thing --tests tests -- git grep -q tested tests/thing.txt"
    Then the exit code is 0
    And the output contains "passes fork(fix_a_thing): passes on its own (tests only)"

  Scenario: A change is proven with what it depends on, and without the rest of the stack
    Given the change "fix_a_thing"
    And the change "fix_b_thing"
    And the change "fix_c_thing" that depends on "fix_a_thing"
    When I run "oxbow verify --plain --repo {repo} --upstream upstream --prefix fork --change fix_c_thing --tests tests -- git grep -q fix_c_thing src/fix_a_thing.txt src/fix_c_thing.txt"
    Then the exit code is 0
    And the output contains "proven fork(fix_c_thing)"
    When I run "oxbow verify --plain --repo {repo} --upstream upstream --prefix fork --change fix_c_thing --tests tests -- git ls-files --error-unmatch src/fix_b_thing.txt"
    Then the exit code is 1
    And the output contains "fails fork(fix_c_thing)"

  Scenario: A fixup counts before it is folded
    Given the change "fix_a_thing"
    And a fixup of "fix_a_thing"
    When I run "oxbow verify --plain --repo {repo} --upstream upstream --prefix fork --change fix_a_thing --tests tests -- git grep -q fixed src/fix_a_thing.txt"
    Then the exit code is 0
    And the output contains "proven fork(fix_a_thing)"

  Scenario: The working tree and the branch are left alone
    Given the change "fix_a_thing" that sets "src/upstream.txt" to "mended"
    When I run "oxbow verify --plain --repo {repo} --upstream upstream --prefix fork --all --tests tests -- git grep -q mended src/upstream.txt"
    Then the exit code is 0
    And the log above "upstream: start" is "fork(fix_a_thing): fix a thing"

  Scenario: The code changes are listed for a CI matrix
    Given the change "fix_a_thing"
    And the addition "add_some_docs" that edits "docs/notes.md"
    And the change "fix_b_thing"
    When I run "oxbow verify --repo {repo} --upstream upstream --prefix fork --list"
    Then the exit code is 0
    And the output contains "fix_a_thing"
    And the output contains "fix_b_thing"
    And the output does not contain "add_some_docs"

  Scenario: The result as JSON
    Given the change "fix_a_thing" that sets "src/upstream.txt" to "mended"
    When I run "oxbow verify --json --repo {repo} --upstream upstream --prefix fork --all --tests tests -- git grep -q mended src/upstream.txt"
    Then the exit code is 0
    And the JSON output has "ok" equal to "true"

  Scenario: Verify needs a change and a test command
    Given the change "fix_a_thing"
    When I run "oxbow verify --plain --repo {repo} --upstream upstream --prefix fork --tests tests"
    Then the exit code is 2
    And the error output contains "name the changes to prove with --change"
    And the error output contains "give the fork's test command after --"

Feature: Fold
  `oxbow fold` folds fixup commits into the changes they name, keeping the stack's base and its final tree. A
  file given a merge rule is merged entry by entry, so a fixup that rehashes an entry merges cleanly into a
  stack whose later change added entries right beside it, where a line merge conflicts.

  Background:
    Given a repository whose manifest has the entries "M0=zero"
    And a change "lake(0001): add M1" that sets the entries to "M0=zero, M1=old"
    And a change "lake(0002): add M2" that sets the entries to "M0=zero, M1=old, M2=two"
    And a change "fixup! lake(0001): add M1" that sets the entries to "M0=zero, M1=new, M2=two"

  Scenario: A rehash beside a later change's entries folds with a keyed merge
    When I run "oxbow fold --plain --repo {repo} --onto base --merge manifest.json=keyed-lines:values=sha256"
    Then the exit code is 0
    And the output contains "Folded 1 commits"
    And the output contains "The final tree is unchanged."
    And the log above "base" is "lake(0001): add M1 | lake(0002): add M2"
    And at "lake(0001): add M1" the entries are "M0=zero, M1=new"
    And at "lake(0002): add M2" the entries are "M0=zero, M1=new, M2=two"
    And the final manifest is unchanged

  Scenario: Without the rule the line merge stops, and the fold can be aborted
    When I run "oxbow fold --plain --repo {repo} --onto base"
    Then the exit code is 3
    And the output contains "conflict: manifest.json"
    When I run "oxbow fold --plain --repo {repo} --abort"
    Then the exit code is 0
    And the log above "base" is "lake(0001): add M1 | lake(0002): add M2 | fixup! lake(0001): add M1"

  Scenario: A stopped fold continues once its conflicts are resolved
    When I run "oxbow fold --plain --repo {repo} --onto base"
    Then the exit code is 3
    When I resolve the manifest as "M0=zero, M1=new"
    And I run "oxbow fold --plain --repo {repo} --continue"
    Then the exit code is 3
    And the output contains "conflict: manifest.json"
    When I resolve the manifest as "M0=zero, M1=new, M2=two"
    And I run "oxbow fold --plain --repo {repo} --continue"
    Then the exit code is 0
    And the output contains "The final tree is unchanged."
    And the log above "base" is "lake(0001): add M1 | lake(0002): add M2"
    And at "lake(0001): add M1" the entries are "M0=zero, M1=new"

  Scenario: A squash-merged fixup, with its pull request's number, folds into its change
    Given a change "lake(0003): add M3" that sets the entries to "M0=zero, M1=new, M2=two, M3=three"
    And a change "fixup! lake(0003): add M3 (#14)" that sets the entries to "M0=zero, M1=new, M2=two, M3=tres"
    When I run "oxbow fold --plain --repo {repo} --onto base --merge manifest.json=keyed-lines:values=sha256"
    Then the exit code is 0
    And the output contains "Folded 2 commits"
    And the output contains "The final tree is unchanged."
    And the log above "base" is "lake(0001): add M1 | lake(0002): add M2 | lake(0003): add M3"

  Scenario: A fixup that names no change is left, and is a problem
    Given a fixup commit "fixup! lake(0009): no such change"
    When I run "oxbow fold --plain --repo {repo} --onto base --merge manifest.json=keyed-lines:values=sha256"
    Then the exit code is 1
    And the output contains "1 fixups name no change in the stack and were left as they are."
    And 1 backups are kept

  Scenario: --continue after the rebase was aborted with git changes nothing
    When I run "oxbow fold --plain --repo {repo} --onto base"
    Then the exit code is 3
    When I run git "rebase --abort"
    And I run "oxbow fold --plain --repo {repo} --continue"
    Then the exit code is 2
    And the error output contains "no fold in progress"
    And the log above "base" is "lake(0001): add M1 | lake(0002): add M2 | fixup! lake(0001): add M1"

  Scenario: --onto is required to start a fold
    When I run "oxbow fold --plain --repo {repo}"
    Then the exit code is 1
    And the error output contains "--onto is required"

Feature: Adopt records
  `oxbow adopt-records` moves a numbered stack, like Lake.Stack's, onto slugs. Every record
  docs/changes/NNNN-*.md becomes changes/<slug>.md, and every subject lake(NNNN) becomes lake(<slug>). The code,
  authors and dates are untouched, and the old stack is backed up under refs/oxbow/backup/ first.

  Background:
    Given a fork of upstream

  Scenario: A numbered stack is moved onto slugs and checks clean
    Given the numbered change 1 "package the library"
    And the numbered change 2 "fix page reads" that depends on 1
    And a fixup of the numbered change 1 "package the library"
    And the map
      | number | slug                | group     |
      | 0001   | package_the_library | packaging |
      | 0002   | fix_page_reads      |           |
    When I run "oxbow adopt-records --plain --repo {repo} --upstream upstream --from-prefix lake --from-dir docs/changes --map {repo}/map.tsv"
    Then the exit code is 0
    And the output contains "0001 -> package_the_library (packaging)"
    And the output contains "0002 -> fix_page_reads"
    And the log above "upstream: start" is "lake(package_the_library): package the library | lake(fix_page_reads): fix page reads | fixup! lake(package_the_library): package the library"
    And the record "changes/fix_page_reads.md" is at the head
    And the record "changes/fix_page_reads.md" has the line "depends_on: [package_the_library]"
    And the record "changes/package_the_library.md" has the line "group: packaging"
    And there are no numbered records at the head
    And only records differ from the backup
    And the commits keep their authors and dates
    When I run "oxbow check --plain --repo {repo} --upstream upstream --prefix lake"
    Then the exit code is 0

  Scenario: A stack out of the derived order is adopted, then ordered
    Given the numbered change 1 "fix page reads"
    And the numbered change 2 "add page cache"
    And the map
      | number | slug           | group |
      | 0001   | fix_page_reads |       |
      | 0002   | add_page_cache |       |
    When I run "oxbow adopt-records --plain --repo {repo} --upstream upstream --from-prefix lake --from-dir docs/changes --map {repo}/map.tsv --prefix fork"
    Then the exit code is 0
    And the output contains "Next: run oxbow order"
    When I run "oxbow order --plain --repo {repo} --upstream upstream --prefix fork"
    Then the exit code is 0
    And the log above "upstream: start" is "fork(add_page_cache): add page cache | fork(fix_page_reads): fix page reads"
    And 2 backups are kept
    When I run "oxbow check --plain --repo {repo} --upstream upstream --prefix fork"
    Then the exit code is 0

  Scenario: Fields Oxbow does not know are dropped and reported
    Given the numbered change 1 "package the library" with the field "pr: 1"
    And the map
      | number | slug                | group |
      | 0001   | package_the_library |       |
    When I run "oxbow adopt-records --plain --repo {repo} --upstream upstream --from-prefix lake --from-dir docs/changes --map {repo}/map.tsv"
    Then the exit code is 0
    And the output contains "dropped pr: 1 from package_the_library"

  Scenario: A map that misses a change of the stack is refused before anything moves
    Given the numbered change 1 "package the library"
    And the numbered change 2 "fix page reads"
    And the map
      | number | slug                | group |
      | 0001   | package_the_library |       |
    When I run "oxbow adopt-records --plain --repo {repo} --upstream upstream --from-prefix lake --from-dir docs/changes --map {repo}/map.tsv"
    Then the exit code is 2
    And the error output contains "0002 is in the stack but not the map"
    And the log above "upstream: start" is "lake(0001): package the library | lake(0002): fix page reads"

  Scenario: A map with a slug that is not three words is refused
    Given the numbered change 1 "package the library"
    And the map
      | number | slug    | group |
      | 0001   | package |       |
    When I run "oxbow adopt-records --plain --repo {repo} --upstream upstream --from-prefix lake --from-dir docs/changes --map {repo}/map.tsv"
    Then the exit code is 2
    And the error output contains "'package' is not three lower-case words"

  Scenario: The result as JSON
    Given the numbered change 1 "package the library"
    And the map
      | number | slug                | group |
      | 0001   | package_the_library |       |
    When I run "oxbow adopt-records --repo {repo} --upstream upstream --from-prefix lake --from-dir docs/changes --map {repo}/map.tsv --json"
    Then the exit code is 0
    And the JSON output has "ok" equal to "true"
    And the JSON output has "mapping[0].slug" equal to "package_the_library"
    And the JSON output has "next" equal to "none"

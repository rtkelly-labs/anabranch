Feature: Help
  With no command, oxbow shows its help. An unknown command is an error that says how to get help.

  Scenario: No arguments show the help
    When I run "oxbow"
    Then the exit code is 0
    And the output contains "--version"
    And the output contains "--plain"

  Scenario: An unknown command fails
    When I run "oxbow rebaseline"
    Then the exit code is 1
    And the error output contains "error: Unrecognized command or argument 'rebaseline'"
    And the error output contains "Run oxbow --help for usage."

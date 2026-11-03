Feature: Version
  `oxbow --version` prints the version of the command and nothing else, so scripts can read it.

  Scenario: The version is printed
    When I run "oxbow --version"
    Then the exit code is 0
    And the output is the version of the command
    And the version starts with "0.0.1"
    And there is no error output

  Scenario Outline: The output options can be given with --version
    When I run "oxbow <arguments>"
    Then the exit code is 0
    And the output is the version of the command

    Examples:
      | arguments         |
      | --version --plain |
      | --plain --version |
      | --version --rich  |

  Scenario: Other arguments cannot be given with --version
    When I run "oxbow --version nope"
    Then the exit code is 1
    And the error output contains "nope"

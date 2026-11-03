Feature: Output
  Output is styled for a person at a terminal, and plain for agents, CI and pipes (decision 23).
  `--plain` and `--rich` override the choice.

  Scenario: A terminal gets styled output
    When I run "oxbow rebaseline"
    Then the error output is styled

  Scenario Outline: Agents, CI and pipes get plain output
    Given <condition>
    When I run "oxbow rebaseline"
    Then the error output is plain

    Examples:
      | condition                                            |
      | the environment variable "AI_AGENT" is "claude-code" |
      | the environment variable "AGENT" is "1"              |
      | the environment variable "CLAUDECODE" is "1"         |
      | the environment variable "GEMINI_CLI" is "1"         |
      | the environment variable "CODEX_SANDBOX" is "seatbelt" |
      | the environment variable "CURSOR_AGENT" is "1"       |
      | the environment variable "CI" is "true"              |
      | the environment variable "NO_COLOR" is "1"           |
      | the environment variable "TERM" is "dumb"            |
      | the error output is redirected                       |

  Scenario: A variable set to false does not count
    Given the environment variable "CI" is "false"
    When I run "oxbow rebaseline"
    Then the error output is styled

  Scenario: --plain gives plain output at a terminal
    When I run "oxbow rebaseline --plain"
    Then the error output is plain

  Scenario: --rich gives styled output under an agent
    Given the environment variable "AI_AGENT" is "claude-code"
    When I run "oxbow rebaseline --rich"
    Then the error output is styled

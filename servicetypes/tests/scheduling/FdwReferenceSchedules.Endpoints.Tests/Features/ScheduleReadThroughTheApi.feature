@FDW-8584 @P1 @Scheduling
Feature: The API host's schedule reads state what an Event or Once schedule waits for
  The scheduler states a schedule's event name and one-time date (FDW-8584). The API host's single read and its toggle read the scheduler's answer into the
  typed schedule and send that on, so a member the typed schedule did not carry would be dropped on the way. Both reads hand on the event name and the
  one-time date as the scheduler stated them, and neither for a schedule that has none.

  Scenario Outline: The API host's <read> hands on the event an Event schedule waits for
    Given the scheduler states the schedule "On file arrival" with the event "FileArrived" and no one-time date
    When a caller asks the API host for the <read> of "On file arrival"
    Then the API host answers the schedule with the event "FileArrived"
    And the API host answers the schedule with no one-time date

    Examples:
      | read        |
      | single read |
      | toggle      |

  Scenario Outline: The API host's <read> hands on the time a Once schedule fires at
    Given the scheduler states the schedule "Year end" with no event and the one-time date "2026-12-31T23:00:00+00:00"
    When a caller asks the API host for the <read> of "Year end"
    Then the API host answers the schedule with the one-time date "2026-12-31T23:00:00+00:00"
    And the API host answers the schedule with no event

    Examples:
      | read        |
      | single read |
      | toggle      |

  Scenario: The API host's single read of a Cron schedule states neither
    Given the scheduler states the schedule "Nightly" with no event and no one-time date
    When a caller asks the API host for the single read of "Nightly"
    Then the API host answers the schedule with no event
    And the API host answers the schedule with no one-time date

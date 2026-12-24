@FDW-8373 @P1 @Scheduling
Feature: A schedule kind the Quartz scheduler cannot run is refused
  The Quartz scheduler runs Cron, Interval, Once, Manual and Event schedules. A host can add a kind of its own, and its rows read fine, but a
  schedule of a kind the scheduler has no way to run was stored with no trigger as if it were Manual, and nothing said why. It is refused with
  REFQUARTZ-60007, which states the kinds the scheduler runs, and the reconciliation pass goes on with the other schedules.

  Scenario Outline: A stored schedule of the kind <kind>, which a host added, is refused and the pass goes on
    Given an enabled "<kind>" schedule "Odd report" that the engine holds nothing for
    And an enabled "Manual" schedule "Nightly report" that the engine holds nothing for
    When the reconciliation pass runs
    Then the pass refuses "Odd report" with the code "REFQUARTZ-60007"
    And the engine is not asked to store "Odd report"
    And the engine is asked to store "Nightly report" as a "Manual" schedule

    Examples:
      | kind        |
      | Quarterly   |
      | Fortnightly |

  Scenario: A job left from before for a kind the scheduler cannot run is deleted
    Given an enabled "Fortnightly" schedule "Odd report" that the engine holds a trigger for
    When the reconciliation pass runs
    Then the engine is asked to delete "Odd report"
    And the engine is not asked to store "Odd report"
    And the pass refuses "Odd report" with the code "REFQUARTZ-60007"

  Scenario: Creating a schedule of a kind the scheduler cannot run is refused and states the kinds it runs
    Given a "Fortnightly" schedule "Odd report" to create
    When the engine is asked to create it
    Then the creation is refused with the code "REFQUARTZ-60007"
    And the refusal states the kinds "Cron, Interval, Once, Manual, Event"

  Scenario: Changing a schedule to a kind the scheduler cannot run is refused
    Given a "Fortnightly" schedule "Odd report" to create
    When the engine is asked to update it
    Then the creation is refused with the code "REFQUARTZ-60007"

  Scenario Outline: A schedule of the kind <kind> is translated as before
    Given a "<kind>" schedule "Nightly report" to create
    When the engine is asked to create it
    Then the creation is accepted

    Examples:
      | kind     |
      | Cron     |
      | Interval |
      | Once     |
      | Manual   |
      | Event    |

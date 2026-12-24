@FDW-8219 @P1 @Scheduling
Feature: Firing a schedule on demand
  Every kind of schedule can be fired now (Mike, 2026-11-29: "it should fire all of them"). The engine holds a job for every enabled schedule, a
  fire asked for is recorded as a Manual fire, and a schedule whose job is not stored yet is refused with its own code.

  Scenario: A fire asked for is recorded as a Manual fire
    Given a fire whose data marks it as asked for
    When the job reads which kind of fire it is
    Then the fire is recorded as "Manual"
    And the fire has no scheduled time of its own and is not a retry

  Scenario Outline: An enabled <kind> schedule gets a stored job and no trigger
    Given an enabled "<kind>" schedule "Nightly report" that the engine holds nothing for
    When the reconciliation pass runs
    Then the engine is asked to store "Nightly report" as a "<kind>" schedule
    And the engine is not asked to pause or delete "Nightly report"

    Examples:
      | kind   |
      | Manual |
      | Event  |

  Scenario: A schedule that changed from Cron to Manual loses its trigger
    Given an enabled "Manual" schedule "Nightly report" that the engine holds a trigger for
    When the reconciliation pass runs
    Then the engine is asked to delete "Nightly report" and then to store it as a "Manual" schedule

  Scenario: A schedule whose job is not stored yet is refused
    Given the engine holds no job for "Nightly report"
    When "Nightly report" is fired now
    Then the fire is refused with the code "REFQUARTZ-30001"
    And the engine is not asked to run the job

  Scenario: A schedule whose job is stored is fired as a Manual fire
    Given the engine holds the job for "Nightly report"
    When "Nightly report" is fired now
    Then the fire is taken
    And the engine runs the job of "Nightly report" with the fire marked as asked for

  @FDW-8450
  Scenario: A standby copy refuses the fire and Quartz is never asked
    Given the engine holds the job for "Nightly report"
    And the copy's role says standby
    When "Nightly report" is fired through the engine
    Then the fire is refused with the code "REFQUARTZ-40001"
    And the engine is not asked to run the job

  @FDW-8450
  Scenario: A copy whose role cannot be read refuses the fire
    Given the engine holds the job for "Nightly report"
    And the copy's role cannot be read
    When "Nightly report" is fired through the engine
    Then the fire is refused with the code "REFQUARTZ-60006"
    And the engine is not asked to run the job

  @FDW-8450
  Scenario: A live copy fires as before
    Given the engine holds the job for "Nightly report"
    And the copy's role says live
    When "Nightly report" is fired through the engine
    Then the fire is taken
    And the engine runs the job of "Nightly report" with the fire marked as asked for

  @FDW-8450
  Scenario: The role is asked on every fire, so a swap to standby refuses the next one
    Given the engine holds the job for "Nightly report"
    And the copy's role says live for the first fire and standby after it
    When "Nightly report" is fired through the engine twice
    Then the first fire is taken and the second is refused with the code "REFQUARTZ-40001"
    And the engine runs the job of "Nightly report" with the fire marked as asked for

  @FDW-8450
  Scenario: A host with no slot file fires as before
    Given the engine holds the job for "Nightly report"
    And the host declares no slot file
    When "Nightly report" is fired through the engine
    Then the fire is taken

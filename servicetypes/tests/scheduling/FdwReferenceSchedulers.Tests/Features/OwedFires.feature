@P0 @Scheduling @FDW-10397
Feature: A fire is owed until its run is accepted
  A fire's execution item stays open until the ETL host has accepted its run, its retries are used up or its schedule is disabled or deleted.
  The scheduler sends the open fires again when it starts and on each reconciliation pass, for the same schedule and due time.

  Background:
    Given the nightly schedule states 2 retries, 60 seconds apart

  Scenario: The scheduler stops before the ETL host answers
    Given the scheduler stops while it sends a fire
    When the nightly fire comes due
    And the scheduler starts again
    Then the fire is sent again now, as attempt 0
    And its run is accepted for the same due time under the same item
    And the fire's item is "Completed"

  Scenario: The scheduler stops after the ETL host accepted the run
    Given the scheduler stops after a fire's run is accepted
    When the nightly fire comes due
    And the scheduler starts again
    Then the fire is sent again now, as attempt 0
    And its run is accepted for the same due time under the same item
    And the fire's item is "Completed"

  Scenario: The scheduler stops between two attempts
    Given the ETL host is busy
    When the nightly fire comes due
    Then the fire's item is "Retrying"
    When the scheduler starts again
    Then the fire is sent again 60 seconds after the failure, as attempt 1
    And its run is accepted for the same due time under the same item
    And the fire's item is "Completed"

  Scenario: The retries are used up
    Given the ETL host is busy
    When the nightly fire comes due
    And the scheduler starts again and sends the fire
    And the scheduler starts again and sends the fire
    Then the fire's item is "Failed"
    When the scheduler starts again
    Then nothing is sent again

  Scenario: The ETL host refuses the fire
    Given the ETL host refuses the fire
    When the nightly fire comes due
    Then the fire's item is "Failed"
    When the scheduler starts again
    Then nothing is sent again

  Scenario: A fire that is being sent is left alone
    Given the scheduler stops while it sends a fire
    When the nightly fire comes due
    And a pass runs while the fire is being sent
    Then nothing is sent again

  Scenario: A fire whose retry Quartz holds is left alone
    Given the ETL host is busy
    When the nightly fire comes due
    And a pass runs while Quartz holds the retry
    Then nothing is sent again

  Scenario: A fire that ended before it was sent again starts nothing
    Given the scheduler stops while it sends a fire
    When the nightly fire comes due
    And the scheduler starts again
    And the fire ends before Quartz runs it
    Then the ETL host was called once

  Scenario Outline: The schedule is <change>
    Given the ETL host is busy
    When the nightly fire comes due
    And the nightly schedule is <change>
    And the scheduler starts again
    Then nothing is sent again
    And the fire's item is "<state>"

    Examples:
      | change     | state     |
      | disabled   | Cancelled |
      | deleted    | Cancelled |
      | unreadable | Retrying  |

  Scenario Outline: A fire already recorded is not made again when its trigger is created
    Given the nightly schedule is a "<kind>" schedule whose last run time was not written
    And its newest fire was recorded as "<state>"
    When the scheduler creates its triggers
    Then <answer>

    Examples:
      | kind | state     | answer                                |
      | Once | Completed | the nightly trigger is not created    |
      | Once | Skipped   | the nightly trigger is created        |
      | Cron | Completed | no missed fire of it is caught up     |

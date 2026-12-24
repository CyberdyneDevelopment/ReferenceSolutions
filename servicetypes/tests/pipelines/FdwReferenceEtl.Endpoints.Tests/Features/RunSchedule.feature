@FDW-8474 @P1 @Scheduling
Feature: A run a schedule fired is recorded with that schedule
  The row of a run in etl.PipelineExecution states the schedule that fired it, as the framework's two other writers of that row do. The etl host's trigger
  wrote it with no schedule, so every run a schedule fired showed none. A run no schedule fired keeps none: nothing stands in for the name.

  Scenario: A run the schedule "Nightly report" fired is recorded with that schedule
    Given a request to run "monthly-sales" that the schedule "Nightly report" fired
    When the trigger accepts the run
    Then the run's row is written once
    And the run's row states the schedule "Nightly report"

  Scenario: A run an API caller started is recorded with no schedule
    Given a request to run "monthly-sales" that no schedule fired
    When the trigger accepts the run
    Then the run's row is written once
    And the run's row states no schedule

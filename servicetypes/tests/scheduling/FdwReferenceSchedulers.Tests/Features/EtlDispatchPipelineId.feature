@FDW-1088 @Scheduling
Feature: The dispatcher triggers the pipeline a schedule stores by its id
  A scheduled job carries the pipeline's id and the dispatcher relays that id to the ETL server (FDW-1088), so a run resolves exactly the pipeline
  the schedule stores, never another tenant's of the same name. The schedule is "NightlyAt2", of the pipeline "Nightly", in the schedule's tenant.

  @P0 @Security
  Scenario: The run is triggered by the pipeline's id with no name
    Given the schedule stores the pipeline
    When the job of the pipeline fires
    Then the fire is accepted
    And the trigger sent states the pipeline's id, no name and the schedule's tenant

  @P0 @Security
  Scenario: The run acts with the roles the schedule recorded
    Given the schedule stores the pipeline, to run with the roles "DataEngineer, Analyst"
    When the job of the pipeline fires
    Then the fire is accepted
    And the trigger sent states the run roles "DataEngineer, Analyst"

  @FDW-9891 @P0 @Etl
  Scenario: The trigger is sent through the client of the firing schedule's connection
    Given the schedule stores the pipeline
    When the job of the pipeline fires
    Then the fire is accepted
    And the dispatcher asked for the client of the schedule it read

  @FDW-9891 @P0 @Etl
  Scenario: A schedule whose connection cannot be used fails the fire with that reason and sends nothing
    Given the schedule stores the pipeline
    And the schedule's dispatch connection cannot be used because "The platform has no connection named 'ApiJobs'"
    When the job of the pipeline fires
    Then the fire is refused
    And the fire's failure says "no connection named 'ApiJobs'"
    And no trigger was sent

  @P0 @Security
  Scenario: A job still holding a pipeline the schedule no longer stores is not run
    Given the schedule stores another pipeline
    When the job of the pipeline fires
    Then the fire is refused
    And no trigger was sent

  @P1 @Security
  Scenario: A process id that is not a pipeline's id is not run
    Given the schedule stores the pipeline
    When the job whose process id is "Nightly" fires
    Then the fire is refused
    And no trigger was sent

  @FDW-10876 @P0 @Scheduling
  Scenario: A fire for a schedule's name is not run
    Given the schedule stores the pipeline
    When the job of the pipeline fires for the schedule "NightlyAt2"
    Then the fire is refused
    And the fire's failure says "'NightlyAt2', which is not a schedule's Id"
    And no schedule was read
    And no trigger was sent

  @P1 @DataIntegrity
  Scenario: The schedule's parameters are relayed to the trigger on every run
    Given the schedule stores the pipeline, with the parameters
      | Name   | Value                |
      | Since  | 2026-10-01T00:00:00Z |
      | Region | EU                   |
    When the job of the pipeline fires
    Then the fire is accepted
    And the trigger sent states the parameters
      | Name   | Value                |
      | Region | EU                   |
      | Since  | 2026-10-01T00:00:00Z |

  @P0 @Etl
  Scenario: The schedule's name, its id and the timeout it states are relayed to the ETL server
    Given the schedule stores the pipeline, to run with the roles "DataWriter" and a timeout of 900 seconds
    When the job of the pipeline fires
    Then the fire is accepted
    And the trigger sent states the schedule "NightlyAt2", its id and a timeout of 900 seconds

  # The ETL host answers a retry of a fire (after a 504) with the run the first call started only when the key is the same (FDW-4317).
  @P0
  Scenario: Every attempt of one fire sends the same key, and a new fire sends another
    Given the schedule stores the pipeline
    When the job of the pipeline fires for the fire due at "2026-11-07T02:00:00Z", 1 second after it was due
    And the job of the pipeline fires for the fire due at "2026-11-07T02:00:00Z", 31 seconds after it was due
    And the job of the pipeline fires for the fire due at "2026-11-08T02:00:00Z", 0 seconds after it was due
    Then 3 triggers were sent
    And the first trigger's key starts with the schedule's id and its fire time is "2026-11-07T02:00:00Z"
    And the second trigger's key is the first's
    And the third trigger's key is not the first's

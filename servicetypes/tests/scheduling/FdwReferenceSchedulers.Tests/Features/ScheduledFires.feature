@P0 @Scheduling
Feature: A scheduled fire
  Quartz builds the scheduled job by constructor injection on every fire, and the job runs the schedule's pipeline for the time the fire was due. A fire of a
  schedule a policy keeps paused is not run: it is recorded as skipped (FDW-9493). The framework's fire recorder opens each fire as an execution item, the
  pipeline is started under it, and the recorder closes it with how the fire ended and writes the schedule's history (FDW-9505).

  @FDW-1055
  Scenario: Quartz builds the job from a container that registers no data gateway
    Given a container that registers the job's services and no data gateway
    When the container is asked for the job
    Then the job is built
    And the job's constructor asks for no data gateway

  @FDW-1055 @P1
  Scenario Outline: The job is not built without its <service>
    Given the job's services without the <service>
    When the job is built by hand
    Then building it throws for the missing <service>

    Examples:
      | service           |
      | fire recorder     |
      | schedule provider |
      | run recorder      |
      | policies          |

  @FDW-4387
  Scenario: An ordinary fire starts its pipeline for the time Quartz scheduled it
    Given a schedule that states no tenant
    When the schedule fires with no fire data
    Then its pipeline is started for "2026-11-08T02:00:00Z"

  @FDW-4598
  Scenario: A fire records its last run and its next run through the recorder
    Given a schedule that states no tenant
    When the schedule fires with no fire data
    Then the recorder is given the fire at "2026-11-08T02:00:01Z", the next run at "2026-11-09T02:00:00Z" and no failure

  @FDW-10876
  Scenario: A job stored under a schedule's name starts nothing
    Given a schedule that states no tenant
    When a job stored under the schedule's name fires
    Then no pipeline is started
    And no fire is opened
    And no run is recorded on the schedule
    And the job logged the code "REFQUARTZ-60011"

  @FDW-9242 @Security
  Scenario: A fire of a schedule that states a tenant runs under that tenant
    Given a schedule of the tenant "92420000-0000-0000-0000-00000000000a"
    When the schedule fires with no fire data
    Then the pipeline ran in the system context of the tenant "92420000-0000-0000-0000-00000000000a"
    And the context the fire ran in is gone after it

  @FDW-9242 @Security
  Scenario: A fire of a schedule that states no tenant runs in the system context with none
    Given a schedule that states no tenant
    When the schedule fires with no fire data
    Then the pipeline ran in the system context with no tenant
    And its pipeline is started for "2026-11-08T02:00:00Z"

  @FDW-9242 @Security
  Scenario: A fire of a schedule whose row cannot be read starts nothing and records nothing
    Given a schedule whose row cannot be read
    When the schedule fires with no fire data
    Then no pipeline is started
    And no run is recorded on the schedule
    And no fire is opened

  @FDW-3788
  Scenario: A catch-up fire starts its pipeline for the time it was due
    Given a schedule that states no tenant
    When the schedule fires as a catch-up due "2026-11-07T02:00:00Z"
    Then its pipeline is started for "2026-11-07T02:00:00Z"

  @FDW-4293
  Scenario: A retry fire starts its pipeline for the time of the fire it retries
    Given a schedule that states no tenant
    When the schedule fires as retry 1 of the fire at "2026-11-07T02:00:00Z"
    Then its pipeline is started for "2026-11-07T02:00:00Z"

  @FDW-4387
  Scenario: A catch-up whose due time cannot be read starts nothing
    Given a schedule that states no tenant
    When the schedule fires as a catch-up due "not a time"
    Then no pipeline is started

  @FDW-4387
  Scenario: A retry without the time of the fire it retries starts nothing
    Given a schedule that states no tenant
    When the schedule fires as retry 1 with no time of the fire it retries
    Then no pipeline is started

  @FDW-6144
  Scenario: A fire that failed is recorded as a failed fire, so it counts toward the failures in a row
    Given a schedule that states no tenant
    And its pipeline fails to start
    When the schedule fires with no fire data
    Then the recorder is given a "Failed" fire that counts as failed

  @FDW-9493
  Scenario: A fire of a schedule a policy keeps paused is skipped and recorded as skipped
    Given a schedule of the tenant "92420000-0000-0000-0000-00000000000a"
    And the evaluation "Nightly failures" paused it until "2026-11-08T05:00:00Z"
    When the schedule fires with no fire data
    Then no pipeline is started
    And no run is recorded on the schedule
    And the fire is closed as "Skipped", naming "Nightly failures"
    And the job logged the line 28

  @FDW-9493
  Scenario: The holds are read for the schedule as a Schedule subject at the time it fired
    Given a schedule of the tenant "92420000-0000-0000-0000-00000000000a"
    When the schedule fires with no fire data
    Then the holds were read for the "Schedule" subject of the schedule at "2026-11-08T02:00:01Z"
    And its pipeline is started for "2026-11-08T02:00:00Z"

  @FDW-9493
  Scenario: A schedule that states no tenant belongs to no policy, so no hold is read
    Given a schedule that states no tenant
    When the schedule fires with no fire data
    Then no hold was read
    And its pipeline is started for "2026-11-08T02:00:00Z"

  @FDW-9493 @FDW-10397
  Scenario: A fire whose holds cannot be read starts nothing and stays owed
    Given a schedule of the tenant "92420000-0000-0000-0000-00000000000a"
    And its holds cannot be read
    When the schedule fires with no fire data
    Then no pipeline is started
    And no run is recorded on the schedule
    And the fire of the schedule is opened, due at "2026-11-08T02:00:00Z"
    And the fire is not closed
    And the job logged the code "REFQUARTZ-60010"

  @FDW-9505
  Scenario: A fire is opened as an execution item, and its pipeline is started under it
    Given a schedule of the tenant "92420000-0000-0000-0000-00000000000a"
    When the schedule fires with no fire data
    Then the fire of the schedule is opened, due at "2026-11-08T02:00:00Z"
    And its pipeline is started under the fire's item
    And the fire is closed as "Pending"

  @FDW-9505
  Scenario: A fire whose item cannot be opened still starts its pipeline, under no item
    Given a schedule of the tenant "92420000-0000-0000-0000-00000000000a"
    And the fire recorder cannot open an item
    When the schedule fires with no fire data
    Then its pipeline is started under no item
    And the fire is closed with no item as "Pending"

  @FDW-9505
  Scenario: A fire that failed to start its pipeline is closed as failed
    Given a schedule of the tenant "92420000-0000-0000-0000-00000000000a"
    And its pipeline fails to start
    When the schedule fires with no fire data
    Then the fire is closed as "Failed"

  @FDW-9505
  Scenario: A fire of a pipeline the ETL host cannot find is closed as failed with the host's own code
    Given a schedule of the tenant "92420000-0000-0000-0000-00000000000a"
    And the ETL client answers the trigger "CLIENT-30000", relaying the host's code "ETLSERVER-30002" and the text "POST etl/trigger/pipeline answered 404: Pipeline 'Nightly' was not found"
    When the schedule fires with no fire data
    Then the fire is closed as "Failed" with the code "ETLSERVER-30002"

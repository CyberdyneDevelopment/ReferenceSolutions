@FDW-8428 @Etl @nonparallelizable
Feature: The tenant a person's manual trigger records its run in
  A server setting chooses the tenant a person's manual trigger of a pipeline records its run in: the person's own ("Caller", the shipped
  choice) or the pipeline's ("Pipeline"). The tracker refuses a tenant the caller may not change, as the real one does, so a choice never
  gives a person more reach. A call with no person behind it never asks for the choice. Under the Pipeline choice the start is judged
  where the run runs, in a view of the pipeline's tenant (FDW-8737). The pipeline triggered is "monthly-sales".

  @P0
  Scenario: Under the shipped choice a person's run is recorded in their own tenant, and the pipeline's tenant is never read
    Given the server's choice of a manual run's tenant is "Caller"
    And the pipeline belongs to "the global tenant"
    And the caller may record runs only in "tenant A"
    When a person of "tenant A" triggers the pipeline
    Then the run is accepted
    And the runs recorded were in "tenant A"
    And one run was started, in "tenant A"
    And the pipeline's tenant was read 0 times

  @P0
  Scenario: Under the pipeline's choice a person acting in the global tenant records and starts the run in the pipeline's tenant
    Given the server's choice of a manual run's tenant is "Pipeline"
    And the pipeline belongs to "tenant B"
    When a person acting in the global tenant triggers the pipeline
    Then the run is accepted
    And the runs recorded were in "tenant B"
    And one run was started, in "tenant B"
    And the pipeline's tenant was read 1 time

  @P0 @Security
  Scenario: Under the pipeline's choice a person of another tenant is refused with the tracker's code, and nothing is started
    Given the server's choice of a manual run's tenant is "Pipeline"
    And the pipeline belongs to "the global tenant"
    And the caller may record runs only in "tenant A"
    When a person of "tenant A" triggers the pipeline
    Then the run is refused, answered with the HTTP status 400 and the code "OPERATIONS-21006"
    And the runs recorded were in "the global tenant"
    And no run was started

  @P0
  Scenario: Under the pipeline's choice a pipeline that is not found is refused, and no run is recorded in any tenant
    Given the server's choice of a manual run's tenant is "Pipeline"
    And the pipeline belongs to "tenant B"
    And the pipeline cannot be found
    When a person acting in the global tenant triggers the pipeline
    Then the run is refused
    And no run was recorded
    And no run was started
    And the pipeline's tenant was read 0 times

  @P0
  Scenario: A pipeline tenant that cannot be read is passed up, and nothing is recorded in the person's tenant instead
    Given the server's choice of a manual run's tenant is "Pipeline"
    And the pipeline's tenant cannot be read: "the pipeline's tenant could not be read"
    When a person acting in the global tenant triggers the pipeline
    Then the run is refused with the message "the pipeline's tenant could not be read"
    And no run was recorded
    And no run was started

  @P0
  Scenario: A setting that cannot be read is passed up, and no run is recorded
    Given the server's choice of a manual run's tenant cannot be read: "the settings store is away"
    And the pipeline belongs to "tenant B"
    When a person of "tenant A" triggers the pipeline
    Then the run is refused with the message "the settings store is away"
    And no run was recorded
    And no run was started

  @P0
  Scenario Outline: A call with no person behind it never asks for the choice, and records the tenant it relays
    Given the server's choice of a manual run's tenant is "<choice>"
    And the pipeline belongs to "the global tenant"
    When the scheduler triggers the pipeline for "tenant B"
    Then the run is accepted
    And the runs recorded were in "tenant B"
    And one run was started, in "tenant B"
    And the choice was read 0 times
    And the pipeline's tenant was read 0 times

    Examples:
      | choice   |
      | Caller   |
      | Pipeline |

  @P0 @Security
  Scenario: Under the pipeline's choice a start is judged in the pipeline's tenant, and refused when its roles cannot run it
    Given the server's choice of a manual run's tenant is "Pipeline"
    And the pipeline belongs to "tenant B"
    And the roles of "tenant B" do not carry the run
    When a person acting in the global tenant triggers the pipeline
    Then the run is refused with a message holding "is not defined in this tenant"
    And the run roles were judged in "tenant B" only
    And no run was recorded
    And no run was started
    And no view is left open

  @P0 @Security
  Scenario: Under the pipeline's choice a start the pipeline's tenant can run is judged there and recorded there
    Given the server's choice of a manual run's tenant is "Pipeline"
    And the pipeline belongs to "tenant B"
    And the roles of "the global tenant" do not carry the run
    When a person acting in the global tenant triggers the pipeline
    Then the run is accepted
    And the run roles were judged in "tenant B" only
    And the runs recorded were in "tenant B"

  # Under the shipped choice the run's tenant is the person's own, so the start is judged in their own context and no view is opened.
  @P1 @Security
  Scenario: Under the shipped choice a start is judged in the person's own context
    Given the server's choice of a manual run's tenant is "Caller"
    And the pipeline belongs to "tenant B"
    And the caller may record runs only in "tenant A"
    And the roles of "tenant B" do not carry the run
    When a person of "tenant A" triggers the pipeline
    Then the run is accepted
    And the run roles were judged in the caller's own context only
    And the runs recorded were in "tenant A"

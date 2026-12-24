@FDW-10331 @Etl @nonparallelizable
Feature: A scheduled fire has one run
  The trigger stores the run and its key together, then starts it. A repeat of the fire answers the run that is stored, and a run the queue refuses
  is taken back. The request is a fire of the pipeline "monthly-sales".

  @P0
  Scenario: The first call for a fire starts its run as a stored run
    When the scheduler triggers a fire of the pipeline for "the relayed tenant"
    Then the trigger answers its own run with the status "Queued"
    And the run was started as a stored run that only the live copy starts

  @P0
  Scenario: A repeat of a fire answers the stored run and starts nothing
    Given an earlier call stored a run for the fire
    When the scheduler triggers a fire of the pipeline for "the relayed tenant"
    Then the trigger answers the other call's run with the status "AlreadyTriggered"
    And the steps taken were "look for the key"

  @P0
  Scenario: Of two calls for one fire at the same moment, the second answers the first one's run
    Given another call stores a run for the fire at the same moment
    When the scheduler triggers a fire of the pipeline for "the relayed tenant"
    Then the trigger answers the other call's run with the status "AlreadyTriggered"
    And the step "start the run" was not taken

  @P0
  Scenario: A run a full queue refuses is taken back, so the fire can be retried
    Given the queue is full
    When the scheduler triggers a fire of the pipeline for "the relayed tenant"
    Then the trigger answers its own run with the status "QueueFull"
    And the step "start the run" was taken before "take back the run"

  @P0
  Scenario: A refused run that could not be taken back is answered as queued, because the host will run it
    Given the queue is full
    And a stored run cannot be taken back
    When the scheduler triggers a fire of the pipeline for "the relayed tenant"
    Then the trigger answers its own run with the status "Queued"

  @P0
  Scenario: A run that requires approval is stored as waiting and is not started
    Given the pipeline requires approval
    When the scheduler triggers a fire of the pipeline for "the relayed tenant"
    Then the trigger answers its own run with the status "AwaitingApproval"
    And the run was stored as waiting for approval
    And the step "hold the run" was taken before "let go of the run"
    And the step "start the run" was not taken

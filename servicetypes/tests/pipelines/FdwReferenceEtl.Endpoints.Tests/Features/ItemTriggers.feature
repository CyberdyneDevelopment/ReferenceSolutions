@FDW-9533 @P0 @Etl
Feature: Each execution item type the trigger route starts has its own trigger
  The trigger route and the approve route find how a kind of run is started, and how a run of it held for approval is released, on the
  trigger of its execution item type. Neither route compares the type's name. A type with no trigger is not started: the trigger route
  answers 501, and the approve route refuses the run as not one that waits for approval.

  Scenario Outline: The trigger of an execution item type is looked up by the type
    When the trigger of the execution item type "<type>" is looked up
    Then the trigger found is "<trigger>"

    Examples:
      | type         | trigger         |
      | Pipeline     | PipelineTrigger |
      | Project      | ProjectTrigger  |
      | Stage        | NotFound        |
      | Step         | NotFound        |
      | Workflow     | NotFound        |
      | ScheduleFire | NotFound        |

  Scenario Outline: The trigger of a held run is looked up by the type the run is recorded as
    When the trigger that records a run as "<recorded>" is looked up
    Then the trigger found is "<trigger>"

    Examples:
      | recorded | trigger         |
      | Job      | PipelineTrigger |
      | Project  | ProjectTrigger  |
      | Stage    | NotFound        |

  Scenario: A project trigger records a Project run under the caller's tenant and queues it
    Given the project "Nfl", whose policy requires no approval
    And a person of the tenant "Afc" calls
    When the project trigger starts "Nfl" from the trigger source "Api"
    Then the run was recorded once, as a "Project" run, under the tenant "Afc"
    And the answer's status is "Queued"

  Scenario: A pipeline trigger refuses a request that states the pipeline by both its id and its name
    Given a person of the tenant "Afc" calls
    When the pipeline trigger starts a pipeline stated by both its id and its name
    Then the start is refused because a pipeline is stated by exactly one of its id or its name
    And the tracker recorded no run

  Scenario: A held run whose type no trigger records is refused with a code of its own and its type
    Given a person of the tenant "Afc" calls
    When a held "Stage" run is released
    Then the release is refused with the code "EXECUTION-20002", which says "'Stage'"

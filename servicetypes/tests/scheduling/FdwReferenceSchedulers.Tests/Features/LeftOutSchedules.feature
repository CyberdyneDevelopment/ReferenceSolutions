@FDW-8360 @P1 @Scheduling
Feature: The reconciliation pass states a schedule the list left out
  A stored schedule whose kind has no implementation (a Window row, after FDW-8360 removed the kind) is left out of the schedule list, and the list says
  so in its answer. The pass goes on with the schedules it has and states each one it left out, on every pass, so an operator finds it in the log:
  without that, the schedule would be missing and nothing would say why.

  Scenario: A schedule the list left out is stated by the pass, and the others are still reconciled
    Given an enabled "Manual" schedule "Nightly report" that the engine holds nothing for
    And the schedule list left out "Old window" of kind "Window" with the code "SERVICES-61006"
    When the reconciliation pass runs
    Then the pass states that it left out "Old window" with the code "SERVICES-61006"
    And the engine is asked to store "Nightly report" as a "Manual" schedule

  Scenario: A pass that left nothing out states nothing
    Given an enabled "Manual" schedule "Nightly report" that the engine holds nothing for
    When the reconciliation pass runs
    Then the pass states no schedule it left out

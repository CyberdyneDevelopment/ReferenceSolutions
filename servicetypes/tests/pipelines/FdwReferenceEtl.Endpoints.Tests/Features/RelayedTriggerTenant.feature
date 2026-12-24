@FDW-7410 @Etl @nonparallelizable
Feature: A service caller with no tenant starts a run of the tenant its request relays
  A service caller with no tenant of its own (the scheduler, whose token states a subject that is no id) starts a run of the tenant its request
  relays. Everything the trigger does for the request runs inside the one relayed-tenant view, so the run is stored for that
  tenant (FDW-7410). A caller with a tenant of its own gets no view. Who a scheduled fire acts as is read before its start is
  judged, and a grant that refuses the fire refuses the start (FDW-8673). The request is a fire of the pipeline "monthly-sales".

  @P0
  Scenario: A scheduler with no tenant starts a run of the tenant the request relays, and every step acts as that tenant
    When the scheduler triggers a fire of the pipeline for "the relayed tenant"
    Then the run is accepted
    And the trigger answers the run it recorded
    And the steps taken were "look for the key, read the pipeline, read the schedule's grant, judge the run roles, store the run, start the run, let go of the run"
    And every step was taken in a view of "the relayed tenant"
    And no view is left open

  # A relayed start is judged as the tenant it relays, so one that relays none is refused before it is judged or recorded (FDW-8673).
  @P0
  Scenario: A scheduler with no tenant and no tenant stated is refused and records nothing
    When the scheduler triggers a fire of the pipeline that states no tenant
    Then the run is refused with the code "ETLSERVER-20008"
    And the steps taken were "read the pipeline"
    And every step was taken with no context, as no tenant is stated
    And no view is left open

  # FDW-7989: the empty tenant in the body is no tenant, and its refusal is the caller's mistake, answered 400, not a 500. Since FDW-8673 it is
  # refused before the start is judged, with the trigger's own code.
  @P0
  Scenario: A request that relays the empty tenant is answered as the caller's mistake and records nothing
    When the scheduler triggers a fire of the pipeline for the empty tenant
    Then the run is refused, answered with the HTTP status 400 and the code "ETLSERVER-20008"
    And the step "store the run" was not taken
    And every step was taken with no context, as no tenant is stated

  @P0
  Scenario: A caller with a tenant of its own gets no view and acts as itself in its own tenant
    Given a person of a tenant of their own is signed in
    When that person triggers a fire of the pipeline for "the relayed tenant"
    Then some steps were taken
    And every step was taken in the signed-in person's own context
    And the signed-in person's own context is current afterwards

  @P0 @Security
  Scenario: Who a scheduled fire acts as is read before the start is judged, with no run yet
    When the scheduler triggers a fire of the pipeline for "the relayed tenant"
    Then the step "read the schedule's grant" was taken before "judge the run roles"
    And the grant was read for one fire, of no run yet, in "the relayed tenant", of the pipeline

  @P0 @Security
  Scenario: A fire whose grant is refused stores nothing
    Given the schedule's grant refuses the fire with the code "SCHEDULERUNAS-100847" and the text "the grant has ended"
    When the scheduler triggers a fire of the pipeline for "the relayed tenant"
    Then the run is refused with the code "SCHEDULERUNAS-100847"
    And the steps taken were "look for the key, read the pipeline, read the schedule's grant"

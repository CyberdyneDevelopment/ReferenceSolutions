@nonparallelizable @FDW-9074
Feature: A person promotes finished data sets and data stores from a development workspace into a data one over the routes of a host
  POST /workspaces/{Name}/promotions moves what the source owns into the target and answers what moved; GET /workspaces/{Name}/promotions lists what a
  workspace received and what it handed on. Each refusal the service gives answers with its own code and the status its number states. The caller sees the
  workspaces of their own tenant only.

  These scenarios run the real endpoints and the real promotion service, with its real refusals, over stand-ins for what lies outside it: the workspace
  reads, the access policy, the owner gate, the movers of the kinds and the unit of work (it keeps the promotion rows and moves the owning rows in memory).
  The service scenarios in Fdw.Services.Tests state what the unit and the movers do.

  Background:
    Given a host serving the promotion routes, with the development workspace "Sandbox" and the data workspace "Production" of one tenant, both written by "Alice" and only viewed by "Eve"
    And "Sandbox" owns the data set "Sales" and the data store "SalesStore"

  Scenario: A data set is promoted and reads back in both workspaces
    When "Alice" promotes the data set "Sales" from "Sandbox" to "Production"
    Then the host answers 200
    And the answer holds one promotion of the data set "Sales" from "Sandbox" to "Production" by "Alice"
    When "Alice" lists the promotions of "Production"
    Then the host answers 200
    And the workspace received the data set "Sales" and handed nothing on
    When "Alice" lists the promotions of "Sandbox"
    Then the host answers 200
    And the workspace handed on the data set "Sales" and received nothing

  Scenario: A data store is promoted and reads back
    When "Alice" promotes the data store "SalesStore" from "Sandbox" to "Production"
    Then the host answers 200
    And the answer holds one promotion of the data store "SalesStore" from "Sandbox" to "Production" by "Alice"
    When "Alice" lists the promotions of "Production"
    Then the workspace received the data store "SalesStore" and handed nothing on

  Scenario: A data set and a data store are promoted in one request
    When "Alice" promotes the data set "Sales" and the data store "SalesStore" from "Sandbox" to "Production"
    Then the host answers 200
    When "Alice" lists the promotions of "Production"
    Then the workspace received the data set "Sales" and the data store "SalesStore"

  Scenario: A promoted item is no longer the source's to promote
    Given "Alice" has promoted the data set "Sales" from "Sandbox" to "Production"
    When "Alice" promotes the data set "Sales" from "Sandbox" to "Production"
    Then the host answers 404
    And the refusal is "30006"

  Scenario: An item the source does not own is refused
    Given "Sandbox" does not own the data store "OtherStore"
    When "Alice" promotes the data store "OtherStore" from "Sandbox" to "Production"
    Then the host answers 404
    And the refusal is "30006"

  Scenario: A data set that reads something the source owns and that is not in the set is refused
    Given the data set "Joined" is owned by "Sandbox" and reads the data set "Sales"
    When "Alice" promotes the data set "Joined" from "Sandbox" to "Production"
    Then the host answers 409
    And the refusal is "41001"

  Scenario: The data set and what it reads are promoted together
    Given the data set "Joined" is owned by "Sandbox" and reads the data set "Sales"
    When "Alice" promotes the data sets "Joined" and "Sales" from "Sandbox" to "Production"
    Then the host answers 200
    When "Alice" lists the promotions of "Production"
    Then the workspace received the data set "Joined" and the data set "Sales"

  Scenario: An item of a kind that cannot be promoted is refused
    Given "Sandbox" owns the pipeline "Nightly"
    When "Alice" promotes the pipeline "Nightly" from "Sandbox" to "Production"
    Then the host answers 400
    And the refusal is "20022"
    And the answer lists no refusals

  Scenario: A request refused for two reasons answers with the first and lists both
    Given "Sandbox" owns the pipeline "Nightly"
    And "Production" is archived, not Active
    When "Alice" promotes the pipeline "Nightly" from "Sandbox" to "Production"
    Then the host answers 400
    And the refusal is "20021"
    And the answer lists the refusals "20021" and "20022" in that order

  Scenario: An item of a promotable kind that the host registers no mover for is refused
    Given "Sandbox" owns the data container "SalesTable", a kind this host registers no mover for
    When "Alice" promotes the data container "SalesTable" from "Sandbox" to "Production"
    Then the host answers 500
    And the refusal is "90020"

  Scenario: A kind that is not registered at all is refused
    When "Alice" promotes an item of the kind "Nonsense" from "Sandbox" to "Production"
    Then the host answers 400
    And the refusal is "20006"

  Scenario: A source that holds no development work is refused
    Given "Production" owns the data set "Reports"
    When "Alice" promotes the data set "Reports" from "Production" to "Sandbox"
    Then the host answers 400
    And the refusal is "20020"

  Scenario: A target that accepts no promotions is refused
    Given a Data Development workspace "Scratch" of the same tenant, written by "Alice"
    When "Alice" promotes the data set "Sales" from "Sandbox" to "Scratch"
    Then the host answers 400
    And the refusal is "20020"

  Scenario Outline: A target that cannot be promoted into is refused
    Given <situation>
    When "Alice" promotes the data set "Sales" from "Sandbox" to "Production"
    Then the host answers 400
    And the refusal is "20021"

    Examples:
      | situation                                    |
      | "Production" is archived, not Active         |
      | "Production" belongs to another organization |

  Scenario: A request that states no item is refused
    When "Alice" promotes no item from "Sandbox" to "Production"
    Then the host answers 400
    And the refusal is "20023"

  Scenario: A question about an item that is not answered holds the promotion
    Given the question "Why are the depths in feet?" about the data set "Sales" is not answered
    When "Alice" promotes the data set "Sales" from "Sandbox" to "Production"
    Then the host answers 409
    And the refusal is "41003"

  Scenario: A caller who may see the workspaces but not write them is refused with the 403 of the access policy
    When "Eve" promotes the data set "Sales" from "Sandbox" to "Production"
    Then the host answers 403
    And the refusal is "100002"

  Scenario: A caller may list the promotions of a workspace they may only view
    Given "Alice" has promoted the data set "Sales" from "Sandbox" to "Production"
    When "Eve" lists the promotions of "Production"
    Then the host answers 200
    And the workspace received the data set "Sales" and handed nothing on

  Scenario: A workspace of another tenant is not there for the caller
    Given the data workspace "Foreign" of another tenant, written by "Alice"
    When "Alice" lists the promotions of "Foreign"
    Then the host answers 404
    And the refusal is "30003"
    When "Alice" promotes the data set "Sales" from "Sandbox" to "Foreign"
    Then the host answers 404
    And the refusal is "30003"
    And "Sandbox" still owns the data set "Sales"

  Scenario: A workspace nobody has made is not there
    When "Alice" lists the promotions of "Nowhere"
    Then the host answers 404
    And the refusal is "30003"

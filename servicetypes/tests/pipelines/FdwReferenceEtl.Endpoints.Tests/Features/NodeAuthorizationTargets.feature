@nonparallelizable @FDW-9808 @FDW-9651 @FDW-9711 @FDW-9787 @P0 @Security
Feature: The ETL node routes are reached only through the tenant that holds the node
  GET, PATCH and DELETE /nodes/{id} declare the node they act on as a "tenant" target with RST's "orchestration_node" kind, and POST /nodes
  declares the parent it creates a node under the same way, as a target the request may leave out (a root node has no parent)
  ([AuthorizationTarget("tenant", Kind = "orchestration_node")], FDW-9808). A project, a stage and a step are all orchestration nodes, so this
  is the kind the project routes use (FDW-9798). It reads the node and answers the tenant that holds it, and FDW's target check then matches
  that tenant against the RFC 9396 authorization_details the caller's token carries. The host here serves RST's real node endpoints with
  every check RST attaches (Endpoints.AttachEndpointChecks): the permission check, then the target check. Only the node store and the way
  the caller signs in are the test's own.
  How a caller is judged depends on its kind of credential (FDW-9787): an API key reaches only what its details state, and a signed-in
  person is judged by the permission check alone when its token carries no details.

  Background:
    Given a host serving the ETL node routes with the checks RST attaches
    And the node "load-orders" is held by the tenant "cyberdyne"

  Scenario Outline: An API key whose details reach the node's tenant reaches the route
    When an API key holding "<permission>" with a tenant detail for "cyberdyne" calls <method> on the node "load-orders"
    Then the node route answers <status>

    Examples:
      | method | permission     | status |
      | GET    | projects:read  | 200    |
      | DELETE | projects:write | 204    |

  Scenario Outline: An API key whose details reach another tenant is refused on every node route, and nothing is changed
    When an API key holding "<permission>" with a tenant detail for "larosai" calls <method> on the node "load-orders"
    Then the node route answers 403
    And the node route's refusal states the tenant "cyberdyne"
    And no node was written

    Examples:
      | method | permission     |
      | GET    | projects:read  |
      | PATCH  | projects:write |
      | DELETE | projects:write |

  Scenario: An API key whose details reach another tenant cannot create a node under the node
    When an API key holding "projects:write" with a tenant detail for "larosai" creates a node under "load-orders"
    Then the node route answers 403
    And the node route's refusal states the tenant "cyberdyne"
    And no node was written

  Scenario: An API key with no authorization_details is refused
    When an API key holding "projects:write" with no authorization details calls DELETE on the node "load-orders"
    Then the node route answers 403
    And the node route's refusal says the token carries no authorization_details
    And no node was written

  Scenario: A signed-in person with no authorization_details is allowed by the permission alone
    When a signed-in person holding "projects:write" with no authorization details calls DELETE on the node "load-orders"
    Then the node route answers 204
    And the node "load-orders" was deleted

  Scenario: A node that is not found cannot be placed in a tenant, and the call is refused
    Given the node "retired" is not found
    When an API key holding "projects:write" with a tenant detail for "cyberdyne" calls DELETE on the node "retired"
    Then the node route answers 403
    And the node route's refusal says the node "retired" could not be resolved
    And no node was written

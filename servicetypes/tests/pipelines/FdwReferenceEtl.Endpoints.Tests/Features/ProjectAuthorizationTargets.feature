@nonparallelizable @FDW-9798 @FDW-9808 @FDW-9651 @FDW-9711 @FDW-9787 @P0 @Security
Feature: The ETL project routes are reached only through the tenant that holds the project
  GET, PATCH and DELETE /projects/{id} declare the project they act on as a "tenant" target with RST's "orchestration_node" kind
  ([AuthorizationTarget("tenant", Kind = "orchestration_node")], FDW-9798, FDW-9808: a project is an orchestration node, and one kind reads
  every node). The kind reads the project and answers the tenant that holds it, and
  FDW's target check then matches that tenant against the RFC 9396 authorization_details the caller's token carries. The host here
  serves RST's real project endpoints with every check RST attaches (Endpoints.AttachEndpointChecks): the permission check, then the
  target check. Only the project store and the way the caller signs in are the test's own.
  How a caller is judged depends on its kind of credential (FDW-9787): an API key reaches only what its details state, and a signed-in
  person is judged by the permission check alone when its token carries no details.

  Background:
    Given a host serving the ETL project routes with the checks RST attaches
    And the project "orders" is held by the tenant "cyberdyne"

  Scenario Outline: An API key whose details reach the project's tenant reaches the route
    When an API key holding "<permission>" with a tenant detail for "cyberdyne" calls <method> on the project "orders"
    Then the host answers <status>

    Examples:
      | method | permission     | status |
      | GET    | projects:read  | 200    |
      | DELETE | projects:write | 204    |

  Scenario Outline: An API key whose details reach another tenant is refused on every project route
    When an API key holding "<permission>" with a tenant detail for "larosai" calls <method> on the project "orders"
    Then the host answers 403
    And the refusal states the tenant "cyberdyne"
    And the project "orders" was not deleted

    Examples:
      | method | permission     |
      | GET    | projects:read  |
      | PATCH  | projects:write |
      | DELETE | projects:write |

  Scenario: An API key with no authorization_details is refused
    When an API key holding "projects:write" with no authorization details calls DELETE on the project "orders"
    Then the host answers 403
    And the refusal says the token carries no authorization_details
    And the project "orders" was not deleted

  Scenario: A signed-in person with no authorization_details is allowed by the permission alone
    When a signed-in person holding "projects:write" with no authorization details calls DELETE on the project "orders"
    Then the host answers 204
    And the project "orders" was deleted

  Scenario: A signed-in person without the permission is refused by the permission check
    When a signed-in person holding "projects:read" with no authorization details calls DELETE on the project "orders"
    Then the host answers 403
    And the project "orders" was not deleted

  Scenario: A signed-in person whose details do not reach the project's tenant is judged by them
    When a signed-in person holding "projects:write" with a tenant detail for "larosai" calls DELETE on the project "orders"
    Then the host answers 403
    And the refusal states the tenant "cyberdyne"
    And the project "orders" was not deleted

  Scenario: A project that is not found cannot be placed in a tenant, and the call is refused
    Given the project "archived" is not found
    When an API key holding "projects:read" with a tenant detail for "cyberdyne" calls GET on the project "archived"
    Then the host answers 403
    And the refusal says the project "archived" could not be resolved

  Scenario: A project that states no tenant cannot be placed in one, and the call is refused
    Given the project "unplaced" states no tenant
    When an API key holding "projects:write" with a tenant detail for "cyberdyne" calls DELETE on the project "unplaced"
    Then the host answers 403
    And the refusal says the project "unplaced" could not be resolved
    And the project "unplaced" was not deleted

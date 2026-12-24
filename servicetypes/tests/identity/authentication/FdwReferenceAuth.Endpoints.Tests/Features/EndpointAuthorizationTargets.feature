@nonparallelizable @FDW-9650 @FDW-9651 @FDW-9707 @FDW-9787 @P0 @Security
Feature: A host refuses a call whose authorization_details do not reach the target its request declares
  RST attaches every check of FDW's EndpointCheckTypes to every endpoint it serves, in the order each states (FDW-9707): the permission
  check, then the check of the targets a request declares with [AuthorizationTarget] against the RFC 9396 authorization_details the
  caller's token carries (FDW-9650), then each check the host declares as an option of the collection (here the test's own HostCheck).
  The route here is one of the test project's own, and the caller is an API key, which FDW judges by the details it carries (FDW-9787).
  RST's own routes declare their targets family by family (FDW-9651); the ETL project routes are proved in ProjectAuthorizationTargets.feature.

  Background:
    Given a host whose endpoints carry the checks RST attaches, serving a route whose request declares its tenant as a target

  Scenario: A call whose authorization_details reach the route's tenant reaches the handler
    When a caller holding "tenants:read" with a tenant detail for "cyberdyne" asks for the tenant "cyberdyne"
    Then the host answers 204
    And the host's own check ran after FDW's checks

  Scenario: A call whose authorization_details lack the route's tenant is refused
    When a caller holding "tenants:read" with a tenant detail for "cyberdyne" asks for the tenant "larosai"
    Then the host answers 403
    And the refusal states the tenant "larosai"
    And the host's own check did not run before FDW's checks refused the call

  Scenario: A call whose token carries no authorization_details is refused on a route that declares a target
    When a caller holding "tenants:read" with no authorization details asks for the tenant "cyberdyne"
    Then the host answers 403
    And the refusal states the tenant "cyberdyne"

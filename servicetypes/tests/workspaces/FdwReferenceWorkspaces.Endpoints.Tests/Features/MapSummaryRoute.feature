@nonparallelizable
Feature: GET /map/summary counts the platform's domains on a host
  The route answers the totals of the domain tables. Connections are counted through the connection provider the host
  registers, which keeps the connection domain's own record (FDW-8515).

  Scenario: The summary of everything answers 200 with the connections the connection table holds
    Given a host serving the map summary over a store holding 4 connections
    When a signed-in caller asks the host for "/api/v1/map/summary"
    Then the host answers 200
    And the answered count of "Connection" is 4
    And the answered count of "Schedule" is 0

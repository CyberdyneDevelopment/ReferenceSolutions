@nonparallelizable
Feature: An HTTP connection row may state a slot address
  The copies of a host call their own peers, so an HTTP connection's address may state ${name} (FDW-8433). The row is saved as
  stated, and the connection each copy builds uses its own value.

  Scenario Outline: Saving accepts an address that states a placeholder and keeps its text
    When a client sends an HTTP connection with the address "<address>"
    Then the connection is accepted with the address "<address>"

    Examples:
      | address                                  |
      | http://127.0.0.1:${ports__web}/api/v1/   |
      | ${services__etl__address}/api/v1/        |

  Scenario: Saving still refuses text that is no address and states no placeholder
    When a client sends an HTTP connection with the address "not-an-address"
    Then the connection is refused saying "baseUrl must be an absolute http or https address"

  Scenario: The built connection calls the address of this copy
    Given the environment states "ports__web" as "5160"
    And a stored HTTP connection "PipelineEventClient" with the address "http://127.0.0.1:${ports__web}/api/v1/"
    When the connection "PipelineEventClient" is resolved
    Then the connection's address is "http://127.0.0.1:5160/api/v1/"
    And the stored row still states the address "http://127.0.0.1:${ports__web}/api/v1/"

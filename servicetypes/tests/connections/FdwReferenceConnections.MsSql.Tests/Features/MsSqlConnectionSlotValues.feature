@nonparallelizable
Feature: A SQL Server connection row may state a slot database
  The copies of a host open their own databases, so a SQL Server connection's database may state ${name} (FDW-8433). The
  connection each copy builds opens its own database; the stored row keeps the text it states. No server is reached here.

  Scenario: The built connection names the database of this copy
    Given the environment states "databases__devOpsDb" as "devOpsDb_B"
    And a stored SQL Server connection "OpsDb" with the database "${databases__devOpsDb}"
    When the connection "OpsDb" is resolved
    Then the connection's database is "devOpsDb_B"
    And the stored row still states the database "${databases__devOpsDb}"

  Scenario: A name nothing states builds no connection
    Given a stored SQL Server connection "OpsDb" with the database "${databases__devOpsDb}"
    When the connection "OpsDb" is resolved
    Then resolving fails and says "databases__devOpsDb"

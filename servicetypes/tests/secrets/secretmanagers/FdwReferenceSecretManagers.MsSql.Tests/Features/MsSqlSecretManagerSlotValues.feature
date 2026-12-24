@nonparallelizable
Feature: A SQL Server secret manager row may state a slot database
  The seeded secret manager row names a database, which differs between the copies of a host, so it may state ${name}
  (FDW-8433). The row passes its own rules as stated, and the secret manager each copy builds is handed its own value.

  Scenario: The row passes its rules as stated
    Given a stored SQL Server secret manager "MsSqlSecrets" with the database "${databases__devConfigurationDb}"
    Then the row passes its own rules
    And the row still states the database "${databases__devConfigurationDb}"

  Scenario: The secret manager is built with the database of this copy
    Given the environment states "databases__devConfigurationDb" as "devConfigurationDb_B"
    And a stored SQL Server secret manager "MsSqlSecrets" with the database "${databases__devConfigurationDb}"
    When the secret manager "MsSqlSecrets" is resolved
    Then the secret manager is built with the database "devConfigurationDb_B"
    And the row still states the database "${databases__devConfigurationDb}"

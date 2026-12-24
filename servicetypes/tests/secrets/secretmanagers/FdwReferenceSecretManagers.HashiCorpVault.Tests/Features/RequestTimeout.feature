@nonparallelizable
Feature: The request timeout of a HashiCorp Vault secret manager is a setting
  A secret manager's row may state how many seconds a call to Vault may take. A row that states none takes the default its type
  declares, which a host can change when it registers its services (FDW-8562). Every host here is built through the type's real
  registration, and the client it gives a secret manager is the one that calls Vault.

  Scenario: A row's own timeout ends a call that Vault does not answer
    Given a host that registers the HashiCorp Vault type
    And a Vault that never answers
    And a secret manager row with a request timeout of 1 seconds
    When its secret is read
    Then the read fails with "VAULT-71000" in less than 15 seconds
    And the client it used has a timeout of 1 seconds

  Scenario: A row that states no timeout takes the type's declared default
    Given a host that registers the HashiCorp Vault type
    And a Vault that answers "stored-value"
    And a secret manager row with no request timeout
    When its secret is read
    Then the read answers "stored-value"
    And the client it used has a timeout of 30 seconds
    And the client is the Vault client the type registers

  Scenario: A default that the host changed ends a call that Vault does not answer
    Given a host that changes the default request timeout to 1 seconds and registers the HashiCorp Vault type
    And a Vault that never answers
    And a secret manager row with no request timeout
    When its secret is read
    Then the read fails with "VAULT-71000" in less than 15 seconds
    And the client it used has a timeout of 1 seconds

  Scenario: A row's own timeout wins over the host's default
    Given a host that changes the default request timeout to 5 seconds and registers the HashiCorp Vault type
    And a Vault that answers "stored-value"
    And a secret manager row with a request timeout of 45 seconds
    When its secret is read
    Then the read answers "stored-value"
    And the client it used has a timeout of 45 seconds

  Scenario: A row that is created without a timeout stores none
    Given a host that changes the default request timeout to 5 seconds and registers the HashiCorp Vault type
    When a secret manager is created with no request timeout
    Then the created row states no request timeout

  Scenario: Two secret managers on one host each have their own timeout
    Given a host that registers the HashiCorp Vault type
    And a Vault that answers "stored-value"
    When a secret manager with a request timeout of 7 seconds and one with 9 seconds are built
    Then their clients have timeouts of 7 and 9 seconds

  Scenario Outline: A timeout that cannot be used is refused when the secret manager is built
    Given a host that registers the HashiCorp Vault type
    And a secret manager row with a request timeout of <seconds> seconds
    When the secret manager is built
    Then it is refused with "<code>"

    Examples:
      | seconds    | code                 |
      | 0          | ABSTRACTIONS3-61031  |
      | -5         | ABSTRACTIONS3-61031  |
      | 2147483647 | VAULT-61003          |

  Scenario: A host's default that cannot be used stops its registration
    When a host changes the default request timeout to 0 seconds and registers the HashiCorp Vault type
    Then the registration is refused with "ABSTRACTIONS3-61029"

  Scenario: A factory built without its type has no default of its own
    Given a factory that is built without the HashiCorp Vault type
    And a secret manager row with no request timeout
    When the secret manager is built
    Then it is refused with "ABSTRACTIONS3-61028"

  Scenario: The caller's own cancel stays a cancel
    Given a host that registers the HashiCorp Vault type
    And a Vault that never answers
    And a secret manager row with a request timeout of 60 seconds
    When its secret is read and the caller cancels
    Then the read is cancelled in less than 15 seconds

Feature: A secret read that leads back to its own secret manager is refused
  A secret manager may read its own secret, a login or a client secret, through another secret manager. When the references lead back to a
  secret manager whose secret is already being read, the read would never end, so it is refused with a code (FDW-8574). HashiCorp Vault and Azure
  Key Vault share one check, so a loop through both kinds is refused too. Only a manager that needs itself to read its own secret is a loop
  (Mike, 2026-12-01): a manager whose secret is kept in another manager, which keeps its own in a third, is the normal setup and reads.

  Scenario: A HashiCorp Vault manager whose login secret is in itself is refused
    Given a HashiCorp Vault row "Hc" whose login secret is in "Hc"
    When the secret "Db" is read from the secret manager "Hc"
    Then the read is refused with "VAULT-61004"

  Scenario: Two HashiCorp Vault managers whose login secrets are in each other are refused
    Given a HashiCorp Vault row "One" whose login secret is in "Two"
    And a HashiCorp Vault row "Two" whose login secret is in "One"
    When the secret "Db" is read from the secret manager "One"
    Then the read is refused with "VAULT-61004"

  Scenario: A loop that starts at a HashiCorp Vault manager and passes an Azure one is refused
    Given a HashiCorp Vault row "Hc" whose login secret is in "Vault"
    And an Azure vault row "Vault" that signs in with "ServicePrincipal"
    And the client secret of "Vault" is in the secret manager "Hc"
    When the secret "Db" is read from the secret manager "Hc"
    Then the read is refused with "VAULT-61004"

  Scenario: A loop that starts at an Azure manager and passes a HashiCorp Vault one is refused
    Given an Azure vault row "Vault" that signs in with "ServicePrincipal"
    And a HashiCorp Vault row "Hc" whose login secret is in "Vault"
    And the client secret of "Vault" is in the secret manager "Hc"
    When the Azure vault "Vault" is resolved
    Then it is refused with "AZUREKEYVAULT-61007"

  Scenario: A chain without a loop reads its secret
    Given a HashiCorp Vault row "Hc" whose login secret is in "Store"
    And the HashiCorp Vault holds "chained-value"
    When the secret "Db" is read from the secret manager "Hc"
    Then the read answers "chained-value"

  Scenario: A chain of three secret managers reads its secret
    Given a HashiCorp Vault row "One" whose login secret is in "Two"
    And a HashiCorp Vault row "Two" whose login secret is in "Store"
    And the HashiCorp Vault holds "chained-value"
    When the secret "Db" is read from the secret manager "One"
    Then the read answers "chained-value"

  Scenario: A chain through both kinds reads its secret
    Given an Azure vault row "Vault" that signs in with "ServicePrincipal"
    And a HashiCorp Vault row "Hc" whose login secret is in "Store"
    And the client secret of "Vault" is in the secret manager "Hc"
    And the HashiCorp Vault holds "chained-client-value"
    And the Azure vault holds "database-password" under the key "Db"
    When the Azure vault "Vault" is resolved
    And the secret "Db" is read from it
    Then the read answers "database-password"
    And the sign-in sent the client secret "chained-client-value"

  Scenario: One manager read twice, one read after the other, is not refused
    Given a HashiCorp Vault row "Hc" whose login secret is in "Store"
    And the HashiCorp Vault holds "chained-value"
    When the secret "Db" is read from the secret manager "Hc"
    And the secret "Db" is read from the secret manager "Hc"
    Then the read answers "chained-value"

  Scenario: Two reads of one manager side by side do not refuse each other
    Given a HashiCorp Vault row "Hc" whose login secret is in "Store"
    And the HashiCorp Vault holds "chained-value"
    And the secret manager "Store" answers only when two reads have asked
    When the secret "Db" is read from the secret manager "Hc" twice side by side
    Then both reads answer "chained-value"

  Scenario: A cancel while the login secret is read stays a cancel, and the manager can be read again
    Given a HashiCorp Vault row "Hc" whose login secret is in "Store"
    And the HashiCorp Vault holds "chained-value"
    And reading the client secret is cancelled
    When the secret "Db" is read from the secret manager "Hc"
    Then the read is cancelled
    When reading the client secret works again
    And the secret "Db" is read from the secret manager "Hc"
    Then the read answers "chained-value"
